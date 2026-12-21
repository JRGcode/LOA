using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Chains;
using LOA.Systems.Traits;

namespace LOA.Systems.Events
{
    /// <summary>An event that has been picked and its scopes filled, waiting for the player to choose.</summary>
    public sealed class PendingEvent
    {
        public PendingEvent(EventTemplate template, ScriptContext context, string? owner, bool random)
        {
            Template = template;
            Context = context;
            Owner = owner;
            Random = random;
            PetName = context.Pet?.Name ?? string.Empty;
        }

        public EventTemplate Template { get; }

        /// <summary>The scopes the event was picked with. Its options run in it.</summary>
        public ScriptContext Context { get; }

        /// <summary>Who asked for it, e.g. "chain:loa:oathbreaker". Told the outcome through <see cref="EventService.Resolved"/>.</summary>
        public string? Owner { get; }

        public bool Random { get; }
        internal string PetName { get; }

        internal Func<bool>? StillAvailable { get; set; }
        internal QueuedEvent? DeferredEntry { get; set; }
        internal bool KeepQueuedUntilResolved { get; set; }
        internal Action<EventOutcome>? AfterResolve { get; set; }
        internal IReadOnlyDictionary<string, string>? TextVariables { get; set; }
        internal IReadOnlyList<(TaleWorlds.CampaignSystem.Hero Hero, TaleWorlds.Localization.TextObject Hint)>? Lineup { get; set; }
        internal Func<string, bool>? SubmitText { get; set; }
        internal IReadOnlyList<string>? PreviewArt { get; set; }
        /// <summary>Given the <see cref="PreviewArt"/> path shown, the rarity ring to draw over it, or null for none.</summary>
        internal Func<string, string?>? PreviewRing { get; set; }

        /// <summary>The hero standing across from the player, or null.</summary>
        public string? ActorHeroId =>
            Template.Actor != null && Context.HeroScopes.TryGetValue(ScriptContext.NormalizeScopeName(Template.Actor), out var id) ? id : null;
    }

    /// <summary>One option as the window shows it.</summary>
    public sealed class EventOptionView
    {
        public EventOptionView(EventOptionTemplate option, bool enabled, IReadOnlyList<ScriptLine> reasons, IReadOnlyList<ScriptLine> effects, EventOdds? odds,
            bool isFavour = false)
        {
            Option = option;
            Enabled = enabled;
            Reasons = reasons;
            Effects = effects;
            Odds = odds;
            IsFavour = isFavour;
            TraitGate = TraitGate.Find(option.ShowIf);
            LeveledTraitGate = LeveledTraitAtLeastCondition.FindGate(option.ShowIf);
            TraitLines = TraitTagLines(option);
        }

        /// <summary>
        /// The trait the option is open to (C23): the first trait condition on the player in its ShowIf, or null for
        /// an option anyone can see. The window marks such an option with the trait level's name.
        /// </summary>
        public TraitGate? TraitGate { get; }
        public LeveledTraitAtLeastCondition? LeveledTraitGate { get; }

        /// <summary>What the option says about the player's character (C23): one line per tagged trait, with the trait XP it gives.</summary>
        public IReadOnlyList<ScriptLine> TraitLines { get; }

        /// <summary>The trait lines for an option's tags: "Shows Valor (+20 trait XP)", "Goes against Mercy".</summary>
        public static List<ScriptLine> TraitTagLines(EventOptionTemplate option)
        {
            var lines = new List<ScriptLine>();
            foreach (var tag in option.Traits)
            {
                var trait = ("TRAIT", "@trait:" + tag.Trait);
                if (option.TraitXp > 0)
                {
                    var xp = ("XP", ScriptLine.Signed(option.TraitXp * tag.Sign));
                    lines.Add(tag.Sign > 0
                        ? new ScriptLine("{=loa_option_trait_for_xp}Shows {TRAIT} ({XP} trait XP)", true, trait, xp)
                        : new ScriptLine("{=loa_option_trait_against_xp}Goes against {TRAIT} ({XP} trait XP)", false, trait, xp));
                }
                else
                {
                    lines.Add(tag.Sign > 0
                        ? new ScriptLine("{=loa_option_trait_for}Shows {TRAIT}", true, trait)
                        : new ScriptLine("{=loa_option_trait_against}Goes against {TRAIT}", false, trait));
                }
            }

            return lines;
        }

        /// <summary>A dialogue option that calls in a favour (C22): it always succeeds and shows in its own colour.</summary>
        public bool IsFavour { get; }

