using System;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Activities;
using Xunit;

namespace LOA.Tests
{
    /// <summary>
    /// What lets an activity be more than a hunt: a venue and a list of settlements, a meter in place of the roll,
    /// outcome levels, its own words in the window, and pursuits with no trophy. The test activity is a course of
    /// study held in towns and castles, reusing the hunt's events.
    /// </summary>
    public class ActivityPursuitTests : IDisposable
    {
        private const string Study = "a:study";

        private const string StudyXml =
            "<Activity id=\"a:study\" title=\"{=a_study}Study\" text=\"{=a_study_text}Attend lectures.\" startEvent=\"loa:hunt_quarry\" category=\"loa:hunt\" venue=\"town castle\""
            + " settlements=\"town:town_S5 castle:castle_A1\" result=\"meter\" minChance=\"0\" maxChance=\"100\""
            + " choosingName=\"{=a_choosing}Choosing a course\" choosingText=\"{=a_choosing_text}You read the lists of lectures.\""
            + " pursuingText=\"{=a_pursuing}You study {PURSUIT}.\" pursuitLabel=\"{=a_course}Course\" chanceLabel=\"{=a_standing}Standing\">"
            + "<Phase id=\"lectures\" dilemmas=\"2\"/>"
            + "<Risk id=\"low\" chance=\"30\"/>"
            + "<Outcome id=\"distinction\" margin=\"80\" event=\"loa:hunt_end_famed\" name=\"{=a_distinction}Distinction\"/>"
            + "<Outcome id=\"pass\" margin=\"40\" event=\"loa:hunt_end_common\" name=\"{=a_pass}Pass\"/>"
            + "<Outcome id=\"fail\" event=\"loa:hunt_end_failure\" name=\"{=a_fail}Fail\"/>"
            + "</Activity>"
            + "<Pursuit id=\"a:rhetoric\" activity=\"a:study\" risk=\"low\" name=\"{=a_rhetoric}rhetoric\"/>";

        private readonly string _root = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N"));
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeActivityWorld _world = new FakeActivityWorld();

        public void Dispose()
        {
            try
            {
                Directory.Delete(_root, true);
            }
            catch (IOException)
            {
            }
        }

        [Fact]
        public void AnActivityReadsItsVenueSettlementsResultAndTexts()
        {
            var set = Load(StudyXml);

            var study = set.Activities.Find(Study)!;
            Assert.Equal(new[] { "town", "castle" }, study.Venues);
            Assert.Equal(new[] { "town_S5", "castle_A1" }, study.Settlements);
            Assert.Equal(ActivityResultMode.Meter, study.Result);
            Assert.Equal("{=a_choosing}Choosing a course", study.Texts.ChoosingName);
            Assert.Equal("{=a_choosing_text}You read the lists of lectures.", study.Texts.ChoosingText);
            Assert.Equal("{=a_pursuing}You study {PURSUIT}.", study.Texts.PursuingText);
            Assert.Equal("{=a_course}Course", study.Texts.PursuitLabel);
            Assert.Equal("{=a_standing}Standing", study.Texts.ChanceLabel);
            Assert.Equal(new[] { "{=a_distinction}Distinction", "{=a_pass}Pass", "{=a_fail}Fail" }, study.Outcomes.Select(o => o.Name));
            Assert.Equal(string.Empty, set.Pursuits.Find("a:rhetoric")!.Trophy);

            // The hunt keeps the defaults: villages, a roll and the shipped words.
            var hunt = set.Activities.Find("loa:hunt")!;
            Assert.Equal(new[] { "village" }, hunt.Venues);
            Assert.Empty(hunt.Settlements);
            Assert.Equal(ActivityResultMode.Roll, hunt.Result);
            Assert.Equal("{=loa_hunt_pursuit_label}Quarry", hunt.Texts.PursuitLabel);
        }

