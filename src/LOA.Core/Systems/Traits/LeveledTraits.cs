using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;

namespace LOA.Systems.Traits
{
    /// <summary>
    /// Leveled trait progress by hero. A hero owns a trait once it has a line here, even at 0 XP: picked in Character
    /// Creator, given by an XP reward, or every track for a hero from a save made before ownership.
    /// </summary>
    public sealed class LeveledTraitState
    {
        private readonly Dictionary<(string Hero, string Trait), (int Xp, int Contracts)> _progress =
            new Dictionary<(string, string), (int, int)>();
        private readonly HashSet<(string Hero, string Trait, string Deed, string Target)> _proofs =
            new HashSet<(string, string, string, string)>();
        private readonly Dictionary<string, (int Days, float X, float Y)> _expeditions =
            new Dictionary<string, (int, float, float)>(StringComparer.Ordinal);

        /// <summary>Marks saves written since battle deeds were rescaled.</summary>
        private const string ScaleLine = "V|2";

        /// <summary>True after loading a save from before the rescale, until the service has converted it.</summary>
        internal bool NeedsRescale { get; private set; }

        /// <summary>
        /// Converts deed-earned XP from ranks at 30, 90 and 180 to ranks at 6, 26 and 56, so each hero keeps their
        /// rank and their way to the next one.
        /// </summary>
        internal void Rescale(Func<string, bool> earnedByDeeds)
        {
            foreach (var key in _progress.Keys.Where(k => earnedByDeeds(k.Trait)).ToList())
            {
                var (xp, contracts) = _progress[key];
                _progress[key] = (xp < 30 ? xp / 5 : 6 + ((xp - 30) / 3), contracts);
            }

            NeedsRescale = false;
        }

        public (int Xp, int Contracts) Get(string hero, string trait) =>
            _progress.TryGetValue((hero, trait), out var progress) ? progress : default;

        public bool Has(string hero, string trait) => _progress.ContainsKey((hero, trait));

        internal void Set(string hero, string trait, int xp, int contracts) => _progress[(hero, trait)] = (xp, contracts);

        /// <summary>Gives a hero a trait at 0 XP. Returns false when the hero already has it.</summary>
        internal bool Grant(string hero, string trait)
        {
            if (Has(hero, trait))
            {
                return false;
            }

            Set(hero, trait, 0, 0);
            return true;
        }

        internal bool Forget(string hero, string trait)
        {
            if (!_progress.Remove((hero, trait)))
            {
                return false;
            }

            _proofs.RemoveWhere(proof => proof.Hero == hero && proof.Trait == trait);
            return true;
        }

        internal bool RecordProof(string hero, string trait, string deed, string target) =>
            _proofs.Add((hero, trait, deed, target));

        internal bool HasProof(string hero, string trait, string deed, string target) =>
            _proofs.Contains((hero, trait, deed, target));

        internal int ProofCount(string hero, string trait, string deed) =>
            _proofs.Count(p => p.Hero == hero && p.Trait == trait && p.Deed == deed);

        internal (int Days, float X, float Y) Expedition(string hero) =>
            _expeditions.TryGetValue(hero, out var expedition) ? expedition : default;

        internal void SetExpedition(string hero, int days, float x, float y)
        {
            if (days == 0)
            {
                _expeditions.Remove(hero);
            }
            else
            {
                _expeditions[hero] = (days, x, y);
            }
        }

        public List<string> Save()
        {
            var lines = _progress.Select(p => FormattableString.Invariant($"{p.Key.Hero}|{p.Key.Trait}|{p.Value.Xp}|{p.Value.Contracts}"));
            var proofs = _proofs.Select(p => $"P|{p.Hero}|{p.Trait}|{p.Deed}|{p.Target}");
            var expeditions = _expeditions.Select(p => FormattableString.Invariant($"J|{p.Key}|{p.Value.Days}|{p.Value.X:R}|{p.Value.Y:R}"));
            var all = lines.Concat(proofs).Concat(expeditions).ToList();
            if (all.Count > 0 && !NeedsRescale)
            {
                all.Add(ScaleLine);
            }

            return all.OrderBy(line => line, StringComparer.Ordinal).ToList();
        }

