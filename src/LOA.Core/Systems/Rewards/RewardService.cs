using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using LOA.Systems.Prestige;

namespace LOA.Systems.Rewards
{
    /// <summary>
    /// The player's hero development, as reward picks see it. Adapters/CampaignRewards is the game's version
    /// (HeroDeveloper); tests use a fake. Skills are named by their StringId, such as "Throwing".
    /// </summary>
    public interface IRewardWorld
    {
        /// <summary>Every skill id the game has, in a fixed order.</summary>
        IReadOnlyList<string> SkillIds();

        /// <summary>Raises the player's skill by whole levels. False when there is no such skill or no player.</summary>
        bool RaiseSkill(string skillId, int levels);

        /// <summary>Gives the player unspent attribute points. False when there is no player.</summary>
        bool AddAttributePoints(int points);

        /// <summary>Gives the player unspent focus points. False when there is no player.</summary>
        bool AddFocusPoints(int points);
    }

    /// <summary>What choosing a reward did.</summary>
    public sealed class RewardGrant
    {
        public RewardGrant(PendingPick pick, RewardOption option, bool given, string message)
        {
            Pick = pick;
            Option = option;
            Given = given;
            Message = message;
        }

        public PendingPick Pick { get; }

        public RewardOption Option { get; }

        /// <summary>False when the reward could no longer be given, such as a band whose troop is gone.</summary>
        public bool Given { get; }

        /// <summary>Debug text for the log and the console, not player-facing.</summary>
        public string Message { get; }
    }

    /// <summary>
    /// Reward picks (C11): when a contract pays out, the player chooses one of three rewards drawn from the
    /// weighted table that content names for it. Design: "Troops and rewards", Reward picks. Draws use
    /// IRandom, so tests can seed them. Nothing here touches the game directly.
    /// </summary>
    public sealed class RewardService
    {
        public const string SystemName = "Rewards";

        /// <summary>How many rewards a pick offers.</summary>
        public const int OptionCount = 3;

        /// <summary>A reward bonus's modifier source id starts with this, then the pick id.</summary>
        public const string BonusSourcePrefix = "loa:reward:";

        private readonly RewardState _state;
        private readonly ContentRegistry<RewardTable>? _tables;
        private readonly ContentRegistry<BandTemplate>? _bandTemplates;
        private readonly IRewardWorld _world;
        private readonly IGameWorld _game;
        private readonly BandService? _bands;
        private readonly PrestigeStore _prestige;
        private readonly ModifierService _modifiers;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly ArtifactService? _artifacts;