        public EventOptionTemplate Option { get; }

        public bool Enabled { get; }

        /// <summary>Why it can't be chosen, for a disabled option.</summary>
        public IReadOnlyList<ScriptLine> Reasons { get; }

        /// <summary>What it does: the effects on success.</summary>
        public IReadOnlyList<ScriptLine> Effects { get; }

        /// <summary>The check's odds, or null if the option has no check.</summary>
        public EventOdds? Odds { get; }
    }

    /// <summary>
    /// A trait gate on an option (C23): the option only shows to a player whose trait is at least (or at most) a
    /// level. Found in the option's ShowIf, at the top or inside an &lt;All&gt;; a trait test under &lt;Any&gt; or
    /// &lt;Not&gt;, or on another hero, isn't a gate, as the option may show without it.
    /// </summary>
    public sealed class TraitGate
    {
        public TraitGate(string trait, int level, bool atMost)
        {
            Trait = trait;
            Level = level;
            AtMost = atMost;
        }

        public string Trait { get; }

        /// <summary>The level named in the condition, -2 to 2.</summary>
        public int Level { get; }

        /// <summary>True for trait_at_most, false for trait_at_least.</summary>
        public bool AtMost { get; }

        /// <summary>
        /// The level the marker names: the gate's own level, or the nearest level past 0 when the gate names 0
        /// (trait_at_least 0 shows to anyone not on the low side, so it reads as level 1).
        /// </summary>
        public int MarkerLevel => Level != 0 ? Level : AtMost ? -1 : 1;

        /// <summary>
        /// The level the window names for this player: their own level when it is past 0 on the gate's side (a
        /// Fearless player sees "Fearless" on a valor 1 option), else <see cref="MarkerLevel"/>.
        /// </summary>
        public int LevelFor(ScriptContext context)
        {
            if (context.Heroes != null && context.TryGetHero(null, out var player, out _))
            {
                var level = Math.Max(-2, Math.Min(2, context.Heroes.GetTraitLevel(player, Trait)));
                if (AtMost ? level < 0 && level <= Level : level > 0 && level >= Level)
                {
                    return level;
                }
            }

            return MarkerLevel;
        }

        /// <summary>The "@traitlevel:valor/2" value the window turns into the game's name for that level.</summary>
        public static string LevelValue(string trait, int level) => "@traitlevel:" + trait + "/" + level.ToString(CultureInfo.InvariantCulture);

        /// <summary>The trait gate in a ShowIf, or null.</summary>
        public static TraitGate? Find(ICondition? condition)
        {
            switch (condition)
            {
                case TraitAtLeastCondition least when IsPlayer(least.Scope):
                    return new TraitGate(least.Trait, least.Value, atMost: false);
                case TraitAtMostCondition most when IsPlayer(most.Scope):
                    return new TraitGate(most.Trait, most.Value, atMost: true);
                case AllCondition all:
                    foreach (var child in all.Children)
                    {
                        var gate = Find(child);
                        if (gate != null)
                        {
                            return gate;
                        }
                    }

                    return null;
                default:
                    return null;
            }
        }

        private static bool IsPlayer(string? scope) => scope == null || scope == ScriptContext.Root;
    }

    /// <summary>A skill check's chance and how it was made, for the odds tooltip.</summary>
    public sealed class EventOdds
    {
        public EventOdds(string skill, int skillValue, int difficulty, int chance, IReadOnlyList<ScriptLine> breakdown)
        {
            Skill = skill;
            SkillValue = skillValue;
            Difficulty = difficulty;
            Chance = chance;
            Breakdown = breakdown;
        }

        public string Skill { get; }

        public int SkillValue { get; }

        public int Difficulty { get; }

        /// <summary>Percent, 5 to 95.</summary>
        public int Chance { get; }

        /// <summary>The skill line and one line per trait that moved the odds, e.g. "Merciful +10%".</summary>
        public IReadOnlyList<ScriptLine> Breakdown { get; }
    }

    /// <summary>What happened when the player chose.</summary>
    public sealed class EventOutcome
    {
        public EventOutcome(string eventId, string optionId, bool success, bool hadCheck, string? text, IReadOnlyList<ScriptLine> lines, string? owner,
            IReadOnlyDictionary<string, string> heroes, IReadOnlyDictionary<string, string> settlements)
        {
            EventId = eventId;
            OptionId = optionId;
            Success = success;
            HadCheck = hadCheck;
            Text = text;
            Lines = lines;
            Owner = owner;
            Heroes = heroes;
            Settlements = settlements;
        }