        public int Load(IEnumerable<string>? lines)
        {
            _progress.Clear();
            _proofs.Clear();
            _expeditions.Clear();
            var skipped = 0;
            var saved = (lines ?? Enumerable.Empty<string>()).ToList();
            NeedsRescale = saved.Count > 0 && !saved.Contains(ScaleLine);
            foreach (var line in saved)
            {
                if (line == ScaleLine)
                {
                    continue;
                }

                var parts = (line ?? string.Empty).Split('|');
                if (parts.Length == 5 && parts[0] == "P" && parts.All(p => p.Length > 0))
                {
                    RecordProof(parts[1], parts[2], parts[3], parts[4]);
                    continue;
                }

                // An active commander trait, from a save made while only one could be active. Every commander trait
                // is active now, so the line is read and dropped.
                if (parts.Length == 4 && parts[0] == "C")
                {
                    continue;
                }

                if (parts.Length == 5 && parts[0] == "J" && parts[1].Length > 0
                    && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var days) && days > 0 && days <= 6
                    && float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                    && float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
                    && !float.IsNaN(x) && !float.IsInfinity(x) && !float.IsNaN(y) && !float.IsInfinity(y))
                {
                    SetExpedition(parts[1], days, x, y);
                    continue;
                }

                if (parts.Length != 4 || parts[0].Length == 0 || parts[1].Length == 0
                    || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var xp)
                    || !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var contracts))
                {
                    skipped++;
                    continue;
                }