        [Fact]
        public void GroundsKeepToTheActivitysVenuesAndSettlements()
        {
            var service = Service(Load(StudyXml));
            _world.GroundList.Add(Ground("village_v1", "village"));
            _world.GroundList.Add(Ground("town_S5", "town"));
            _world.GroundList.Add(Ground("town_S9", "town"));
            _world.GroundList.Add(Ground("castle_A1", "castle"));

            Assert.Equal(new[] { "town_S5", "castle_A1" }.OrderBy(x => x), service.Grounds(Study).Select(g => g.SettlementId).OrderBy(x => x));
            Assert.Equal(new[] { "village_v1" }, service.Grounds("loa:hunt").Select(g => g.SettlementId));
        }

        [Theory]
        [InlineData(85, "distinction")]
        [InlineData(80, "distinction")]
        [InlineData(55, "pass")]
        [InlineData(39, "fail")]
        public void AMeterEndsAtTheLevelItReachedWithNoRoll(int progress, string expected)
        {
            var service = Service(Load(StudyXml));
            service.PlaceSite(Study, Ground("town_S5", "town"));
            _world.PlayerPosition = new MapPoint(10.5f, 10);
            Assert.True(service.ArriveAtSite());
            Assert.True(service.ChoosePursuit("low"));
            service.Resolved("loa:hunt_quarry");
            var run = service.Run!;
            Assert.Equal(ActivityStage.Dilemmas, run.Stage);
            Assert.True(service.AddProgress(progress - 30));

            var outcome = service.Roll(run, service.RunTemplate!)!;

            Assert.Equal(expected, outcome.Id);
            Assert.Equal(progress, run.FinalChance);
            Assert.Equal(0, run.FinalRoll);
            Assert.Equal(outcome.Name, service.Variables(run, service.RunTemplate!)["LEVEL"]);
            Assert.Equal("{=a_rhetoric}rhetoric", service.Variables(run, service.RunTemplate!)["PURSUIT"]);
        }

        [Fact]
        public void APursuitWithNoTrophyGivesNone()
        {
            var service = Service(Load(StudyXml));
            service.PlaceSite(Study, Ground("town_S5", "town"));
            Assert.True(service.StartWith(service.FindPursuit("a:rhetoric")!));

            Assert.Null(service.GiveTrophy("common", null!, "test"));
        }

        [Theory]
        [InlineData("venue=\"town harbour\"", "venue \"harbour\" must be village, town, castle or capital")]
        [InlineData("result=\"dice\"", "result=\"dice\" must be roll or meter")]
        public void BadActivitySettingsAreReported(string attribute, string message)
        {
            var set = Load(StudyXml.Replace(attribute.StartsWith("venue") ? "venue=\"town castle\"" : "result=\"meter\"", attribute));

            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains(message));
            Assert.Null(set.Activities.Find(Study));
        }

        [Fact]
        public void ABadTrophyIdIsReported()
        {
            var set = Load(StudyXml.Replace("name=\"{=a_rhetoric}rhetoric\"", "name=\"{=a_rhetoric}rhetoric\" trophy=\"Not An Id\""));

            Assert.Contains(set.Issues, i => i.Message.Contains("trophy=\"Not An Id\" must be an artifact type id"));
            Assert.Null(set.Pursuits.Find("a:rhetoric"));
        }

        private ActivityService Service(ContentSet set) =>
            new ActivityService(new ActivityState(), set, _world, new FakeActivityEvents(set) { IsWindowOpen = true }, _kit.World, new FakeHeroWorld(),
                _kit.Modifiers, new SeededRandom(5), _kit.Clock, _ => true, 5, null);

        private static ActivityGround Ground(string settlementId, string venue) =>
            new ActivityGround(settlementId, settlementId, "empire", new MapPoint(10, 10), "plain", 1f, venue);

        /// <summary>LOA's shipped content, for the hunt's events, then a pack with the given activities.</summary>
        private ContentSet Load(string activities)
        {
            var shipped = new PackSource("LOA", Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA"));
            var pack = new PackSource("ModA", Path.Combine(_root, "ModA", "ModuleData", "LOA"));
            Directory.CreateDirectory(pack.Directory);
            File.WriteAllText(Path.Combine(pack.Directory, PackManifest.FileName), "<LoaPack id=\"a\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(pack.Directory, "activities.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Activities>\n" + activities + "\n</Activities>");
            return new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { shipped, pack });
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