        public string EventId { get; }

        public string OptionId { get; }

        /// <summary>True when the option had no check, or its check passed.</summary>
        public bool Success { get; }

        public bool HadCheck { get; }

        /// <summary>The result or fail text to show, or null to close at once.</summary>
        public string? Text { get; }

        /// <summary>What the effects that ran do, for the result window.</summary>
        public IReadOnlyList<ScriptLine> Lines { get; }

        public string? Owner { get; }

        public IReadOnlyDictionary<string, string> Heroes { get; }

        public IReadOnlyDictionary<string, string> Settlements { get; }
    }

    /// <summary>
    /// The events engine (C15): picks a random event for a trigger by weight among those whose conditions,
    /// cooldowns and scopes work out, works out each option's odds, and resolves the player's choice. Plain C#
    /// over the content registries and the script context, so tests drive it with fakes. The behaviour decides
    /// when it is safe to show one; the UI shows it.
    /// </summary>
    public sealed class EventService : IEventScheduler
    {
        public const string SystemName = "Events";
        public const int MinChance = 5;
        public const int MaxChance = 95;
        public const int TraitCap = 25;
        public const string DeceasedScope = "deceased";
        private const string MemoryOwnerPrefix = "death_memory:";

        /// <summary>Fewest days between two random events, whatever triggers them.</summary>
        public const double MinDaysBetweenRandom = 2;

        private static readonly Dictionary<string, float> TriggerChances = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            [EventTriggers.Daily] = 0.12f,
            [EventTriggers.SettlementEntered] = 0.25f,
            [EventTriggers.TownWait] = 0.25f,
            [EventTriggers.SeaTravel] = 0.22f,
            [EventTriggers.TownNight] = 0.16f,
            [EventTriggers.RoadNight] = 0.05f,
            [EventTriggers.HideoutApproach] = 0.3f,
            [EventTriggers.PetDaily] = 0.06f,
            [EventTriggers.BattleWon] = 0.35f,
            [EventTriggers.BattleLost] = 0.35f,
            [EventTriggers.ContractFinished] = 0.5f,
            [EventTriggers.ProvisionsLow] = 1f,
        };

        private readonly ContentRegistry<EventTemplate>? _events;
        private readonly ContentRegistry<EventCategoryTemplate>? _categories;
        private readonly EventState _state;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly Func<string, ScriptContext> _newContext;
        private readonly float _frequency;

        public EventService(ContentRegistry<EventTemplate>? events, ContentRegistry<EventCategoryTemplate>? categories, EventState state, IRandom random,
            IGameClock clock, Func<string, ScriptContext> newContext, float frequency = 1f)
        {
            _events = events;
            _categories = categories;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _newContext = newContext ?? throw new ArgumentNullException(nameof(newContext));
            _frequency = Math.Max(0f, frequency);
        }

        /// <summary>Raised after every choice, so chains can follow their events. Static so stateless services share it.</summary>
        public static event Action<EventOutcome>? Resolved;

        public EventState State => _state;

        public IEnumerable<EventTemplate> All => _events?.Entries.Select(e => e.Value) ?? Enumerable.Empty<EventTemplate>();

        public EventTemplate? Find(string id) => _events?.Find(id);

        public bool Exists(string eventId) => _events?.Contains(eventId) ?? false;

        /// <summary>The chance a trigger tries to fire an event at all, after the frequency setting.</summary>
        public float TriggerChance(string trigger) => TriggerChances.TryGetValue(trigger, out var chance) ? Math.Min(1f, chance * _frequency) : 0f;

        /// <summary>
        /// Maybe picks a random event for a trigger. Null when the roll fails, it is too soon after the last one, or
        /// no event fits. <paramref name="settlementId"/> is the settlement in play (entered, or the one the player is in).
        /// </summary>
        public PendingEvent? TryTrigger(string trigger, string? settlementId, bool skipRoll = false)
        {
            if (EventTriggers.IsNeverRolled(trigger) || EventTriggers.IsDeathMemory(trigger) || _events == null)
            {
                return null;
            }

            var now = _clock.Now;
            if (!skipRoll)
            {
                if (now - _state.LastRandomDay < MinDaysBetweenRandom)
                {
                    return null;
                }

                if (_random.NextFloat() >= TriggerChance(trigger))
                {
                    return null;
                }
            }

            var candidates = new List<PendingEvent>();
            foreach (var template in All.Where(t => t.Trigger == trigger && t.Weight > 0 && IsOffCooldown(t, now)))
            {
                var pending = Prepare(template, settlementId, null, null, null, random: true, out _);
                if (pending != null)
                {
                    candidates.Add(pending);
                }
            }

            return PickWeighted(candidates);
        }

