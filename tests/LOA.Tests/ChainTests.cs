using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.State;
using LOA.Systems.Chains;
using LOA.Systems.Decisions;
using LOA.Systems.Events;
using LOA.Systems.NpcAdventurers;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The player's party for chain tests: where it is.</summary>
    internal sealed class FakePlayerParty : IPlayerPartyWorld
    {
        public string? Terrain { get; set; } = "plain";

        public string? SettlementId { get; set; }

        public string? SettlementKind { get; set; }

        public int HealthyMen { get; set; } = 20;

        public float Morale { get; set; } = 50f;

        public int WoundTroops(float share) => 0;
    }

    /// <summary>Decisions (C16): visibility, blocking, cooldowns, effects and saving.</summary>
    public sealed class DecisionTests : IDisposable
    {
        private readonly XmlPack _pack = new XmlPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FlagStore _flags = new FlagStore();
        private readonly DecisionState _state = new DecisionState();

        public void Dispose() => _pack.Dispose();

        private static string Decision(string id, string attributes, string inner) =>
            $"<Decision id=\"{id}\" title=\"{{=d_t}}Title\" text=\"{{=d_x}}Text\" {attributes}>{inner}</Decision>";

        private DecisionService Service(string body, bool enabled = true)
        {
            var set = _pack.Load(("Decisions", body));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            return new DecisionService(set.Decisions, _state, _kit.Clock, NewContext, enabled);
        }

        private ScriptContext NewContext(string sourceId)
        {
            var context = _kit.Context(sourceId);
            context.Flags = _flags;
            return context;
        }

        private const string SetsFlag = "<Effects><Effect type=\"set_flag\" flag=\"a:done\"/></Effects>";

        [Fact]
        public void TakingRunsTheEffectsAndStartsTheCooldown()
        {
            var service = Service(Decision("a:rest", "cooldownDays=\"10\"", SetsFlag));
            Assert.True(service.Take("a:rest", false, out _, out _));
            Assert.True(_flags.Has("a:done", _kit.Clock.Now));

            Assert.Equal(10, service.CooldownLeft(service.Find("a:rest")!));

            var view = service.Visible().Single();
            Assert.False(view.Enabled);
            Assert.NotEmpty(view.Reasons);
            Assert.False(service.Take("a:rest", false, out _, out _));

            _kit.Clock.Now += 10;
            Assert.True(service.Visible().Single().Enabled);
        }

        [Fact]
        public void ShowIfHidesADecision()
        {
            var service = Service(Decision("a:secret", string.Empty, "<ShowIf><Condition type=\"has_flag\" flag=\"a:key\"/></ShowIf>" + SetsFlag));
            Assert.Empty(service.Visible());
            Assert.False(service.Take("a:secret", false, out _, out _));
            _flags.Set("a:key", _kit.Clock.Now, null);
            Assert.Single(service.Visible());
        }

        [Fact]
        public void AOnceDecisionLeavesTheListAfterItIsTaken()
        {
            var service = Service(Decision("a:legacy", "once=\"true\"", SetsFlag));
            Assert.True(service.Find("a:legacy")!.Once);
            Assert.Single(service.Visible());
            Assert.True(service.Take("a:legacy", false, out _, out _));

            _kit.Clock.Now += 1000;
            Assert.Empty(service.Visible());
            Assert.False(service.Take("a:legacy", false, out var why, out _));
            Assert.Contains("once", why, StringComparison.Ordinal);
        }

        [Fact]
        public void OnceMustBeTrueOrFalse()
        {
            var set = _pack.Load(("Decisions", Decision("a:bad", "once=\"maybe\"", SetsFlag)));
            Assert.Contains(set.Issues, i => i.ToString().Contains("once must be true or false"));
        }

        [Fact]
        public void ValidIfGreysItOutAndForceSkipsIt()
        {
            var service = Service(Decision("a:locked", string.Empty, "<ValidIf><Condition type=\"has_flag\" flag=\"a:key\"/></ValidIf>" + SetsFlag));
            var view = service.Visible().Single();
            Assert.False(view.Enabled);
            Assert.False(service.Take("a:locked", false, out var why, out _));
            Assert.NotEmpty(why);
            Assert.True(service.Take("a:locked", true, out _, out _));
            Assert.True(_flags.Has("a:done", _kit.Clock.Now));
        }

        [Fact]
        public void DecisionsAreListedUnderSectionsThenCulturesThenMajorThenMinor()
        {
            var service = Service(
                Decision("a:minor", string.Empty, SetsFlag)
                + Decision("a:major", "major=\"true\"", SetsFlag)
                + Decision("a:khuzait", "cultureSection=\"{=s_k}Khuzait\" major=\"true\"", SetsFlag)
                + Decision("a:hunt", "section=\"{=s_a}Activities\"", SetsFlag)
                + Decision("a:empire", "cultureSection=\"{=s_e}Empire\"", SetsFlag)
                + Decision("a:dig", "section=\"{=s_a}Activities\" cultureSection=\"{=s_e}Empire\" major=\"true\"", SetsFlag)
                + Decision("a:horse", "cultureSection=\"{=s_k}Khuzait\"", SetsFlag));

            var sections = DecisionSections.Group(service.Visible(), view => view.Template);

            Assert.Equal(new[] { DecisionSectionKind.Named, DecisionSectionKind.Culture, DecisionSectionKind.Culture, DecisionSectionKind.Major, DecisionSectionKind.Minor },
                sections.Select(s => s.Kind));
            // Visible() lists decisions by id, so the culture sections come in the order of their first decision's id.
            Assert.Equal(new[] { "{=s_a}Activities", "{=s_e}Empire", "{=s_k}Khuzait", null, null }, sections.Select(s => s.Title));
            Assert.Equal(new[] { "a:dig", "a:hunt" }, sections[0].Items.Select(v => v.Template.Id));
            Assert.Equal(new[] { "a:horse", "a:khuzait" }, sections[2].Items.Select(v => v.Template.Id));
            Assert.Equal(new[] { "a:major" }, sections[3].Items.Select(v => v.Template.Id));
            Assert.Equal(sections.Count, sections.Select(s => s.Key).Distinct().Count());
        }

        [Fact]
        public void EmptyDecisionSectionsAreLeftOut()
        {
            var service = Service(Decision("a:hunt", "section=\"{=s_a}Activities\"", SetsFlag));

            var section = Assert.Single(DecisionSections.Group(service.Visible(), view => view.Template));
            Assert.Equal(DecisionSectionKind.Named, section.Kind);
        }

        [Fact]
        public void LoasActivitiesHaveTheirOwnSection()
        {
            var root = new System.IO.DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (root != null && !System.IO.File.Exists(System.IO.Path.Combine(root.FullName, "LOA.sln")))
            {
                root = root.Parent;
            }

            var file = System.IO.Path.Combine(root!.FullName, "src", "LOA.Content", "ModuleData", "LOA", "decisions", "activities.xml");
            Assert.All(System.Xml.Linq.XDocument.Load(file).Root!.Elements("Decision"), d =>
                Assert.Equal("{=loa_decision_section_activities}Activities", (string?)d.Attribute("section")));
        }

        [Fact]
        public void MajorDecisionShowsBothMetAndUnmetRequirementsAndIdentifiesResourceCosts()
        {
            var service = Service(Decision("a:major", "major=\"true\"", "<ValidIf><Condition type=\"gold_at_least\" value=\"30\"/>"
                + "<Condition type=\"gold_at_least\" value=\"100\"/></ValidIf>"
                + "<Effects><Effect type=\"add_gold\" value=\"-100\"/><Effect type=\"add_gold\" value=\"5\"/></Effects>"));
            _kit.World.Gold["main_hero"] = 50;

            var view = Assert.Single(service.Visible());
            Assert.True(view.Template.Major);
            Assert.False(view.Enabled);
            Assert.Equal(new[] { true, false }, view.Requirements.Select(r => r.Met));
            Assert.Equal(new[] { true, false }, view.Effects.Select(e => e.IsCost));
            Assert.Single(view.Reasons);
        }

        [Fact]
        public void DecisionPreviewKeepsCostResourcesAndBandIdsSeparateFromLocalizedLines()
        {
            var service = Service(Decision("a:charter", string.Empty, "<Effects>"
                + "<Effect type=\"add_gold\" value=\"-6500\"/>"
                + "<Effect type=\"add_prestige\" value=\"-300\"/>"
                + "<Effect type=\"add_provisions\" value=\"-2\"/>"
                + "<Effect type=\"unlock_band\" band=\"loa:sword_sisters\"/>"
                + "<Effect type=\"unlock_band\" band=\"loa:veteran_sword_sisters\"/></Effects>"));

            var effects = Assert.Single(service.Visible()).Effects;
            Assert.Equal(new[]
            {
                ((ScriptResource?)ScriptResource.Gold, -6500),
                ((ScriptResource?)ScriptResource.Prestige, -300),
                ((ScriptResource?)ScriptResource.Provisions, -2),
            }, effects.Where(line => line.IsCost).Select(line => (line.Resource, line.ResourceDelta)));
            Assert.Equal(new[] { "loa:sword_sisters", "loa:veteran_sword_sisters" },
                effects.Select(line => line.UnlockedBandId).OfType<string>());
        }

        [Fact]
        public void TakingRaisesTaken()
        {
            var service = Service(Decision("a:raise", string.Empty, SetsFlag));
            string? seen = null;
            void Listener(DecisionTemplate d, ScriptContext c)
            {
                if (d.Id == "a:raise")
                {
                    seen = c.SpawnOwner;
                }
            }

            DecisionService.Taken += Listener;
            try
            {
                service.Take("a:raise", false, out _, out _);
            }
            finally
            {
                DecisionService.Taken -= Listener;
            }

            Assert.Equal("decision:a:raise", seen);
        }

        [Fact]
        public void SwitchedOffListsNothingAndTakesNothing()
        {
            var service = Service(Decision("a:off", string.Empty, SetsFlag), enabled: false);
            Assert.Empty(service.Visible());
            Assert.False(service.Take("a:off", false, out _, out _));
        }

        [Fact]
        public void DecisionStateSurvivesSaveAndLoadAndSkipsBadLines()
        {
            _state.MarkTaken("a:rest", 42.5);
            var lines = _state.Save();
            lines.Add("broken");
            var loaded = new DecisionState();
            Assert.Equal(1, loaded.Load(lines));
            Assert.Equal(42.5, loaded.LastTaken("a:rest"));
            Assert.Equal(DecisionState.Never, loaded.LastTaken("a:other"));
            Assert.Equal(0, new DecisionState().Load(null));
        }
    }

    /// <summary>Chains (C17): starting, scopes, objectives, branches, endings, clean-up and saving.</summary>
    public sealed class ChainTests : IDisposable
    {
        private readonly XmlPack _pack = new XmlPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeHeroWorld _heroes = new FakeHeroWorld();
        private readonly FakePlayerParty _party = new FakePlayerParty();
        private readonly FlagStore _flags = new FlagStore();
        private readonly EventState _eventState = new EventState();
        private readonly ChainState _state = new ChainState();
        private readonly DecisionState _decisionState = new DecisionState();
        private readonly ScriptedRandom _random = new ScriptedRandom();
        private readonly List<ChainNotice> _notices = new List<ChainNotice>();
        private EventService _events = null!;
        private ChainService _chains = null!;
        private DecisionService _decisions = null!;
        private readonly SpawnRegistry _spawnRegistry = new SpawnRegistry();
        private PartySpawner? _spawner;
        private ContentSet? _shipped;

        // Off unless a test sets them, so the chains run as they did before towns could change hands.
        private FakeSettlementWorld? _settlements;
        private NpcAdventurerService? _npcs;

        public void Dispose() => _pack.Dispose();

        private const string Go = "<Option id=\"go\" text=\"{=a_go}Go\"/>";

        private static string Event(string id, string options = Go) =>
            $"<Event id=\"{id}\" title=\"{{=a_t}}Title\" text=\"{{=a_x}}Text\" trigger=\"followup\">{options}</Event>";

        private static string Chain(string id, string attributes, string inner) =>
            $"<Chain id=\"{id}\" journalTitle=\"{{=c_t}}Story\" {attributes}>{inner}</Chain>";

        private const string Ending = "<Stage id=\"done\" text=\"{=c_done}It is over.\"/>";

        private void Load(string chains, string events = "", string decisions = "")
        {
            var files = new List<(string, string)> { ("Chains", chains) };
            if (events.Length > 0)
            {
                files.Add(("Events", events));
            }

            if (decisions.Length > 0)
            {
                files.Add(("Decisions", decisions));
            }

            var set = _pack.Load(files.ToArray());
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            _events = new EventService(set.Events, set.EventCategories, _eventState, _random, _kit.Clock, NewContext, 1f);
            _chains = new ChainService(set.Chains, _state, _random, _kit.Clock, NewContext, _events, enabled: true);
            _decisions = new DecisionService(set.Decisions, _decisionState, _kit.Clock, NewContext, enabled: true);
        }

        private ScriptContext NewContext(string sourceId)
        {
            var context = _kit.Context(sourceId);
            context.Heroes = _heroes;
            context.Flags = _flags;
            context.PlayerParty = _party;
            context.Events = _events;
            context.Chains = _chains;
            context.Spawner = _spawner;
            context.Settlements = _settlements;
            context.NpcAdventurers = _npcs;
            return context;
        }

        private void Listen(ChainNotice notice) => _notices.Add(notice);

        private T Watching<T>(Func<T> action)
        {
            ChainService.Noticed += Listen;
            try
            {
                return action();
            }
            finally
            {
                ChainService.Noticed -= Listen;
            }
        }

        private void Start(string chainId)
        {
            Assert.True(_chains.Start(chainId, null, null, force: false, out var reason), reason);
        }

        /// <summary>Shows the next queued event and answers it, as the event window would, passing the outcome to the chains.</summary>
        private EventOutcome Answer(string eventId, string optionId)
        {
            var pending = _events.NextDue(null);
            Assert.NotNull(pending);
            Assert.Equal(eventId, pending!.Template.Id);
            var outcome = _events.Resolve(pending, optionId);
            Assert.NotNull(outcome);
            _chains.OnEventResolved(outcome!);
            return outcome!;
        }

        /// <summary>Loads LOA's own content (src/LOA.Content) into the services, as the game does.</summary>
        private void LoadShipped()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            _shipped = set;
            _events = new EventService(set.Events, set.EventCategories, _eventState, _random, _kit.Clock, NewContext, 1f);
            _chains = new ChainService(set.Chains, _state, _random, _kit.Clock, NewContext, _events, enabled: true);
            _decisions = new DecisionService(set.Decisions, _decisionState, _kit.Clock, NewContext, enabled: true);
            var map = new FakePartyWorld();
            map.Templates["mountain_bandits_template"] = new List<SpawnTroop> { new SpawnTroop("mountain_bandit", 20) };
            map.Troops.Add("mountain_bandit");
            map.Clans.Add("mountain_bandits");
            _spawner = new PartySpawner(_spawnRegistry, set.Spawns, map, new SeededRandom(3), _kit.Clock);
            _spawnRegistry.Ended += _chains.OnPartyEnded;
        }

        private void TalkTo(string heroId)
        {
            var talk = Assert.Single(_chains.TalksWith(heroId));
            Assert.True(_chains.Talk(talk, out var reason), reason);
        }

        private void StartOathbreaker()
        {
            LoadShipped();
            _heroes.Picks["random_lord"] = new List<string> { "lord_sturgian", "lord_vlandian" };
            _heroes.Picks["random_notable"] = new List<string> { "notable_witness" };
            _kit.World.Heroes.UnionWith(new[] { "lord_sturgian", "lord_vlandian", "notable_witness" });
            _kit.World.Cultures["lord_sturgian"] = "sturgia";
            _kit.World.Cultures["lord_vlandian"] = "vlandia";
            _kit.World.Gold["main_hero"] = 1000;

            Assert.True(_decisions.Take("loa:seek_old_debts", true, out var message, out _), message);
            _chains.OnDecisionTaken(_decisions.Find("loa:seek_old_debts")!, NewContext("decision:loa:seek_old_debts"));
            var run = _state.Run("loa:oathbreaker");
            Assert.NotNull(run);
            Assert.Equal("find_witness", run!.StageId);
            Assert.Equal("lord_vlandian", run.Heroes["oathbreaker"]);
            Assert.Equal("notable_witness", run.Heroes["witness"]);

            TalkTo("notable_witness");
            Answer("loa:ob_witness_talk", "press");
            Assert.Equal("confront", run.StageId);
        }

        [Fact]
        public void TheOathbreakersDebtRunsFromItsDecisionThroughBlackmailToAnEnding()
        {
            StartOathbreaker();
            TalkTo("lord_vlandian");
            Answer("loa:ob_confrontation", "blackmail");
            Assert.Equal("blackmail_wait", _state.Run("loa:oathbreaker")!.StageId);

            _kit.Clock.Now += 5;
            var gold = _kit.World.Gold["main_hero"];
            Answer("loa:ob_payment", "take");
            Assert.Equal("paid_off", _chains.EndedWith("loa:oathbreaker"));
            Assert.Equal(gold + 2500, _kit.World.Gold["main_hero"]);
            Assert.True(_flags.Has("loa:oathbreaker_paid", _kit.Clock.Now));
            Assert.Equal(-20, _heroes.GetRelationWithPlayer("lord_vlandian"));
        }

        [Fact]
        public void TheOathbreakersDebtCanBeExposedOnlyWithASwornWitness()
        {
            StartOathbreaker();
            TalkTo("lord_vlandian");
            var pending = _events.NextDue(null)!;
            Assert.Equal("loa:ob_confrontation", pending.Template.Id);
            Assert.Null(_events.Resolve(pending, "expose"));
        }

        [Fact]
        public void TheOathbreakersDebtGoesColdWhenTheWitnessIsNeverFound()
        {
            LoadShipped();
            _heroes.Picks["random_lord"] = new List<string> { "lord_vlandian" };
            _heroes.Picks["random_notable"] = new List<string> { "notable_witness" };
            _kit.World.Heroes.UnionWith(new[] { "lord_vlandian", "notable_witness" });
            _kit.World.Cultures["lord_vlandian"] = "vlandia";
            Assert.True(_chains.Start("loa:oathbreaker", null, null, force: false, out var reason), reason);

            _kit.Clock.Now += 31;
            _chains.Tick();
            Assert.Equal("trail_gone_cold", _chains.EndedWith("loa:oathbreaker"));
            Assert.True(_flags.Has("loa:oathbreaker_lost", _kit.Clock.Now));
        }

        /// <summary>Starts Varek's chain with Ingrith as the sworn companion, a Sturgian jarl and a fence to find.</summary>
        private ChainRun StartVarek(bool fence = true)
        {
            LoadShipped();
            _heroes.Picks["party_companion"] = new List<string> { "hero_ingrith" };
            _heroes.Picks["random_lord"] = new List<string> { "lord_sturgian" };
            if (fence)
            {
                _heroes.Picks["random_notable"] = new List<string> { "notable_fence" };
            }

            _kit.World.Heroes.UnionWith(new[] { "hero_ingrith", "lord_sturgian", "notable_fence" });
            _kit.World.Cultures["lord_sturgian"] = "sturgia";
            _kit.World.Gold["main_hero"] = 2000;
            Start("loa:varek_reclaims_tyal");
            var run = _state.Run("loa:varek_reclaims_tyal")!;
            Assert.Equal("road_north", run.StageId);
            Assert.Equal("hero_ingrith", run.Heroes["sworn"]);
            Assert.Equal("lord_sturgian", run.Heroes["jarl"]);
            return run;
        }

        /// <summary>Plays Varek's chain from the start to the Grey Wolves, with every check passing.</summary>
        private ChainRun VarekToTheRival()
        {
            var run = StartVarek();
            _kit.Clock.Now += 2;
            Answer("loa:varek_sworn_scouts", "scout");
            Assert.True(_flags.Has("loa:varek_road_scouted", _kit.Clock.Now));
            Assert.Equal("gather_allies", run.StageId);

            _chains.OnSettlementEntered("town_S1");
            Answer("loa:varek_allies", "oath");
            Assert.True(_flags.Has("loa:varek_has_allies", _kit.Clock.Now));
            Assert.Equal("jarl_audience", run.StageId);

            TalkTo("lord_sturgian");
            Answer("loa:varek_jarl_audience", "persuade");
            Assert.True(_flags.Has("loa:varek_jarl_backs", _kit.Clock.Now));
            Assert.Equal("wolf_trail", run.StageId);

            // The side chain started with the main chain's scopes and picked its own fence.
            var side = _state.Run("loa:varek_wolf_fence");
            Assert.NotNull(side);
            Assert.Equal("hero_ingrith", side!.Heroes["sworn"]);
            Assert.Equal("notable_fence", side.Heroes["fence"]);
            TalkTo("notable_fence");
            var gold = _kit.World.Gold["main_hero"];
            Answer("loa:varek_fence_talk", "buy");
            Assert.Equal(gold - 500, _kit.World.Gold["main_hero"]);
            Assert.Equal("sold_out", _chains.EndedWith("loa:varek_wolf_fence"));

            // Two objectives: the trail event and at least 20 fit men (the fake party has 20).
            _kit.Clock.Now += 3;
            Answer("loa:varek_wolf_sign", "follow");
            Assert.True(_flags.Has("loa:varek_wolves_found", _kit.Clock.Now));
            Assert.Equal("rival_company", run.StageId);
            Assert.Single(run.Parties);
            return run;
        }

        /// <summary>Plays Varek's chain to the final choice: the ambush is open because the fence sold the Wolves out.</summary>
        private ChainRun VarekToTheChoice()
        {
            var run = VarekToTheRival();
            _kit.Clock.Now += 1;
            Answer("loa:varek_rival_word", "ambush");
            var party = Assert.Single(run.Parties).Value;
            Assert.True(_spawner!.OnPartyDestroyed(party));
            Assert.Equal("final_choice", run.StageId);

            _kit.Clock.Now += 2;
            return run;
        }

        [Fact]
        public void VareksChainRetakesTyalAfterTheRoadTheJarlTheWolvesTheChoiceAndTheOath()
        {
            var run = VarekToTheChoice();
            Answer("loa:varek_choice", "retake");
            Assert.Equal("tyal_road", run.StageId);

            var wardens = Assert.Single(run.Parties).Value;
            Assert.True(_spawner!.OnPartyDestroyed(wardens));
            Assert.Equal("march_on_tyal", run.StageId);

            _chains.OnSettlementEntered("town_S5");
            Answer("loa:varek_tyal_gates", "speak");
            Assert.Equal("sworn_oath", run.StageId);

            // Staying at Ingrith's side needs her to like you: 5 relation, as the road's "talk" option gives.
            _heroes.Relations["hero_ingrith"] = 5;

            // The ending hands Tyal (town_S5) to the player's clan.
            _kit.World.Clans["main_hero"] = "player_clan";
            _settlements = new FakeSettlementWorld();
            _settlements.Stats["town_S5"] = new Dictionary<SettlementStat, float>();
            _settlements.Owners["town_S5"] = "clan_s_tyal";
            _settlements.HeroClan = h => _kit.World.GetClanId(h);

            _kit.Clock.Now += 1;
            Answer("loa:varek_sworn_oath", "stay");
            Assert.Equal("player_clan", _settlements.Owners["town_S5"]);
            _settlements = null;
            Assert.Equal(15, _heroes.GetRelationWithPlayer("hero_ingrith"));
            Assert.Equal("tyal_retaken", _chains.EndedWith("loa:varek_reclaims_tyal"));
            Assert.True(_flags.Has("loa:varek_tyal_retaken", _kit.Clock.Now));
            Assert.False(_flags.Has("loa:varek_has_allies", _kit.Clock.Now));
            Assert.Empty(_spawnRegistry.Records);
        }

        [Fact]
        public void VareksChainCanSellTheClaim()
        {
            VarekToTheChoice();
            var gold = _kit.World.Gold["main_hero"];
            Answer("loa:varek_choice", "sell");
            Assert.Equal("claim_sold", _chains.EndedWith("loa:varek_reclaims_tyal"));
            Assert.Equal(gold + 5000, _kit.World.Gold["main_hero"]);
            Assert.True(_flags.Has("loa:varek_claim_sold", _kit.Clock.Now));
        }

        [Fact]
        public void AFailedScoutingCheckSendsVareksChainThroughTheWaitStage()
        {
            var run = StartVarek();
            _kit.Clock.Now += 2;
            _random.Ints(99);
            Answer("loa:varek_sworn_scouts", "scout");
            Assert.Equal("tend_sworn", run.StageId);
            Assert.False(_flags.Has("loa:varek_road_scouted", _kit.Clock.Now));

            _kit.Clock.Now += 3;
            _chains.Tick();
            Assert.Equal("gather_allies", run.StageId);
        }

        [Fact]
        public void LosingTheJarlsDuelStillGoesOnToTheWolfTrail()
        {
            var run = StartVarek();
            _kit.Clock.Now += 2;
            Answer("loa:varek_sworn_scouts", "march");
            _chains.OnSettlementEntered("town_S1");
            Answer("loa:varek_allies", "leave");
            Assert.Equal("jarl_audience", run.StageId);

            TalkTo("lord_sturgian");
            _random.Ints(99);
            Answer("loa:varek_jarl_audience", "duel");
            Assert.Equal("wolf_trail", run.StageId);
            Assert.False(_flags.Has("loa:varek_jarl_backs", _kit.Clock.Now));
        }

        [Fact]
        public void TheAmbushIsHiddenAndTheFenceRunsOutWhenThereIsNoNotableToSellTheWolvesOut()
        {
            var run = StartVarek(fence: false);
            _kit.Clock.Now += 2;
            Answer("loa:varek_sworn_scouts", "march");
            _chains.OnSettlementEntered("town_S1");
            Answer("loa:varek_allies", "leave");
            TalkTo("lord_sturgian");
            Answer("loa:varek_jarl_audience", "leave");
            Assert.Equal("wolf_trail", run.StageId);

            var side = _state.Run("loa:varek_wolf_fence");
            Assert.NotNull(side);
            Assert.False(side!.Heroes.ContainsKey("fence"));
            _kit.Clock.Now += 3;
            Answer("loa:varek_wolf_sign", "mark");
            Assert.Equal("rival_company", run.StageId);

            _kit.Clock.Now += 1;
            var pending = _events.NextDue(null)!;
            Assert.Equal("loa:varek_rival_word", pending.Template.Id);
            Assert.Null(_events.Resolve(pending, "ambush"));

            _kit.Clock.Now += 17;
            _chains.Tick();
            Assert.Equal("missed", _chains.EndedWith("loa:varek_wolf_fence"));
        }

        [Fact]
        public void VareksChainEndsWhenTheWolvesGetAwayOrHeNeverGoesToVarcheg()
        {
            var run = VarekToTheRival();
            _kit.Clock.Now += 1;
            Answer("loa:varek_rival_word", "turn");

            // The losing ending hands Tyal (town_S5) to the Grey Wolves, spawned there as Ragna Grey-Pelt's company.
            var npcWorld = new FakeNpcWorld();
            npcWorld.Towns["town_S5"] = 0;
            _npcs = new NpcAdventurerService(new NpcAdventurerState(), _shipped, npcWorld, null, new SeededRandom(1), _kit.Clock, enabled: true, cap: 15);
            _settlements = new FakeSettlementWorld();
            _settlements.Stats["town_S5"] = new Dictionary<SettlementStat, float>();
            _settlements.Owners["town_S5"] = "clan_s_tyal";
            _settlements.HeroClan = h => _npcs.FindNamed("loa:ragna_grey_pelt")?.HeroId == h ? _npcs.FindNamed("loa:ragna_grey_pelt")!.ClanId : null;

            _kit.Clock.Now += 31;
            _chains.Tick();
            Assert.Equal("rival_claims", _chains.EndedWith("loa:varek_reclaims_tyal"));
            Assert.True(_flags.Has("loa:varek_claim_lost", _kit.Clock.Now));
            Assert.Empty(_spawnRegistry.Records);
            var wolves = _npcs.FindNamed("loa:ragna_grey_pelt");
            Assert.NotNull(wolves);
            Assert.Equal("town_S5", npcWorld.LastSpec!.NearSettlementId);
            Assert.Equal(wolves!.ClanId, _settlements.Owners["town_S5"]);
            Assert.True(wolves.HostileToPlayer);
            Assert.True(_npcs.IsHostileToPlayer(wolves.ClanId));
            Assert.Equal(new[] { wolves.ClanId }, npcWorld.WarRefreshed);
            _npcs = null;
            _settlements = null;

            Assert.True(_chains.Start("loa:varek_reclaims_tyal", null, null, force: true, out var reason), reason);
            _kit.Clock.Now += 11;
            _chains.Tick();
            Assert.Equal("gather_allies", _state.Run("loa:varek_reclaims_tyal")!.StageId);
            _kit.Clock.Now += 41;
            _chains.Tick();
            Assert.Equal("claim_forgotten", _chains.EndedWith("loa:varek_reclaims_tyal"));
        }

        // ----- Starting -----

        [Fact]
        public void ADecisionStartsItsChainAndTheFirstStageQueuesItsEvent()
        {
            Load(Chain("a:story", string.Empty, "<Entry type=\"decision\" decision=\"a:begin\"/>"
                    + "<Stage id=\"meet\"><Objective type=\"event\" event=\"a:meet\"/><OnSuccess next=\"done\"/></Stage>" + Ending),
                Event("a:meet"),
                "<Decision id=\"a:begin\" title=\"{=d_t}Begin\" text=\"{=d_x}Begin it\"><Effects><Effect type=\"set_flag\" flag=\"a:begun\"/></Effects></Decision>");

            Assert.True(_decisions.Take("a:begin", false, out _, out _));
            _chains.OnDecisionTaken(_decisions.Find("a:begin")!, NewContext("decision:a:begin"));

            var run = _state.Run("a:story");
            Assert.NotNull(run);
            Assert.Equal("meet", run!.StageId);
            var queued = Assert.Single(_eventState.Queue);
            Assert.Equal("a:meet", queued.EventId);
            Assert.Equal("chain:a:story", queued.Owner);
        }

        [Fact]
        public void AChainThatIsntRepeatableStartsOnceButForceStartsItAgain()
        {
            Load(Chain("a:once", string.Empty, "<Stage id=\"wait\"><Objective type=\"wait\" days=\"1\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            Start("a:once");
            Assert.False(_chains.Start("a:once", null, null, false, out _));
            _kit.Clock.Now += 1;
            _chains.Tick();
            Assert.Equal("done", _chains.EndedWith("a:once"));
            Assert.False(_chains.Start("a:once", null, null, false, out var reason));
            Assert.Contains("repeatable", reason);
            Assert.True(_chains.Start("a:once", null, null, true, out _));
        }

        [Fact]
        public void ARepeatableChainStartsAgainAfterItEnds()
        {
            Load(Chain("a:again", "repeatable=\"true\"", "<Stage id=\"wait\"><Objective type=\"wait\" days=\"1\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            Start("a:again");
            _kit.Clock.Now += 1;
            _chains.Tick();
            Assert.True(_chains.Start("a:again", null, null, false, out _));
        }

        [Fact]
        public void AHeroScopeIsPickedAndSavedForTheWholeChain()
        {
            Load(Chain("a:friend", string.Empty, "<SaveScope name=\"friend\" pick=\"companion\"/>"
                + "<Stage id=\"wait\"><Objective type=\"wait\" days=\"5\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            _heroes.Picks["companion"] = new List<string> { "knight" };
            _kit.World.Heroes.Add("knight");
            Start("a:friend");
            Assert.Equal("knight", _state.Run("a:friend")!.Heroes["friend"]);
        }

        [Fact]
        public void ARequiredScopeWithNoHeroStopsTheStart()
        {
            Load(Chain("a:friend", string.Empty, "<SaveScope name=\"friend\" pick=\"companion\"/>"
                + "<Stage id=\"wait\"><Objective type=\"wait\" days=\"5\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            Assert.False(_chains.Start("a:friend", null, null, false, out var reason));
            Assert.Contains("friend", reason);
            Assert.Null(_state.Run("a:friend"));
        }

        [Fact]
        public void StartingRaisesStartedAndEndingRaisesEndedWithTheText()
        {
            Load(Chain("a:quick", string.Empty, "<Stage id=\"wait\"><Objective type=\"wait\" days=\"1\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            Watching(() =>
            {
                Start("a:quick");
                _kit.Clock.Now += 1;
                _chains.Tick();
                return 0;
            });

            var mine = _notices.Where(n => n.Chain.Id == "a:quick").ToList();
            Assert.Equal(ChainNoticeKind.Started, mine.First().Kind);
            var ended = mine.Last();
            Assert.Equal(ChainNoticeKind.Ended, ended.Kind);
            Assert.Equal("done", ended.Result);
            Assert.Equal("{=c_done}It is over.", ended.Text);
        }

        // ----- Objectives and branches -----

        [Fact]
        public void ABranchSendsTheChainToAnotherStage()
        {
            Load(Chain("a:fork", string.Empty,
                    "<Stage id=\"choose\"><Objective type=\"event\" event=\"a:choice\"/>"
                    + "<Branch option=\"pay\" next=\"paid\"><Effect type=\"set_flag\" flag=\"a:paid\"/></Branch>"
                    + "<Branch option=\"fight\" next=\"fought\"/></Stage>"
                    + "<Stage id=\"paid\" text=\"{=c_paid}You paid.\"/><Stage id=\"fought\" text=\"{=c_fought}You fought.\"/>"),
                Event("a:choice", "<Option id=\"pay\" text=\"{=a_p}Pay\"/><Option id=\"fight\" text=\"{=a_f}Fight\"/>"));
            Start("a:fork");
            Answer("a:choice", "fight");
            Assert.Equal("fought", _chains.EndedWith("a:fork"));
            Assert.False(_flags.Has("a:paid", _kit.Clock.Now));
            Assert.True(NewContext("test").Chains!.EndedWith("a:fork") == "fought");
        }

        [Fact]
        public void AnOptionWithNoBranchDoesTheObjectiveAndOnSuccessMovesOn()
        {
            Load(Chain("a:line", string.Empty,
                    "<Stage id=\"one\"><Objective type=\"event\" event=\"a:first\"/><OnSuccess next=\"two\"><Effect type=\"set_flag\" flag=\"a:one\"/></OnSuccess></Stage>"
                    + "<Stage id=\"two\"><Objective type=\"event\" event=\"a:second\"/><OnSuccess next=\"done\"/></Stage>" + Ending),
                Event("a:first") + Event("a:second"));
            Start("a:line");
            Answer("a:first", "go");
            Assert.True(_flags.Has("a:one", _kit.Clock.Now));
            Assert.Equal("two", _state.Run("a:line")!.StageId);
            Answer("a:second", "go");
            Assert.Equal("done", _chains.EndedWith("a:line"));
        }

        [Fact]
        public void AnEventTheChainDoesntOwnLeavesItAlone()
        {
            Load(Chain("a:line", string.Empty, "<Stage id=\"one\"><Objective type=\"event\" event=\"a:first\"/><OnSuccess next=\"done\"/></Stage>" + Ending),
                Event("a:first"));
            Start("a:line");
            _eventState.RemoveOwnedBy("chain:a:line");
            var pending = _events.PrepareById("a:first", null, null, null, null, false, out _)!;
            _chains.OnEventResolved(_events.Resolve(pending, "go")!);
            Assert.Equal("one", _state.Run("a:line")!.StageId);
        }

        [Fact]
        public void AWaitObjectiveIsDoneAfterItsDays()
        {
            Load(Chain("a:wait", string.Empty, "<Stage id=\"wait\"><Objective type=\"wait\" days=\"3\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            Start("a:wait");
            _kit.Clock.Now += 2;
            _chains.Tick();
            Assert.True(_chains.IsRunning("a:wait"));
            _kit.Clock.Now += 1;
            _chains.Tick();
            Assert.Equal("done", _chains.EndedWith("a:wait"));
        }

        [Fact]
        public void AConditionObjectiveIsDoneOnceItHolds()
        {
            Load(Chain("a:cond", string.Empty,
                "<Stage id=\"wait\"><Objective type=\"condition\"><Condition type=\"has_flag\" flag=\"a:ready\"/></Objective><OnSuccess next=\"done\"/></Stage>" + Ending));
            Start("a:cond");
            _chains.Tick();
            Assert.True(_chains.IsRunning("a:cond"));
            _flags.Set("a:ready", _kit.Clock.Now, null);
            _chains.Tick();
            Assert.Equal("done", _chains.EndedWith("a:cond"));
        }

        [Fact]
        public void TravelToIsDoneOnArrivalWithTheKindPrefixStripped()
        {
            Load(Chain("a:trip", string.Empty,
                "<Stage id=\"go\"><Objective type=\"travel_to\" settlement=\"town:town_S5\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            Start("a:trip");
            _chains.OnSettlementEntered("town_A1");
            Assert.True(_chains.IsRunning("a:trip"));
            _chains.OnSettlementEntered("town_S5");
            Assert.Equal("done", _chains.EndedWith("a:trip"));
        }

        [Fact]
        public void TravelToIsDoneAtOnceWhenThePlayerIsAlreadyThere()
        {
            Load(Chain("a:trip", string.Empty,
                "<Stage id=\"go\"><Objective type=\"travel_to\" settlement=\"town:town_S5\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            _party.SettlementId = "town_S5";
            Start("a:trip");
            Assert.Equal("done", _chains.EndedWith("a:trip"));
        }

        [Fact]
        public void DefeatPartyWithNoSpawnerFailsTheStage()
        {
            Load(Chain("a:fight", string.Empty,
                "<Stage id=\"fight\"><Objective type=\"defeat_party\" spawn=\"loa:bandit_gang\"/><OnSuccess next=\"done\"/>"
                + "<OnFail next=\"lost\"/></Stage>" + Ending + "<Stage id=\"lost\" text=\"{=c_lost}They got away.\"/>"));
            Start("a:fight");
            Assert.Equal("lost", _chains.EndedWith("a:fight"));
        }

        [Fact]
        public void AStageThatRunsOutOfTimeTakesOnExpire()
        {
            Load(Chain("a:late", string.Empty,
                "<Stage id=\"go\" days=\"5\"><Objective type=\"travel_to\" settlement=\"town:town_S5\"/><OnSuccess next=\"done\"/>"
                + "<OnExpire><Effect type=\"set_flag\" flag=\"a:late\"/></OnExpire></Stage>" + Ending));
            Start("a:late");
            _kit.Clock.Now += 5;
            _chains.Tick();
            Assert.Equal(ChainService.Expired, _chains.EndedWith("a:late"));
            Assert.True(_flags.Has("a:late", _kit.Clock.Now));
        }

        [Fact]
        public void AnEndingStagesOnStartRunsBeforeTheChainEnds()
        {
            Load(Chain("a:reward", string.Empty, "<Stage id=\"wait\"><Objective type=\"wait\" days=\"1\"/><OnSuccess next=\"done\"/></Stage>"
                + "<Stage id=\"done\" text=\"{=c_done}It is over.\"><OnStart><Effect type=\"set_flag\" flag=\"a:rewarded\"/></OnStart></Stage>"));
            Start("a:reward");
            _kit.Clock.Now += 1;
            _chains.Tick();
            Assert.True(_flags.Has("a:rewarded", _kit.Clock.Now));
            Assert.Equal("done", _chains.EndedWith("a:reward"));
        }

        // ----- Scripts -----

        [Fact]
        public void StartChainAndChainActiveWorkFromScripts()
        {
            Load(Chain("a:story", string.Empty, "<Stage id=\"wait\"><Objective type=\"wait\" days=\"5\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            var context = NewContext("test:script");
            Assert.False(_kit.Check("<Condition type=\"chain_active\" chain=\"a:story\"/>", context).Passed);
            var effect = _kit.Effect("<Effect type=\"start_chain\" chain=\"a:story\"/>")!;
            Assert.True(effect.Apply(context).Applied);
            Assert.True(_kit.Check("<Condition type=\"chain_active\" chain=\"a:story\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"chain_ended\" chain=\"a:story\"/>", context).Passed);
        }

        [Fact]
        public void ChainEndedCanAskForAResult()
        {
            Load(Chain("a:story", string.Empty, "<Stage id=\"wait\"><Objective type=\"wait\" days=\"1\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            Start("a:story");
            _kit.Clock.Now += 1;
            _chains.Tick();
            var context = NewContext("test:script");
            Assert.True(_kit.Check("<Condition type=\"chain_ended\" chain=\"a:story\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"chain_ended\" chain=\"a:story\" result=\"done\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"chain_ended\" chain=\"a:story\" result=\"failed\"/>", context).Passed);
        }

        [Fact]
        public void ABadChainIdIsAnError()
        {
            _kit.Effect("<Effect type=\"start_chain\" chain=\"Not An Id\"/>");
            Assert.Contains(_kit.Issues, i => !i.IsWarning && i.Message.Contains("chain"));
        }

        [Fact]
        public void ATravelObjectiveThatNamesASettlementScopeAsASettlementIsAnError()
        {
            var set = _pack.Load(("Chains", Chain("a:road", string.Empty,
                "<SaveScope name=\"home\" settlement=\"town:town_S1\"/>"
                + "<Stage id=\"go\"><Objective type=\"travel_to\" settlement=\"home\"/><OnSuccess next=\"done\"/></Stage>" + Ending)));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("Use scope=\"home\""));
        }

        // ----- Console and clean-up -----

        [Fact]
        public void StopEndsTheChainAndDropsItsQueuedEvents()
        {
            Load(Chain("a:line", string.Empty, "<Stage id=\"one\"><Objective type=\"event\" event=\"a:first\" days=\"3\"/><OnSuccess next=\"done\"/></Stage>" + Ending),
                Event("a:first"));
            Start("a:line");
            Assert.Single(_eventState.Queue);
            Assert.True(_chains.Stop("a:line", out _));
            Assert.Empty(_eventState.Queue);
            Assert.Equal(ChainService.Stopped, _chains.EndedWith("a:line"));
        }

        [Fact]
        public void GoToMovesARunningChain()
        {
            Load(Chain("a:line", string.Empty, "<Stage id=\"one\"><Objective type=\"wait\" days=\"9\"/><OnSuccess next=\"two\"/></Stage>"
                + "<Stage id=\"two\"><Objective type=\"wait\" days=\"9\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            Start("a:line");
            Assert.False(_chains.GoTo("a:line", "nowhere", out _));
            Assert.True(_chains.GoTo("a:line", "two", out _));
            Assert.Equal("two", _state.Run("a:line")!.StageId);
            Assert.True(_chains.GoTo("a:line", "done", out _));
            Assert.Equal("done", _chains.EndedWith("a:line"));
        }

        [Fact]
        public void EndBrokenEndsARunWhoseChainIsGone()
        {
            Load(Chain("a:here", string.Empty, "<Stage id=\"wait\"><Objective type=\"wait\" days=\"9\"/><OnSuccess next=\"done\"/></Stage>" + Ending));
            _state.Add(new ChainRun("a:gone", "wait", 1, 1));
            Start("a:here");
            Assert.Equal(1, _chains.EndBroken());
            Assert.Equal(ChainService.Failed, _chains.EndedWith("a:gone"));
            Assert.True(_chains.IsRunning("a:here"));
        }

        [Fact]
        public void TheJournalShowsTheStageObjectivesAndDaysLeft()
        {
            Load(Chain("a:late", string.Empty,
                "<Stage id=\"go\" days=\"5\" text=\"{=c_go}Go.\"><Objective type=\"wait\" days=\"9\" text=\"{=c_w}Wait\"/><OnSuccess next=\"done\"/><OnExpire next=\"done\"/></Stage>" + Ending));
            Start("a:late");
            _kit.Clock.Now += 2;
            var entry = Assert.Single(_chains.Journal());
            Assert.Equal("go", entry.Stage.Id);
            Assert.Equal(3, entry.DaysLeft);
            Assert.False(Assert.Single(entry.Objectives).Done);
        }

        // ----- Saving -----

        [Fact]
        public void ChainStateSurvivesSaveAndLoad()
        {
            var run = new ChainRun("a:story", "meet", 10, 12.5);
            run.Heroes["friend"] = "knight";
            run.Settlements["home"] = "town_S5";
            run.Done.Add(1);
            run.Fired.Add(0);
            run.Parties[2] = "loa_party_7";
            _state.Add(run);
            var ended = new ChainRun("a:old", "x", 1, 1);
            _state.Add(ended);
            _state.End(ended, 5, "paid");

            var loaded = new ChainState();
            Assert.Equal(0, loaded.Load(_state.Save()));
            var back = loaded.Run("a:story")!;
            Assert.Equal("meet", back.StageId);
            Assert.Equal(10, back.StartedDay);
            Assert.Equal(12.5, back.StageDay);
            Assert.Equal("knight", back.Heroes["friend"]);
            Assert.Equal("town_S5", back.Settlements["home"]);
            Assert.Equal(new[] { 1 }, back.Done);
            Assert.Equal(new[] { 0 }, back.Fired);
            Assert.Equal("loa_party_7", back.Parties[2]);
            Assert.Equal("paid", loaded.LastEnd("a:old")!.Result);
        }

        [Fact]
        public void ChainStateSkipsBadLinesAndLoadsNothingFromAnOldSave()
        {
            var loaded = new ChainState();
            Assert.Equal(0, loaded.Load(null));
            Assert.Equal(3, loaded.Load(new List<string> { "run|a:x|s|zz|1||||||", "end|a:x|notaday|done", "rubbish" }));
            Assert.Empty(loaded.Runs);
            Assert.Empty(loaded.Ended);
        }
    }
}
