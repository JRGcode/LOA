using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Artifacts;
using LOA.Systems.Paths;
using LOA.Systems.Prestige;
using LOA.Systems.Rewards;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The player's attributes in memory.</summary>
    internal sealed class FakePathWorld : IPathWorld
    {
        public Dictionary<string, int> Attributes { get; } = new Dictionary<string, int>();

        public int GetAttribute(string attributeId) => Attributes.TryGetValue(attributeId, out var level) ? level : 0;
    }

    /// <summary>C13: path content, XP and levels, perks in order, traits, the focus, activities, saving and scripts.</summary>
    public class PathTests : IDisposable
    {
        private const string Content =
            "<Path id=\"a:fight\" attribute=\"vigor\" order=\"1\" name=\"{=a_fight}Fight\">"
            + "<Gain activity=\"battle_won\" xp=\"50\"/><Gain activity=\"travelled\" xp=\"5\"/><Gain activity=\"settlement_discovered\" xp=\"20\"/>"
            + "<Tree id=\"a:blade\" name=\"{=a_blade}Blade\">"
            + "<Perk id=\"a:blade_1\" name=\"{=a_blade_1}Cut\"><Modifier stat=\"party_morale\" value=\"1\" kind=\"flat\"/></Perk>"
            + "<Perk id=\"a:blade_2\" name=\"{=a_blade_2}Thrust\"><Modifier stat=\"party_speed\" value=\"0.02\"/></Perk>"
            + "<Trait id=\"a:blade_trait\" name=\"{=a_blade_trait}Bladesman\"><Modifier stat=\"party_morale\" value=\"3\" kind=\"flat\"/></Trait>"
            + "</Tree>"
            + "<Tree id=\"a:shield\" name=\"{=a_shield}Shield\">"
            + "<Perk id=\"a:shield_1\" name=\"{=a_shield_1}Block\"><Modifier stat=\"battle_deaths\" value=\"-0.05\"/></Perk>"
            + "</Tree>"
            + "</Path>"
            + "<Path id=\"a:roam\" attribute=\"endurance\" order=\"2\" name=\"{=a_roam}Roam\">"
            + "<Gain activity=\"travelled\" xp=\"10\"/>"
            + "<Tree id=\"a:road\"><Perk id=\"a:road_1\"><Modifier stat=\"party_speed\" value=\"0.01\"/></Perk></Tree>"
            + "</Path>";

        private readonly XmlPack _pack = new XmlPack();
        private readonly FakeClock _clock = new FakeClock();
        private readonly PathState _state = new PathState();
        private readonly ModifierService _modifiers;
        private ContentSet _set;

        public PathTests()
        {
            _modifiers = new ModifierService(_clock);
            _set = _pack.Load(("Paths", Content));
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
        }

        public void Dispose() => _pack.Dispose();

        private PathService Service(bool enabled = true) => new PathService(_state, _set.Paths, _modifiers, _clock, 365, enabled);

        private static float Xp(int level) => PathService.TotalXpFor(level);

        // Loading

        [Fact]
        public void ContentLoadsPathsTreesPerksAndGains()
        {
            var service = Service();
            Assert.Equal(new[] { "a:fight", "a:roam" }, service.Paths.Select(p => p.Id));
            var fight = service.FindPath("a:fight")!;
            Assert.Equal("vigor", fight.Attribute);
            Assert.Equal(50f, fight.Gains[PathActivities.BattleWon]);
            Assert.Equal(2, fight.Trees.Count);
            Assert.Equal(new[] { 0, 1 }, fight.Trees[0].Perks.Select(p => p.Index));
            Assert.Equal("a:blade_trait", fight.Trees[0].Trait!.Id);
            Assert.Null(fight.Trees[1].Trait);
            Assert.Equal("path_xp_fight", fight.XpStat);
            Assert.Equal("a:fight", service.FindPerk("a:shield_1")!.PathId);
        }

        [Theory]
        [InlineData("<Path id=\"a:x\"><Tree id=\"a:x_t\"><Perk id=\"a:x_1\"/></Tree></Path>")]
        [InlineData("<Path id=\"a:x\" attribute=\"luck\"><Tree id=\"a:x_t\"><Perk id=\"a:x_1\"/></Tree></Path>")]
        [InlineData("<Path id=\"a:x\" attribute=\"vigor\"/>")]
        [InlineData("<Path id=\"a:x\" attribute=\"vigor\"><Tree id=\"a:x_t\"/></Path>")]
        [InlineData("<Path id=\"a:x\" attribute=\"vigor\"><Tree id=\"a:x_t\"><Perk id=\"a:x_1\"/><Perk id=\"a:x_1\"/></Tree></Path>")]
        [InlineData("<Path id=\"a:x\" attribute=\"vigor\"><Tree id=\"a:x_t\"><Perk id=\"a:x_1\"/></Tree><Skill/></Path>")]
        [InlineData("<Path id=\"Bad Id\" attribute=\"vigor\"><Tree id=\"a:x_t\"><Perk id=\"a:x_1\"/></Tree></Path>")]
        [InlineData("<Talent id=\"a:x\"/>")]
        public void BadContentIsAnErrorWithItsLine(string body)
        {
            var set = _pack.Load(("Paths", Content + "\n" + body));

            Assert.True(set.ErrorCount > 0);
            Assert.All(set.Issues.Where(i => !i.IsWarning), i => Assert.Equal(4, i.Line));
        }

        [Fact]
        public void ATreeHoldsSixPerksAtMost()
        {
            string Tree(int perks) => "<Path id=\"a:x\" attribute=\"vigor\"><Tree id=\"a:x_t\">"
                + string.Concat(Enumerable.Range(1, perks).Select(i => $"<Perk id=\"a:x_{i}\"/>")) + "</Tree></Path>";

            Assert.Equal(0, _pack.Load(("Paths", Tree(PathDefinitions.MaxPerks))).ErrorCount);
            var tooMany = _pack.Load(("Paths", Tree(PathDefinitions.MaxPerks + 1)));
            Assert.Contains(tooMany.Issues, i => !i.IsWarning && i.Message.Contains("1 to 6"));
            Assert.Null(tooMany.Paths.Find("a:x"));
        }

        [Fact]
        public void AnUnknownActivityIsAWarningOnly()
        {
            var set = _pack.Load(("Paths", "<Path id=\"a:x\" attribute=\"vigor\"><Gain activity=\"sailing\" xp=\"5\"/><Tree id=\"a:x_t\"><Perk id=\"a:x_1\"/></Tree></Path>"));

            Assert.Equal(0, set.ErrorCount);
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("activity"));
        }

        // XP and levels

        [Fact]
        public void EachLevelNeedsAHundredMoreThanTheLast()
        {
            Assert.Equal(200, PathService.XpToNext(0));
            Assert.Equal(300, PathService.XpToNext(1));
            Assert.Equal(0f, Xp(0));
            Assert.Equal(200f, Xp(1));
            Assert.Equal(500f, Xp(2));
            Assert.Equal(900f, Xp(3));
            Assert.Equal(0, PathService.LevelOf(199f));
            Assert.Equal(1, PathService.LevelOf(200f));
            Assert.Equal(1, PathService.LevelOf(499f));
            Assert.Equal(2, PathService.LevelOf(500f));
            Assert.Equal(PathService.MaxLevel, PathService.LevelOf(1_000_000f));
        }

        [Fact]
        public void XpRaisesLevelsQueuesLevelUpsAndStopsAtTheCap()
        {
            var service = Service();

            Assert.Equal(900f, service.AddXp("a:fight", 900f));
            Assert.Equal(3, service.LevelOf("a:fight"));
            Assert.Equal(new[] { 1, 2, 3 }, _state.LevelUps.Select(l => l.Level));
            service.LevelProgress("a:fight", out var into, out var needed);
            Assert.Equal(0f, into);
            Assert.Equal(PathService.XpToNext(3), needed);

            service.AddXp("a:fight", 1_000_000f);
            Assert.Equal(Xp(PathService.MaxLevel), service.XpOf("a:fight"));
            Assert.Equal(0f, service.AddXp("a:fight", 10f));
            Assert.Equal(PathService.MaxLevel, _state.LevelUps.Count);
        }

        [Fact]
        public void XpIsIgnoredForUnknownPathsBadAmountsOrWhenSwitchedOff()
        {
            Assert.Equal(0f, Service().AddXp("a:nothing", 100f));
            Assert.Equal(0f, Service().AddXp("a:fight", -5f));
            Assert.Equal(0f, Service().AddXp("a:fight", float.NaN));
            Assert.Equal(0f, Service(enabled: false).AddXp("a:fight", 100f));
            Assert.Empty(_state.Paths);
        }

        [Fact]
        public void PathXpAndThePathsOwnStatRaiseXp()
        {
            var service = Service();
            _modifiers.Add(new Modifier(StatKeys.PathXp, 0.1f, ModifierKind.Percent, "test:all", "{=!}All"));
            _modifiers.Add(new Modifier("path_xp_fight", 0.5f, ModifierKind.Percent, "test:fight", "{=!}Fight"));

            Assert.Equal(165f, service.AddXp("a:fight", 100f), 3);
            Assert.Equal(110f, service.AddXp("a:roam", 100f), 3);
            Assert.Equal(100f, service.AddXp("a:roam", 100f, raise: false), 3);
        }

        // Activities

        [Fact]
        public void ActivitiesGiveXpToEveryPathThatLearnsFromThem()
        {
            var service = Service();

            service.Record(PathActivities.BattleWon, 2f);
            service.Record(PathActivities.ContractDone);

            Assert.Equal(100f, service.XpOf("a:fight"));
            Assert.Equal(0f, service.XpOf("a:roam"));
        }

        [Fact]
        public void TravelCountsWholeStepsAndKeepsTheRest()
        {
            var service = Service();

            service.Travel(PathService.TravelStep * 2.5f);

            Assert.Equal(10f, service.XpOf("a:fight"));
            Assert.Equal(20f, service.XpOf("a:roam"));
            Assert.Equal(PathService.TravelStep * 0.5f, _state.Distance, 3);
            service.Travel(PathService.TravelStep * 0.5f);
            Assert.Equal(30f, service.XpOf("a:roam"));
            Assert.Equal(0f, _state.Distance, 3);
        }

        [Fact]
        public void OnlyTheFirstVisitToASettlementCounts()
        {
            var service = Service();

            Assert.True(service.Visit("town_a"));
            Assert.False(service.Visit("town_a"));
            Assert.True(service.Visit("town_b"));
            Assert.False(service.Visit(""));

            Assert.Equal(40f, service.XpOf("a:fight"));
        }

        [Fact]
        public void EachDayGivesXpForThePathsAttribute()
        {
            var world = new FakePathWorld();
            world.Attributes["vigor"] = 4;
            var service = Service();

            service.DailyTick(world);
            service.DailyTick(null);

            Assert.Equal(4 * PathService.DailyXpPerAttribute, service.XpOf("a:fight"));
            Assert.Equal(0f, service.XpOf("a:roam"));
        }

        // Perks

        [Fact]
        public void PerksAreTakenInOrderWithTheirPathsPoints()
        {
            var service = Service();
            Assert.Equal(PathFailure.NoPoints, service.CanTake("a:blade_1"));
            Assert.Equal(PathFailure.NeedsEarlierPerk, service.CanTake("a:blade_2"));
            Assert.Equal(PathFailure.NotFound, service.CanTake("a:nothing"));

            service.AddXp("a:fight", Xp(2));
            Assert.Equal(2, service.PointsOf("a:fight"));
            Assert.Equal(PathFailure.None, service.TakePerk("a:blade_1"));
            Assert.Equal(PathFailure.AlreadyTaken, service.TakePerk("a:blade_1"));
            Assert.Equal(PathFailure.None, service.TakePerk("a:blade_2"));
            Assert.Equal(0, service.PointsOf("a:fight"));
            Assert.Equal(2, _state.Paths["a:fight"].Spent);
            Assert.Equal(PathFailure.NoPoints, service.TakePerk("a:shield_1"));
            Assert.Equal(PathFailure.Disabled, Service(enabled: false).CanTake("a:shield_1"));
        }

        [Fact]
        public void AFreePointIsSpentOnlyWhenThePathHasNone()
        {
            var service = Service();
            Assert.Equal(2, service.AddFreePoints(2));
            Assert.Equal(0, service.AddFreePoints(0));
            service.AddXp("a:roam", Xp(1));

            service.TakePerk("a:road_1");
            Assert.Equal(2, _state.FreePoints);
            service.TakePerk("a:shield_1");
            Assert.Equal(1, _state.FreePoints);
            Assert.Equal(0, Service(enabled: false).AddFreePoints(3));
        }

        [Fact]
        public void PerksAndAFinishedTreesTraitAddBonusesWithTheirNames()
        {
            var service = Service();
            service.AddFreePoints(2);

            service.TakePerk("a:blade_1");
            var perk = Assert.Single(_modifiers.GetActive(), m => m.SourceId.StartsWith(PathService.SourcePrefix, StringComparison.Ordinal));
            Assert.Equal(PathService.PerkSource("a:blade_1"), perk.SourceId);
            Assert.Equal("{=a_blade_1}Cut", perk.SourceName);
            Assert.False(service.HasTrait(service.FindTree("a:blade")!));

            service.TakePerk("a:blade_2");
            Assert.True(service.HasTrait(service.FindTree("a:blade")!));
            Assert.Contains(_modifiers.GetActive(), m => m.SourceId == PathService.TraitSource("a:blade") && m.SourceName == "{=a_blade_trait}Bladesman");
            Assert.Equal(4f, _modifiers.Calculate(StatKeys.PartyMorale).ApplyTo(0f));
        }

        [Fact]
        public void RefreshIsSafeToRepeatAndSwitchedOffClearsEverything()
        {
            var service = Service();
            service.AddFreePoints(1);
            service.TakePerk("a:blade_1");
            service.SetFocus("a:fight");

            service.Refresh();
            service.Refresh();
            Assert.Equal(2, _modifiers.GetActive().Count(m => m.SourceId.StartsWith(PathService.SourcePrefix, StringComparison.Ordinal)));

            Service(enabled: false).Refresh();
            Assert.DoesNotContain(_modifiers.GetActive(), m => m.SourceId.StartsWith(PathService.SourcePrefix, StringComparison.Ordinal));
        }

        // Focus

        [Fact]
        public void TheFocusLearnsHalfAgainAsFast()
        {
            var service = Service();
            Assert.Equal(PathFailure.None, service.SetFocus("a:fight"));

            Assert.Equal(150f, service.AddXp("a:fight", 100f), 3);
            Assert.Equal(100f, service.AddXp("a:roam", 100f), 3);
            var focus = Assert.Single(_modifiers.GetActive(), m => m.SourceId == PathService.FocusSourceId);
            Assert.Equal(PathService.FocusSourceName, focus.SourceName);
        }

        [Fact]
        public void TheFirstFocusIsFreeAndThenItWaitsAYear()
        {
            var service = Service();
            Assert.Equal(0, service.FocusCooldownLeft);
            service.SetFocus("a:fight");

            Assert.Equal(PathFailure.SameFocus, service.SetFocus("a:fight"));
            Assert.Equal(PathFailure.FocusCooldown, service.SetFocus("a:roam"));
            Assert.Equal(365, service.FocusCooldownLeft, 3);
            Assert.Equal(PathFailure.NotFound, service.SetFocus("a:nothing"));

            _clock.Now += 365;
            Assert.Equal(PathFailure.None, service.SetFocus("a:roam"));
            Assert.Equal("a:roam", service.Focus!.Id);
        }

        [Fact]
        public void AForcedFocusSkipsTheCooldownOnly()
        {
            var service = Service();
            service.SetFocus("a:fight");

            Assert.Equal(PathFailure.None, service.SetFocus("a:roam", force: true));
            Assert.Equal(PathFailure.SameFocus, service.SetFocus("a:roam", force: true));
            Assert.Equal(PathFailure.Disabled, Service(enabled: false).SetFocus("a:fight", force: true));
        }

        // Saving

        [Fact]
        public void TheStateSavesAndLoadsEveryField()
        {
            var service = Service();
            service.AddXp("a:fight", 750.5f);
            service.AddFreePoints(3);
            service.TakePerk("a:blade_1");
            service.SetFocus("a:fight");
            service.Travel(4.25f);
            service.Visit("town_a|odd");

            var copy = new PathState();
            Assert.Equal(0, copy.Load(_state.Save()));

            Assert.Equal(_state.FreePoints, copy.FreePoints);
            Assert.Equal(4.25f, copy.Distance);
            Assert.Equal("a:fight", copy.FocusId);
            Assert.Equal(_clock.Now, copy.FocusDay);
            Assert.Equal(_state.Paths["a:fight"].Xp, copy.Paths["a:fight"].Xp);
            Assert.Equal(1, copy.Paths["a:fight"].Spent);
            Assert.Equal(new[] { "a:blade_1" }, copy.Perks);
            Assert.Equal(new[] { "town_a|odd" }, copy.Visited);
            Assert.Empty(copy.LevelUps);
        }

        [Fact]
        public void BadSaveLinesAreSkippedAndAnOldSaveIsAFreshStart()
        {
            var copy = new PathState();
            Assert.Equal(0, copy.Load(null));
            Assert.Null(copy.FocusId);

            Assert.Equal(4, copy.Load(new[] { "N|lots", "P|a%3Afight|1|2|3", "Q|x", "N|99999999999", "K|a%3Ablade_1", "D|-3" }));
            Assert.Equal(new[] { "a:blade_1" }, copy.Perks);
            Assert.Equal(0f, copy.Distance);
        }

        // Scripts

        [Fact]
        public void PathScriptsAddXpAndPointsAndCheckPerksAndLevels()
        {
            var kit = new ScriptTestKit();
            var service = new PathService(_state, _set.Paths, kit.Modifiers, kit.Clock, 365);
            var context = kit.Context();
            context.Paths = service;

            Assert.False(kit.Check("<Condition type=\"path_level_at_least\" path=\"a:fight\" value=\"2\"/>", context).Passed);
            Assert.True(kit.Effect("<Effect type=\"add_path_xp\" path=\"a:fight\" xp=\"500\"/>")!.Apply(context).Applied);
            Assert.True(kit.Check("<Condition type=\"path_level_at_least\" path=\"a:fight\" value=\"2\"/>", context).Passed);

            Assert.False(kit.Check("<Condition type=\"has_perk\" perk=\"a:road_1\"/>", context).Passed);
            Assert.True(kit.Effect("<Effect type=\"add_perk_point\" value=\"1\"/>")!.Apply(context).Applied);
            Assert.Equal(1, _state.FreePoints);
            service.TakePerk("a:road_1");
            Assert.True(kit.Check("<Condition type=\"has_perk\" perk=\"a:road_1\"/>", context).Passed);
        }

        [Theory]
        [InlineData("<Effect type=\"add_path_xp\" path=\"a:fight\"/>")]
        [InlineData("<Effect type=\"add_path_xp\" path=\"fight\" xp=\"10\"/>")]
        [InlineData("<Effect type=\"add_path_xp\" path=\"a:fight\" xp=\"0\"/>")]
        [InlineData("<Effect type=\"add_perk_point\" value=\"0\"/>")]
        public void PathEffectsNeedGoodArguments(string xml) => Assert.Null(new ScriptTestKit().Effect(xml));

        [Fact]
        public void PathScriptsFailCleanlyWithoutPaths()
        {
            var kit = new ScriptTestKit();
            var context = kit.Context();

            Assert.False(kit.Check("<Condition type=\"has_perk\" perk=\"a:road_1\"/>", context).Passed);
            Assert.False(kit.Effect("<Effect type=\"add_perk_point\" value=\"1\"/>")!.Apply(context).Applied);
        }

        // Rewards

        [Fact]
        public void RewardsCanGiveAPerkPointOrAnArtifact()
        {
            var set = _pack.Load(("Paths", Content),
                ("Artifacts", "<ArtifactType id=\"a:helm\" slot=\"helmet\"><Roll stat=\"party_morale\" min=\"1\" max=\"2\" kind=\"flat\"/></ArtifactType>"
                    + "<Artifact id=\"a:wolf_helm\" type=\"a:helm\" rarity=\"famed\" name=\"{=a_wolf}The Wolf Helm\"><Modifier stat=\"party_morale\" value=\"5\" kind=\"flat\"/></Artifact>"),
                ("Rewards", "<RewardTable id=\"a:points\"><Reward kind=\"perk_point\" min=\"2\"/></RewardTable>"
                    + "<RewardTable id=\"a:helm\"><Reward kind=\"artifact\" artifact=\"a:wolf_helm\"/></RewardTable>"));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            var world = new FakeWorld();
            var paths = new PathService(_state, set.Paths, _modifiers, _clock, 365);
            var artifacts = new ArtifactState();
            var artifactService = new ArtifactService(artifacts, set.ArtifactTypes, set.Artifacts, set.ArtifactNames, world, new FakeArtifactWorld(), _modifiers,
                new PrestigeStore(), new SeededRandom(1), _clock);
            RewardService Rewards() => new RewardService(new RewardState(), set.RewardTables, null, new FakeRewardWorld(), world, null, new PrestigeStore(), _modifiers,
                new SeededRandom(2), _clock, artifactService, paths);

            var rewards = Rewards();
            var points = rewards.Offer("a:points", "a:source", "{=!}Source")!;
            Assert.True(rewards.Choose(points.Id, 0)!.Given);
            Assert.Equal(2, _state.FreePoints);

            var helm = rewards.Offer("a:helm", "a:source", "{=!}Source")!;
            Assert.True(rewards.Choose(helm.Id, 0)!.Given);
            Assert.Equal("a:wolf_helm", Assert.Single(artifacts.Artifacts).TemplateId);
            Assert.Null(rewards.Offer("a:helm", "a:source", "{=!}Source"));

            var off = new RewardService(new RewardState(), set.RewardTables, null, new FakeRewardWorld(), world, null, new PrestigeStore(), _modifiers,
                new SeededRandom(2), _clock);
            Assert.Null(off.Offer("a:points", "a:source", "{=!}Source"));
        }

        // Shipped content

        [Fact]
        public void LoasPathsHaveThreeFullTreesEachAndEveryPerkCanBeTaken()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "LOA.sln")))
            {
                dir = dir.Parent;
            }

            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(dir!.FullName, "src", "LOA.Content", "ModuleData", "LOA")) });
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));

            var service = new PathService(new PathState(), set.Paths, _modifiers, _clock, 365);
            Assert.Equal(6, service.Paths.Count);
            Assert.Equal(PathTemplate.Attributes.Count() - 1, service.Paths.Select(p => p.Attribute).Distinct().Count());
            Assert.All(service.Paths, p =>
            {
                Assert.Equal(3, p.Trees.Count);
                Assert.NotEmpty(p.Gains);
                Assert.All(p.Trees, t =>
                {
                    Assert.Equal(5, t.Perks.Count);
                    Assert.NotNull(t.Trait);
                    Assert.All(t.Perks, k => Assert.NotEmpty(k.Bonuses));
                });
            });

            service.AddFreePoints(90);
            foreach (var perk in service.Paths.SelectMany(p => p.Perks))
            {
                Assert.Equal(PathFailure.None, service.TakePerk(perk.Id));
            }

            Assert.All(service.Paths.SelectMany(p => p.Trees), t => Assert.True(service.HasTrait(t)));
        }
    }
}
