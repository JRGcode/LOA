using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;

namespace LOA.Systems.Paths
{
    /// <summary>The game calls the path rules need. CampaignPaths in Adapters is the game's one.</summary>
    public interface IPathWorld
    {
        /// <summary>The player's level in a game attribute ("vigor"), or 0 if there's no such attribute.</summary>
        int GetAttribute(string attributeId);
    }

    /// <summary>Something that turns what the adventurer does into path XP (C13). PathService is the one.</summary>
    public interface IPathActivity
    {
        /// <summary>Records an activity, one of <see cref="PathActivities"/>, <paramref name="amount"/> times.</summary>
        void Record(string activity, float amount = 1f);
    }

    /// <summary>Why a path action didn't happen.</summary>
    public enum PathFailure
    {
        None,

        /// <summary>Paths are switched off in the settings.</summary>
        Disabled,

        /// <summary>No path or perk has that id.</summary>
        NotFound,

        AlreadyTaken,

        /// <summary>Perks are taken in their tree's order, and the one before isn't taken.</summary>
        NeedsEarlierPerk,

        /// <summary>No point of the perk's path and no free point to spend.</summary>
        NoPoints,

        /// <summary>That path is already the focus.</summary>
        SameFocus,

        /// <summary>The focus was changed less than a year ago.</summary>
        FocusCooldown,
    }

    /// <summary>
    /// The path rules (C13), with no game code. Design: "Troops and rewards", Paths. Each path earns XP from
    /// what the adventurer does (the activities its content lists), from scripts and a little each day from
    /// its attribute. Each level gives a point to spend on that path's perks, taken in each tree's order;
    /// finishing a tree grants its trait. One path at a time is the focus and learns faster.
    /// </summary>
    public sealed class PathService : IPathActivity
    {
        public const string SystemName = "Paths";

        /// <summary>Every path bonus's source id starts with this, so they can all be cleared at once.</summary>
        public const string SourcePrefix = "loa_path:";

        public const string FocusSourceId = SourcePrefix + "focus";

        /// <summary>The focus's source name in tooltips.</summary>
        public const string FocusSourceName = "{=loa_path_focus_source}Path focus";

        public const int MaxLevel = 15;

        /// <summary>The focus path's XP raise, as a fraction.</summary>
        public const float FocusBonus = 0.5f;

        /// <summary>XP a day each path gets for each level of its attribute.</summary>
        public const float DailyXpPerAttribute = 2f;

        /// <summary>Map distance that makes one travel step of the "travelled" activity.</summary>
        public const float TravelStep = 10f;

        private readonly PathState _state;
        private readonly ContentRegistry<PathTemplate>? _paths;
        private readonly ModifierService _modifiers;
        private readonly IGameClock _clock;
        private readonly double _focusCooldownDays;
        private readonly bool _enabled;

        public PathService(PathState state, ContentRegistry<PathTemplate>? paths, ModifierService modifiers, IGameClock clock, double focusCooldownDays, bool enabled = true)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _paths = paths;
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _focusCooldownDays = focusCooldownDays;
            _enabled = enabled;
        }

        public PathState State => _state;

        public bool Enabled => _enabled;

        /// <summary>Every loaded path, in order.</summary>
        public IReadOnlyList<PathTemplate> Paths =>
            (_paths?.Entries.Select(e => e.Value) ?? Enumerable.Empty<PathTemplate>())
                .OrderBy(p => p.Order).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();

        public PathTemplate? FindPath(string id) => _paths?.Find(id);

        public PathTemplate? Focus => _state.FocusId == null ? null : FindPath(_state.FocusId);

        public PerkTemplate? FindPerk(string perkId) => Paths.SelectMany(p => p.Perks).FirstOrDefault(p => p.Id == perkId);

        public PerkTreeTemplate? FindTree(string treeId) => Paths.SelectMany(p => p.Trees).FirstOrDefault(t => t.Id == treeId);

        /// <summary>XP from a level to the next: 200, then 100 more for each level.</summary>
        public static int XpToNext(int level) => 200 + (100 * Math.Max(0, level));

        /// <summary>Total XP a path needs to reach a level.</summary>
        public static float TotalXpFor(int level)
        {
            var l = Math.Max(0, Math.Min(MaxLevel, level));
            return (200f * l) + (50f * l * (l - 1));
        }

