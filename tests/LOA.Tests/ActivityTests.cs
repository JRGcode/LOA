using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.State;
using LOA.Systems.Activities;
using LOA.Systems.Artifacts;
using LOA.Systems.Events;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The map and camp as activities see them.</summary>
    internal sealed class FakeActivityWorld : IActivityWorld
    {
        public MapPoint? PlayerPosition { get; set; } = new MapPoint(0, 0);

        public string? Busy { get; set; }

        public List<ActivityGround> GroundList { get; } = new List<ActivityGround>();

        public int Holds { get; private set; }

        public MapPoint? SentTo { get; private set; }

        public bool IsPlayerWounded { get; set; }

        public HashSet<string> Attachments { get; } = new HashSet<string>(StringComparer.Ordinal);

        public Dictionary<string, string> Officers { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool CanSetOut(out string reason)
        {
            reason = Busy ?? string.Empty;
            return Busy == null;
        }

        public IReadOnlyList<ActivityGround> FindGrounds(float travelDays, IReadOnlyCollection<string> venues) =>
            GroundList.Where(g => g.Days <= travelDays && g.Fits(venues)).ToList();

        public void HoldParty() => Holds++;

        public bool SendPartyTo(MapPoint point)
        {
            SentTo = point;
            return true;
        }

        public string? SentToSettlement { get; private set; }

        public bool SendPartyToSettlement(string settlementId)
        {
            SentToSettlement = settlementId;
            return true;
        }

        public bool HasAttachment(string attachmentId) => Attachments.Contains(attachmentId);

        public string? OfficerOf(string postId) => Officers.TryGetValue(postId, out var hero) ? hero : null;
    }

    /// <summary>Records what activities put up. Every offer succeeds unless the event is in Refuse.</summary>
    internal sealed class FakeActivityEvents : IActivityEvents
    {
        private readonly ContentSet _content;

        public FakeActivityEvents(ContentSet content)
        {
            _content = content;
        }

        public List<(string EventId, string Ground, bool Force, IReadOnlyDictionary<string, string> Variables)> Offers { get; } =
            new List<(string, string, bool, IReadOnlyDictionary<string, string>)>();

        public HashSet<string> Refuse { get; } = new HashSet<string>(StringComparer.Ordinal);

        public HashSet<string> Waiting { get; } = new HashSet<string>(StringComparer.Ordinal);

        public bool IsBusy { get; set; }

        /// <summary>The activity window: events are only put up while it is open.</summary>
        public bool IsWindowOpen { get; set; } = true;

        public IEnumerable<EventTemplate> Dilemmas(string category) =>
            _content.Events.Entries.Select(e => e.Value).Where(e => e.Category == category && e.Trigger == "activity");

        public bool IsWaiting(string eventId) => Waiting.Contains(eventId);

        public bool Offer(string eventId, string groundId, bool force, IReadOnlyDictionary<string, string> variables, Func<bool> stillAvailable,
            Action<IReadOnlyList<ActivityResult>> afterResolve, out string reason)
        {
            if (!IsWindowOpen)
            {
                reason = "the activity window is not open";
                return false;
            }

            if (Refuse.Contains(eventId))
            {
                reason = "refused";
                return false;
            }

            Offers.Add((eventId, groundId, force, variables));
            Waiting.Add(eventId);
            reason = string.Empty;
            return true;
        }
    }

    public class ActivityTests
    {
        private const string Hunt = "loa:hunt";
        private static readonly Lazy<ContentSet> Shipped = new Lazy<ContentSet>(LoadShipped);

        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeActivityWorld _world = new FakeActivityWorld();
        private readonly FakeHeroWorld _heroes = new FakeHeroWorld();
        private readonly ActivityState _state = new ActivityState();
        private readonly HashSet<string> _off = new HashSet<string>(StringComparer.Ordinal);
        private readonly FakeActivityEvents _events;
        private readonly ActivityService _service;

        public ActivityTests()
        {
            _events = new FakeActivityEvents(Shipped.Value);
            _service = new ActivityService(_state, Shipped.Value, _world, _events, _kit.World, _heroes, _kit.Modifiers, new SeededRandom(5),
                _kit.Clock, id => !_off.Contains(id), 5, null);
            _kit.World.Gold["main_hero"] = 1000;
        }

        private ActivityTemplate HuntTemplate => _service.Find(Hunt)!;

        private static ActivityGround Ground(string culture = "vlandia", string terrain = "forest", float days = 1f) =>
            new ActivityGround("village_v1", "Ferton", culture, new MapPoint(10, 10), terrain, days);

        [Fact]
        public void TheShippedHuntMatchesTheDesign()
        {
            var hunt = HuntTemplate;
            Assert.Equal(new[] { "setting_out", "tracking", "approach", "kill" }, hunt.Phases.Select(p => p.Id));
            Assert.Equal(new[] { 1, 2, 1, 1 }, hunt.DilemmaCounts(5));
            Assert.Equal(new[] { 1, 5, 1, 1 }, hunt.DilemmaCounts(8));
            Assert.Equal(new[] { "low", "medium", "high" }, hunt.Risks.Select(r => r.Id));
            Assert.Equal(300, hunt.Cost);
            Assert.Equal(30, hunt.CooldownDays);
            Assert.NotNull(Shipped.Value.Events.Find(hunt.StartEvent));

            // Every outcome's event exists, and every risk has an outcome it always reaches.
            Assert.All(hunt.Outcomes, o => Assert.NotNull(Shipped.Value.Events.Find(o.EventId)));
            Assert.All(hunt.Risks, r => Assert.Contains(hunt.Outcomes, o => o.Margin == null && (o.Risks.Count == 0 || o.Risks.Contains(r.Id))));

            // Every quarry's trophy comes in the rarities give_activity_trophy gives.
            var quarry = Shipped.Value.Pursuits.Entries.Select(e => e.Value).Where(q => q.Activity == Hunt).ToList();
            Assert.Equal(12, quarry.Count);
            foreach (var q in quarry)
            {
                Assert.Contains(hunt.Risks, r => r.Id == q.Risk);
                foreach (var rarity in new[] { "common", "masterwork", "famed" })
                {
                    Assert.True(Shipped.Value.Artifacts.Find(q.Trophy + "_" + rarity) != null, q.Id + " has no " + rarity + " trophy");
                }
            }
        }

        [Fact]
        public void EveryHuntPhaseHasEnoughDilemmasForTheLongestOuting()
        {
            var phaseOf = HuntDilemmaPhases();
            var counts = HuntTemplate.DilemmaCounts(ActivityService.MaxDilemmas);
            for (var i = 0; i < HuntTemplate.Phases.Count; i++)
            {
                var phase = HuntTemplate.Phases[i].Id;
                var have = phaseOf.Count(p => p.Value == phase);
                Assert.True(have >= counts[i], $"phase {phase} needs {counts[i]} dilemmas and has {have}");
            }

            // Every dilemma is in a phase.
            Assert.Equal(_events.Dilemmas("loa:hunt").Select(e => e.Id).OrderBy(x => x), phaseOf.Keys.OrderBy(x => x));
        }

        [Fact]
        public void EveryHuntEventHasAnOptionOpenToEveryone()
        {
            var file = Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA", "events", "hunt.xml");
            Assert.All(XDocument.Load(file).Root!.Elements("Event"), e =>
                Assert.True(e.Elements("Option").Any(o => !o.Elements("ValidIf").Any()), (string)e.Attribute("id")! + " can leave a player stuck"));
        }

        [Fact]
        public void StateSavesAndLoadsARunMidway()
        {
            _state.MarkPlanned(Hunt, 42.5);
            var run = _service.PlaceSite(Hunt, Ground("culture:aserai", "Desert"));
            run.PursuitOptions.AddRange(new[] { "loa:hunt_gazelle", "loa:hunt_viper" });
            run.Pursuit = "loa:hunt_viper";
            run.Risk = "medium";
            run.Stage = ActivityStage.Dilemmas;
            run.Phase = 1;
            run.PhaseDone = 1;
            run.PhaseCounts.AddRange(new[] { 1, 2, 1, 1 });
            run.Drawn.AddRange(new[] { "loa:hunt_rain", "loa:hunt_shrine" });
            run.Progress = -7;
            run.NextDue = 101.25;
            run.AwaitingEvent = "loa:hunt_shrine";

            var lines = _state.Save();
            var loaded = new ActivityState();
            Assert.Equal(0, loaded.Load(lines));

            Assert.Equal(lines, loaded.Save());
            var back = loaded.Run!;
            Assert.Equal("aserai", back.Culture);
            Assert.Equal("desert", back.Terrain);
            Assert.Equal(ActivityStage.Dilemmas, back.Stage);
            Assert.Equal(new[] { 1, 2, 1, 1 }, back.PhaseCounts);
            Assert.Equal(-7, back.Progress);
            Assert.Equal(42.5, loaded.LastPlanned(Hunt));
            Assert.Equal(2, new ActivityState().Load(new[] { "run|broken", "cooldown|loa:hunt|soon" }));
        }

        [Fact]
        public void ResultsSurviveASaveWithTheirSeparatorsAndAnOldSaveStillLoads()
        {
            var run = _service.PlaceSite(Hunt, Ground());
            run.Stage = ActivityStage.Concluded;
            run.Outcome = "common";
            run.Results.Add(new ActivityResult("Gained 5 renown; the men cheer | loudly", true));
            run.Results.Add(new ActivityResult("Lost a horse\nand a back\\slash\nline two", false));

            var lines = _state.Save();
            var loaded = new ActivityState();
            Assert.Equal(0, loaded.Load(lines));
            var back = loaded.Run!;
            Assert.Equal(ActivityStage.Concluded, back.Stage);
            Assert.Equal(run.Results.Select(r => (r.Text, r.IsGood)), back.Results.Select(r => (r.Text, r.IsGood)));
            Assert.Equal(lines, loaded.Save());

            // A save from before the activity window has 22 fields and no results.
            var old = lines.Single(l => l.StartsWith("run|", StringComparison.Ordinal));
            old = old.Substring(0, old.LastIndexOf('|'));
            var older = new ActivityState();
            Assert.Equal(0, older.Load(new[] { old }));
            Assert.Empty(older.Run!.Results);
            Assert.Equal("common", older.Run.Outcome);
        }

        [Fact]
        public void CallingOffEndsTheRunUntilItConcludes()
        {
            Assert.False(_service.Abandon());
            Assert.False(_service.Finish());
            _service.PlaceSite(Hunt, Ground());
            _world.PlayerPosition = new MapPoint(10, 10);
            _service.ArriveAtSite();
            Assert.False(_service.Finish());
            Assert.True(_service.Abandon());
            Assert.Null(_service.Run);
        }

        [Fact]
        public void EventsWaitForTheActivityWindow()
        {
            _events.IsWindowOpen = false;
            _service.PlaceSite(Hunt, Ground());
            _world.PlayerPosition = new MapPoint(10, 10);
            Assert.True(_service.ArriveAtSite());
            Assert.Empty(_events.Offers);
            _service.Tick();
            Assert.Empty(_events.Offers);
            Assert.Equal("loa:hunt_quarry", _service.Run!.AwaitingEvent);

            // Opened: the awaited event goes up, and again if it was dropped.
            _events.IsWindowOpen = true;
            _service.Tick();
            Assert.Equal("loa:hunt_quarry", _events.Offers.Last().EventId);
            _events.Waiting.Clear();
            _service.Tick();
            Assert.Equal(2, _events.Offers.Count);
        }

        [Fact]
        public void EveryHuntPhaseHasANameForTheWindow()
        {
            Assert.All(HuntTemplate.Phases, p => Assert.StartsWith("{=loa_hunt_phase_", p.Name));
        }

        [Fact]
        public void HuntTextsCapitalizeThePursuitAndLeaveTheRollToTheFoot()
        {
            var hunt = Shipped.Value.Events.Entries.Select(e => e.Value).Where(e => e.Id.StartsWith("loa:hunt", StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(hunt);
            var lowerStart = new System.Text.RegularExpressions.Regex(@"^\{=[^}]*\}\{PURSUIT[A-Z_]*\}");
            Assert.All(hunt, e =>
            {
                Assert.False(lowerStart.IsMatch(e.Text), $"{e.Id} starts with the quarry's lower-case name; write {{.^}}{{PURSUIT}}");
                Assert.DoesNotContain("{ROLL}", e.Text);
            });
        }

        [Fact]
        public void ChanceAddsSkillsTraitsBonusesCampAndWounds()
        {
            _kit.World.Skills["Bow"] = 80;          // 80 / 15 = 5
            _kit.World.Skills["Scouting"] = 100;    // 100 / 20 = 5
            _kit.World.Skills["Riding"] = 300;      // 300 / 25 = 12, capped at 8, only on open ground
            _heroes.SetTrait("main_hero", "valor", 2);       // 6, only against dangerous quarry
            _heroes.SetTrait("main_hero", "calculating", -1); // -3
            _kit.Modifiers.Add(new Modifier(StatKeys.HuntChance, 3, ModifierKind.Flat, "artifact_1", "Famed antlers"));
            _kit.Modifiers.Add(new Modifier(StatKeys.HuntingCheck, 0.02f, ModifierKind.Percent, "perk", "A keen eye"));
            _world.Attachments.Add("loa:kennels");
            _world.Officers["loa:huntsman"] = "huntsman_1";
            _kit.World.Skills["huntsman_1:Scouting"] = 90; // 90 / 30 = 3

            var low = _service.ChanceFor(HuntTemplate, "low", "forest", 0);
            Assert.Equal(55 + 5 + 5 - 3 + 3 + 2 + 5 + 3, low.Total);
            Assert.Contains(low.Lines, l => l.Text == "Famed antlers" && l.Value == 3);
            Assert.Contains(low.Lines, l => l.Text == "A keen eye" && l.Value == 2);
            Assert.DoesNotContain(low.Lines, l => l.Text.Contains("loa_hunt_chance_valor"));
            Assert.DoesNotContain(low.Lines, l => l.Text.Contains("loa_hunt_chance_riding"));

            var high = _service.ChanceFor(HuntTemplate, "high", "steppe", 4);
            Assert.Contains(high.Lines, l => l.Text.Contains("loa_hunt_chance_valor") && l.Value == 6);
            Assert.Contains(high.Lines, l => l.Text.Contains("loa_hunt_chance_riding") && l.Value == 8);
            Assert.Contains(high.Lines, l => l.Text.Contains("loa_activity_chance_choices") && l.Value == 4);
            Assert.Equal(25 + 5 + 5 + 8 + 6 - 3 + 3 + 2 + 5 + 3 + 4, high.Total);

            _world.IsPlayerWounded = true;
            Assert.Equal(high.Total - 10, _service.ChanceFor(HuntTemplate, "high", "steppe", 4).Total);
        }

        [Fact]
        public void ChanceIsHeldBetweenTheActivitysLimits()
        {
            var top = _service.ChanceFor(HuntTemplate, "low", "forest", 90);
            Assert.Equal(HuntTemplate.MaxChance, top.Total);
            Assert.Contains(top.Lines, l => l.Text.Contains("loa_activity_chance_limit") && l.Value < 0);
            Assert.Equal(top.Total, top.Lines.Sum(l => l.Value));

            var bottom = _service.ChanceFor(HuntTemplate, "high", "forest", -90);
            Assert.Equal(HuntTemplate.MinChance, bottom.Total);
            Assert.Equal(bottom.Total, bottom.Lines.Sum(l => l.Value));
        }

        [Theory]
        [InlineData("low", 60, "famed")]
        [InlineData("high", 40, "famed")]
        [InlineData("low", 39, "masterwork")]
        [InlineData("medium", 15, "masterwork")]
        [InlineData("low", 1, "common")]
        [InlineData("low", 0, "near_miss")]
        [InlineData("high", -19, "near_miss")]
        [InlineData("medium", -20, "failure")]
        [InlineData("low", -45, "failure")]
        [InlineData("medium", -46, "mauled")]
        [InlineData("high", -99, "mauled")]
        [InlineData("low", -46, "lost")]
        public void OutcomeIsTheFirstWhoseMarginTheRollReached(string risk, int margin, string expected)
        {
            Assert.Equal(expected, ActivityService.PickOutcome(HuntTemplate, risk, margin)!.Id);
        }

        [Fact]
        public void PursuitFitsTheGroundsCultureAndTerrain()
        {
            var aserai = _service.PickPursuits(HuntTemplate, "aserai", "desert");
            Assert.Equal(new[] { "loa:hunt_gazelle", "loa:hunt_viper", "loa:hunt_lion" }, aserai.Select(q => q.Id));

            // Vlandian woods: the elk and the wolf belong to other lands, so the deer and the boar come up.
            for (var i = 0; i < 20; i++)
            {
                var vlandia = _service.PickPursuits(HuntTemplate, "vlandia", "forest").Select(q => q.Id).ToList();
                Assert.Equal("loa:hunt_red_deer", vlandia[0]);
                Assert.Equal("loa:hunt_boar", vlandia[1]);
                Assert.Contains(vlandia[2], new[] { "loa:hunt_bear", "loa:hunt_aurochs" });
            }

            // No quarry of the culture fits the terrain: culture alone decides, then terrain alone, then anything.
            var khuzaitDesert = _service.PickPursuits(HuntTemplate, "khuzait", "desert").Select(q => q.Id).ToList();
            Assert.Equal(3, khuzaitDesert.Count);
            Assert.Contains(khuzaitDesert[0], new[] { "loa:hunt_red_deer", "loa:hunt_saiga" });
            var nowhere = _service.PickPursuits(HuntTemplate, "nowhere", "water");
            Assert.Equal(new[] { "low", "medium", "high" }, nowhere.Select(q => q.Risk));
        }

        [Fact]
        public void PlanningPaysStartsTheCooldownAndSendsTheParty()
        {
            Assert.True(_service.CanPlan(Hunt, out _));
            Assert.True(_service.Plan(Hunt, Ground(), out _));
            Assert.Equal(700, _kit.World.GetGold("main_hero"));
            Assert.Equal(new MapPoint(10, 10).X, _world.SentTo!.Value.X);
            Assert.Equal(30, _service.CooldownLeft(Hunt), 3);

            Assert.False(_service.CanPlan(Hunt, out var busy));
            Assert.Contains("loa_activity_busy", busy.Template);
            _service.End("test");
            Assert.False(_service.CanPlan(Hunt, out var cooldown));
            Assert.Contains("loa_activity_cooldown", cooldown.Template);

            _state.ForgetCooldown(Hunt);
            _kit.World.Gold["main_hero"] = 299;
            Assert.False(_service.CanPlan(Hunt, out var poor));
            Assert.Contains("loa_activity_gold", poor.Template);

            _kit.World.Gold["main_hero"] = 1000;
            _world.Busy = "in a siege";
            Assert.False(_service.CanPlan(Hunt, out _));
            _world.Busy = null;
            _off.Add(Hunt);
            Assert.False(_service.CanPlan(Hunt, out var off));
            Assert.Contains("loa_activity_off", off.Template);
        }

        [Fact]
        public void AHuntRunsFromArrivalThroughFiveDilemmasToItsOutcome()
        {
            _service.PlaceSite(Hunt, Ground());
            _world.PlayerPosition = new MapPoint(30, 30);
            _service.Tick();
            Assert.Equal(ActivityStage.Travelling, _service.Run!.Stage);

            // The party rides into the site on the map.
            _world.PlayerPosition = new MapPoint(10.5f, 10);
            Assert.True(_service.ArriveAtSite());
            Assert.False(_service.ArriveAtSite());
            var run = _service.Run!;
            Assert.Equal(1, _world.Holds);
            Assert.Equal(ActivityStage.ChoosingPursuit, run.Stage);
            Assert.Equal(3, run.PursuitOptions.Count);
            var start = _events.Offers.Last();
            Assert.Equal("loa:hunt_quarry", start.EventId);
            Assert.Equal("village_v1", start.Ground);
            Assert.True(start.Force);
            Assert.Equal("{=loa_hunt_quarry_boar}a wild boar", start.Variables["PURSUIT_MEDIUM"]);
            Assert.True(start.Variables.ContainsKey("CHANCE_HIGH"));

            // The player picks the medium quarry; the start event then closes.
            Assert.True(_service.ChoosePursuit("medium"));
            _service.Resolved("loa:hunt_quarry");
            Assert.Equal(ActivityStage.Dilemmas, run.Stage);
            Assert.Equal("loa:hunt_boar", run.Pursuit);
            Assert.Equal(0, run.PhaseDone);

            for (var i = 0; i < 5; i++)
            {
                _kit.Clock.Now = run.NextDue + 0.01;
                _service.Tick();
                Assert.Equal(i + 1, run.Drawn.Count);
                Assert.Equal(run.Drawn.Last(), run.AwaitingEvent);
                Assert.False(_events.Offers.Last().Force);
                _service.AddProgress(2);
                _service.Resolved(run.AwaitingEvent);
            }

            Assert.Equal(run.Drawn.Count, run.Drawn.Distinct().Count());
            Assert.Equal(4, run.Phase);

            _kit.Clock.Now = run.NextDue + 0.01;
            _service.Tick();
            Assert.Equal(ActivityStage.Outcome, run.Stage);
            Assert.Equal(_service.ChanceFor(HuntTemplate, "medium", "forest", 10).Total, run.FinalChance);
            var outcome = ActivityService.PickOutcome(HuntTemplate, "medium", run.FinalChance - run.FinalRoll)!;
            Assert.Equal(outcome.Id, run.Outcome);
            Assert.Equal(outcome.EventId, _events.Offers.Last().EventId);

            // The outcome leaves the run on the conclusion page, with what it brought, until the player returns.
            _service.Resolved(outcome.EventId, new[] { new ActivityResult("Gained 10 renown", true), new ActivityResult(" ", false) });
            Assert.Equal(ActivityStage.Concluded, run.Stage);
            Assert.Equal("Gained 10 renown", Assert.Single(run.Results).Text);
            Assert.Equal(run.FinalChance, _service.ShownChance());
            Assert.False(_service.Abandon());
            Assert.True(_service.Finish());
            Assert.Null(_service.Run);
        }

        [Fact]
        public void APhaseWithNoDilemmaThatFitsIsSkipped()
        {
            _service.PlaceSite(Hunt, Ground());
            _world.PlayerPosition = new MapPoint(10, 10);
            _service.StartWith(_service.FindPursuit("loa:hunt_red_deer")!);
            foreach (var dilemma in _events.Dilemmas("loa:hunt"))
            {
                _events.Refuse.Add(dilemma.Id);
            }

            _kit.Clock.Now = _service.Run!.NextDue + 0.01;
            _service.Tick();
            Assert.Equal(ActivityStage.Outcome, _service.Run!.Stage);
        }

        [Fact]
        public void TheRunEndsIfThePartyNeverArrivesOrRidesAway()
        {
            _service.PlaceSite(Hunt, Ground());
            _world.PlayerPosition = new MapPoint(50, 50);
            _kit.Clock.Now += HuntTemplate.SiteDays + 0.1;
            _service.Tick();
            Assert.Null(_service.Run);

            _service.PlaceSite(Hunt, Ground());
            _world.PlayerPosition = new MapPoint(10, 10);
            _service.ArriveAtSite();
            Assert.Equal(ActivityStage.ChoosingPursuit, _service.Run!.Stage);
            _world.PlayerPosition = new MapPoint(10 + ActivityService.LeaveRadius + 1, 10);
            _service.Tick();
            Assert.Null(_service.Run);

            // Switched off mid-run: called off.
            _service.PlaceSite(Hunt, Ground());
            _off.Add(Hunt);
            _service.Tick();
            Assert.Null(_service.Run);
        }

        [Fact]
        public void ClosingTheStartEventWithoutAPursuitEndsTheRun()
        {
            _service.PlaceSite(Hunt, Ground());
            _world.PlayerPosition = new MapPoint(10, 10);
            _service.ArriveAtSite();
            _service.Resolved("loa:hunt_quarry");
            Assert.Null(_service.Run);
        }

        [Fact]
        public void ConditionsReadTheRunUnderWay()
        {
            var context = Context();
            Assert.True(_kit.Check("<Condition type=\"activity_enabled\" value=\"loa:hunt\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"activity_available\" value=\"loa:hunt\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"activity_active\"/>", context).Passed);

            _service.PlaceSite(Hunt, Ground(terrain: "Forest"));
            _service.StartWith(_service.FindPursuit("loa:hunt_bear")!);
            _service.AddProgress(6);
            Assert.True(_kit.Check("<Condition type=\"activity_active\" value=\"loa:hunt\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"activity_available\" value=\"loa:hunt\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"activity_risk_is\" value=\"medium high\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"activity_risk_is\" value=\"low\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"activity_pursuit_is\" value=\"loa:hunt_bear\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"activity_phase_is\" value=\"setting_out\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"activity_phase_is\" value=\"kill\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"activity_terrain_is\" value=\"plain FOREST\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"activity_progress_at_least\" value=\"6\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"activity_progress_at_least\" value=\"7\"/>", context).Passed);

            // Switched off, or no map to plan on: the camp decision hides.
            _off.Add(Hunt);
            Assert.False(_kit.Check("<Condition type=\"activity_enabled\" value=\"loa:hunt\"/>", context).Passed);
            _off.Clear();
            context.OpenActivityPlanning = null;
            Assert.False(_kit.Check("<Condition type=\"activity_enabled\" value=\"loa:hunt\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"activity_enabled\" value=\"loa:hunt\"/>", _kit.Context()).Passed);
            Assert.Empty(_kit.Issues);
        }

        [Fact]
        public void EffectsStartChooseMoveRewardAndEndTheRun()
        {
            var opened = new List<string>();
            var context = Context(opened);
            var artifacts = new ArtifactService(new ArtifactState(), Shipped.Value.ArtifactTypes, Shipped.Value.Artifacts, Shipped.Value.ArtifactNames,
                _kit.World, null, _kit.Modifiers, null, new SeededRandom(3), _kit.Clock, null, true);
            var prestige = new PrestigeStore();
            context.Artifacts = artifacts;
            context.Prestige = prestige;

            Assert.True(Apply("<Effect type=\"start_activity\" value=\"loa:hunt\"/>", context).Applied);
            Assert.Equal(new[] { Hunt }, opened);
            Assert.False(Apply("<Effect type=\"choose_activity_pursuit\" value=\"low\"/>", context).Applied);

            _service.PlaceSite(Hunt, Ground("aserai", "desert"));
            _world.PlayerPosition = new MapPoint(10, 10);
            _service.ArriveAtSite();
            Assert.True(Apply("<Effect type=\"choose_activity_pursuit\" value=\"high\"/>", context).Applied);
            Assert.Equal("loa:hunt_lion", _service.Run!.Pursuit);
            Assert.True(Apply("<Effect type=\"add_activity_progress\" value=\"-4\"/>", context).Applied);
            Assert.Equal(-4, _service.Run.Progress);

            Assert.True(Apply("<Effect type=\"give_activity_trophy\" value=\"famed\"/>", context).Applied);
            var trophy = Assert.Single(artifacts.Owned);
            Assert.Equal("loa:trophy_great_cat", trophy.TypeId);
            Assert.Equal(ArtifactRarity.Famed, trophy.Rarity);

            Assert.True(Apply("<Effect type=\"add_activity_rewards\" share=\"2\"/>", context).Applied);
            Assert.Equal(30f, prestige.Amount, 3);

            Assert.True(Apply("<Effect type=\"end_activity\"/>", context).Applied);
            Assert.Null(_service.Run);
            Assert.False(Apply("<Effect type=\"add_activity_progress\" value=\"3\"/>", context).Applied);
            Assert.False(Apply("<Effect type=\"give_activity_trophy\" value=\"common\"/>", context).Applied);
            Assert.Empty(_kit.Issues);
        }

        [Fact]
        public void BadArgumentsAreReported()
        {
            Assert.Null(_kit.Effect("<Effect type=\"give_activity_trophy\" value=\"legendary\"/>"));
            Assert.Null(_kit.Effect("<Effect type=\"add_activity_progress\" value=\"0\"/>"));
            Assert.Null(_kit.Effect("<Effect type=\"add_activity_rewards\" share=\"20\"/>"));
            Assert.Equal(3, _kit.Issues.Count);
        }

        [Fact]
        public void TrophiesAreNeverRandomFinds()
        {
            var artifacts = new ArtifactService(new ArtifactState(), Shipped.Value.ArtifactTypes, Shipped.Value.Artifacts, Shipped.Value.ArtifactNames,
                _kit.World, null, _kit.Modifiers, null, new SeededRandom(9), _kit.Clock, null, true);
            for (var i = 0; i < 200; i++)
            {
                var found = artifacts.GrantRandom(0.1f, 0.2f, "test");
                Assert.True(found.Ok, found.Failure.ToString());
                Assert.False(found.Artifact!.TypeId.StartsWith("loa:trophy_", StringComparison.Ordinal) && found.Artifact.TypeId != "loa:trophy_rack",
                    found.Artifact.TypeId);
            }
        }

        private const string Expedition = "loa:expedition";

        [Fact]
        public void TheShippedExpeditionMatchesItsDesign()
        {
            var expedition = _service.Find(Expedition)!;
            Assert.Equal(new[] { ActivityVenues.Village }, expedition.Venues);
            Assert.Equal(ActivityResultMode.Roll, expedition.Result);
            Assert.NotNull(Shipped.Value.Events.Find(expedition.StartEvent));
            Assert.All(expedition.Outcomes, o => Assert.NotNull(Shipped.Value.Events.Find(o.EventId)));
            Assert.NotNull(Shipped.Value.Decisions.Find("loa:plan_expedition"));

            // Every risk has a site that fits any land, so the start event always offers all three.
            var sites = Shipped.Value.Pursuits.Entries.Select(e => e.Value).Where(s => s.Activity == Expedition).ToList();
            Assert.All(expedition.Risks, r => Assert.Contains(sites, s => s.Risk == r.Id && s.Cultures.Count == 0));
            foreach (var site in sites)
            {
                Assert.NotEmpty(site.Skills);
                foreach (var rarity in new[] { "common", "masterwork", "famed", "illustrious" })
                {
                    Assert.True(Shipped.Value.Artifacts.Find(site.Trophy + "_" + rarity) != null, site.Id + " has no " + rarity + " find");
                }
            }

            // The expedition's own finds come only from digging.
            var finds = Shipped.Value.ArtifactTypes.Entries.Where(e => e.Id.StartsWith("loa:find_", StringComparison.Ordinal)).ToList();
            Assert.Equal(5, finds.Count);
            Assert.All(finds, f => Assert.False(f.Value.RandomFinds, f.Id + " is a random find"));
        }

        [Fact]
        public void EveryExpeditionPhaseHasEnoughDilemmasOnAnyGround()
        {
            // Dilemmas that need a terrain, a risk or someone in particular may not show, so the rest must be enough.
            var file = Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA", "events", "expedition.xml");
            var events = XDocument.Load(file).Root!.Elements("Event").ToList();
            var dilemmas = events.Where(e => (string?)e.Attribute("trigger") == "activity").ToList();
            var expedition = _service.Find(Expedition)!;
            var counts = expedition.DilemmaCounts(ActivityService.MaxDilemmas);
            string? PhaseOf(XElement e) => e.Descendants("Condition").FirstOrDefault(c => (string?)c.Attribute("type") == "activity_phase_is")?.Attribute("value")?.Value;
            bool Always(XElement e) => !e.Elements("Scope").Any() && !e.Descendants("Condition").Any(c =>
                (string?)c.Attribute("type") == "activity_terrain_is" || (string?)c.Attribute("type") == "activity_risk_is");
            for (var i = 0; i < expedition.Phases.Count; i++)
            {
                var phase = expedition.Phases[i].Id;
                var always = dilemmas.Count(e => PhaseOf(e) == phase && Always(e));
                Assert.True(always >= counts[i], $"phase {phase} needs {counts[i]} dilemmas and always has {always}");
            }

            Assert.All(dilemmas, e => Assert.Contains(PhaseOf(e), expedition.Phases.Select(p => p.Id)));
            Assert.Equal(_events.Dilemmas(Expedition).Select(e => e.Id).OrderBy(x => x), dilemmas.Select(e => (string)e.Attribute("id")!).OrderBy(x => x));
            Assert.All(events, e =>
                Assert.True(e.Elements("Option").Any(o => !o.Elements("ValidIf").Any()), (string)e.Attribute("id")! + " can leave a player stuck"));
        }

        [Theory]
        // margin is the chance less the roll (0 to 99), so at the 80% cap an illustrious find is rolls 0-10 deep, 0-4 shallow.
        [InlineData("high", 70, "illustrious")]
        [InlineData("high", 69, "famed")]
        [InlineData("medium", 76, "illustrious_shallow")]
        [InlineData("medium", 75, "famed")]
        [InlineData("low", 80, "illustrious_shallow")]
        [InlineData("low", 40, "famed")]
        public void AnIllustriousFindNeedsANearPerfectRoll(string risk, int margin, string outcome)
        {
            var expedition = _service.Find(Expedition)!;
            Assert.Equal(80, expedition.MaxChance);
            Assert.Equal(outcome, ActivityService.PickOutcome(expedition, risk, margin)!.Id);
        }

        [Fact]
        public void TheExpeditionCanGiveAnIllustriousFind()
        {
            var context = Context(new List<string>());
            var artifacts = new ArtifactService(new ArtifactState(), Shipped.Value.ArtifactTypes, Shipped.Value.Artifacts, Shipped.Value.ArtifactNames,
                _kit.World, null, _kit.Modifiers, null, new SeededRandom(5), _kit.Clock, null, true);
            context.Artifacts = artifacts;

            Assert.True(Apply("<Effect type=\"start_activity\" value=\"loa:expedition\"/>", context).Applied);
            _service.PlaceSite(Expedition, Ground("battania", "forest"));
            _world.PlayerPosition = new MapPoint(10, 10);
            _service.ArriveAtSite();
            Assert.True(Apply("<Effect type=\"choose_activity_pursuit\" value=\"high\"/>", context).Applied);
            Assert.True(Apply("<Effect type=\"give_activity_trophy\" value=\"illustrious\"/>", context).Applied);
            Assert.Equal(ArtifactRarity.Illustrious, Assert.Single(artifacts.Owned).Rarity);
            Assert.Empty(_kit.Issues);
        }

        [Theory]
        [InlineData("aserai", "desert", "loa:dig_dune_tomb")]
        [InlineData("empire", "plain", "loa:dig_villa")]
        [InlineData("battania", "forest", "loa:dig_hillfort")]
        [InlineData("khuzait", "steppe", "loa:dig_khan_kurgan")]
        [InlineData("vlandia", "snow", "loa:dig_tomb")]
        public void TheExpeditionOffersSitesOfTheLand(string culture, string terrain, string highSite)
        {
            for (var i = 0; i < 20; i++)
            {
                var offered = _service.PickPursuits(_service.Find(Expedition)!, culture, terrain);
                Assert.Equal(new[] { "low", "medium", "high" }, offered.Select(s => s.Risk));
                if (offered[2].Id == highSite)
                {
                    return;
                }
            }

            Assert.Fail(highSite + " was never offered on " + culture + " " + terrain);
        }

        [Fact]
        public void TheExpeditionGivesItsSiteFind()
        {
            var context = Context(new List<string>());
            var artifacts = new ArtifactService(new ArtifactState(), Shipped.Value.ArtifactTypes, Shipped.Value.Artifacts, Shipped.Value.ArtifactNames,
                _kit.World, null, _kit.Modifiers, null, new SeededRandom(5), _kit.Clock, null, true);
            context.Artifacts = artifacts;

            Assert.True(Apply("<Effect type=\"start_activity\" value=\"loa:expedition\"/>", context).Applied);
            _service.PlaceSite(Expedition, Ground("empire", "plain"));
            _world.PlayerPosition = new MapPoint(10, 10);
            _service.ArriveAtSite();
            Assert.True(Apply("<Effect type=\"choose_activity_pursuit\" value=\"medium\"/>", context).Applied);
            Assert.True(Apply("<Effect type=\"give_activity_trophy\" value=\"masterwork\"/>", context).Applied);
            var find = Assert.Single(artifacts.Owned);
            Assert.Equal(Shipped.Value.Pursuits.Find(_service.Run!.Pursuit!)!.Trophy, find.TypeId);
            Assert.Equal(ArtifactRarity.Masterwork, find.Rarity);
            Assert.Empty(_kit.Issues);
        }

        private const string University = "loa:university";

        private ActivityTemplate UniversityTemplate => _service.Find(University)!;

        private static ActivityGround Capital(bool isCapital = true) =>
            new ActivityGround("town_v1", "Pravend", "vlandia", new MapPoint(20, 20), "plain", 3f, ActivityVenues.Town) { IsCapital = isCapital };

        [Fact]
        public void TheShippedUniversityMatchesTheDesign()
        {
            var university = UniversityTemplate;
            Assert.Equal(new[] { ActivityVenues.Capital }, university.Venues);
            Assert.Equal(ActivityArrival.Settlement, university.Arrive);
            Assert.Equal(ActivityResultMode.Meter, university.Result);
            Assert.Equal(new int?[] { 80, 60, 40, 20, null }, university.Outcomes.Select(o => o.Margin));
            Assert.All(university.Outcomes, o => Assert.NotNull(Shipped.Value.Events.Find(o.EventId)));
            Assert.All(university.Outcomes, o => Assert.NotEmpty(o.Name));
            Assert.NotNull(Shipped.Value.Events.Find(university.StartEvent));

            var courses = Shipped.Value.Pursuits.Entries.Select(e => e.Value).Where(c => c.Activity == University).ToList();
            Assert.All(university.Risks, r => Assert.Contains(courses, c => c.Risk == r.Id));
            foreach (var course in courses)
            {
                Assert.NotEmpty(course.Skills);
                Assert.Equal("loa:book", course.Trophy);
                foreach (var rarity in new[] { "common", "masterwork" })
                {
                    Assert.True(Shipped.Value.Artifacts.Find("loa:book_" + rarity) != null, "no " + rarity + " book");
                }
            }

            Assert.Equal(25000, university.Cost);
            Assert.Equal((12, 24), (university.MinHours, university.MaxHours));

            // Every phase has enough dilemmas even when the ones that need a noble, notable or companion can't show.
            var file = Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA", "events", "university.xml");
            var dilemmas = XDocument.Load(file).Root!.Elements("Event").Where(e => (string?)e.Attribute("trigger") == "activity").ToList();
            var counts = university.DilemmaCounts(ActivityService.MaxDilemmas);
            for (var i = 0; i < university.Phases.Count; i++)
            {
                var phase = university.Phases[i].Id;
                var have = dilemmas.Count(e => e.Descendants("Condition").Any(c => (string?)c.Attribute("type") == "activity_phase_is" && (string?)c.Attribute("value") == phase));
                var open = dilemmas.Count(e => !e.Elements("Scope").Any()
                    && e.Descendants("Condition").Any(c => (string?)c.Attribute("type") == "activity_phase_is" && (string?)c.Attribute("value") == phase));
                Assert.True(have >= counts[i], $"phase {phase} needs {counts[i]} dilemmas and has {have}");
                Assert.True(open >= 1, $"phase {phase} has no dilemma that needs no one");
            }

            Assert.All(XDocument.Load(file).Root!.Elements("Event"), e =>
                Assert.True(e.Elements("Option").Any(o => !o.Elements("ValidIf").Any()), (string)e.Attribute("id")! + " can leave a player stuck"));

            // Study success is never given outright: every option that raises it is a skill check.
            foreach (var option in dilemmas.SelectMany(e => e.Elements("Option")))
            {
                var gains = option.Elements("Effects").Elements("Effect")
                    .Any(f => (string?)f.Attribute("type") == "add_activity_progress" && (int)f.Attribute("value")! > 0);
                Assert.False(gains && option.Element("Check") == null,
                    $"{option.Parent!.Attribute("id")}/{option.Attribute("id")} raises study success without a check");
            }
        }

        [Theory]
        [InlineData(100, "honours")]
        [InlineData(85, "honours")]
        [InlineData(80, "honours")]
        [InlineData(79, "distinction")]
        [InlineData(65, "distinction")]
        [InlineData(45, "merit")]
        [InlineData(25, "pass")]
        [InlineData(20, "pass")]
        [InlineData(19, "fail")]
        [InlineData(0, "fail")]
        public void TheUniversityMeterPicksItsTier(int meter, string expected)
        {
            foreach (var risk in new[] { "low", "medium", "high" })
            {
                Assert.Equal(expected, ActivityService.PickOutcome(UniversityTemplate, risk, meter)!.Id);
            }
        }

        [Fact]
        public void OnlyCapitalsFitTheCapitalVenue()
        {
            var capital = new[] { ActivityVenues.Capital };
            Assert.True(Capital().Fits(capital));
            Assert.False(Capital(false).Fits(capital));
            Assert.False(Ground().Fits(capital));
            Assert.True(Capital().Fits(new[] { ActivityVenues.Town }));

            _world.GroundList.Add(Capital());
            _world.GroundList.Add(Capital(false));
            _world.GroundList.Add(Ground());
            Assert.Single(_service.Grounds(University));
        }

        [Fact]
        public void AUniversityStartsWhenThePartyGoesInFromTheTown()
        {
            _kit.World.Gold["main_hero"] = 30000;
            Assert.True(_service.Plan(University, Capital(), out var reason), reason);
            Assert.Equal("town_v1", _world.SentToSettlement);
            Assert.Null(_world.SentTo);
            Assert.True(_service.AwaitsEntryTo("town_v1"));
            Assert.False(_service.AwaitsEntryTo("town_v2"));
            Assert.False(_service.ArriveAtSettlement("town_v2"));

            _world.PlayerPosition = new MapPoint(500, 500);
            Assert.True(_service.ArriveAtSettlement("town_v1"));
            Assert.Equal(ActivityStage.ChoosingPursuit, _service.Run!.Stage);
            Assert.Equal("loa:university_course", _events.Offers.Last().EventId);
            Assert.False(_service.AwaitsEntryTo("town_v1"));

            // A hunt still rides to its site: the town menu never starts it.
            _service.End("test");
            _state.ForgetCooldown(Hunt);
            _service.Plan(Hunt, Ground(), out _);
            Assert.False(_service.AwaitsEntryTo("village_v1"));
        }

        [Fact]
        public void PlanningAnActivityListsItsFeeAsAGoldCost()
        {
            var context = Context();
            foreach (var (id, fee) in new[] { (Hunt, _service.Find(Hunt)!.Cost), (University, 25000), (Expedition, 1000) })
            {
                var lines = ScriptDescriber.Effects(new[] { _kit.Effect("<Effect type=\"start_activity\" value=\"" + id + "\"/>")! }, context);
                Assert.Equal("{=loa_fx_start_activity}Choose where to hold it on the map", lines[0].Template);
                Assert.False(lines[0].IsCost);
                if (fee > 0)
                {
                    var cost = Assert.Single(lines, line => line.IsCost);
                    Assert.Equal(ScriptResource.Gold, cost.Resource);
                    Assert.Equal(-fee, cost.ResourceDelta);
                }
                else
                {
                    Assert.Single(lines);
                }
            }
        }

        [Fact]
        public void UniversityEndingsTeachTheCourseSkillsAndGiveFocus()
        {
            var context = Context();
            _service.PlaceSite(University, Capital());
            _world.PlayerPosition = new MapPoint(20, 20);
            _service.StartWith(_service.FindPursuit("loa:course_law")!);
            _kit.World.Skills["Steward"] = 50;
            _kit.World.Skills["Trade"] = 20;

            // The conclusion lists the XP one skill to a line.
            var described = ScriptDescriber.Effects(new[] { _kit.Effect("<Effect type=\"add_activity_skill_xp\" value=\"1500\"/>")! }, context);
            Assert.Equal(new[] { "@skill:Steward", "@skill:Trade" }, described.Select(l => l.Variables["SKILL"]));
            Assert.All(described, l => Assert.Equal("+1500", l.Variables["VALUE"]));

            Assert.True(Apply("<Effect type=\"add_activity_skill_xp\" value=\"1500\"/>", context).Applied);
            Assert.Equal(1500, _kit.World.SkillXp[("main_hero", "Steward")]);
            Assert.Equal(1500, _kit.World.SkillXp[("main_hero", "Trade")]);
            Assert.True(Apply("<Effect type=\"add_focus_points\" value=\"1\"/>", context).Applied);
            Assert.Equal(1, _kit.World.FocusPoints["main_hero"]);

            _service.End("test");
            Assert.False(Apply("<Effect type=\"add_activity_skill_xp\" value=\"100\"/>", context).Applied);
            Assert.Null(_kit.Effect("<Effect type=\"add_focus_points\" value=\"0\"/>"));
            Assert.Null(_kit.Effect("<Effect type=\"add_activity_skill_xp\" value=\"0\"/>"));
            Assert.Equal(2, _kit.Issues.Count);
        }

        [Fact]
        public void TheUniversityCountsDownToItsLastDilemmaAndKeepsOnlyTheEndingsResults()
        {
            _service.PlaceSite(University, Capital());
            _world.PlayerPosition = new MapPoint(20, 20);
            Assert.True(_service.StartWith(_service.FindPursuit("loa:course_law")!));
            var run = _service.Run!;
            var total = run.PhaseCounts.Sum();
            var left = _service.TimeLeft()!.Value;
            var next = (run.NextDue - _kit.Clock.Now) * 24;
            Assert.InRange(next, 12, 24);
            Assert.Equal(next, left.NextHours, 6);
            Assert.Equal(next + (total - 1) * 18, left.LeftHours, 6);
            Assert.True(left.LeftHours / 24 >= 3, "the term should take several days");

            // What a dilemma gives is not kept for the conclusion page.
            _service.Resolved("loa:university_library", new[] { new ActivityResult("-150 gold", false) });
            Assert.Empty(run.Results);

            _kit.Clock.Now = run.NextDue + 1;
            Assert.Equal(0, _service.TimeLeft()!.Value.NextHours);
            _service.End("test");
            Assert.Null(_service.TimeLeft());
        }

        private ScriptContext Context(List<string>? opened = null)
        {
            var context = _kit.Context("loa:hunt_test");
            context.Activities = _service;
            context.OpenActivityPlanning = id =>
            {
                opened?.Add(id);
                return true;
            };
            return context;
        }

        private EffectResult Apply(string xml, ScriptContext context)
        {
            var effect = _kit.Effect(xml) ?? throw new InvalidOperationException("Did not parse: " + string.Join("; ", _kit.Issues));
            return effect.Apply(context);
        }

        /// <summary>Each hunt dilemma's phase, from its activity_phase_is condition.</summary>
        private static Dictionary<string, string> HuntDilemmaPhases()
        {
            var file = Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA", "events", "hunt.xml");
            return XDocument.Load(file).Root!.Elements("Event")
                .Where(e => (string?)e.Attribute("trigger") == "activity")
                .ToDictionary(
                    e => (string)e.Attribute("id")!,
                    e => (string)e.Descendants("Condition").First(c => (string?)c.Attribute("type") == "activity_phase_is").Attribute("value")!);
        }

        private static ContentSet LoadShipped()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA")) });
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            return set;
        }

        private static string RepoRoot()
        {
            var root = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "LOA.sln")))
            {
                root = root.Parent;
            }

            return root!.FullName;
        }
    }
}