        /// <param name="artifacts">Null or switched off: artifact rewards are never drawn.</param>
        /// <param name="bands">Null when bands are switched off: band rewards are then never drawn.</param>
        public RewardService(RewardState state, ContentRegistry<RewardTable>? tables, ContentRegistry<BandTemplate>? bandTemplates, IRewardWorld world,
            IGameWorld game, BandService? bands, PrestigeStore prestige, ModifierService modifiers, IRandom random, IGameClock clock,
            ArtifactService? artifacts = null)
        {
            _artifacts = artifacts;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _tables = tables;
            _bandTemplates = bandTemplates;
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _game = game ?? throw new ArgumentNullException(nameof(game));
            _bands = bands;
            _prestige = prestige ?? throw new ArgumentNullException(nameof(prestige));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public RewardState State => _state;

        public IReadOnlyList<RewardTable> Tables => _tables?.Entries.Select(e => e.Value).ToList() ?? new List<RewardTable>();

        public RewardTable? Table(string tableId) => _tables?.Find(tableId);

        /// <summary>
        /// Draws up to three different entries from the table, by weight, leaving out any the game can't give
        /// now, and rolls each one's amount or skill. Empty when the table is missing or nothing can be given.
        /// </summary>
        public IReadOnlyList<RewardOption> Draw(string tableId)
        {
            var table = Table(tableId);
            if (table == null)
            {
                return Array.Empty<RewardOption>();
            }

            var candidates = table.Entries.Where(Available).ToList();
            var options = new List<RewardOption>();
            while (options.Count < OptionCount && candidates.Count > 0)
            {
                var entry = PickWeighted(candidates);
                candidates.Remove(entry);
                var option = Roll(entry, options);
                if (option != null && !options.Any(o => Same(o, option)))
                {
                    options.Add(option);
                }
            }

            return options;
        }

        /// <summary>
        /// Draws a pick from the table and queues it for the player. Null (and a log line) when the table is
        /// missing or has nothing to give.
        /// </summary>
        public PendingPick? Offer(string tableId, string sourceId, string sourceName)
        {
            if (Table(tableId) == null)
            {
                LoaLog.Warn(SystemName, $"{sourceId} names reward table \"{tableId}\", which no pack defines. No pick was offered");
                return null;
            }

            var options = Draw(tableId);
            if (options.Count == 0)
            {
                LoaLog.Warn(SystemName, $"Reward table {tableId} had nothing the game can give now, so {sourceId} offered no pick");
                return null;
            }

            var pick = new PendingPick(_state.NewId(), sourceId, sourceName ?? string.Empty, tableId, options);
            _state.Add(pick);
            LoaLog.Info(SystemName, $"Offered {pick.Id} from {sourceId} ({tableId}): {string.Join(", ", options)}");
            return pick;
        }

        /// <summary>Gives the chosen reward and drops the pick. Null when there is no such pick or option.</summary>
        public RewardGrant? Choose(string pickId, int index)
        {
            var pick = _state.Find(pickId);
            if (pick == null || index < 0 || index >= pick.Options.Count)
            {
                return null;
            }

            _state.Remove(pick);
            var option = pick.Options[index];
            var given = Give(pick, option, out var message);
            var grant = new RewardGrant(pick, option, given, message);
            if (given)
            {
                LoaLog.Info(SystemName, $"{pick.Id}: {message}");
            }
            else
            {
                LoaLog.Warn(SystemName, $"{pick.Id}: could not give {option}: {message}");
            }

            return grant;
        }

        /// <summary>Drops a pick without giving anything (the console's loa.reward_discard).</summary>
        public bool Discard(string pickId)
        {
            var pick = _state.Find(pickId);
            return pick != null && _state.Remove(pick);
        }

        private bool Available(RewardEntry entry)
        {
            switch (entry.Kind)
            {
                case RewardKind.Band:
                    return _bands != null && entry.Id != null && _bandTemplates?.Find(entry.Id) != null;
                case RewardKind.Bonus:
                    return entry.Id != null && _modifiers.GetDefinition(entry.Id) != null;
                case RewardKind.Skill:
                    return entry.Id != null && (entry.Id == RewardEntry.AnySkill ? _world.SkillIds().Count > 0 : SkillId(entry.Id) != null);
                case RewardKind.Artifact:
                    var artifact = entry.Id == null ? null : _artifacts?.FindTemplate(entry.Id);
                    return _artifacts != null && _artifacts.Enabled && artifact != null && !(artifact.IsUnique && _artifacts.OwnsTemplate(artifact.Id));
                case RewardKind.Gear:
                    return _world is IGearWorld gear && entry.Id != null
                        && Enumerable.Range(entry.Min, entry.Max - entry.Min + 1).Any(t => gear.GearIds(entry.Id, t).Count > 0);
                case RewardKind.Item:
                    return _world is IGearWorld items && entry.Id != null && items.ItemName(entry.Id) != null;
                default:
                    return true;
            }
        }

        private RewardEntry PickWeighted(List<RewardEntry> entries)
        {
            var total = entries.Sum(e => e.Weight);
            var roll = _random.Next(total);
            foreach (var entry in entries)
            {
                roll -= entry.Weight;
                if (roll < 0)
                {
                    return entry;
                }
            }

            return entries[entries.Count - 1];
        }

        /// <param name="taken">The options already in the pick: an "any" skill rolls only skills not offered yet.</param>
        private RewardOption? Roll(RewardEntry entry, IReadOnlyList<RewardOption> taken)
        {
            var amount = entry.Max > entry.Min ? _random.Next(entry.Min, entry.Max + 1) : entry.Min;
            switch (entry.Kind)
            {
                case RewardKind.Prestige:
                    return new RewardOption(entry.Kind, null, Math.Max(1, (int)PrestigeStore.Raised(amount, _modifiers)));
                case RewardKind.Band:
                case RewardKind.Artifact:
                    return new RewardOption(entry.Kind, entry.Id, 0);
                case RewardKind.Gear:
                    var rolled = GearSlots.Roll((IGearWorld)_world, _random, entry.Id!, entry.Min, entry.Max,
                        item => taken.Any(o => o.Kind == RewardKind.Gear && o.Id == item));
                    return rolled is { } piece ? new RewardOption(entry.Kind, piece.Item, piece.Tier) : null;
                case RewardKind.Item:
                    return new RewardOption(entry.Kind, entry.Id, amount);
                case RewardKind.Bonus:
                    return new RewardOption(entry.Kind, entry.Id, 0, entry.Value, entry.Percent, entry.Days);
                case RewardKind.Skill:
                    var skills = _world.SkillIds().Where(s => !taken.Any(o => o.Kind == RewardKind.Skill && o.Id == s)).ToList();
                    var skill = entry.Id != RewardEntry.AnySkill ? SkillId(entry.Id!) : skills.Count == 0 ? null : skills[_random.Next(skills.Count)];
                    return skill == null ? null : new RewardOption(entry.Kind, skill, amount);
                default:
                    return new RewardOption(entry.Kind, null, amount);
            }
        }

        /// <summary>Two options the player couldn't tell apart, such as two "any skill" entries that rolled the same skill.</summary>
        private static bool Same(RewardOption a, RewardOption b) =>
            a.Kind == b.Kind && a.Id == b.Id && (a.Kind == RewardKind.Skill || a.Kind == RewardKind.Band || a.Kind == RewardKind.Bonus || a.Kind == RewardKind.Artifact
                || a.Kind == RewardKind.Gear || a.Kind == RewardKind.Item);

        private string? SkillId(string id) => _world.SkillIds().FirstOrDefault(s => string.Equals(s, id, StringComparison.OrdinalIgnoreCase));

        private bool Give(PendingPick pick, RewardOption option, out string message)
        {
            var hero = _game.MainHeroId;
            switch (option.Kind)
            {
                case RewardKind.Gold:
                    if (hero == null)
                    {
                        message = "no player hero";
                        return false;
                    }

                    _game.ChangeGold(hero, option.Amount);
                    message = $"gave {option.Amount} gold";
                    return true;
                case RewardKind.Prestige:
                    // Raised by prestige_gain when drawn, so the popup showed what is paid.
                    var gained = _prestige.Gain(option.Amount, null);
                    message = $"gave {gained:0.#} Prestige";
                    return true;
                case RewardKind.Band:
                    var template = option.Id == null ? null : _bandTemplates?.Find(option.Id);
                    if (_bands == null || template == null)
                    {
                        message = _bands == null ? "bands are switched off" : $"band {option.Id} is no longer defined";
                        return false;
                    }

                    var result = _bands.Give(template, pick.SourceId);
                    message = result.Ok ? $"gave band {template.Id} ({result.Men} men){(result.OverCapacity ? ", over capacity" : string.Empty)}" : $"band {template.Id}: {result.Failure}";
                    return result.Ok;
                case RewardKind.Bonus:
                    if (option.Id == null || _modifiers.GetDefinition(option.Id) == null)
                    {
                        message = $"unknown stat \"{option.Id}\"";
                        return false;
                    }

                    var modifier = new Modifier(option.Id, option.Value, option.Percent ? ModifierKind.Percent : ModifierKind.Flat,
                        BonusSourcePrefix + pick.Id, pick.SourceName, _clock.Now + option.Days);
                    _modifiers.Add(modifier);
                    message = $"added {modifier}";
                    return true;
                case RewardKind.Skill:
                    var raised = option.Id != null && _world.RaiseSkill(option.Id, option.Amount);
                    message = raised ? $"raised {option.Id} by {option.Amount}" : $"could not raise skill {option.Id}";
                    return raised;
                case RewardKind.Attribute:
                    var attribute = _world.AddAttributePoints(option.Amount);
                    message = attribute ? $"gave {option.Amount} attribute point(s)" : "no player hero";
                    return attribute;
                case RewardKind.Focus:
                    var focus = _world.AddFocusPoints(option.Amount);
                    message = focus ? $"gave {option.Amount} focus point(s)" : "no player hero";
                    return focus;
                case RewardKind.Artifact:
                    if (_artifacts == null || option.Id == null)
                    {
                        message = "artifacts are switched off";
                        return false;
                    }

                    var granted = _artifacts.Grant(option.Id, pick.SourceName.Length > 0 ? pick.SourceName : pick.SourceId);
                    message = granted.Ok ? $"gave artifact {granted.Artifact!.Id} ({_artifacts.NameOf(granted.Artifact)})" : $"artifact {option.Id}: {granted.Failure}";
                    return granted.Ok;
                case RewardKind.Gear:
                case RewardKind.Item:
                    var count = option.Kind == RewardKind.Gear ? 1 : option.Amount;
                    var taken = option.Id != null && _world is IGearWorld world && world.GiveItem(option.Id, count);
                    message = taken ? $"gave {count} {option.Id}" : $"could not give item {option.Id}";
                    return taken;
                default:
                    message = $"unknown reward kind {option.Kind}";
                    return false;
            }
        }
    }
}