        public static int LevelOf(float xp)
        {
            var level = 0;
            while (level < MaxLevel && xp >= TotalXpFor(level + 1))
            {
                level++;
            }

            return level;
        }

        public float XpOf(string pathId) => _state.Paths.TryGetValue(pathId, out var p) ? p.Xp : 0f;

        public int LevelOf(string pathId) => LevelOf(XpOf(pathId));

        /// <summary>XP into the current level, and the XP the level needs (0 at the top level).</summary>
        public void LevelProgress(string pathId, out float into, out int needed)
        {
            var level = LevelOf(pathId);
            into = XpOf(pathId) - TotalXpFor(level);
            needed = level >= MaxLevel ? 0 : XpToNext(level);
        }

        /// <summary>Points of the path's own left to spend.</summary>
        public int PointsOf(string pathId) => Math.Max(0, LevelOf(pathId) - (_state.Paths.TryGetValue(pathId, out var p) ? p.Spent : 0));

        public bool HasPerk(string perkId) => _state.HasPerk(perkId);

        /// <summary>True once every perk in the tree is taken: its trait applies.</summary>
        public bool HasTrait(PerkTreeTemplate tree) => tree.Trait != null && tree.Perks.All(p => _state.HasPerk(p.Id));

        /// <summary>None if the perk can be taken now.</summary>
        public PathFailure CanTake(string perkId)
        {
            if (!_enabled)
            {
                return PathFailure.Disabled;
            }

            var perk = FindPerk(perkId);
            if (perk == null)
            {
                return PathFailure.NotFound;
            }

            if (_state.HasPerk(perkId))
            {
                return PathFailure.AlreadyTaken;
            }

            var tree = FindTree(perk.TreeId);
            if (perk.Index > 0 && tree != null && !_state.HasPerk(tree.Perks[perk.Index - 1].Id))
            {
                return PathFailure.NeedsEarlierPerk;
            }

            return PointsOf(perk.PathId) > 0 || _state.FreePoints > 0 ? PathFailure.None : PathFailure.NoPoints;
        }

        /// <summary>Takes a perk with a point of its path, or a free point when the path has none.</summary>
        public PathFailure TakePerk(string perkId)
        {
            var failure = CanTake(perkId);
            if (failure != PathFailure.None)
            {
                return failure;
            }

            var perk = FindPerk(perkId)!;
            if (PointsOf(perk.PathId) > 0)
            {
                _state.Progress(perk.PathId).Spent++;
            }
            else
            {
                _state.FreePoints--;
            }

            _state.AddPerk(perkId);
            Refresh();
            return PathFailure.None;
        }

        /// <summary>Adds points any path can spend.</summary>
        public int AddFreePoints(int count)
        {
            if (!_enabled || count <= 0)
            {
                return 0;
            }

            _state.FreePoints += count;
            return count;
        }

        /// <summary>
        /// Adds XP to a path. With <paramref name="raise"/>, path_xp and the path's own stat raise it (the
        /// focus is a bonus on the path's stat). Levels gained wait in the state's LevelUps. Returns the XP added.
        /// </summary>
        public float AddXp(string pathId, float amount, bool raise = true)
        {
            var path = FindPath(pathId);
            if (!_enabled || path == null || float.IsNaN(amount) || amount <= 0f)
            {
                return 0f;
            }

            var xp = raise ? Raised(path, amount) : amount;
            if (xp <= 0f)
            {
                return 0f;
            }

            var progress = _state.Progress(path.Id);
            var before = LevelOf(progress.Xp);
            var cap = TotalXpFor(MaxLevel);
            var start = progress.Xp;
            progress.Xp = Math.Min(cap, progress.Xp + xp);
            var after = LevelOf(progress.Xp);
            for (var level = before + 1; level <= after; level++)
            {
                _state.LevelUps.Add(new PathLevelUp(path.Id, level));
            }

            return progress.Xp - start;
        }

        /// <summary>The XP an amount becomes after path_xp and the path's own stat.</summary>
        public float Raised(PathTemplate path, float amount) =>
            _modifiers.Calculate(StatKeys.PathXp).ApplyTo(_modifiers.Calculate(path.XpStat).ApplyTo(amount));