        /// <summary>Capture one eligible memory while the victim's relationship and family links are intact.</summary>
        public bool QueueDeathMemory(string playerId, string victimId, bool execution)
        {
            if (playerId == victimId || !EventState.IsSaveable(victimId))
            {
                return false;
            }

            var owner = MemoryOwnerPrefix + playerId;
            if (_state.Queue.Any(q => q.Owner == owner &&
                q.Heroes.TryGetValue(DeceasedScope, out var deceased) && deceased == victimId))
            {
                return false;
            }

            var trigger = execution ? EventTriggers.HeroExecution : EventTriggers.HeroDeath;
            var heroes = new Dictionary<string, string> { [DeceasedScope] = victimId };
            var candidates = new List<PendingEvent>();
            foreach (var template in All.Where(t => t.Trigger == trigger && t.Weight > 0))
            {
                var pending = Prepare(template, null, owner, heroes, null, random: false, out _);
                if (pending != null)
                {
                    candidates.Add(pending);
                }
            }

            var chosen = PickWeighted(candidates);
            return chosen != null && Schedule(chosen.Template.Id, 1, owner, chosen.Context.HeroScopes, null, out _);
        }

        private PendingEvent? PickWeighted(List<PendingEvent> candidates)
        {
            if (candidates.Count == 0)
            {
                return null;
            }

            var total = candidates.Sum(c => c.Template.Weight);
            var roll = _random.Next(total);
            foreach (var candidate in candidates)
            {
                roll -= candidate.Template.Weight;
                if (roll < 0)
                {
                    return candidate;
                }
            }

            return candidates[candidates.Count - 1];
        }

        /// <summary>Prepares one event by id, for follow-ups, chains and loa.fire_event. Force skips its conditions.</summary>
        public PendingEvent? PrepareById(string eventId, string? settlementId, string? owner, IReadOnlyDictionary<string, string>? heroes,
            IReadOnlyDictionary<string, string>? settlements, bool force, out string reason)
        {
            var template = Find(eventId);
            if (template == null)
            {
                reason = $"there is no event \"{eventId}\"";
                return null;
            }

            return Prepare(template, settlementId, owner, heroes, settlements, random: false, out reason, force);
        }

        /// <summary>
        /// Prepares an event built in code for the save in play (a dilemma whose options depend on who is around), skipping
        /// its conditions. It is not in the content set, so it can't be found or queued by id.
        /// </summary>
        public PendingEvent? PrepareAdHoc(EventTemplate template, string? settlementId, out string reason) =>
            Prepare(template, settlementId, owner: null, heroes: null, settlements: null, random: false, out reason, force: true);

        public bool IsOffCooldown(EventTemplate template, double now)
        {
            if (now - _state.LastFired(template.Id) < template.CooldownDays)
            {
                return false;
            }

            var category = template.Category == null ? null : _categories?.Find(template.Category);
            return category == null || now - _state.CategoryLastFired(category.Id) >= category.CooldownDays;
        }

        /// <summary>The options the player sees, with their odds, effects and why any are greyed out.</summary>
        public List<EventOptionView> Options(PendingEvent pending)
        {
            var views = new List<EventOptionView>();
            foreach (var option in pending.Template.Options)
            {
                var context = pending.Context;
                if (option.ShowIf != null && !EventRunner.Passes(option.ShowIf, context))
                {
                    continue;
                }

                var enabled = option.ValidIf == null || EventRunner.Passes(option.ValidIf, context);
                var reasons = enabled ? new List<ScriptLine>() : ScriptDescriber.FailingConditions(option.ValidIf, context);
                views.Add(new EventOptionView(option, enabled, reasons, ScriptDescriber.Effects(option.Effects, context), Odds(option, context)));
            }

            return views;
        }

        /// <summary>
        /// The odds of an option's check: 50% plus half the gap between the skill and the difficulty, held to 5-95%,
        /// then each tagged trait level of the player and of the check's target moves it by the trait step
        /// (10 points by default), up to 25 points in all, and the result is held to 5-95% again.
        /// </summary>
        public EventOdds? Odds(EventOptionTemplate option, ScriptContext context) => CheckOdds(option.Check, option.Traits, context);