                Set(parts[0], parts[1], xp, contracts);
            }

            return skipped;
        }
    }

    public sealed class LeveledTraitProgress
    {
        internal LeveledTraitProgress(LeveledTraitTemplate template, int xp, int contracts)
        {
            Template = template;
            Xp = xp;
            Contracts = contracts;
            Level = template.Levels.Count(level => xp >= level.Xp);
        }

        public LeveledTraitTemplate Template { get; }
        public int Xp { get; }
        public int Contracts { get; }
        public int Level { get; }
        public LeveledTraitLevel? Current => Level == 0 ? null : Template.Levels[Level - 1];
        public LeveledTraitLevel? Next => Level < Template.Levels.Count ? Template.Levels[Level] : null;
    }

    public sealed class LeveledTraitService
    {
        public const string SourcePrefix = "loa_leveled_trait:";
        private const int XpLimit = 1000000;
        private readonly ContentRegistry<LeveledTraitTemplate> _templates;
        private readonly LeveledTraitState _state;
        private readonly ModifierService _modifiers;
        private readonly string? _hero;

        public LeveledTraitService(ContentRegistry<LeveledTraitTemplate> templates, LeveledTraitState state, ModifierService modifiers, string? hero, bool enabled)
        {
            _templates = templates;
            _state = state;
            _modifiers = modifiers;
            _hero = hero;
            Enabled = enabled;
        }

        public bool Enabled { get; }

        private void Rescale()
        {
            if (_state.NeedsRescale && Templates.Any())
            {
                _state.Rescale(id => Find(id)?.Proofs.Count > 0);
            }
        }
        public LeveledTraitTemplate? Find(string id) => _templates.Find(id);

        /// <summary>Every loaded track, owned or not, in load order.</summary>
        public IEnumerable<LeveledTraitTemplate> Templates => _templates.Entries.Select(e => e.Value);

        /// <summary>The current hero's progress on every loaded track, owned or not.</summary>
        public IEnumerable<LeveledTraitProgress> Progress => Templates.Select(ProgressOf);

        /// <summary>The current hero's progress on the tracks they own. Only these earn contract XP.</summary>
        public IEnumerable<LeveledTraitProgress> Owned => Templates.Where(t => Owns(t.Id)).Select(ProgressOf);

        public bool Owns(string id) => _hero != null && Find(id) != null && _state.Has(_hero, id);

        public int DeedCount(string id, string deed) => _hero == null ? 0 : _state.ProofCount(_hero, id, deed);

        /// <summary>Every owned trait's bonuses apply, commander traits included, unless a trait that blocks it has a rank.</summary>
        public bool BonusesApply(LeveledTraitTemplate template) => Enabled
            && (template.BlockedBy == null || LevelOf(template.BlockedBy) == 0);

        public bool RecordDeed(string deed, string target, double now, string? distinctFrom = null, ISet<bool>? awardedGroups = null)
        {
            if (!Enabled || _hero == null || string.IsNullOrEmpty(target) || target.IndexOfAny(new[] { '|', '\r', '\n' }) >= 0)
            {
                return false;
            }

            var recorded = false;
            foreach (var progress in Progress.Where(p => p.Next != null && p.Template.Proofs.ContainsKey(deed)).ToList())
            {
                var template = progress.Template;
                if ((distinctFrom != null && _state.HasProof(_hero, template.Id, distinctFrom, target))
                    || !_state.RecordProof(_hero, template.Id, deed, target))
                {
                    continue;
                }

                recorded = true;
                if (progress.Level > 0)
                {
                    var xp = 5;
                    if (template.MasteryDeed != null && DeedCount(template.Id, template.MasteryDeed) < template.MasteryCount)
                    {
                        xp = Math.Min(xp, template.Levels[template.Levels.Count - 1].Xp - 1 - progress.Xp);
                    }

                    // One battle advances one ordinary trait, but every commander trait it proves.
                    if (xp > 0 && (awardedGroups == null || template.Commander || awardedGroups.Add(false)))
                    {
                        AwardXp(template.Id, xp);
                    }
                }
                else if (template.Proofs.All(proof => _state.ProofCount(_hero, template.Id, proof.Key) >= proof.Value))
                {
                    AwardXp(template.Id, template.Levels[0].Xp);
                }
            }

            return recorded;
        }

        public int LevelOf(string id) => Enabled && Find(id) is LeveledTraitTemplate template ? ProgressOf(template).Level : 0;

        /// <summary>
        /// Gives the current hero a trait at 0 XP, such as one picked in Character Creator. Works with trait bonuses
        /// off too, so the pick is kept. Returns false for an unknown trait or one the hero already has.
        /// </summary>
        public bool Grant(string id) => _hero != null && Find(id) != null && _state.Grant(_hero, id);

        public bool Renounce(string id)
        {
            if (!Enabled || _hero == null || !_state.Forget(_hero, id))
            {
                return false;
            }

            Apply();
            return true;
        }

        /// <summary>Gives the current hero every loaded track. Used once for a save made before ownership.</summary>
        public int GrantAll() => Templates.Count(t => !t.Mystery && Grant(t.Id));

        /// <summary>Adds XP to a trait, giving it to the hero first if they lack it. Returns the XP added.</summary>
        public int AwardXp(string id, int amount)
        {
            Rescale();
            var template = Find(id);
            if (!Enabled || _hero == null || template == null || amount <= 0)
            {
                return 0;
            }

            var before = ProgressOf(template);
            var xp = (int)Math.Min(XpLimit, (long)before.Xp + amount);
            _state.Set(_hero, id, xp, before.Contracts);
            if (before.Next != null && xp >= before.Next.Xp)
            {
                Apply();
            }

            return xp - before.Xp;
        }

        public void RecordContract(ContractType type, bool criminal = false)
        {
            if (!Enabled || _hero == null)
            {
                return;
            }

            foreach (var progress in Progress.Where(p => p.Next != null &&
                ((p.Template.CriminalContracts && criminal && (p.Template.ContractTypes.Count == 0 || p.Template.ContractTypes.Contains(type)))
                || (!p.Template.CriminalContracts && Owns(p.Template.Id) && p.Template.ContractTypes.Contains(type)))).ToList())
            {
                var template = progress.Template;
                var count = Math.Min(progress.Contracts, template.ContractsPerAward - 1) + 1;
                var awarded = count == template.ContractsPerAward;
                _state.Set(_hero, template.Id, progress.Xp, awarded ? 0 : count);
                if (awarded)
                {
                    AwardXp(template.Id, template.ContractXp);
                }
            }
        }

        public int Apply()
        {
            _modifiers.RemoveSourcesStartingWith(SourcePrefix);
            Rescale();
            if (!Enabled)
            {
                return 0;
            }

            var count = 0;
            foreach (var progress in Owned)
            {
                if (!BonusesApply(progress.Template))
                {
                    continue;
                }

                foreach (var modifier in progress.Current?.Modifiers ?? Array.Empty<CampModifier>())
                {
                    _modifiers.Add(new Modifier(modifier.Stat, modifier.Value, modifier.Kind, SourcePrefix + progress.Template.Id, progress.Template.Name));
                    count++;
                }
            }

            return count;
        }

        private LeveledTraitProgress ProgressOf(LeveledTraitTemplate template)
        {
            Rescale();
            var (xp, contracts) = _hero == null ? default : _state.Get(_hero, template.Id);
            return new LeveledTraitProgress(template, Math.Min(XpLimit, xp), contracts);
        }
    }
}