        /// <summary>Gives XP to every path that learns from the activity, <paramref name="amount"/> times its gain.</summary>
        public void Record(string activity, float amount = 1f)
        {
            if (!_enabled || amount <= 0f)
            {
                return;
            }

            foreach (var path in Paths)
            {
                if (path.Gains.TryGetValue(activity, out var gain))
                {
                    AddXp(path.Id, gain * amount);
                }
            }
        }

        /// <summary>The day's XP from each path's attribute.</summary>
        public void DailyTick(IPathWorld? world)
        {
            if (!_enabled || world == null)
            {
                return;
            }

            foreach (var path in Paths)
            {
                var level = world.GetAttribute(path.Attribute);
                if (level > 0)
                {
                    AddXp(path.Id, level * DailyXpPerAttribute);
                }
            }
        }

        /// <summary>Counts map distance travelled, giving the travelled activity for each whole step.</summary>
        public void Travel(float distance)
        {
            if (!_enabled || float.IsNaN(distance) || distance <= 0f)
            {
                return;
            }

            _state.Distance += distance;
            var steps = (int)Math.Floor(_state.Distance / TravelStep);
            if (steps > 0)
            {
                _state.Distance -= steps * TravelStep;
                Record(PathActivities.Travelled, steps);
            }
        }

        /// <summary>A settlement entered: the first visit to each gives the settlement_discovered activity.</summary>
        public bool Visit(string settlementId)
        {
            if (!_enabled || string.IsNullOrEmpty(settlementId) || !_state.Visit(settlementId))
            {
                return false;
            }

            Record(PathActivities.SettlementDiscovered);
            return true;
        }

        /// <summary>Days until the focus can change again; 0 when it can.</summary>
        public double FocusCooldownLeft => _state.FocusDay == null ? 0 : Math.Max(0, _state.FocusDay.Value + _focusCooldownDays - _clock.Now);

        /// <summary>None if the path can be made the focus now.</summary>
        public PathFailure CanFocus(string pathId)
        {
            if (!_enabled)
            {
                return PathFailure.Disabled;
            }

            if (FindPath(pathId) == null)
            {
                return PathFailure.NotFound;
            }

            if (_state.FocusId == pathId)
            {
                return PathFailure.SameFocus;
            }

            return _state.FocusId != null && FocusCooldownLeft > 0 ? PathFailure.FocusCooldown : PathFailure.None;
        }

        /// <summary>Makes a path the focus. The first choice is free; after that once a year, unless <paramref name="force"/>.</summary>
        public PathFailure SetFocus(string pathId, bool force = false)
        {
            var failure = CanFocus(pathId);
            if (failure != PathFailure.None && !(force && failure == PathFailure.FocusCooldown))
            {
                return failure;
            }

            _state.FocusId = pathId;
            _state.FocusDay = _clock.Now;
            Refresh();
            return PathFailure.None;
        }

        /// <summary>
        /// Puts the paths' bonuses in the modifier service to match the state: each perk taken, each trait
        /// earned and the focus. Clears the old ones first, so calling it again is safe.
        /// </summary>
        public void Refresh()
        {
            ClearModifiers();
            if (!_enabled)
            {
                return;
            }

            foreach (var path in Paths)
            {
                foreach (var tree in path.Trees)
                {
                    foreach (var perk in tree.Perks.Where(p => _state.HasPerk(p.Id)))
                    {
                        foreach (var m in perk.Bonuses)
                        {
                            _modifiers.Add(new Modifier(m.Stat, m.Value, m.Kind, PerkSource(perk.Id), perk.Name ?? perk.Id));
                        }
                    }

                    if (HasTrait(tree))
                    {
                        foreach (var m in tree.Trait!.Bonuses)
                        {
                            _modifiers.Add(new Modifier(m.Stat, m.Value, m.Kind, TraitSource(tree.Id), tree.Trait.Name ?? tree.Trait.Id));
                        }
                    }
                }
            }

            var focus = Focus;
            if (focus != null)
            {
                _modifiers.Add(new Modifier(focus.XpStat, FocusBonus, ModifierKind.Percent, FocusSourceId, FocusSourceName));
            }
        }

        /// <summary>Takes every path bonus out of the modifier service, e.g. when Paths is switched off.</summary>
        public int ClearModifiers() => _modifiers.RemoveSourcesStartingWith(SourcePrefix);

        public static string PerkSource(string perkId) => SourcePrefix + "perk:" + perkId;

        public static string TraitSource(string treeId) => SourcePrefix + "trait:" + treeId;
    }
}