        /// <summary>The odds of a skill check, as <see cref="Odds"/>. Dialogue options (C22) use it too.</summary>
        public static EventOdds? CheckOdds(EventCheckTemplate? check, IReadOnlyList<TraitTag> traits, ScriptContext context)
        {
            if (check == null)
            {
                return null;
            }

            var skillId = check.Skill;
            var difficulty = check.Difficulty;
            if (check.Opponent != null && context.TryGetHero(check.Opponent, out var opponent, out _))
            {
                var best = -1;
                foreach (var candidate in check.Skills)
                {
                    if (context.World.TryGetSkill(opponent, candidate, out var opposingSkill) && opposingSkill > best)
                    {
                        best = opposingSkill;
                        skillId = candidate;
                    }
                }

                difficulty = Math.Max(difficulty, best);
            }

            var contractShift = ContractDifficultyShift(context);
            difficulty = Math.Max(0, difficulty + contractShift);

            var skill = 0;
            if (context.TryGetHero(check.Subject, out var subject, out _) && context.World.TryGetSkill(subject, skillId, out var value))
            {
                skill = value;
                if (subject == context.World.MainHeroId && skillId.Equals("Charm", StringComparison.OrdinalIgnoreCase))
                {
                    // Artifacts that raise the player's Charm (hero_skill_charm) count in every Charm check.
                    skill += (int)Math.Round(context.Modifiers.Calculate(StatKeys.HeroSkillCharm).FlatTotal);
                }
            }

            var chance = Chance(skill, difficulty);
            var breakdown = new List<ScriptLine>
            {
                check.Subject == null ? new ScriptLine("{=loa_odds_skill}{SKILL} {VALUE} against {DIFFICULTY}: {CHANCE}%", chance >= 50,
                    ("SKILL", "@skill:" + skillId), ("VALUE", Number(skill)), ("DIFFICULTY", Number(difficulty)), ("CHANCE", Number(chance)))
                    : new ScriptLine("{=loa_odds_scoped_skill}{HERO}: {SKILL} {VALUE} against {DIFFICULTY}: {CHANCE}%", chance >= 50,
                        ("HERO", "@scope:" + check.Subject), ("SKILL", "@skill:" + skillId), ("VALUE", Number(skill)),
                        ("DIFFICULTY", Number(difficulty)), ("CHANCE", Number(chance))),
            };

            if (contractShift != 0)
            {
                breakdown.Add(new ScriptLine("{=loa_odds_contract_level}Contract level {VALUE} to the difficulty", contractShift < 0, ("VALUE", ScriptLine.Signed(contractShift))));
            }

            var final = ShiftByTraits(chance, traits, check.Target, check.TraitStep, context, breakdown);
            var bonusStat = check.BonusStat ?? (skillId.Equals("Roguery", StringComparison.OrdinalIgnoreCase) ? StatKeys.RogueryCheck : null);
            if (subject == context.World.MainHeroId && bonusStat != null)
            {
                var bonus = context.Modifiers.Calculate(bonusStat);
                foreach (var line in bonus.Modifiers.Where(m => m.Kind == ModifierKind.Flat))
                {
                    var shift = (int)Math.Round(line.Value);
                    final += shift;
                    breakdown.Add(new ScriptLine("{=loa_odds_source}{SOURCE} {VALUE}%", shift >= 0,
                        ("SOURCE", line.SourceName), ("VALUE", ScriptLine.Signed(shift))));
                }

                final = Clamp(final, MinChance, MaxChance);
            }

            if (subject == context.World.MainHeroId && skillId.Equals("Charm", StringComparison.OrdinalIgnoreCase))
            {
                // A Charm check is persuasion: persuasion_chance (percent) makes it more likely, as it does in the game's own persuasion.
                var persuasion = context.Modifiers.Calculate(StatKeys.PersuasionChance);
                if (!persuasion.IsEmpty && persuasion.PercentTotal != 0f)
                {
                    var raised = Clamp((int)Math.Round(final * (1f + persuasion.PercentTotal)), MinChance, MaxChance);
                    var change = raised - final;
                    if (change != 0)
                    {
                        final = raised;
                        breakdown.Add(new ScriptLine("{=loa_odds_persuasion}Persuasion {VALUE}%", change >= 0, ("VALUE", ScriptLine.Signed(change))));
                    }
                }
            }

            return new EventOdds(skillId, skill, difficulty, final, breakdown);
        }

        /// <summary>The difficulty an event's checks gain for each contract level above the middle one (3), or lose below it.</summary>
        public const int ContractDifficultyPerLevel = 10;

