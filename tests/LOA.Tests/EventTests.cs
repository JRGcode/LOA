using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.State;
using LOA.Systems.Events;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Heroes, traits and relations in memory, for events and chains (C15).</summary>
    internal sealed class FakeHeroWorld : IHeroWorld, IHeroFamilyWorld, IHeroAgeWorld, IHeroTraitWorld, IClanLeaderWorld
    {
        public Dictionary<string, Dictionary<string, int>> Traits { get; } = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);

        public Dictionary<string, int> PlayerTraitXp { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public Dictionary<string, int> Relations { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public Dictionary<string, List<string>> Picks { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        public HashSet<string> Family { get; } = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, int> Ages { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public bool IsFamilyOfPlayer(string heroId) => Family.Contains(heroId);
        public int? AgeInYears(string heroId) => Ages.TryGetValue(heroId, out var age) ? age : (int?)null;

        public bool ShiftPlayerTraitLevel(string trait, int direction)
        {
            var before = GetTraitLevel("main_hero", trait);
            var after = Math.Max(-2, Math.Min(2, before + direction));
            SetTrait("main_hero", trait, after);
            return before != after;
        }

        public void SetTrait(string heroId, string trait, int level)
        {
            if (!Traits.TryGetValue(heroId, out var traits))
            {
                Traits[heroId] = traits = new Dictionary<string, int>(StringComparer.Ordinal);
            }

            traits[trait] = level;
        }

        public int GetTraitLevel(string heroId, string trait) => Traits.TryGetValue(heroId, out var traits) && traits.TryGetValue(trait, out var level) ? level : 0;

        public void AddPlayerTraitXp(string trait, int xp) => PlayerTraitXp[trait] = (PlayerTraitXp.TryGetValue(trait, out var old) ? old : 0) + xp;

        public int GetRelationWithPlayer(string heroId) => Relations.TryGetValue(heroId, out var relation) ? relation : 0;

        public Dictionary<string, string> ClanLeaders { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public string? ClanLeaderId(string clanId) => ClanLeaders.TryGetValue(clanId, out var leader) ? leader : null;

        public void ChangeRelationWithPlayer(string heroId, int amount) => Relations[heroId] = GetRelationWithPlayer(heroId) + amount;

        public IReadOnlyList<string> Candidates(string pick, string? settlementId) =>
            Picks.TryGetValue(pick, out var heroes) ? heroes : (IReadOnlyList<string>)Array.Empty<string>();
    }

    /// <summary>Returns the numbers it is given, in order, then 0. Next(max) keeps them below max.</summary>
    internal sealed class ScriptedRandom : IRandom
    {
        private readonly Queue<int> _ints = new Queue<int>();
        private readonly Queue<float> _floats = new Queue<float>();

        public ScriptedRandom Ints(params int[] values)
        {
            foreach (var v in values)
            {
                _ints.Enqueue(v);
            }

            return this;
        }

        public ScriptedRandom Floats(params float[] values)
        {
            foreach (var v in values)
            {
                _floats.Enqueue(v);
            }

            return this;
        }

        public int Next(int maxExclusive) => maxExclusive <= 0 ? 0 : Math.Min(_ints.Count > 0 ? _ints.Dequeue() : 0, maxExclusive - 1);

        public int Next(int minInclusive, int maxExclusive) => minInclusive + Next(maxExclusive - minInclusive);

        public float NextFloat() => _floats.Count > 0 ? _floats.Dequeue() : 0f;
    }

    public sealed class EventTests : IDisposable
    {
        private const string Player = "main_hero";
        private readonly XmlPack _pack = new XmlPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeHeroWorld _heroes = new FakeHeroWorld();
        private readonly FlagStore _flags = new FlagStore();
        private readonly EventState _state = new EventState();
        private readonly ScriptedRandom _random = new ScriptedRandom();

        public void Dispose() => _pack.Dispose();

        private static string Event(string id, string attributes, string inner) =>
            $"<Event id=\"{id}\" title=\"{{=a_t}}Title\" text=\"{{=a_x}}Text\" {attributes}>{inner}</Event>";

        private const string PlainOption = "<Option id=\"go\" text=\"{=a_go}Go\"/>";

        private ContentSet Load(string body)
        {
            var set = _pack.Load(("Events", body));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            return set;
        }

        private EventService Service(ContentSet set, float frequency = 1f) =>
            new EventService(set.Events, set.EventCategories, _state, _random, _kit.Clock, NewContext, frequency);

        private void Pick(string pick, params string[] heroes)
        {
            _heroes.Picks[pick] = heroes.ToList();
            _kit.World.Heroes.UnionWith(heroes);
        }

        private ScriptContext NewContext(string sourceId)
        {
            var context = _kit.Context(sourceId);
            context.Heroes = _heroes;
            context.Flags = _flags;
            return context;
        }

        // ----- Loading -----

        [Fact]
        public void AValidEventLoads()
        {
            var set = Load(Event("a:ford", "trigger=\"daily\" weight=\"10\" cooldownDays=\"30\" actor=\"guide\"",
                "<Scope name=\"guide\" pick=\"companion\"/>"
                + "<Option id=\"wade\" text=\"{=a_w}Wade\" trait=\"valor\" traitXp=\"20\"><Check skill=\"Athletics\" difficulty=\"60\" target=\"guide\"/>"
                + "<Effects><Effect type=\"set_flag\" flag=\"a:waded\"/></Effects><OnFailure><Effect type=\"set_flag\" flag=\"a:soaked\"/></OnFailure></Option>"
                + PlainOption));
            var template = set.Events.Find("a:ford");
            Assert.NotNull(template);
            Assert.Equal(EventTriggers.Daily, template!.Trigger);
            Assert.Equal(2, template.Options.Count);
            var wade = template.Options[0];
            Assert.Equal("Athletics", wade.Check!.Skill);
            Assert.Equal(60, wade.Check.Difficulty);
            Assert.Equal(10, wade.Check.TraitStep);
            Assert.Equal("valor", Assert.Single(wade.Traits).Trait);
        }

        [Fact]
        public void ARandomEventNeedsAWeightAndACooldown()
        {
            var set = _pack.Load(("Events", Event("a:nag", "trigger=\"daily\"", PlainOption)));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("needs a weight"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("needs cooldownDays"));
            Assert.Null(set.Events.Find("a:nag"));
        }

        [Fact]
        public void AFollowupNeedsNoWeight()
        {
            var set = Load(Event("a:next", "trigger=\"followup\"", PlainOption));
            Assert.NotNull(set.Events.Find("a:next"));
        }

        [Fact]
        public void OnFailureWithoutACheckIsAWarning()
        {
            var set = _pack.Load(("Events", Event("a:odd", "trigger=\"followup\"",
                "<Option id=\"go\" text=\"{=a_go}Go\"><OnFailure><Effect type=\"set_flag\" flag=\"a:x\"/></OnFailure></Option>")));
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("no <Check>"));
            Assert.NotNull(set.Events.Find("a:odd"));
        }

        [Fact]
        public void AnUnknownTraitIsAnError()
        {
            var set = _pack.Load(("Events", Event("a:bad", "trigger=\"followup\"", "<Option id=\"go\" text=\"{=a_go}Go\" trait=\"cruelty\"/>")));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("cruelty"));
        }

        [Fact]
        public void ACheckTargetMustBeAScope()
        {
            var set = _pack.Load(("Events", Event("a:bad", "trigger=\"followup\"",
                "<Option id=\"go\" text=\"{=a_go}Go\"><Check skill=\"Charm\" difficulty=\"50\" target=\"nobody\"/></Option>")));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("nobody"));
        }

        // ----- Odds -----

        private EventOdds Odds(int skill, int difficulty, string traitAttr = "", string checkExtra = "")
        {
            var set = Load(Event("a:check", "trigger=\"followup\"",
                $"<Option id=\"go\" text=\"{{=a_go}}Go\" {traitAttr}><Check skill=\"Charm\" difficulty=\"{difficulty}\" {checkExtra}/></Option>"));
            _kit.World.Skills["Charm"] = skill;
            var service = Service(set);
            var pending = service.PrepareById("a:check", null, null, null, null, force: false, out var reason);
            Assert.True(pending != null, reason);
            return service.Options(pending!).Single().Odds!;
        }

        [Theory]
        [InlineData(80, 60, 60)]
        [InlineData(60, 60, 50)]
        [InlineData(0, 60, 20)]
        [InlineData(300, 0, 95)]
        [InlineData(0, 300, 5)]
        public void OddsAreFiftyPlusHalfTheGap(int skill, int difficulty, int expected)
        {
            Assert.Equal(expected, Odds(skill, difficulty).Chance);
        }

        [Fact]
        public void PlayerTraitsMoveTheOdds()
        {
            _heroes.SetTrait(Player, "mercy", 2);
            Assert.Equal(70, Odds(60, 60, "trait=\"mercy\"").Chance);
        }

        [Fact]
        public void ATraitAgainstTheTagLowersTheOdds()
        {
            _heroes.SetTrait(Player, "mercy", 1);
            Assert.Equal(40, Odds(60, 60, "trait=\"-mercy\"").Chance);
        }

        [Fact]
        public void TraitShiftsAreCappedAtTwentyFive()
        {
            _heroes.SetTrait(Player, "mercy", 2);
            _heroes.SetTrait(Player, "honor", 2);
            var odds = Odds(60, 60, "trait=\"mercy honor\"");
            Assert.Equal(75, odds.Chance);
        }

        [Fact]
        public void TheTraitStepCanBeSet()
        {
            _heroes.SetTrait(Player, "valor", 1);
            Assert.Equal(55, Odds(60, 60, "trait=\"valor\"", "traitStep=\"5\"").Chance);
        }

        [Fact]
        public void TheFinalChanceStaysWithinFiveAndNinetyFive()
        {
            _heroes.SetTrait(Player, "valor", 2);
            Assert.Equal(95, Odds(300, 0, "trait=\"valor\"").Chance);
        }

        [Fact]
        public void TheTargetsTraitsMoveTheOddsToo()
        {
            var set = Load(Event("a:plea", "trigger=\"followup\"",
                "<Scope name=\"lord\" pick=\"random_lord\"/><Option id=\"beg\" text=\"{=a_b}Beg\" trait=\"mercy\"><Check skill=\"Charm\" difficulty=\"60\" target=\"lord\"/></Option>"));
            _kit.World.Skills["Charm"] = 60;
            Pick("random_lord", "lord_a");
            _heroes.SetTrait("lord_a", "mercy", 1);
            var service = Service(set);
            var pending = service.PrepareById("a:plea", null, null, null, null, force: false, out _)!;
            var odds = service.Options(pending).Single().Odds!;
            Assert.Equal(60, odds.Chance);
            Assert.Equal(2, odds.Breakdown.Count);
        }

        // ----- Triggers -----

        private const string TwoDaily =
            "<Event id=\"a:one\" title=\"{=a_t}T\" text=\"{=a_x}X\" trigger=\"daily\" weight=\"10\" cooldownDays=\"5\">" + PlainOption + "</Event>"
            + "<Event id=\"a:two\" title=\"{=a_t}T\" text=\"{=a_x}X\" trigger=\"daily\" weight=\"30\" cooldownDays=\"5\">" + PlainOption + "</Event>";

        [Fact]
        public void TryTriggerRespectsTheGapBetweenRandomEvents()
        {
            var service = Service(Load(TwoDaily));
            _state.LastRandomDay = _kit.Clock.Now - 1;
            Assert.Null(service.TryTrigger(EventTriggers.Daily, null));
            _state.LastRandomDay = _kit.Clock.Now - EventService.MinDaysBetweenRandom;
            Assert.NotNull(service.TryTrigger(EventTriggers.Daily, null));
        }

        [Fact]
        public void TryTriggerFailsWhenTheRollMisses()
        {
            var service = Service(Load(TwoDaily));
            _random.Floats(0.5f);
            Assert.Null(service.TryTrigger(EventTriggers.Daily, null));
        }

        [Fact]
        public void FrequencyZeroTurnsRandomEventsOff()
        {
            var service = Service(Load(TwoDaily), frequency: 0f);
            Assert.Equal(0f, service.TriggerChance(EventTriggers.Daily));
            Assert.Null(service.TryTrigger(EventTriggers.Daily, null));
        }

        [Fact]
        public void FrequencyScalesTheChanceUpToOne()
        {
            var service = Service(Load(TwoDaily), frequency: 10f);
            Assert.Equal(1f, service.TriggerChance(EventTriggers.Daily));
        }

        [Theory]
        [InlineData(0, "a:one")]
        [InlineData(9, "a:one")]
        [InlineData(10, "a:two")]
        [InlineData(39, "a:two")]
        public void TheWeightedPickFollowsTheWeights(int roll, string expected)
        {
            var service = Service(Load(TwoDaily));
            _random.Ints(roll);
            Assert.Equal(expected, service.TryTrigger(EventTriggers.Daily, null, skipRoll: true)!.Template.Id);
        }

        [Fact]
        public void TheWeightedPickSpreadMatchesTheWeights()
        {
            var service = new EventService(Load(TwoDaily).Events, null, _state, new SeededRandom(7), _kit.Clock, NewContext);
            var two = Enumerable.Range(0, 4000).Count(_ => service.TryTrigger(EventTriggers.Daily, null, skipRoll: true)!.Template.Id == "a:two");
            Assert.InRange(two, 2800, 3200);
        }

        [Fact]
        public void FollowupsAreNeverRolled()
        {
            var service = Service(Load(Event("a:next", "trigger=\"followup\"", PlainOption)));
            Assert.Null(service.TryTrigger(EventTriggers.Followup, null, skipRoll: true));
        }

        [Fact]
        public void OnlyEventsOfTheTriggerAreCandidates()
        {
            var service = Service(Load(TwoDaily));
            Assert.Null(service.TryTrigger(EventTriggers.BattleWon, null, skipRoll: true));
        }

        [Fact]
        public void AnEventWhoseConditionsFailIsNotPicked()
        {
            var service = Service(Load(Event("a:flagged", "trigger=\"daily\" weight=\"10\" cooldownDays=\"5\"",
                "<ShowIf><Condition type=\"has_flag\" flag=\"a:ready\"/></ShowIf>" + PlainOption)));
            Assert.Null(service.TryTrigger(EventTriggers.Daily, null, skipRoll: true));
            _flags.Set("a:ready", _kit.Clock.Now);
            Assert.NotNull(service.TryTrigger(EventTriggers.Daily, null, skipRoll: true));
        }

        [Fact]
        public void AnEventWithNoChoosableOptionIsNotPicked()
        {
            var service = Service(Load(Event("a:locked", "trigger=\"daily\" weight=\"10\" cooldownDays=\"5\"",
                "<Option id=\"go\" text=\"{=a_go}Go\"><ValidIf><Condition type=\"has_flag\" flag=\"a:key\"/></ValidIf></Option>")));
            Assert.Null(service.TryTrigger(EventTriggers.Daily, null, skipRoll: true));
        }

        [Fact]
        public void ATriggerSetsTheTownScope()
        {
            var service = Service(Load(Event("a:gate", "trigger=\"settlement_entered\" weight=\"10\" cooldownDays=\"5\"", PlainOption)));
            var pending = service.TryTrigger(EventTriggers.SettlementEntered, "town_A1", skipRoll: true)!;
            Assert.Equal("town_A1", pending.Context.SettlementScopes[ScriptContext.DefaultSettlementScope]);
        }

        // ----- Cooldowns -----

        [Fact]
        public void AnEventCoolsDownAfterItFires()
        {
            var service = Service(Load(Event("a:one", "trigger=\"daily\" weight=\"10\" cooldownDays=\"5\"", PlainOption)));
            var pending = service.TryTrigger(EventTriggers.Daily, null, skipRoll: true)!;
            Assert.NotNull(service.Resolve(pending, "go"));
            Assert.Equal(_kit.Clock.Now, _state.LastRandomDay);
            _kit.Clock.Now += 4;
            Assert.Null(service.TryTrigger(EventTriggers.Daily, null, skipRoll: true));
            _kit.Clock.Now += 1;
            Assert.NotNull(service.TryTrigger(EventTriggers.Daily, null, skipRoll: true));
        }

        [Fact]
        public void ACategorySharesItsCooldown()
        {
            var body = "<Category id=\"a:road\" name=\"{=a_road}Road\" cooldownDays=\"20\"/>"
                + Event("a:one", "trigger=\"daily\" category=\"a:road\" weight=\"10\" cooldownDays=\"1\"", PlainOption)
                + Event("a:two", "trigger=\"daily\" category=\"a:road\" weight=\"10\" cooldownDays=\"1\"", PlainOption);
            var set = Load(body);
            var service = Service(set);
            var one = service.PrepareById("a:one", null, null, null, null, false, out _)!;
            service.Resolve(one, "go");
            _kit.Clock.Now += 10;
            Assert.False(service.IsOffCooldown(set.Events.Find("a:two")!, _kit.Clock.Now));
            _kit.Clock.Now += 10;
            Assert.True(service.IsOffCooldown(set.Events.Find("a:two")!, _kit.Clock.Now));
        }

        [Fact]
        public void AFollowupDoesNotMoveTheRandomGap()
        {
            var service = Service(Load(Event("a:next", "trigger=\"followup\"", PlainOption)));
            var pending = service.PrepareById("a:next", null, null, null, null, false, out _)!;
            service.Resolve(pending, "go");
            Assert.Equal(EventState.Never, _state.LastRandomDay);
            Assert.Equal(_kit.Clock.Now, _state.LastFired("a:next"));
        }

        // ----- Scopes -----

        [Fact]
        public void AScopePicksAHeroThatPassesItsFilter()
        {
            var service = Service(Load(Event("a:friend", "trigger=\"followup\"",
                "<Scope name=\"friend\" pick=\"companion\"><Condition type=\"trait_at_least\" trait=\"honor\" value=\"1\"/></Scope>" + PlainOption)));
            Pick("companion", "rogue", "knight");
            _heroes.SetTrait("knight", "honor", 1);
            var pending = service.PrepareById("a:friend", null, null, null, null, false, out var reason);
            Assert.True(pending != null, reason);
            Assert.Equal("knight", pending!.Context.HeroScopes["friend"]);
        }

        [Fact]
        public void ARequiredScopeWithNoHeroStopsTheEvent()
        {
            var service = Service(Load(Event("a:friend", "trigger=\"followup\"",
                "<Scope name=\"friend\" pick=\"companion\"><Condition type=\"trait_at_least\" trait=\"honor\" value=\"1\"/></Scope>" + PlainOption)));
            Pick("companion", "rogue");
            Assert.Null(service.PrepareById("a:friend", null, null, null, null, false, out var reason));
            Assert.Contains("friend", reason);
        }

        [Fact]
        public void AnOptionalScopeWithNoHeroIsLeftEmpty()
        {
            var service = Service(Load(Event("a:friend", "trigger=\"followup\"",
                "<Scope name=\"friend\" pick=\"companion\" optional=\"true\"><Condition type=\"trait_at_least\" trait=\"honor\" value=\"1\"/></Scope>" + PlainOption)));
            Pick("companion", "rogue");
            var pending = service.PrepareById("a:friend", null, null, null, null, false, out var reason);
            Assert.True(pending != null, reason);
            Assert.False(pending!.Context.HeroScopes.ContainsKey("friend"));
        }

        [Fact]
        public void GivenHeroesFillTheirScopes()
        {
            var service = Service(Load(Event("a:friend", "trigger=\"followup\"", "<Scope name=\"friend\" pick=\"companion\"/>" + PlainOption)));
            var heroes = new Dictionary<string, string> { ["friend"] = "chosen" };
            var pending = service.PrepareById("a:friend", null, "chain:a:story", heroes, null, false, out _)!;
            Assert.Equal("chosen", pending.Context.HeroScopes["friend"]);
            Assert.Equal("chain:a:story", pending.Owner);
            Assert.Equal("chain:a:story", pending.Context.SpawnOwner);
        }

        [Fact]
        public void ForceSkipsTheConditions()
        {
            var service = Service(Load(Event("a:flagged", "trigger=\"followup\"",
                "<ShowIf><Condition type=\"has_flag\" flag=\"a:ready\"/></ShowIf>" + PlainOption)));
            Assert.Null(service.PrepareById("a:flagged", null, null, null, null, force: false, out _));
            Assert.NotNull(service.PrepareById("a:flagged", null, null, null, null, force: true, out _));
        }

        // ----- Resolve -----

        private const string CheckEvent =
            "<Option id=\"leap\" text=\"{=a_l}Leap\" trait=\"valor -calculating\" traitXp=\"20\" resultText=\"{=a_ok}Made it\" failText=\"{=a_no}Fell\">"
            + "<Check skill=\"Athletics\" difficulty=\"60\"/>"
            + "<Effects><Effect type=\"set_flag\" flag=\"a:leapt\"/></Effects><OnFailure><Effect type=\"set_flag\" flag=\"a:fell\"/></OnFailure></Option>";

        private (EventService Service, PendingEvent Pending) PrepareCheck()
        {
            var service = Service(Load(Event("a:gap", "trigger=\"followup\"", CheckEvent)));
            _kit.World.Skills["Athletics"] = 60;
            return (service, service.PrepareById("a:gap", null, null, null, null, false, out _)!);
        }

        [Fact]
        public void APassedCheckRunsTheEffects()
        {
            var (service, pending) = PrepareCheck();
            _random.Ints(49);
            var outcome = service.Resolve(pending, "leap")!;
            Assert.True(outcome.Success);
            Assert.True(outcome.HadCheck);
            Assert.Equal("{=a_ok}Made it", outcome.Text);
            Assert.True(_flags.Has("a:leapt", _kit.Clock.Now));
            Assert.False(_flags.Has("a:fell", _kit.Clock.Now));
        }

        [Fact]
        public void AFailedCheckRunsOnFailure()
        {
            var (service, pending) = PrepareCheck();
            _random.Ints(50);
            var outcome = service.Resolve(pending, "leap")!;
            Assert.False(outcome.Success);
            Assert.Equal("{=a_no}Fell", outcome.Text);
            Assert.True(_flags.Has("a:fell", _kit.Clock.Now));
            Assert.False(_flags.Has("a:leapt", _kit.Clock.Now));
        }

        [Fact]
        public void ChoosingGivesTraitXpEachWay()
        {
            var (service, pending) = PrepareCheck();
            service.Resolve(pending, "leap");
            Assert.Equal(20, _heroes.PlayerTraitXp["valor"]);
            Assert.Equal(-20, _heroes.PlayerTraitXp["calculating"]);
        }

        [Fact]
        public void AGreyedOutOptionCantBeChosen()
        {
            var service = Service(Load(Event("a:locked", "trigger=\"followup\"",
                PlainOption + "<Option id=\"key\" text=\"{=a_k}Key\"><ValidIf><Condition type=\"has_flag\" flag=\"a:key\"/></ValidIf></Option>")));
            var pending = service.PrepareById("a:locked", null, null, null, null, false, out _)!;
            var key = service.Options(pending).Single(o => o.Option.Id == "key");
            Assert.False(key.Enabled);
            Assert.NotEmpty(key.Reasons);
            Assert.Null(service.Resolve(pending, "key"));
            Assert.Equal(EventState.Never, _state.LastFired("a:locked"));
        }

        [Fact]
        public void AHiddenOptionIsNotListed()
        {
            var service = Service(Load(Event("a:hidden", "trigger=\"followup\"",
                PlainOption + "<Option id=\"secret\" text=\"{=a_s}Secret\"><ShowIf><Condition type=\"has_flag\" flag=\"a:key\"/></ShowIf></Option>")));
            var pending = service.PrepareById("a:hidden", null, null, null, null, false, out _)!;
            Assert.Equal(new[] { "go" }, service.Options(pending).Select(o => o.Option.Id));
        }

        [Fact]
        public void ResolveRaisesResolvedWithTheScopes()
        {
            var service = Service(Load(Event("a:friend", "trigger=\"followup\"", "<Scope name=\"friend\" pick=\"companion\"/>" + PlainOption)));
            Pick("companion", "knight");
            var pending = service.PrepareById("a:friend", "town_A1", "chain:a:story", null, null, false, out _)!;
            EventOutcome? seen = null;
            void Listener(EventOutcome o) => seen = o;
            EventService.Resolved += Listener;
            try
            {
                service.Resolve(pending, "go");
            }
            finally
            {
                EventService.Resolved -= Listener;
            }

            Assert.NotNull(seen);
            Assert.Equal("a:friend", seen!.EventId);
            Assert.Equal("go", seen.OptionId);
            Assert.Equal("chain:a:story", seen.Owner);
            Assert.Equal("knight", seen.Heroes["friend"]);
            Assert.Equal("town_A1", seen.Settlements[ScriptContext.DefaultSettlementScope]);
        }

        // ----- Queue -----

        [Fact]
        public void AScheduledEventComesDueAfterItsDays()
        {
            var service = Service(Load(Event("a:next", "trigger=\"followup\"", PlainOption)));
            Assert.True(service.Schedule("a:next", 3, null, null, null, out _));
            Assert.Null(service.NextDue(null));
            _kit.Clock.Now += 3;
            Assert.Equal("a:next", service.NextDue(null)!.Template.Id);
            Assert.Empty(_state.Queue);
        }

        [Fact]
        public void SchedulingAMissingEventFails()
        {
            var service = Service(Load(Event("a:next", "trigger=\"followup\"", PlainOption)));
            Assert.False(service.Schedule("a:gone", 0, null, null, null, out var reason));
            Assert.Contains("a:gone", reason);
        }

        [Fact]
        public void AQueuedEventWhoseConditionsFailIsDropped()
        {
            var service = Service(Load(Event("a:flagged", "trigger=\"followup\"",
                "<ShowIf><Condition type=\"has_flag\" flag=\"a:ready\"/></ShowIf>" + PlainOption)));
            service.Schedule("a:flagged", 0, null, null, null, out _);
            Assert.Null(service.NextDue(null));
            Assert.Empty(_state.Queue);
        }

        [Fact]
        public void AChainsQueuedEventAlwaysShows()
        {
            var service = Service(Load(Event("a:flagged", "trigger=\"followup\"",
                "<ShowIf><Condition type=\"has_flag\" flag=\"a:ready\"/></ShowIf>" + PlainOption)));
            service.Schedule("a:flagged", 0, "chain:a:story", null, null, out _);
            Assert.Equal("chain:a:story", service.NextDue(null)!.Owner);
        }

        [Fact]
        public void AQueuedEventThatWasRemovedIsDropped()
        {
            _state.Enqueue(new QueuedEvent("a:gone", _kit.Clock.Now, null, null, null));
            var service = Service(Load(Event("a:next", "trigger=\"followup\"", PlainOption)));
            Assert.Null(service.NextDue(null));
            Assert.Empty(_state.Queue);
        }

        [Fact]
        public void StartEventQueuesWithTheContextsScopes()
        {
            var service = Service(Load(Event("a:first", "trigger=\"followup\"",
                "<Scope name=\"friend\" pick=\"companion\"/><Option id=\"go\" text=\"{=a_go}Go\"><Effects><Effect type=\"start_event\" event=\"a:second\" days=\"2\"/></Effects></Option>")
                + Event("a:second", "trigger=\"followup\"", PlainOption)));
            Pick("companion", "knight");
            var first = service.PrepareById("a:first", null, null, null, null, false, out _)!;
            first.Context.Events = service;
            service.Resolve(first, "go");
            var queued = Assert.Single(_state.Queue);
            Assert.Equal("a:second", queued.EventId);
            Assert.Equal(_kit.Clock.Now + 2, queued.Due);
            Assert.Equal("knight", queued.Heroes["friend"]);
        }

        [Fact]
        public void AnOwnerThatCantBeSavedIsRefused()
        {
            var service = Service(Load(Event("a:next", "trigger=\"followup\"", PlainOption)));
            Assert.False(service.Schedule("a:next", 0, "bad|owner", null, null, out _));
        }

        // ----- Saving -----

        [Fact]
        public void EventStateSurvivesSaveAndLoad()
        {
            _state.MarkFired("a:one", "a:road", 90, random: true);
            _state.Enqueue(new QueuedEvent("a:next", 104, "chain:a:story",
                new Dictionary<string, string> { ["friend"] = "knight" }, new Dictionary<string, string> { ["town"] = "town_A1" }));
            var loaded = new EventState();
            var problems = loaded.Load(_state.Save());
            Assert.Equal(0, problems);
            Assert.Equal(90, loaded.LastFired("a:one"));
            Assert.Equal(90, loaded.CategoryLastFired("a:road"));
            Assert.Equal(90, loaded.LastRandomDay);
            var queued = Assert.Single(loaded.Queue);
            Assert.Equal("a:next", queued.EventId);
            Assert.Equal(104, queued.Due);
            Assert.Equal("chain:a:story", queued.Owner);
            Assert.Equal("knight", queued.Heroes["friend"]);
            Assert.Equal("town_A1", queued.Settlements["town"]);
        }

        [Fact]
        public void EventStateLoadsNothingFromAnOldSave()
        {
            var loaded = new EventState();
            loaded.Load(null);
            Assert.Equal(EventState.Never, loaded.LastRandomDay);
            Assert.Empty(loaded.Queue);
        }

        [Fact]
        public void EventStateSkipsBadLines()
        {
            var loaded = new EventState();
            var lines = _state.Save();
            lines.Add("nonsense");
            Assert.True(loaded.Load(lines) > 0);
        }

        [Fact]
        public void FlagsSurviveSaveAndLoad()
        {
            _flags.Set("a:forever", 100);
            _flags.Set("a:brief", 100, 5);
            var loaded = new FlagStore();
            loaded.Load(_flags.Save());
            Assert.True(loaded.Has("a:forever", 1000));
            Assert.True(loaded.Has("a:brief", 104));
            Assert.False(loaded.Has("a:brief", 105));
        }

        [Fact]
        public void PruneDropsFlagsThatRanOut()
        {
            _flags.Set("a:brief", 100, 5);
            _flags.Set("a:forever", 100);
            Assert.Equal(1, _flags.Prune(106));
            Assert.Single(_flags.Active(106));
        }

        [Theory]
        [InlineData("a:spared", true)]
        [InlineData("plain_flag", true)]
        [InlineData("Bad", false)]
        [InlineData("a b", false)]
        [InlineData("", false)]
        public void FlagNamesAreChecked(string name, bool valid)
        {
            Assert.Equal(valid, FlagStore.IsValidName(name));
        }
    }
}
