using System;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Camp;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Writes camp content to a temp pack and loads it.</summary>
    internal sealed class CampPack : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "loa_camp_tests_" + Guid.NewGuid().ToString("N"));

        /// <summary>Loads one camp.xml whose body starts on line 3.</summary>
        public ContentSet Load(string body)
        {
            var source = new PackSource("ModA", Path.Combine(_root, "ModA", "ModuleData", "LOA"));
            Directory.CreateDirectory(source.Directory);
            File.WriteAllText(Path.Combine(source.Directory, PackManifest.FileName), "<LoaPack id=\"a\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(source.Directory, "camp.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Camp>\n" + body + "\n</Camp>");
            return new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { source });
        }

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
    }

    public class CampDefinitionTests : IDisposable
    {
        private readonly CampPack _pack = new CampPack();

        public void Dispose() => _pack.Dispose();

        [Fact]
        public void AnUpgradeLoadsWithTiersAndDefaults()
        {
            var set = _pack.Load(
                "<Upgrade id=\"a:wagons\" order=\"5\" name=\"{=a_w}Wagons\">\n"
                + "  <Tier gold=\"100\" days=\"2\"><Modifier stat=\"provisions_capacity\" value=\"0.25\"/></Tier>\n"
                + "  <Tier gold=\"300\" days=\"0\"><Modifier stat=\"roster_capacity\" value=\"1\" kind=\"flat\"/></Tier>\n"
                + "</Upgrade>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var upgrade = set.CampUpgrades.Find("a:wagons")!;
            Assert.Equal(5, upgrade.Order);
            Assert.Equal(2, upgrade.Tiers.Count);
            Assert.Equal(ModifierKind.Percent, upgrade.Tier(1)!.Modifiers[0].Kind);
            Assert.Equal(ModifierKind.Flat, upgrade.Tier(2)!.Modifiers[0].Kind);
            Assert.Equal(300, upgrade.Tier(2)!.Gold);
            Assert.Null(upgrade.Tier(0));
            Assert.Null(upgrade.Tier(3));
        }

        [Fact]
        public void APurposeLoadsAndUpcomingIsRead()
        {
            var set = _pack.Load(
                "<Purpose id=\"a:merc\" name=\"{=a_m}Mercenary\" contracts=\"{=a_mc}War\"><Modifier stat=\"party_speed\" value=\"0.05\"/></Purpose>\n"
                + "<Purpose id=\"a:scholar\" name=\"{=a_s}Scholar\" upcoming=\"true\"/>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.False(set.CampPurposes.Find("a:merc")!.Upcoming);
            Assert.Single(set.CampPurposes.Find("a:merc")!.Modifiers);
            Assert.True(set.CampPurposes.Find("a:scholar")!.Upcoming);
            Assert.Null(set.CampPurposes.Find("a:merc")!.Art);
        }

        [Fact]
        public void APurposesIconIsReadAndABadPathIsDroppedWithAWarning()
        {
            var set = _pack.Load(
                "<Purpose id=\"a:merc\" name=\"{=a_m}Mercenary\" upcoming=\"true\" art=\"MyMod/Art/merc\"/>\n"
                + "<Purpose id=\"a:bad\" name=\"{=a_b}Bad\" upcoming=\"true\" art=\"../merc.png\"/>");

            Assert.All(set.Issues, i => Assert.True(i.IsWarning));
            Assert.Single(set.Issues);
            Assert.Equal("MyMod/Art/merc", set.CampPurposes.Find("a:merc")!.Art);
            Assert.Null(set.CampPurposes.Find("a:bad")!.Art);
        }

        [Fact]
        public void APurposesNameWordsLoadByPart()
        {
            var set = _pack.Load(
                "<Purpose id=\"a:royal\" name=\"{=a_r}Royal\" upcoming=\"true\">\n"
                + "  <NameWord part=\"first\" text=\"{=a_n1}Royal\"/>\n"
                + "  <NameWord part=\"second\" text=\"{=a_n2}Guard\"/>\n"
                + "  <NameWord part=\"first\" text=\"{=a_n3}Crown's\"/>\n"
                + "</Purpose>\n"
                + "<Purpose id=\"a:plain\" name=\"{=a_p}Plain\" upcoming=\"true\"/>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var royal = set.CampPurposes.Find("a:royal")!;
            Assert.Equal(new[] { "{=a_n1}Royal", "{=a_n3}Crown's" }, royal.FirstWords);
            Assert.Equal(new[] { "{=a_n2}Guard" }, royal.SecondWords);
            Assert.Empty(set.CampPurposes.Find("a:plain")!.FirstWords);
        }

        [Fact]
        public void CultureNamesLoadAndPickTheLeadersCultureOrAny()
        {
            var set = _pack.Load(
                "<CultureNames id=\"a:north\" culture=\"sturgia\">\n"
                + "  <NameWord part=\"first\" text=\"{=a_c1}Grey\"/>\n"
                + "  <NameWord part=\"second\" text=\"{=a_c2}Wolves\"/>\n"
                + "</CultureNames>\n"
                + "<CultureNames id=\"a:any\" culture=\"any\">\n"
                + "  <NameWord part=\"first\" text=\"{=a_c3}Free\"/>\n"
                + "  <NameWord part=\"second\" text=\"{=a_c4}Company\"/>\n"
                + "</CultureNames>\n"
                + "<CultureNames id=\"a:bad\" culture=\"empire\"><NameWord part=\"first\" text=\"{=a_c5}Purple\"/></CultureNames>\n"
                + "<CultureNames id=\"a:noculture\"><NameWord part=\"first\" text=\"{=a_c6}X\"/><NameWord part=\"second\" text=\"{=a_c7}Y\"/></CultureNames>");

            Assert.False(set.CampCultureNames.Contains("a:bad"));
            Assert.False(set.CampCultureNames.Contains("a:noculture"));
            Assert.True(set.ErrorCount >= 2, string.Join(Environment.NewLine, set.Issues));
            var names = set.CampCultureNames.Entries.Select(e => e.Value).ToList();
            var random = new SeededRandom(1);
            Assert.Equal(Tuple.Create("{=a_c1}Grey", "{=a_c2}Wolves"), CompanyName.PickForCulture(names, "sturgia", random));
            Assert.Equal(Tuple.Create("{=a_c3}Free", "{=a_c4}Company"), CompanyName.PickForCulture(names, "khuzait", random));
            Assert.Null(CompanyName.PickForCulture(names.Where(n => n.Culture != "any"), "khuzait", random));
            Assert.Null(CompanyName.PickForCulture(null, "sturgia", random));
        }

        [Fact]
        public void NameWordsInOnlyOnePartGiveAWarningAndNoNames()
        {
            var set = _pack.Load("<Purpose id=\"a:x\" name=\"{=a}X\" upcoming=\"true\"><NameWord part=\"first\" text=\"{=a_n}Royal\"/></Purpose>");

            Assert.Single(set.Issues);
            Assert.True(set.Issues[0].IsWarning);
            Assert.Empty(set.CampPurposes.Find("a:x")!.FirstWords);
        }

        [Theory]
        [InlineData("<NameWord part=\"third\" text=\"{=a_n}Royal\"/>")]
        [InlineData("<NameWord part=\"first\"/>")]
        [InlineData("<NameWord part=\"first\" text=\"{=a_n}Royal\" colour=\"red\"/>")]
        [InlineData("<Tier gold=\"1\" days=\"1\"/>")]
        public void BadNameWordsAreErrorsAndThePurposeIsSkipped(string child)
        {
            var set = _pack.Load("<Purpose id=\"a:x\" name=\"{=a}X\" upcoming=\"true\">" + child + "</Purpose>");

            Assert.Contains(set.Issues, i => !i.IsWarning);
            Assert.Null(set.CampPurposes.Find("a:x"));
        }

        [Theory]
        [InlineData("<Upgrade id=\"a:x\" name=\"{=a}X\"><Tier gold=\"-1\" days=\"1\"/></Upgrade>")]
        [InlineData("<Upgrade id=\"a:x\" name=\"{=a}X\"><Tier gold=\"1\" days=\"400\"/></Upgrade>")]
        [InlineData("<Upgrade id=\"a:x\" name=\"{=a}X\" colour=\"red\"><Tier gold=\"1\" days=\"1\"/></Upgrade>")]
        [InlineData("<Upgrade id=\"a:x\" name=\"{=a}X\"/>")]
        [InlineData("<Upgrade id=\"a:x\" name=\"{=a}X\"><Tier gold=\"1\" days=\"1\"><Modifier stat=\"party_speed\" value=\"abc\"/></Tier></Upgrade>")]
        public void BadUpgradesAreErrorsAndSkipped(string body)
        {
            var set = _pack.Load(body);

            Assert.Contains(set.Issues, i => !i.IsWarning);
            Assert.Null(set.CampUpgrades.Find("a:x"));
        }

        [Fact]
        public void AnUnknownStatIsAWarningNotAnError()
        {
            var set = _pack.Load("<Upgrade id=\"a:x\" name=\"{=a}X\"><Tier gold=\"1\" days=\"1\"><Modifier stat=\"made_up\" value=\"1\"/></Tier></Upgrade>");

            Assert.All(set.Issues, i => Assert.True(i.IsWarning));
            Assert.Contains(set.Issues, i => i.IsWarning);
            Assert.NotNull(set.CampUpgrades.Find("a:x"));
        }
    }

    public class CampStateTests
    {
        [Fact]
        public void TheGivenNameIsSavedAndClearedAndAnOldSaveHasNone()
        {
            var state = new CampState();
            Assert.Equal(0, state.Load(null, null, 0, 0, 0, "loa:legitimist", 3, givenName: "The Royal Guard"));
            Assert.Equal("The Royal Guard", state.GivenName);

            state.Clear();
            Assert.Null(state.GivenName);

            Assert.Equal(0, state.Load(null, null, 0, 0, 0, null, -1, givenName: string.Empty));
            Assert.Null(state.GivenName);
        }
        [Fact]
        public void SaveAndLoadRoundTrips()
        {
            var state = new CampState();
            state.SetTier("loa:b", 2);
            state.SetTier("loa:a", 1);

            var saved = state.SaveTiers();
            Assert.Equal(new[] { "loa:a=1", "loa:b=2" }, saved.ToArray());

            var loaded = new CampState();
            Assert.Equal(0, loaded.Load(saved, "loa:c", 1, 3, 500, "loa:merc", 42));
            Assert.Equal(2, loaded.TierOf("loa:b"));
            Assert.Equal("loa:c", loaded.Build!.UpgradeId);
            Assert.Equal(3, loaded.Build.DaysLeft);
            Assert.Equal(500, loaded.Build.GoldPaid);
            Assert.Equal("loa:merc", loaded.PurposeId);
            Assert.Equal(42, loaded.PurposeDay);
        }

        [Fact]
        public void DamagedEntriesAreSkippedAndCounted()
        {
            var state = new CampState();
            var skipped = state.Load(new[] { "loa:a=1", "nonsense", "=2", "loa:b=x", "loa:c=0" }, "loa:d", 0, 1, 1, "", 10);

            Assert.Equal(5, skipped);
            Assert.Equal(1, state.TierOf("loa:a"));
            Assert.Single(state.Tiers);
            Assert.Null(state.Build);
            Assert.Null(state.PurposeId);
            Assert.Null(state.PurposeDay);
        }

        [Fact]
        public void ASaveFromBeforeTheCampLoadsEmpty()
        {
            var state = new CampState();
            state.SetTier("loa:a", 3);

            Assert.Equal(0, state.Load(null, null, 0, 0, 0, null, -1));
            Assert.Empty(state.Tiers);
            Assert.Null(state.Build);
            Assert.Null(state.PurposeId);
        }
    }

    public class CampServiceTests : IDisposable
    {
        private const string Content =
            "<Upgrade id=\"a:wagons\" order=\"10\" name=\"{=a_w}Wagons\">\n"
            + "  <Tier gold=\"1000\" days=\"2\"><Modifier stat=\"provisions_capacity\" value=\"0.25\"/></Tier>\n"
            + "  <Tier gold=\"2500\" days=\"3\"><Modifier stat=\"provisions_capacity\" value=\"0.5\"/></Tier>\n"
            + "</Upgrade>\n"
            + "<Upgrade id=\"a:lodge\" order=\"20\" name=\"{=a_l}Lodge\">\n"
            + "  <Tier gold=\"0\" days=\"0\"><Modifier stat=\"map_sight\" value=\"1\" kind=\"flat\"/></Tier>\n"
            + "</Upgrade>\n"
            + "<Purpose id=\"a:merc\" order=\"1\" name=\"{=a_m}Mercenary\"><Modifier stat=\"band_recruit_cost\" value=\"-0.15\"/></Purpose>\n"
            + "<Purpose id=\"a:explorer\" order=\"2\" name=\"{=a_e}Explorer\"><Modifier stat=\"party_speed\" value=\"0.05\"/></Purpose>\n"
            + "<Purpose id=\"a:scholar\" order=\"3\" name=\"{=a_s}Scholar\" upcoming=\"true\"><Modifier stat=\"party_speed\" value=\"0.5\"/></Purpose>";

        private const double Year = 84;

        private readonly CampPack _pack = new CampPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly CampState _state = new CampState();
        private readonly CampService _camp;

        public CampServiceTests()
        {
            var set = _pack.Load(Content);
            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            _camp = new CampService(_state, set.CampUpgrades, set.CampPurposes, _kit.World, _kit.Modifiers, _kit.Clock, Year);
            _kit.World.Gold["main_hero"] = 5000;
        }

        public void Dispose() => _pack.Dispose();

        private float Percent(string stat) => _kit.Modifiers.Calculate(stat).PercentTotal;

        [Fact]
        public void UpgradesAndPurposesComeInOrder()
        {
            Assert.Equal(new[] { "a:wagons", "a:lodge" }, _camp.Upgrades.Select(u => u.Id).ToArray());
            Assert.Equal(new[] { "a:merc", "a:explorer", "a:scholar" }, _camp.Purposes.Select(p => p.Id).ToArray());
        }

        [Fact]
        public void BuildingPaysUpFrontAndFinishesAfterItsDays()
        {
            var result = _camp.StartBuild("a:wagons");

            Assert.True(result.Ok);
            Assert.False(result.Finished);
            Assert.Equal(4000, _kit.World.Gold["main_hero"]);
            Assert.Equal(0, _camp.TierOf("a:wagons"));
            Assert.Equal(0f, Percent(StatKeys.ProvisionsCapacity));

            Assert.Null(_camp.AdvanceDay());
            Assert.Equal(1, _state.Build!.DaysLeft);

            var done = _camp.AdvanceDay();
            Assert.NotNull(done);
            Assert.True(done!.Finished);
            Assert.Null(_state.Build);
            Assert.Equal(1, _camp.TierOf("a:wagons"));
            Assert.Equal(0.25f, Percent(StatKeys.ProvisionsCapacity), 3);
        }

        [Fact]
        public void TheBonusShowsWithTheUpgradesName()
        {
            _camp.StartBuild("a:wagons");
            _camp.FinishNow();

            var modifier = Assert.Single(_kit.Modifiers.Calculate(StatKeys.ProvisionsCapacity).Modifiers);
            Assert.Equal("{=a_w}Wagons", modifier.SourceName);
            Assert.Equal(CampService.UpgradeSource("a:wagons"), modifier.SourceId);
        }

        [Fact]
        public void TheNextTierReplacesTheLastOne()
        {
            _camp.SetTier("a:wagons", 1);
            _camp.StartBuild("a:wagons");
            _camp.FinishNow();

            Assert.Equal(2, _camp.TierOf("a:wagons"));
            Assert.Equal(0.5f, Percent(StatKeys.ProvisionsCapacity), 3);
            Assert.Equal(5000 - 2500, _kit.World.Gold["main_hero"]);
        }

        [Fact]
        public void OnlyOneBuildAtATime()
        {
            _camp.StartBuild("a:wagons");

            var second = _camp.StartBuild("a:lodge");

            Assert.Equal(CampFailure.BuildInProgress, second.Failure);
            Assert.Equal(CampFailure.BuildInProgress, _camp.Choice(_camp.FindUpgrade("a:lodge")!).Failure);
        }

        [Fact]
        public void NotEnoughGoldIsRefusedAndNothingIsTaken()
        {
            _kit.World.Gold["main_hero"] = 999;

            Assert.Equal(CampFailure.NotEnoughGold, _camp.StartBuild("a:wagons").Failure);
            Assert.Equal(999, _kit.World.Gold["main_hero"]);
            Assert.Null(_state.Build);
        }

        [Fact]
        public void CancellingRefundsEveryDenar()
        {
            _camp.StartBuild("a:wagons");
            _camp.AdvanceDay();

            var result = _camp.CancelBuild();

            Assert.True(result.Ok);
            Assert.Equal(1000, result.Gold);
            Assert.Equal(5000, _kit.World.Gold["main_hero"]);
            Assert.Null(_state.Build);
            Assert.Equal(0, _camp.TierOf("a:wagons"));
            Assert.Equal(CampFailure.NoBuild, _camp.CancelBuild().Failure);
        }

        [Fact]
        public void AZeroDayTierIsBuiltAtOnce()
        {
            var result = _camp.StartBuild("a:lodge");

            Assert.True(result.Finished);
            Assert.Null(_state.Build);
            Assert.Equal(1f, _kit.Modifiers.Calculate(StatKeys.MapSight).FlatTotal, 3);
        }

        [Fact]
        public void AFullyBuiltUpgradeCantBeBuiltAgain()
        {
            _camp.SetTier("a:lodge", 1);

            Assert.Equal(CampFailure.MaxTier, _camp.StartBuild("a:lodge").Failure);
            Assert.Equal(CampFailure.NotFound, _camp.StartBuild("a:ghost").Failure);
        }

        [Fact]
        public void SetTierIsClampedAndDropsABuildOfThatUpgrade()
        {
            _camp.StartBuild("a:wagons");

            var result = _camp.SetTier("a:wagons", 9);

            Assert.Equal(2, result.Tier);
            Assert.Null(_state.Build);
            Assert.Equal(0.5f, Percent(StatKeys.ProvisionsCapacity), 3);

            _camp.SetTier("a:wagons", 0);
            Assert.Equal(0f, Percent(StatKeys.ProvisionsCapacity));
        }

        [Fact]
        public void ABuildWhoseContentIsGoneIsRefunded()
        {
            _state.Build = new CampBuild("a:ghost", 1, 2, 700);

            var result = _camp.AdvanceDay();

            Assert.NotNull(result);
            Assert.False(result!.Finished);
            Assert.Equal(700, result.Gold);
            Assert.Equal(5700, _kit.World.Gold["main_hero"]);
            Assert.Null(_state.Build);
        }

        [Fact]
        public void TheFirstPurposeIsFreeAndLaterOnesCostGoldOncePerYear()
        {
            Assert.Equal(0, _camp.PurposeCost);
            Assert.True(_camp.ChoosePurpose("a:merc").Ok);
            Assert.Equal(5000, _kit.World.Gold["main_hero"]);
            Assert.Equal(-0.15f, Percent(StatKeys.BandRecruitCost), 3);

            Assert.Equal(CampService.PurposeChangeGold, _camp.PurposeCost);
            Assert.Equal(CampFailure.SamePurpose, _camp.ChoosePurpose("a:merc").Failure);
            Assert.Equal(CampFailure.PurposeCooldown, _camp.ChoosePurpose("a:explorer").Failure);
            Assert.Equal(Year, _camp.PurposeCooldownLeft, 3);

            _kit.Clock.Now += Year;
            Assert.Equal(0, _camp.PurposeCooldownLeft);
            Assert.True(_camp.ChoosePurpose("a:explorer").Ok);
            Assert.Equal(5000 - CampService.PurposeChangeGold, _kit.World.Gold["main_hero"]);
            Assert.Equal(0f, Percent(StatKeys.BandRecruitCost));
            Assert.Equal(0.05f, Percent(StatKeys.PartySpeed), 3);
        }

        [Fact]
        public void AChangeOfPurposeNeedsTheGold()
        {
            _camp.ChoosePurpose("a:merc");
            _kit.Clock.Now += Year;
            _kit.World.Gold["main_hero"] = 100;

            Assert.Equal(CampFailure.NotEnoughGold, _camp.ChoosePurpose("a:explorer").Failure);
            Assert.Equal("a:merc", _state.PurposeId);
        }

        [Fact]
        public void ResettingTheCooldownLetsThePurposeChangeNow()
        {
            _camp.ChoosePurpose("a:merc");

            _camp.ResetPurposeCooldown();

            Assert.Equal(0, _camp.PurposeCooldownLeft);
            Assert.True(_camp.ChoosePurpose("a:explorer").Ok);
        }

        [Fact]
        public void AnUpcomingPurposeGivesNoBonusYet()
        {
            Assert.True(_camp.ChoosePurpose("a:scholar").Ok);

            Assert.Equal(0f, Percent(StatKeys.PartySpeed));
            Assert.Equal("a:scholar", _camp.Purpose!.Id);
        }

        [Fact]
        public void ApplyingTwiceDoesntStackAndClearingTakesOnlyCampBonuses()
        {
            _kit.Modifiers.Add(new Modifier(StatKeys.PartySpeed, 0.1f, ModifierKind.Percent, "other:source", "Other"));
            _camp.SetTier("a:wagons", 1);
            _camp.ChoosePurpose("a:explorer");

            _camp.ApplyModifiers();
            _camp.ApplyModifiers();

            Assert.Equal(0.25f, Percent(StatKeys.ProvisionsCapacity), 3);
            Assert.Equal(0.15f, Percent(StatKeys.PartySpeed), 3);

            Assert.Equal(2, _camp.ClearModifiers());
            Assert.Equal(0.1f, Percent(StatKeys.PartySpeed), 3);
            Assert.Equal(0f, Percent(StatKeys.ProvisionsCapacity));
        }

        [Fact]
        public void ALandedCompanysCampGivesAShareOfItsBonusesUnderAFadingName()
        {
            _camp.SetTier("a:wagons", 1);
            _camp.SetTier("a:lodge", 1);
            _camp.ChoosePurpose("a:explorer");

            _camp.ApplyModifiers(0.5f, name => name + " (fading)");

            Assert.Equal(0.125f, Percent(StatKeys.ProvisionsCapacity), 3);
            Assert.Equal(0.025f, Percent(StatKeys.PartySpeed), 3);
            Assert.Equal(0.5f, _kit.Modifiers.Calculate(StatKeys.MapSight).FlatTotal, 3);
            Assert.All(_kit.Modifiers.GetActive(), m => Assert.EndsWith(" (fading)", m.SourceName));

            // Back on the road the bonuses are whole again under their own names.
            _camp.ApplyModifiers();
            Assert.Equal(0.25f, Percent(StatKeys.ProvisionsCapacity), 3);
            Assert.DoesNotContain(_kit.Modifiers.GetActive(), m => m.SourceName.EndsWith(" (fading)"));
        }

        [Fact]
        public void AFadedCampGivesNothingButKeepsWhatWasBuilt()
        {
            _camp.SetTier("a:wagons", 1);
            _camp.ApplyModifiers();

            _camp.ApplyModifiers(0f, name => name);

            Assert.Empty(_kit.Modifiers.GetActive());
            Assert.Equal(1, _camp.TierOf("a:wagons"));
        }
    }

    public class CampMathTests
    {
        [Theory]
        [InlineData(10, 10, 1f)]
        [InlineData(10, 25, 0.5f)]
        [InlineData(10, 37, 0.1f)]
        [InlineData(10, 40, 0f)]
        [InlineData(10, 400, 0f)]
        [InlineData(10, 5, 1f)]
        public void ALandedCampFadesEvenlyOverThirtyDays(double landed, double now, float expected)
        {
            Assert.Equal(expected, CampService.FadeShare(landed, now), 3);
        }

        [Theory]
        [InlineData(10, 10, 0.25f, 1f)]
        [InlineData(10, 25, 0.25f, 0.5f)]
        [InlineData(10, 38, 0.25f, 0.25f)]
        [InlineData(10, 400, 0.25f, 0.25f)]
        [InlineData(10, 20, 0.25f, 0.667f)]
        public void TheFadeStopsAtThePermanentShare(double landed, double now, float floor, float expected)
        {
            Assert.Equal(expected, CampService.FadeShare(landed, now, floor), 3);
        }

        [Fact]
        public void AnyNonAdventurerKeepsAQuarterOfTheCamp()
        {
            Assert.Equal(0.25f, CampService.PermanentShare);
        }

        [Theory]
        [InlineData(0.9f, 0f, 0.9f)]
        [InlineData(0.9f, -0.5f, 0.95f)]
        [InlineData(0.9f, -1f, 1f)]
        [InlineData(0.9f, -2f, 1f)]
        [InlineData(0.9f, 1f, 0.8f)]
        [InlineData(1f, -0.5f, 1f)]
        [InlineData(0f, 0.5f, 0f)]
        public void BattleDeathsScaleTheChanceOfDying(float survival, float percent, float expected)
        {
            Assert.Equal(expected, CampMath.SurvivalWithDeaths(survival, percent), 4);
        }

        [Theory]
        [InlineData(100f, 0.2f, 120f)]
        [InlineData(100f, 0f, 100f)]
        [InlineData(100f, -2f, 0f)]
        public void ScaledNeverGoesBelowZero(float value, float percent, float expected)
        {
            Assert.Equal(expected, CampMath.Scaled(value, percent), 4);
        }

        [Theory]
        [InlineData(0, 0, 3, 1)]   // nothing clicked, nothing built: level 1
        [InlineData(0, 1, 3, 1)]   // nothing clicked: the level built now
        [InlineData(0, 3, 3, 3)]   // fully built: the top level
        [InlineData(1, 2, 3, 1)]   // a built level can be looked at
        [InlineData(3, 0, 3, 3)]   // so can one further ahead
        [InlineData(4, 1, 3, 1)]   // out of range falls back to the level built now
        [InlineData(2, 0, 0, 0)]   // no levels at all
        public void TheDetailPanelShowsTheClickedLevel(int clicked, int built, int max, int expected)
        {
            Assert.Equal(expected, CampMath.ViewedTier(clicked, built, max));
        }

        [Theory]
        [InlineData(null, 6, true)]
        [InlineData("loa:mercenary", 6, false)]
        [InlineData(null, 0, false)]   // nothing to choose: don't ask
        public void TheCompanyIsAskedForAPurposeOnlyWhenItHasNone(string? purpose, int count, bool expected)
        {
            Assert.Equal(expected, CampMath.NeedsPurpose(purpose, count));
        }
    }

    /// <summary>U01: the central building's tiers give the slots other buildings need.</summary>
    public class CampSlotTests : IDisposable
    {
        internal const string Content =
            "<Upgrade id=\"a:tent\" order=\"0\" central=\"true\" art=\"ModA/Art/tent\" name=\"{=a_t}Tent\">\n"
            + "  <Tier gold=\"100\" days=\"1\"><Modifier stat=\"camp_slots\" value=\"1\" kind=\"flat\"/></Tier>\n"
            + "  <Tier gold=\"100\" days=\"1\"><Modifier stat=\"camp_slots\" value=\"2\" kind=\"flat\"/></Tier>\n"
            + "</Upgrade>\n"
            + "<Upgrade id=\"a:wagons\" order=\"10\" name=\"{=a_w}Wagons\">\n"
            + "  <Tier gold=\"100\" days=\"1\"><Modifier stat=\"provisions_capacity\" value=\"0.25\"/></Tier>\n"
            + "  <Tier gold=\"100\" days=\"1\"><Modifier stat=\"provisions_capacity\" value=\"0.5\"/></Tier>\n"
            + "</Upgrade>\n"
            + "<Upgrade id=\"a:lodge\" order=\"20\" name=\"{=a_l}Lodge\">\n"
            + "  <Tier gold=\"100\" days=\"1\"><Modifier stat=\"map_sight\" value=\"1\" kind=\"flat\"/></Tier>\n"
            + "</Upgrade>\n"
            + "<Upgrade id=\"a:chest\" order=\"30\" name=\"{=a_c}Chest\">\n"
            + "  <Tier gold=\"100\" days=\"1\"><Modifier stat=\"battle_gold\" value=\"0.1\"/></Tier>\n"
            + "</Upgrade>";

        private readonly CampPack _pack = new CampPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly CampState _state = new CampState();
        private readonly CampService _camp;

        public CampSlotTests()
        {
            var set = _pack.Load(Content);
            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            _camp = new CampService(_state, set.CampUpgrades, set.CampPurposes, _kit.World, _kit.Modifiers, _kit.Clock, 84);
            _kit.World.Gold["main_hero"] = 5000;
        }

        public void Dispose() => _pack.Dispose();

        private CampFailure Why(string id) => _camp.Choice(_camp.FindUpgrade(id)!).Failure;

        [Fact]
        public void TheCentralBuildingIsReadWithItsArt()
        {
            var tent = _camp.Central;
            Assert.NotNull(tent);
            Assert.Equal("a:tent", tent!.Id);
            Assert.Equal("ModA/Art/tent", tent.Art);
            Assert.True(_camp.UsesSlots);
        }

        [Fact]
        public void ABareCampHasOneSlot()
        {
            Assert.Equal(1, _camp.SlotCount);
            Assert.True(_camp.StartBuild("a:wagons").Ok);
            _camp.FinishNow();

            Assert.Equal(1, _camp.UsedSlots);
            Assert.Equal(CampFailure.NoFreeSlot, Why("a:lodge"));
            Assert.Equal(CampFailure.NoFreeSlot, _camp.StartBuild("a:lodge").Failure);
        }

        [Fact]
        public void ABuildingInASlotCanStillBeRaised()
        {
            _camp.SetTier("a:wagons", 1);
            Assert.Equal(CampFailure.None, Why("a:wagons"));
            Assert.True(_camp.StartBuild("a:wagons").Ok);
        }

        [Fact]
        public void TheCentralBuildingTakesNoSlotAndGivesMore()
        {
            _camp.SetTier("a:wagons", 1);
            Assert.Equal(CampFailure.None, Why("a:tent"));
            _camp.StartBuild("a:tent");
            _camp.FinishNow();

            Assert.Equal(2, _camp.SlotCount);
            Assert.Equal(1, _camp.UsedSlots);
            Assert.Equal(CampFailure.None, Why("a:lodge"));

            _camp.SetTier("a:tent", 2);
            Assert.Equal(3, _camp.SlotCount);
        }

        [Fact]
        public void ANewCampStartsWithTheCentralBuildingsFirstLevel()
        {
            Assert.True(_camp.SetUpCentral(oldLayout: false));
            Assert.Equal(1, _state.TierOf("a:tent"));
            Assert.False(_camp.SetUpCentral(oldLayout: false));
            Assert.Equal(1, _state.TierOf("a:tent"));
        }

        [Fact]
        public void AnOldSavesCentralLevelsMoveUpOneToKeepItsSlots()
        {
            _camp.SetTier("a:tent", 1);
            Assert.True(_camp.SetUpCentral(oldLayout: true));
            Assert.Equal(2, _state.TierOf("a:tent"));

            // Never past the last level.
            Assert.True(_camp.SetUpCentral(oldLayout: true));
            Assert.Equal(2, _state.TierOf("a:tent"));
        }

        [Fact]
        public void AnOldSavesCentralBuildMovesUpOneToo()
        {
            _state.Load(null, "a:tent", 1, 1, 100, null, -1);
            Assert.True(_camp.SetUpCentral(oldLayout: true));
            Assert.Equal(1, _state.TierOf("a:tent"));
            Assert.Equal(2, _state.Build!.Tier);
            Assert.Equal(100, _state.Build.GoldPaid);
        }

        [Fact]
        public void ShippedCampHasAFourLevelTentAndFiveLevelBuildings()
        {
            ContentSet? set = null;
            for (var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory); dir != null && set == null; dir = dir.Parent)
            {
                if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "LOA.sln")))
                {
                    var source = new PackSource("LOA", System.IO.Path.Combine(dir.FullName, "src", "LOA.Content", "ModuleData", "LOA"));
                    set = new ContentLoader(LOA.Services.Scripting.ScriptTypeRegistry.CreateDefault()).Load(new[] { source });
                }
            }

            Assert.NotNull(set);
            foreach (var upgrade in set.CampUpgrades.Entries.Select(e => e.Value))
            {
                Assert.Equal(upgrade.Central ? 4 : 5, upgrade.Tiers.Count);
            }

            var tent = set.CampUpgrades.Find("loa:command_tent")!;
            Assert.Equal(0, tent.Tiers[0].Gold);
            Assert.Contains(tent.Tiers[2].Modifiers, m => m.Stat == StatKeys.CompanionLimit && m.Value == 1);
            Assert.Contains(tent.Tiers[3].Modifiers, m => m.Stat == StatKeys.CompanionHitPoints && m.Value == 20);
            Assert.Contains(tent.Tiers[3].Modifiers, m => m.Stat == StatKeys.CompanionSkillXp && m.Value == 0.5f);

            foreach (var culture in new[] { "empire", "sturgia", "aserai", "vlandia", "battania", "khuzait", "any" })
            {
                Assert.Contains(set.CampCultureNames.Entries, e => e.Value.Culture == culture && e.Value.FirstWords.Count > 0 && e.Value.SecondWords.Count > 0);
            }
        }

        [Fact]
        public void AFirstTierUnderWayTakesItsSlot()
        {
            _camp.SetTier("a:tent", 1);
            _camp.StartBuild("a:wagons");

            Assert.Equal(new[] { "a:wagons" }, _camp.SlottedUpgrades.Select(u => u.Id).ToArray());
            _camp.CancelBuild();
            Assert.Equal(0, _camp.UsedSlots);
        }

        [Fact]
        public void AnOldCampOverTheLimitKeepsItsBuildings()
        {
            _camp.SetTier("a:wagons", 1);
            _camp.SetTier("a:lodge", 1);

            Assert.Equal(2, _camp.UsedSlots);
            Assert.Equal(1, _camp.TierOf("a:lodge"));
            Assert.Equal(CampFailure.NoFreeSlot, Why("a:chest"));
            Assert.Equal(CampFailure.None, Why("a:wagons"));
        }

        [Fact]
        public void TheSlotsShowWithTheTentsName()
        {
            _camp.SetTier("a:tent", 1);
            var modifier = Assert.Single(_camp.SlotBreakdown.Modifiers);
            Assert.Equal("{=a_t}Tent", modifier.SourceName);
        }
    }

    public class ShippedCampTests
    {
        [Fact]
        public void LoaShipsACentralTentFiveBuildingsAndSixPurposes()
        {
            var repo = AppContext.BaseDirectory;
            while (repo != null && !File.Exists(Path.Combine(repo, "LOA.sln")))
            {
                repo = Path.GetDirectoryName(repo);
            }

            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(repo!, "src", "LOA.Content", "ModuleData", "LOA")) });

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal(6, set.CampUpgrades.Entries.Count());
            Assert.Single(set.CampUpgrades.Entries, e => e.Value.Central);
            Assert.All(set.CampUpgrades.Entries, e => Assert.NotNull(e.Value.Art));
            Assert.All(set.CampUpgrades.Entries, e => Assert.True(File.Exists(Path.Combine(repo, "src", "LOA.Core", "_Module", e.Value.Art!.Substring("LOA/".Length) + ".png")), e.Value.Art));
            Assert.Equal(6, set.CampPurposes.Entries.Count());
            Assert.DoesNotContain(set.CampPurposes.Entries, e => e.Value.Upcoming);
            Assert.All(set.CampPurposes.Entries, e => Assert.NotEmpty(e.Value.Modifiers));
            Assert.All(set.CampPurposes.Entries, e => Assert.True(e.Value.FirstWords.Count >= 3 && e.Value.SecondWords.Count >= 3, e.Value.Id));
            Assert.All(set.CampPurposes.Entries, e => Assert.All(e.Value.FirstWords.Concat(e.Value.SecondWords),
                w => Assert.StartsWith("{=loa_camp_name_", w, StringComparison.Ordinal)));
            Assert.Contains(set.CampPurposes.Find("loa:legitimist")!.FirstWords, w => w.EndsWith("}Royal", StringComparison.Ordinal));
            Assert.All(set.CampPurposes.Entries, e => Assert.Single(e.Value.OpensBands));
            Assert.True(set.CampPurposes.Find("loa:legitimist")!.OpensBands[0].OwnCulture);
            Assert.Equal("sea", set.CampPurposes.Find("loa:freebooter")!.OpensBands[0].Group);
            Assert.All(set.CampUpgrades.Entries, e => Assert.All(e.Value.Tiers, t => Assert.NotEmpty(t.Modifiers)));

            var attachments = set.CampUpgrades.Entries.SelectMany(e => e.Value.Attachments).ToList();
            // Batch 2 note 3: every building offers at least six attachments, more than its five levels can hold.
            Assert.All(set.CampUpgrades.Entries.Where(e => !e.Value.Central), e => Assert.True(e.Value.Attachments.Count >= 6, e.Value.Id));
            Assert.All(attachments, a => Assert.NotEmpty(a.Modifiers));
            // A picture not drawn yet falls back to attachment/default, but must have its row in docs/art-needed.md.
            var artNeeded = File.ReadAllText(Path.Combine(repo, "docs", "art-needed.md"));
            Assert.All(attachments, a => Assert.True(a.Art != null
                && (File.Exists(Path.Combine(repo, "src", "LOA.Core", "_Module", a.Art.Substring("LOA/".Length) + ".png"))
                    || artNeeded.Contains(a.Art.Substring("LOA/".Length) + ".png")), a.Id));
            Assert.All(attachments.Where(a => a.Purpose != null), a => Assert.NotNull(set.CampPurposes.Find(a.Purpose!)));

            var officers = set.CampOfficers.Entries.Select(e => e.Value).ToList();
            // 10 posts, then the 7 combat posts of batch 5.
            Assert.Equal(19, officers.Count);
            Assert.All(officers.SelectMany(o => o.Purposes), p => Assert.NotNull(set.CampPurposes.Find(p)));
            var messenger = Assert.Single(officers, officer => officer.SendsMessages);
            Assert.Equal("loa:messenger", messenger.Id);
            Assert.Equal("loa:command_tent", messenger.UpgradeId);
            Assert.Equal(1, messenger.Tier);
            Assert.All(officers, o => Assert.True(o.Art != null
                && (File.Exists(Path.Combine(repo, "src", "LOA.Core", "_Module", o.Art.Substring("LOA/".Length) + ".png"))
                    || artNeeded.Contains(o.Art.Substring("LOA/".Length) + ".png")), o.Id));
            Assert.All(attachments.Where(a => a.Officer != null), a => Assert.NotNull(set.CampOfficers.Find(a.Officer!)));
            Assert.All(officers, o => Assert.True(o.UpgradeId != null || attachments.Any(a => a.Officer == o.Id), o.Id + " has nothing to open it"));
            Assert.True(File.Exists(Path.Combine(repo, "src", "LOA.Core", "_Module", "LoaArt", "officer", "default.png")));
            Assert.True(File.Exists(Path.Combine(repo, "src", "LOA.Core", "_Module", "LoaArt", "attachment", "default.png")));
        }
    }
}