        /// <summary>
        /// How much harder or easier a skill check is because the event belongs to a contract: a 1-star contract's checks are
        /// 20 easier than written, a 3-star's as written, a 5-star's 20 harder. 0 for events that no contract owns.
        /// </summary>
        public static int ContractDifficultyShift(ScriptContext context)
        {
            var owner = context.SpawnOwner;
            if (owner == null || context.ContractProgress == null
                || !owner.StartsWith(LOA.Systems.Contracts.ContractService.SpawnOwnerPrefix, StringComparison.Ordinal))
            {
                return 0;
            }

            var contract = context.ContractProgress.Find(owner.Substring(LOA.Systems.Contracts.ContractService.SpawnOwnerPrefix.Length));
            return contract == null ? 0 : (contract.Tier - 3) * ContractDifficultyPerLevel;
        }

        /// <summary>50% plus half the gap between the value and the difficulty, held to 5-95%.</summary>
        public static int Chance(int value, int difficulty) => Clamp(50 + ((value - difficulty) / 2), MinChance, MaxChance);

        private static int ShiftByTraits(int chance, IReadOnlyList<TraitTag> traits, string? targetScope, int step, ScriptContext context, List<ScriptLine> breakdown)
        {
            var traitTotal = 0;
            if (context.Heroes != null && context.TryGetHero(null, out var player, out _))
            {
                foreach (var tag in traits)
                {
                    var playerShift = context.Heroes.GetTraitLevel(player, tag.Trait) * tag.Sign * step;
                    if (playerShift != 0)
                    {
                        traitTotal += playerShift;
                        breakdown.Add(TraitLine(tag, "@scope:root", playerShift));
                    }

                    if (targetScope != null && context.TryGetHero(targetScope, out var target, out _) && target != player)
                    {
                        var targetShift = context.Heroes.GetTraitLevel(target, tag.Trait) * tag.Sign * step;
                        if (targetShift != 0)
                        {
                            traitTotal += targetShift;
                            breakdown.Add(TraitLine(tag, "@scope:" + targetScope, targetShift));
                        }
                    }
                }
            }

            traitTotal = Clamp(traitTotal, -TraitCap, TraitCap);
            return Clamp(chance + traitTotal, MinChance, MaxChance);
        }

        /// <summary>
        /// Resolves the player's choice: rolls the check, gives trait XP, runs the effects (or OnFailure), starts
        /// the cooldowns and raises <see cref="Resolved"/>. Null if the option can't be chosen now.
        /// </summary>
        public EventOutcome? Resolve(PendingEvent pending, string optionId)
        {
            if (pending.StillAvailable?.Invoke() == false)
            {
                return null;
            }

            var view = Options(pending).FirstOrDefault(o => o.Option.Id == optionId);
            if (view == null || !view.Enabled)
            {
                LoaLog.Warn(SystemName, $"Option {optionId} of {pending.Template.Id} can't be chosen now");
                return null;
            }

            if (pending.KeepQueuedUntilResolved && pending.DeferredEntry is QueuedEvent entry && !_state.Remove(entry))
            {
                return null;
            }

            var option = view.Option;
            var context = pending.Context;
            var success = view.Odds == null || _random.Next(100) < view.Odds.Chance;
            _state.MarkFired(pending.Template.Id, pending.Template.Category, _clock.Now, pending.Random);

            if (option.TraitXp > 0 && context.Heroes != null)
            {
                foreach (var tag in option.Traits)
                {
                    try
                    {
                        context.Heroes.AddPlayerTraitXp(tag.Trait, option.TraitXp * tag.Sign);
                    }
                    catch (Exception ex)
                    {
                        LoaLog.Warn(SystemName, $"Could not give {tag} trait XP for {pending.Template.Id}: {ex.Message}");
                    }
                }
            }

            var effects = success ? option.Effects : option.OnFailure;
            var lines = ScriptDescriber.Effects(effects, context);
            EffectRunner.Run(effects, context, SystemName);
            var text = success ? option.ResultText : option.FailText ?? option.ResultText;
            LoaLog.Info(SystemName, $"{pending.Template.Id}: chose {optionId}{(view.Odds == null ? string.Empty : success ? " and passed the check" : " and failed the check")}");

            var outcome = new EventOutcome(pending.Template.Id, optionId, success, view.Odds != null, text, lines, pending.Owner,
                context.HeroScopes.ToDictionary(p => p.Key, p => p.Value), context.SettlementScopes.ToDictionary(p => p.Key, p => p.Value));
            try
            {
                pending.AfterResolve?.Invoke(outcome);
                Resolved?.Invoke(outcome);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"A listener failed on the outcome of {pending.Template.Id}", ex);
            }

            return outcome;
        }

        /// <summary>
        /// Queues an event to fire after <paramref name="days"/>, carrying the context's scopes (start_event).
        /// A chain's context passes its owner through <see cref="ScriptContext.SpawnOwner"/>, which names it.
        /// </summary>
        private readonly HashSet<QueuedEvent> _heldLogged = new HashSet<QueuedEvent>();

        public bool Schedule(string eventId, double days, ScriptContext context, out string reason)
        {
            return Schedule(eventId, days, context.SpawnOwner, context.HeroScopes, context.SettlementScopes, out reason);
        }

        public bool Schedule(string eventId, double days, string? owner, IReadOnlyDictionary<string, string>? heroes, IReadOnlyDictionary<string, string>? settlements, out string reason)
        {
            if (!Exists(eventId))
            {
                reason = $"there is no event \"{eventId}\"";
                return false;
            }

            if (!EventState.IsSaveable(owner ?? string.Empty))
            {
                reason = $"owner \"{owner}\" can't be saved";
                return false;
            }

            _state.Enqueue(new QueuedEvent(eventId, _clock.Now + Math.Max(0, days), owner, heroes, settlements));
            reason = days <= 0 ? $"queued {eventId}" : $"queued {eventId} in {days:0.#} days";
            return true;
        }

        public bool IsQueued(string eventId, string? owner) =>
            _state.Queue.Any(q => q.EventId == eventId && q.Owner == owner);

        /// <summary>
        /// The next queued event that is due and can be prepared. Queued events whose event is gone are dropped.
        /// A queued event with waitForSettlement stays in the queue until it can open in its scoped settlement.
        /// </summary>
        public PendingEvent? NextDue(string? settlementId)
        {
            foreach (var queued in _state.Due(_clock.Now))
            {
                if (queued.Owner?.StartsWith(MemoryOwnerPrefix, StringComparison.Ordinal) == true)
                {
                    var context = _newContext("event:" + queued.EventId);
                    if (queued.Owner != MemoryOwnerPrefix + context.World.MainHeroId ||
                        !queued.Heroes.TryGetValue(DeceasedScope, out var victim) || !context.World.HeroExists(victim))
                    {
                        _state.Remove(queued);
                        continue;
                    }

                    if (!context.EventsEnabled)
                    {
                        continue;
                    }

                    var memory = PrepareById(queued.EventId, settlementId, queued.Owner, queued.Heroes, queued.Settlements, force: true, out _);
                    if (memory != null)
                    {
                        memory.DeferredEntry = queued;
                        return memory;
                    }

                    _state.Remove(queued);
                    continue;
                }

                var locationScope = Find(queued.EventId)?.WaitForSettlement;
                if (locationScope != null && queued.Settlements.TryGetValue(locationScope, out var target))
                {
                    if (target != settlementId)
                    {
                        continue;
                    }

                    var deferred = PrepareById(queued.EventId, settlementId, queued.Owner, queued.Heroes, queued.Settlements, force: false, out var held);
                    if (deferred != null && (deferred.Context.ChainsEnabled ||
                        queued.Owner?.StartsWith(ChainService.OwnerPrefix, StringComparison.Ordinal) != true))
                    {
                        deferred.DeferredEntry = queued;
                        return deferred;
                    }

                    // Said once per queued event, so a dilemma that waits in its settlement and never opens shows why.
                    if (_heldLogged.Add(queued))
                    {
                        LoaLog.Info(SystemName, $"{queued.EventId} is due in {settlementId} but can't open yet: {(deferred == null ? held : "chains are off")}");
                    }

                    continue;
                }

                _state.Remove(queued);
                if (locationScope != null)
                {
                    LoaLog.Warn(SystemName, $"Dropped queued event {queued.EventId}: missing settlement scope {locationScope}");
                    continue;
                }

                var pending = PrepareById(queued.EventId, settlementId, queued.Owner, queued.Heroes, queued.Settlements, force: queued.Owner != null, out var reason);
                if (pending != null)
                {
                    return pending;
                }

                LoaLog.Info(SystemName, $"Dropped queued event {queued.EventId}: {reason}");
            }

            return null;
        }

        internal bool BeginDisplay(PendingEvent pending, string? settlementId)
        {
            var entry = pending.DeferredEntry;
            if (entry?.Owner?.StartsWith(MemoryOwnerPrefix, StringComparison.Ordinal) == true)
            {
                return entry.Owner == MemoryOwnerPrefix + pending.Context.World.MainHeroId && _state.Remove(entry);
            }

            return entry == null || (entry.Settlements[pending.Template.WaitForSettlement!] == settlementId
                && (pending.KeepQueuedUntilResolved ? _state.Queue.Contains(entry) : _state.Remove(entry)));
        }

        private PendingEvent? Prepare(EventTemplate template, string? settlementId, string? owner, IReadOnlyDictionary<string, string>? heroes,
            IReadOnlyDictionary<string, string>? settlements, bool random, out string reason, bool force = false)
        {
            var context = _newContext("event:" + template.Id);
            context.SpawnOwner = owner ?? "event:" + template.Id;
            foreach (var pair in settlements ?? new Dictionary<string, string>())
            {
                context.SetSettlementScope(pair.Key, pair.Value);
            }

            if (settlementId != null && !context.SettlementScopes.ContainsKey(ScriptContext.DefaultSettlementScope))
            {
                context.SetSettlementScope(ScriptContext.DefaultSettlementScope, settlementId);
            }

            foreach (var pair in heroes ?? new Dictionary<string, string>())
            {
                context.SetScope(pair.Key, pair.Value);
            }

            foreach (var scope in template.Scopes)
            {
                if (scope.Pick == HeroPicks.RecruitableBand)
                {
                    var band = PickBand(context);
                    if (band != null)
                    {
                        context.BandPicks[ScriptContext.NormalizeScopeName(scope.Name)] = band;
                    }
                    else if (!scope.Optional)
                    {
                        reason = $"no band can be offered for scope \"{scope.Name}\"";
                        return null;
                    }

                    continue;
                }

                if (context.HeroScopes.ContainsKey(ScriptContext.NormalizeScopeName(scope.Name)))
                {
                    continue;
                }

                var picked = PickHero(scope, context, settlementId);
                if (picked != null)
                {
                    context.SetScope(scope.Name, picked);
                }
                else if (!scope.Optional)
                {
                    reason = $"no hero fits scope \"{scope.Name}\" ({scope.Pick})";
                    return null;
                }
            }

            if (!force)
            {
                if (template.ShowIf != null && !EventRunner.Passes(template.ShowIf, context))
                {
                    reason = "its conditions are not met";
                    return null;
                }

                var pending = new PendingEvent(template, context, owner, random);
                if (!Options(pending).Any(o => o.Enabled))
                {
                    reason = "none of its options can be chosen";
                    return null;
                }

                reason = string.Empty;
                return pending;
            }

            reason = string.Empty;
            return new PendingEvent(template, context, owner, random);
        }

        /// <summary>A random band the camp would take now. One the player can't afford still counts; a full company doesn't.</summary>
        private string? PickBand(ScriptContext context)
        {
            if (!context.BandsEnabled || context.Recruitment == null)
            {
                return null;
            }

            // A road or battle offer: a band of the culture of the land the company is in, up to its tier ladder.
            var offers = context.Recruitment().Offers();
            return offers.Count == 0 ? null : offers[_random.Next(offers.Count)].Template.Id;
        }

        private string? PickHero(EventScopeTemplate scope, ScriptContext context, string? settlementId)
        {
            if (context.Heroes == null)
            {
                return null;
            }

            var candidates = context.Heroes.Candidates(scope.Pick, settlementId).ToList();
            for (var i = candidates.Count - 1; i > 0; i--)
            {
                var j = _random.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            foreach (var candidate in candidates)
            {
                if (scope.Filter == null)
                {
                    return candidate;
                }

                context.SetScope(scope.Name, candidate);
                var previous = context.DefaultScope;
                context.DefaultScope = scope.Name;
                try
                {
                    if (EventRunner.Passes(scope.Filter, context))
                    {
                        return candidate;
                    }
                }
                finally
                {
                    context.DefaultScope = previous;
                }
            }

            // Don't leave the last rejected hero in the scope.
            context.ClearScope(scope.Name);
            return null;
        }

        private static ScriptLine TraitLine(TraitTag tag, string who, int shift) =>
            new ScriptLine("{=loa_odds_trait}{HERO}: {TRAIT} {VALUE}%", shift > 0, ("HERO", who), ("TRAIT", "@trait:" + tag.Trait), ("VALUE", ScriptLine.Signed(shift)));

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Checks a condition quietly: a condition that throws counts as failed.</summary>
    internal static class EventRunner
    {
        public static bool Passes(ICondition condition, ScriptContext context) => EffectRunner.Check(condition, context, EventService.SystemName).Passed;
    }
}
