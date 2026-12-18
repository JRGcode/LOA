using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Camp;
using LOA.Services.Scripting;
using LOA.Systems.Artifacts;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The town and inventory calls in memory, so artifact rules run without the game.</summary>
    internal sealed class FakeArtifactWorld : IArtifactWorld, IArtifactSmithWorld, IArtifactLocation
    {
        public bool Town { get; set; } = true;

        public string? LocalCultureId { get; set; } = "sturgia";

        public List<string> Items { get; } = new List<string>();

        public bool InTown() => Town;

        public string? AvailableSmithTown { get; set; }

        public bool GiveItem(string itemId)
        {
            Items.Add(itemId);
            return true;
        }
    }

    /// <summary>C12: artifact content, granting, rolls, slots, wear, repairs, fame, saving and scripts.</summary>
    public class ArtifactTests : IDisposable
    {
        private const string Content =
            "<ArtifactType id=\"a:helm\" slot=\"helmet\" art=\"T/art/helm\" name=\"{=a_helm}Helm\">"
            + "<Roll stat=\"party_morale\" min=\"2\" max=\"4\" kind=\"flat\"/>"
            + "<Roll stat=\"party_speed\" min=\"0.02\" max=\"0.04\"/>"
            + "<Roll stat=\"map_sight\" min=\"0.04\" max=\"0.08\"/>"
            + "<Roll stat=\"party_healing\" min=\"0.05\" max=\"0.1\"/>"
            + "<Roll stat=\"battle_loot\" min=\"0.05\" max=\"0.1\"/>"
            + "</ArtifactType>"
            + "<ArtifactType id=\"a:standard\" slot=\"banner\" name=\"{=a_standard}Standard\">"
            + "<Roll stat=\"party_morale\" min=\"2\" max=\"4\" kind=\"flat\"/>"
            + "</ArtifactType>"
            + "<Artifact id=\"a:helm_common\" type=\"a:helm\" rarity=\"common\"/>"
            + "<Artifact id=\"a:helm_masterwork\" type=\"a:helm\" rarity=\"masterwork\"/>"
            + "<Artifact id=\"a:helm_famed\" type=\"a:helm\" rarity=\"famed\"/>"
            + "<Artifact id=\"a:helm_illustrious\" type=\"a:helm\" rarity=\"illustrious\"/>"
            + "<Artifact id=\"a:wolf_helm\" type=\"a:helm\" rarity=\"famed\" name=\"{=a_wolf}The Wolf Helm\" story=\"{=a_wolf_story}Worn by a raider king.\" item=\"battania_helmet_a\" art=\"T/art/wolf\">"
            + "<Modifier stat=\"party_morale\" value=\"5\" kind=\"flat\"/>"
            + "<Modifier stat=\"party_speed\" value=\"0.05\"/>"
            + "</Artifact>"
            + "<Artifact id=\"a:standard_common\" type=\"a:standard\" rarity=\"common\"/>"
            + "<ArtifactNames id=\"a:names_sturgia\" culture=\"sturgia\" adjective=\"{=a_sturgian}Sturgian\"><Word text=\"{=a_bear}Bear\"/></ArtifactNames>"
            + "<ArtifactNames id=\"a:names_any\" culture=\"any\"><Word text=\"{=a_iron}Iron\"/></ArtifactNames>";

        private readonly XmlPack _pack = new XmlPack();
        private readonly FakeWorld _world = new FakeWorld();
        private readonly FakeClock _clock = new FakeClock();
        private readonly FakeArtifactWorld _artifactWorld = new FakeArtifactWorld();
        private readonly ArtifactState _state = new ArtifactState();
        private readonly PrestigeStore _prestige = new PrestigeStore();
        private readonly ModifierService _modifiers;
        private ContentSet _set;

        public ArtifactTests()
        {
            _modifiers = new ModifierService(_clock);
            _world.Cultures["main_hero"] = "sturgia";
            _set = Use(Content);
        }

        public void Dispose() => _pack.Dispose();

        private ContentSet Use(string body)
        {
            var set = _pack.Load(("Artifacts", body));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            return set;
        }

        private ArtifactService Service(int seed = 7, bool enabled = true, double daysInYear = LoaServices.DefaultDaysInYear) =>
            new ArtifactService(_state, _set.ArtifactTypes, _set.Artifacts, _set.ArtifactNames,
                _world, _artifactWorld, _modifiers, _prestige, new SeededRandom(seed), _clock, null, enabled, daysInYear);

        [Fact]
        public void CommonFindsFavorTheRegionAndCanBeImports()
        {
            _set = Use(Content + "<ArtifactNames id=\"a:names_battania\" culture=\"battania\" adjective=\"{=a_battanian}Battanian\"><Word text=\"{=a_stag}Stag\"/></ArtifactNames>");
            _artifactWorld.LocalCultureId = "battania";
            var service = Service(seed: 17);
            var finds = Enumerable.Range(0, 40).Select(_ => service.Grant("a:helm_common", "test").Artifact!.Adjective).ToList();

            Assert.True(finds.Count(adjective => adjective == "{=a_battanian}Battanian") > 20);
            Assert.Contains("{=a_sturgian}Sturgian", finds);
            Assert.Equal("{=a_sturgian}Sturgian", service.Grant("a:helm_famed", "test").Artifact!.Adjective);
        }

        [Fact]
        public void SmithOffersThreeArtifactsAndOnlyChargesForAnAvailablePurchase()
        {
            var service = Service();
            Assert.Empty(service.RollSmithStock("smith", 0.10f, 0.02f));
            _artifactWorld.AvailableSmithTown = "town_a";

            var stock = service.RollSmithStock("smith", 0.10f, 0.02f);

            Assert.Equal(3, stock.Count);
            Assert.Equal(3, stock.Select(artifact => artifact.Id).Distinct().Count());
            Assert.NotEqual(stock[0].TypeId, stock[1].TypeId);
            Assert.Empty(service.Owned);
            var price = service.SmithPrice(stock[0]);
            _world.Gold["main_hero"] = price - 1;
            Assert.False(service.BuyFromSmith(stock[0], price, "town_a"));
            _world.Gold["main_hero"] = price;
            Assert.False(service.BuyFromSmith(stock[0], price, "town_b"));
            Assert.True(service.BuyFromSmith(stock[0], price, "town_a"));
            Assert.Equal(0, _world.Gold["main_hero"]);
            Assert.Same(stock[0], Assert.Single(service.Owned));
            Assert.False(service.BuyFromSmith(stock[0], price, "town_a"));
        }

        [Fact]
        public void SmithRarityUsesTheConfiguredChances()
        {
            var service = Service();
            _artifactWorld.AvailableSmithTown = "town_a";
            Assert.All(service.RollSmithStock("smith", 0f, 0f), a => Assert.Equal(ArtifactRarity.Common, a.Rarity));
            Assert.All(service.RollSmithStock("smith", 1f, 0f), a => Assert.Equal(ArtifactRarity.Famed, a.Rarity));
            Assert.All(service.RollSmithStock("smith", 0f, 1f), a => Assert.Equal(ArtifactRarity.Masterwork, a.Rarity));
        }

        private ArtifactInstance Grant(ArtifactService service, string id)
        {
            var result = service.Grant(id, "test");
            Assert.True(result.Ok, result.Failure.ToString());
            return result.Artifact!;
        }

        // Loading

        [Fact]
        public void ContentLoadsTypesArtifactsAndNames()
        {
            Assert.Equal(2, _set.ArtifactTypes.Entries.Count());
            // Five written, plus the standard's generated masterwork, famed and illustrious (the helm's four are written).
            Assert.Equal(9, _set.Artifacts.Entries.Count());
            var wolf = _set.Artifacts.Find("a:wolf_helm")!;
            Assert.True(wolf.IsUnique);
            Assert.Equal(ArtifactRarity.Famed, wolf.Rarity);
            Assert.Equal(2, wolf.Bonuses.Count);
            Assert.False(_set.Artifacts.Find("a:helm_common")!.IsUnique);
            Assert.Equal(ArtifactSlots.Helmet, _set.ArtifactTypes.Find("a:helm")!.Slot);
        }

        [Theory]
        [InlineData("<ArtifactType id=\"a:x\" name=\"{=x}X\"><Roll stat=\"party_speed\" min=\"0.1\" max=\"0.2\"/></ArtifactType>")]
        [InlineData("<ArtifactType id=\"a:x\" slot=\"boots\"><Roll stat=\"party_speed\" min=\"0.1\" max=\"0.2\"/></ArtifactType>")]
        [InlineData("<ArtifactType id=\"a:x\" slot=\"helmet\"><Roll stat=\"party_speed\" min=\"0.1\" max=\"-0.2\"/></ArtifactType>")]
        [InlineData("<ArtifactType id=\"a:x\" slot=\"helmet\"><Roll stat=\"party_speed\"/></ArtifactType>")]
        [InlineData("<Artifact id=\"a:x\" rarity=\"common\"/>")]
        [InlineData("<Artifact id=\"a:x\" type=\"a:helm\" rarity=\"legendary\"/>")]
        [InlineData("<ArtifactNames id=\"a:x\"><Word text=\"{=w}W\"/></ArtifactNames>")]
        [InlineData("<ArtifactNames id=\"a:x\" culture=\"any\"/>")]
        [InlineData("<Relic id=\"a:x\"/>")]
        [InlineData("<Artifact id=\"NoNamespace\" type=\"a:helm\"/>")]
        public void BadContentIsAnErrorWithItsLine(string body)
        {
            var set = _pack.Load(("Artifacts", Content + "\n" + body));

            Assert.True(set.ErrorCount > 0);
            Assert.All(set.Issues.Where(i => !i.IsWarning), i => Assert.Equal(4, i.Line));
        }

        [Fact]
        public void AnArtifactCanCarryAStoryAndItsStoryOnlyRecordsWhenItWasFound()
        {
            // Batch 4 note 3.
            Assert.Equal("{=a_wolf_story}Worn by a raider king.", _set.Artifacts.Find("a:wolf_helm")!.Story);
            Assert.Null(_set.Artifacts.Find("a:helm_common")!.Story);

            var service = Service();
            var wolf = Grant(service, "a:wolf_helm");
            Assert.Equal("{=a_wolf_story}Worn by a raider king.", service.StoryOf(wolf));
            Assert.Equal(ArtifactEvents.Found, Assert.Single(wolf.History).Kind);
        }

        [Fact]
        public void AnArtifactOfAMissingTypeIsDropped()
        {
            var set = _pack.Load(("Artifacts", Content + "<Artifact id=\"a:lost\" type=\"a:boots\"/>"));

            Assert.Null(set.Artifacts.Find("a:lost"));
            Assert.Contains(set.Issues, i => i.Message.Contains("a:boots"));
        }

        [Fact]
        public void EveryTypeThatRollsGetsAnArtifactPerRarity()
        {
            var set = _pack.Load(("Artifacts", Content + "<ArtifactType id=\"a:empty\" slot=\"trinket\"/>"));

            Assert.Equal(0, set.ErrorCount);
            foreach (var rarity in new[] { "common", "masterwork", "famed", "illustrious" })
            {
                var standard = set.Artifacts.Find("a:standard_" + rarity)!;
                Assert.Equal("a:standard", standard.TypeId);
                Assert.Equal(rarity, standard.Rarity.ToString().ToLowerInvariant());
                Assert.False(standard.IsUnique);
            }

            // A type with no rolls would give nothing, so it gets none.
            Assert.Null(set.Artifacts.Find("a:empty_common"));
            Assert.Equal("a:helm_famed", ArtifactDefinitions.RarityArtifactId("a:helm", ArtifactRarity.Famed));
        }

        [Fact]
        public void AWrittenArtifactWinsOverTheGeneratedOne()
        {
            var set = _pack.Load(("Artifacts", Content.Replace("<Artifact id=\"a:helm_famed\" type=\"a:helm\" rarity=\"famed\"/>",
                "<Artifact id=\"a:helm_famed\" type=\"a:helm\" rarity=\"famed\" culture=\"sturgia\"/>")));

            Assert.Equal("sturgia", set.Artifacts.Find("a:helm_famed")!.Culture);
            Assert.False(set.Artifacts.Find("a:helm_famed")!.IsGenerated);
            Assert.True(set.Artifacts.Find("a:standard_famed")!.IsGenerated);
        }

        [Fact]
        public void ASwitchedOffTypeTakesItsGeneratedArtifactsWithIt()
        {
            var set = _pack.Load(("Artifacts", "<ArtifactType id=\"a:oak\" slot=\"banner\" setting=\"calradia\"><Roll stat=\"party_morale\" min=\"2\" max=\"4\" kind=\"flat\"/></ArtifactType>"));
            Assert.NotNull(set.Artifacts.Find("a:oak_common"));

            var off = _pack.Load(new[] { SettingFilter.Calradia }, ("Artifacts", "<ArtifactType id=\"a:oak\" slot=\"banner\" setting=\"calradia\"><Roll stat=\"party_morale\" min=\"2\" max=\"4\" kind=\"flat\"/></ArtifactType>"));
            Assert.Null(off.Artifacts.Find("a:oak_common"));
            Assert.Equal(0, off.ErrorCount);
        }

        [Fact]
        public void AnArtifactWithNothingToGiveIsDropped()
        {
            var set = _pack.Load(("Artifacts", Content + "<ArtifactType id=\"a:empty\" slot=\"trinket\"/><Artifact id=\"a:dud\" type=\"a:empty\"/>"));

            Assert.Null(set.Artifacts.Find("a:dud"));
        }

        [Fact]
        public void AnUnknownStatIsAWarningOnly()
        {
            var set = _pack.Load(("Artifacts", Content + "<ArtifactType id=\"a:odd\" slot=\"trinket\"><Roll stat=\"luck\" min=\"1\" max=\"2\" kind=\"flat\"/></ArtifactType>"));

            Assert.Equal(0, set.ErrorCount);
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("luck"));
        }

        // Granting

        [Fact]
        public void AUniqueArtifactKeepsItsNameAndBonusesAndGivesItsItem()
        {
            var service = Service();
            var wolf = Grant(service, "a:wolf_helm");

            Assert.Equal("The Wolf Helm", service.NameOf(wolf));
            Assert.Equal(2, wolf.Bonuses.Count);
            Assert.Equal(5f, wolf.Bonuses[0].Value);
            Assert.False(wolf.Equipped);
            Assert.Equal(ArtifactInstance.FullDurability, wolf.Durability);
            Assert.Equal(_clock.Now, wolf.DayGained);
            Assert.Equal(new[] { "battania_helmet_a" }, _artifactWorld.Items);
            Assert.Equal(ArtifactEvents.Found, Assert.Single(wolf.History).Kind);
            Assert.Contains(wolf, _state.NewlyFound);
        }

        [Fact]
        public void AUniqueArtifactCanBeOwnedOnce()
        {
            var service = Service();
            Grant(service, "a:wolf_helm");

            Assert.Equal(ArtifactFailure.AlreadyOwned, service.Grant("a:wolf_helm", "test").Failure);
            Assert.True(service.Grant("a:helm_common", "test").Ok);
            Assert.True(service.Grant("a:helm_common", "test").Ok);
        }

        [Fact]
        public void GrantFailsForUnknownContentOrWhenSwitchedOff()
        {
            Assert.Equal(ArtifactFailure.NotFound, Service().Grant("a:nothing", "test").Failure);
            Assert.Equal(ArtifactFailure.Disabled, Service(enabled: false).Grant("a:helm_common", "test").Failure);
            Assert.Empty(_state.Artifacts);
        }

        [Fact]
        public void AGeneratedNameUsesThePlayersCultureWords()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");

            Assert.Equal("{=a_sturgian}Sturgian", helm.Adjective);
            Assert.Contains(helm.Word, new[] { "{=a_bear}Bear", "{=a_iron}Iron" });
            Assert.StartsWith("Fine Sturgian Helm of the ", service.NameOf(helm));
            var reloaded = new ArtifactState();
            Assert.Equal(0, reloaded.Load(_state.Save()));
            Assert.Equal(service.NameOf(helm), service.NameOf(reloaded.Find(helm.Id)!));
        }

        [Fact]
        public void ACultureWithNoWordsBorrowsAnothers()
        {
            _world.Cultures["main_hero"] = "nord";
            var helm = Grant(Service(), "a:helm_common");

            Assert.Equal("{=a_sturgian}Sturgian", helm.Adjective);
        }

        [Theory]
        [InlineData("a:helm_common", 1)]
        [InlineData("a:helm_masterwork", 2)]
        [InlineData("a:helm_famed", 3)]
        [InlineData("a:helm_illustrious", 4)]
        public void RarerArtifactsRollMoreDifferentBonuses(string id, int rolls)
        {
            for (var seed = 1; seed <= 20; seed++)
            {
                _state.Clear();
                var artifact = Grant(Service(seed), id);
                Assert.Equal(rolls, artifact.Bonuses.Count);
                Assert.Equal(rolls, artifact.Bonuses.Select(b => b.Stat).Distinct().Count());
            }
        }

        [Fact]
        public void RollsStayInsideTheirRangeTimesTheRaritySize()
        {
            for (var seed = 1; seed <= 50; seed++)
            {
                _state.Clear();
                var artifact = Grant(Service(seed), "a:helm_illustrious");
                foreach (var bonus in artifact.Bonuses)
                {
                    var roll = _set.ArtifactTypes.Find("a:helm")!.Rolls.Single(r => r.Stat == bonus.Stat);
                    Assert.InRange(bonus.Value, roll.Min * 3f - 0.001f, roll.Max * 3f + 0.001f);
                }
            }
        }

        [Fact]
        public void RollValueRoundsPercentsAndKeepsFlatsWholeAndNonZero()
        {
            var percent = new ArtifactRoll("party_speed", 0.02f, 0.04f, ModifierKind.Percent);
            var flat = new ArtifactRoll("party_morale", 0.1f, 0.2f, ModifierKind.Flat);
            var negative = new ArtifactRoll("battle_deaths", -0.2f, -0.1f, ModifierKind.Flat);

            Assert.Equal(0.03f, ArtifactService.RollValue(percent, 1f, 0.5f), 3);
            Assert.Equal(0.09f, ArtifactService.RollValue(percent, 3f, 0.5f), 3);
            Assert.Equal(1f, ArtifactService.RollValue(flat, 1f, 0.5f));
            Assert.Equal(-1f, ArtifactService.RollValue(negative, 1f, 0.5f));
        }

        // Slots and bonuses

        [Fact]
        public void EquippingGivesBonusesWithTheArtifactsNameAndSwapsTheSlot()
        {
            var service = Service();
            var wolf = Grant(service, "a:wolf_helm");
            var plain = Grant(service, "a:helm_common");
            Assert.Equal(0f, _modifiers.Calculate(StatKeys.PartySpeed).ApplyTo(0f));

            var first = service.Equip(wolf.Id);
            Assert.True(first.Ok);
            Assert.Null(first.Replaced);
            var active = _modifiers.GetActive().Where(m => m.SourceId == ArtifactService.BonusSource(wolf.Id)).ToList();
            Assert.Equal(2, active.Count);
            Assert.All(active, m => Assert.Equal("The Wolf Helm", m.SourceName));
            Assert.Same(wolf, service.InSlot(ArtifactSlots.Helmet));

            var second = service.Equip(plain.Id);
            Assert.Same(wolf, second.Replaced);
            Assert.False(wolf.Equipped);
            Assert.Same(plain, service.InSlot(ArtifactSlots.Helmet));
            Assert.DoesNotContain(_modifiers.GetActive(), m => m.SourceId == ArtifactService.BonusSource(wolf.Id));
            Assert.Equal(ArtifactFailure.AlreadyEquipped, service.Equip(plain.Id).Failure);
        }

        [Fact]
        public void UnequipAndRemoveTakeTheBonusesAway()
        {
            var service = Service();
            var wolf = Grant(service, "a:wolf_helm");
            service.Equip(wolf.Id);

            Assert.True(service.Unequip(wolf.Id).Ok);
            Assert.DoesNotContain(_modifiers.GetActive(), m => m.SourceId == ArtifactService.BonusSource(wolf.Id));
            Assert.Equal(ArtifactFailure.NotEquipped, service.Unequip(wolf.Id).Failure);

            service.Equip(wolf.Id);
            Assert.True(service.Remove(wolf.Id).Ok);
            Assert.Empty(_state.Artifacts);
            Assert.DoesNotContain(_modifiers.GetActive(), m => m.SourceId.StartsWith(ArtifactService.SourcePrefix, StringComparison.Ordinal));
        }

        [Fact]
        public void PersonalAndCampSlotsAreSeparate()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            var standard = Grant(service, "a:standard_common");
            service.Equip(helm.Id);
            service.Equip(standard.Id);

            Assert.True(helm.Equipped);
            Assert.True(standard.Equipped);
            Assert.True(ArtifactSlots.IsCamp(standard.Slot));
            Assert.False(ArtifactSlots.IsCamp(helm.Slot));
        }

        [Fact]
        public void SwitchedOffClearsEveryBonus()
        {
            var on = Service();
            var wolf = Grant(on, "a:wolf_helm");
            on.Equip(wolf.Id);

            Service(enabled: false).Refresh();

            Assert.DoesNotContain(_modifiers.GetActive(), m => m.SourceId.StartsWith(ArtifactService.SourcePrefix, StringComparison.Ordinal));
        }

        // Wear and repair

        [Fact]
        public void OnlyEquippedArtifactsWearAndABrokenOneGivesNothing()
        {
            var service = Service();
            var worn = Grant(service, "a:helm_common");
            var stored = Grant(service, "a:standard_common");
            service.Equip(worn.Id);

            service.DailyTick();
            var dailyWear = 100d / LoaServices.DefaultDaysInYear;
            Assert.Equal(100d - dailyWear, worn.Durability, 3);
            Assert.Equal(100f, stored.Durability);

            service.BattleWear();
            Assert.Equal(100d - dailyWear - ArtifactService.BattleWearAmount, worn.Durability, 3);

            var broken = service.Wear(500f);
            Assert.Same(worn, Assert.Single(broken));
            Assert.True(worn.IsBroken);
            // Batch 4 note 3: breaking, repairing and improving are not written into its story.
            Assert.DoesNotContain(worn.History, h => h.Kind == ArtifactEvents.Broken);
            Assert.DoesNotContain(_modifiers.GetActive(), m => m.SourceId == ArtifactService.BonusSource(worn.Id));
            Assert.Empty(service.Wear(5f));
        }

        [Fact]
        public void ArtifactWearChangesHowFastTheyWear()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            service.Equip(helm.Id);
            _modifiers.Add(new Modifier(StatKeys.ArtifactWear, -0.5f, ModifierKind.Percent, "test:wear", "{=!}Test"));

            service.Wear(10f);

            Assert.Equal(95f, helm.Durability, 3);
        }

        [Theory]
        [InlineData("common", 1f, 84)]
        [InlineData("masterwork", 0.5f, 420)]
        [InlineData("famed", 0.25f, 1680)]
        [InlineData("illustrious", 0.1f, 4200)]
        public void ArtifactQualitySetsServiceLifeAndScalesBattleWear(string rarity, float battleFactor, int days)
        {
            var service = Service();
            var helm = Grant(service, "a:helm_" + rarity);
            Assert.Equal(days, service.RemainingServiceDays(helm));
            service.Equip(helm.Id);
            service.DailyTick();
            service.BattleWear();

            Assert.Equal(100d - 100d / days - ArtifactService.BattleWearAmount * battleFactor, helm.Durability, 4);
            _modifiers.Add(new Modifier(StatKeys.ArtifactWear, -1f, ModifierKind.Percent, "test:wear", "{=!}Test"));
            Assert.True(double.IsPositiveInfinity(service.RemainingServiceDays(helm)));
        }

        [Theory]
        [InlineData("common", 84, 84)]
        [InlineData("illustrious", 84, 4200)]
        [InlineData("common", 24, 24)]
        [InlineData("illustrious", 24, 1200)]
        public void ArtifactBreaksOnTheForecastDayEvenAcrossReloads(string rarity, int yearLength, int lifespan)
        {
            var service = Service(daysInYear: yearLength);
            var helm = Grant(service, "a:helm_" + rarity);
            service.Equip(helm.Id);
            Assert.Equal(lifespan, service.RemainingServiceDays(helm));
            for (var days = 1; days < lifespan; days++)
            {
                Assert.Empty(service.DailyTick());
                if (days == lifespan / 2)
                {
                    Assert.Equal(0, _state.Load(_state.Save()));
                    helm = Assert.Single(service.Owned);
                    Assert.Equal(lifespan - days, service.RemainingServiceDays(helm));
                }
            }

            Assert.Equal(1d, service.RemainingServiceDays(helm));
            Assert.Same(helm, Assert.Single(service.DailyTick()));
            Assert.Equal(0d, service.RemainingServiceDays(helm));
        }

        [Fact]
        public void RepairCostIsTheRaritysPriceForTheShareMissing()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            var wolf = Grant(service, "a:wolf_helm");
            Assert.Equal(0, service.RepairCost(helm));

            helm.Durability = 50f;
            wolf.Durability = 0f;

            Assert.Equal(125, service.RepairCost(helm));
            Assert.Equal(1500, service.RepairCost(wolf));
            _modifiers.Add(new Modifier(StatKeys.ArtifactRepairCost, -0.2f, ModifierKind.Percent, "test:smith", "{=!}Test"));
            Assert.Equal(100, service.RepairCost(helm));
        }

        [Fact]
        public void RepairNeedsATownAndTheGold()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            Assert.Equal(ArtifactFailure.NotDamaged, service.Repair(helm.Id).Failure);
            helm.Durability = 0f;
            _world.Gold["main_hero"] = 100;

            _artifactWorld.Town = false;
            Assert.Equal(ArtifactFailure.NotInTown, service.Repair(helm.Id).Failure);
            _artifactWorld.Town = true;
            Assert.Equal(ArtifactFailure.NotEnoughGold, service.Repair(helm.Id).Failure);

            _world.Gold["main_hero"] = 300;
            var done = service.Repair(helm.Id);
            Assert.True(done.Ok);
            Assert.Equal(250, done.Gold);
            Assert.Equal(50, _world.Gold["main_hero"]);
            Assert.Equal(100f, helm.Durability);
            Assert.DoesNotContain(helm.History, h => h.Kind == ArtifactEvents.Repaired);
        }

        [Fact]
        public void RepairAllRepairsEveryDamagedArtifactOrNone()
        {
            var service = Service();
            var first = Grant(service, "a:helm_common");
            var second = Grant(service, "a:helm_common");
            var whole = Grant(service, "a:helm_common");
            Assert.Equal(ArtifactFailure.NotDamaged, service.RepairAll().Failure);
            first.Durability = 0f;
            second.Durability = 50f;
            Assert.Equal(375, service.RepairAllCost());

            _artifactWorld.Town = false;
            _world.Gold["main_hero"] = 1000;
            Assert.Equal(ArtifactFailure.NotInTown, service.RepairAll().Failure);
            _artifactWorld.Town = true;
            _world.Gold["main_hero"] = 374;
            Assert.Equal(ArtifactFailure.NotEnoughGold, service.RepairAll().Failure);
            Assert.Equal(0f, first.Durability);

            _world.Gold["main_hero"] = 400;
            var done = service.RepairAll();
            Assert.True(done.Ok);
            Assert.Equal(2, done.Count);
            Assert.Equal(375, done.Gold);
            Assert.Equal(25, _world.Gold["main_hero"]);
            Assert.All(new[] { first, second, whole }, helm => Assert.Equal(100f, helm.Durability));
        }

        // Improving with Prestige (batch 2 note 9)

        [Fact]
        public void ImprovingSpendsRisingPrestigeAndRaisesTheBonuses()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            var first = helm.Bonuses[0].Value;
            Assert.Equal(40, ArtifactService.ImproveCost(helm));

            _artifactWorld.Town = false;
            _prestige.Load(1000f);
            Assert.Equal(ArtifactFailure.NotInTown, service.Improve(helm.Id).Failure);
            _artifactWorld.Town = true;
            _prestige.Load(10f);
            Assert.Equal(ArtifactFailure.NotEnoughPrestige, service.Improve(helm.Id).Failure);
            Assert.Equal(0, helm.Improvements);

            _prestige.Load(1000f);
            var done = service.Improve(helm.Id);
            Assert.True(done.Ok);
            Assert.Equal(40, done.Gold);
            Assert.Equal(960f, _prestige.Amount, 3);
            Assert.Equal(1, helm.Improvements);
            Assert.DoesNotContain(helm.History, h => h.Kind == ArtifactEvents.Improved);
            Assert.Equal(first * 1.15f, ArtifactService.BonusesOf(helm)[0].Value, 4);
            Assert.Equal(first, helm.Bonuses[0].Value, 4);
            Assert.Equal(80, ArtifactService.ImproveCost(helm));

            Assert.True(service.Improve(helm.Id).Ok);
            Assert.True(service.Improve(helm.Id).Ok);
            Assert.Equal(ArtifactService.MaxImprovements, helm.Improvements);
            Assert.Equal(0, ArtifactService.ImproveCost(helm));
            Assert.Equal(ArtifactFailure.FullyImproved, service.Improve(helm.Id).Failure);
            Assert.Equal(1000f - 40f - 80f - 120f, _prestige.Amount, 3);
        }

        [Fact]
        public void AnEquippedImprovedArtifactAddsTheRaisedBonus()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            Assert.True(service.Equip(helm.Id).Ok);
            var stat = helm.Bonuses[0].Stat;
            var before = _modifiers.Calculate(stat).ApplyTo(100f);
            Assert.True(service.Improve(helm.Id, force: true).Ok);
            var after = _modifiers.Calculate(stat).ApplyTo(100f);
            Assert.NotEqual(before, after);
        }

        [Fact]
        public void ImprovementsSurviveSaveAndOldLinesLoadAsNone()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            Assert.True(service.Improve(helm.Id, force: true).Ok);
            Assert.True(service.Improve(helm.Id, force: true).Ok);

            var lines = _state.Save();
            var copy = new ArtifactState();
            Assert.Equal(0, copy.Load(lines));
            Assert.Equal(2, copy.Find(helm.Id)!.Improvements);

            var old = lines.Select(l => l.StartsWith("A|", StringComparison.Ordinal) ? string.Join("|", l.Split('|').Take(15)) : l).ToList();
            var fromOld = new ArtifactState();
            Assert.Equal(0, fromOld.Load(old));
            Assert.Equal(0, fromOld.Find(helm.Id)!.Improvements);
        }

        // Selling (the notes batch after C25)

        [Fact]
        public void TheSellPriceFollowsRarityAndTypeValueAndHalvesWhenBroken()
        {
            var set = _pack.Load(("Artifacts", Content.Replace("<ArtifactType id=\"a:standard\" slot=\"banner\"", "<ArtifactType id=\"a:standard\" slot=\"banner\" value=\"1.5\"")));
            Assert.Equal(0, set.ErrorCount);
            Assert.Equal(1.5f, set.ArtifactTypes.Find("a:standard")!.Value);
            Assert.Equal(1f, set.ArtifactTypes.Find("a:helm")!.Value);

            var service = new ArtifactService(_state, set.ArtifactTypes, set.Artifacts, set.ArtifactNames,
                _world, _artifactWorld, _modifiers, _prestige, new SeededRandom(7), _clock, null, true);
            var common = Grant(service, "a:helm_common");
            Assert.Equal(500, service.SellPrice(common));
            Assert.Equal(15000, service.SellPrice(Grant(service, "a:helm_masterwork")));
            Assert.Equal(45000, service.SellPrice(Grant(service, "a:helm_famed")));
            Assert.Equal(100000, service.SellPrice(Grant(service, "a:helm_illustrious")));
            Assert.Equal(1000, service.SellPrice(Grant(service, "a:standard_common")));

            common.Durability = 0f;
            Assert.Equal(250, service.SellPrice(common));
        }

        [Fact]
        public void EachImprovementRaisesTheSellPrice()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            foreach (var expected in new[] { 575, 650, 725 })
            {
                Assert.True(service.Improve(helm.Id, force: true).Ok);
                Assert.Equal(expected, service.SellPrice(helm));
            }

            helm.Durability = 0f;
            Assert.Equal(363, service.SellPrice(helm));
        }

        [Theory]
        [InlineData("abc")]
        [InlineData("0")]
        [InlineData("-1")]
        [InlineData("101")]
        public void ABadTypeValueIsAWarningAndCountsAsOne(string value)
        {
            var set = _pack.Load(("Artifacts", Content.Replace("<ArtifactType id=\"a:standard\" slot=\"banner\"", "<ArtifactType id=\"a:standard\" slot=\"banner\" value=\"" + value + "\"")));

            Assert.Equal(0, set.ErrorCount);
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("value"));
            Assert.Equal(1f, set.ArtifactTypes.Find("a:standard")!.Value);
        }

        [Fact]
        public void SellingNeedsATownThenPaysAndRemovesTheArtifact()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            _world.Gold["main_hero"] = 50;

            _artifactWorld.Town = false;
            Assert.Equal(ArtifactFailure.NotInTownToSell, service.Sell(helm.Id).Failure);
            Assert.NotNull(service.Find(helm.Id));

            _artifactWorld.Town = true;
            var done = service.Sell(helm.Id);
            Assert.True(done.Ok);
            Assert.Equal(500, done.Gold);
            Assert.Equal(550, _world.Gold["main_hero"]);
            Assert.Null(service.Find(helm.Id));
            Assert.Equal(ArtifactFailure.NotFound, service.Sell(helm.Id).Failure);
        }

        [Theory]
        [InlineData("test", true)]
        [InlineData("contract", true)]
        [InlineData("console", false)]
        [InlineData("start:loa:noble", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void OnlyAPlainSourceIsShownInTheStory(string? source, bool plain)
        {
            Assert.Equal(plain, ArtifactTexts.IsPlainSource(source));
        }

        [Fact]
        public void AForcedRepairIsFreeAnywhere()
        {
            var service = Service();
            var helm = Grant(service, "a:helm_common");
            helm.Durability = 10f;
            _artifactWorld.Town = false;

            var done = service.Repair(helm.Id, force: true);

            Assert.True(done.Ok);
            Assert.Equal(0, done.Gold);
            Assert.Equal(100f, helm.Durability);
        }

        // Fame

        [Fact]
        public void FamedAndIllustriousArtifactsAddDailyPrestigeOnlyWhileEquipped()
        {
            var service = Service();
            var common = Grant(service, "a:helm_common");
            service.Equip(common.Id);
            Assert.Equal(0f, service.DailyPrestige);

            var famed = Grant(service, "a:helm_famed");
            var illustrious = Grant(service, "a:helm_illustrious");
            Assert.Equal(0f, service.DailyPrestige);

            service.Equip(famed.Id);
            Assert.Equal(0.5f, service.DailyPrestige, 3);
            Assert.Equal(0.5f, service.PayDailyPrestige(), 3);
            Assert.Equal(0.5f, _prestige.Amount, 3);

            // The illustrious helm takes the famed one's slot, so only its fame counts.
            service.Equip(illustrious.Id);
            Assert.Equal(1f, service.DailyPrestige, 3);

            service.Unequip(illustrious.Id);
            Assert.Equal(0f, service.DailyPrestige);
            Assert.Equal(0f, Service(enabled: false).PayDailyPrestige());
        }

        [Fact]
        public void ABrokenFamedArtifactBringsNoFame()
        {
            var service = Service();
            var famed = Grant(service, "a:helm_famed");
            service.Equip(famed.Id);
            service.Wear(1000f);

            Assert.Equal(0f, service.DailyPrestige);
        }

        // Art

        [Theory]
        [InlineData("a:helm_common", "T/art/helm_common")]
        [InlineData("a:helm_masterwork", "T/art/helm_masterwork")]
        [InlineData("a:helm_famed", "T/art/helm_famed")]
        [InlineData("a:helm_illustrious", "T/art/helm_illustrious")]
        public void AGeneratedArtifactTriesItsTypesArtForItsRarityFirst(string template, string first)
        {
            var service = Service();
            var artifact = Grant(service, template);

            Assert.Equal(new[] { first, "T/art/helm" }, service.ArtOf(artifact));
        }

        [Fact]
        public void AUniqueTriesItsOwnArtBeforeItsTypes()
        {
            var service = Service();
            var wolf = Grant(service, "a:wolf_helm");

            Assert.Equal(new[] { "T/art/wolf", "T/art/helm_famed", "T/art/helm" }, service.ArtOf(wolf));
        }

        [Fact]
        public void ATypeWithNoArtLeavesTheDefault()
        {
            var service = Service();
            var standard = Grant(service, "a:standard_common");

            Assert.Empty(service.ArtOf(standard));
        }

        [Theory]
        [InlineData("a:helm_common", "LOA/LoaArt/artifact/helm", null)]
        [InlineData("a:helm_masterwork", "LOA/LoaArt/artifact/helm", "LOA/LoaArt/artifact/frame/masterwork")]
        [InlineData("a:helm_famed", "LOA/LoaArt/artifact/helm", "LOA/LoaArt/artifact/frame/famed")]
        [InlineData("a:helm_illustrious", "LOA/LoaArt/artifact/helm", "LOA/LoaArt/artifact/frame/illustrious")]
        [InlineData("a:helm_famed", ArtifactService.DefaultArt, "LOA/LoaArt/artifact/frame/famed")]
        [InlineData("a:helm_famed", "LOA/LoaArt/artifact/helm_famed", null)]
        [InlineData("a:wolf_helm", "LOA/LoaArt/artifact/unique/wolf", null)]
        [InlineData("a:wolf_helm", "LOA/LoaArt/artifact/helm", "LOA/LoaArt/artifact/frame/famed")]
        public void LoasSharedTypeArtGetsARingForItsRarity(string template, string shown, string? ring)
        {
            _set = Use(Content.Replace("T/art/helm", "LOA/LoaArt/artifact/helm"));
            var service = Service();
            var artifact = Grant(service, template);

            Assert.Equal(ring, service.RingOf(artifact, shown));
        }

        [Fact]
        public void APacksOwnTypeArtGetsNoRing()
        {
            var service = Service();
            var artifact = Grant(service, "a:helm_famed");

            Assert.Null(service.RingOf(artifact, "T/art/helm"));
        }

        [Fact]
        public void EveryRarityAboveCommonShipsARing()
        {
            var folder = Path.Combine(ShippedContent.LoaPack, "..", "..", "..", "LOA.Core", "_Module", "LoaArt", "artifact", "frame");
            foreach (var rarity in new[] { ArtifactRarity.Masterwork, ArtifactRarity.Famed, ArtifactRarity.Illustrious })
            {
                Assert.True(File.Exists(Path.Combine(folder, ArtifactService.RarityId(rarity) + ".png")), rarity.ToString());
            }
        }

        // Saving

        [Fact]
        public void TheStateSavesAndLoadsEveryField()
        {
            var service = Service();
            var wolf = Grant(service, "a:wolf_helm");
            var helm = Grant(service, "a:helm_masterwork");
            service.Equip(wolf.Id);
            wolf.Durability = 42.5f;
            helm.Record(5, ArtifactEvents.Repaired, "-");
            helm.Record(6, ArtifactEvents.Broken, "pipes | and ; tildes ~ %");

            var copy = new ArtifactState();
            Assert.Equal(0, copy.Load(_state.Save()));

            Assert.Equal(2, copy.Artifacts.Count);
            var w = copy.Find(wolf.Id)!;
            Assert.Equal(wolf.TemplateId, w.TemplateId);
            Assert.Equal(wolf.FixedName, w.FixedName);
            Assert.Equal(ArtifactRarity.Famed, w.Rarity);
            Assert.Equal(42.5f, w.Durability);
            Assert.True(w.Equipped);
            Assert.Equal(wolf.DayGained, w.DayGained);
            Assert.Equal(wolf.Bonuses.Select(b => (b.Stat, b.Value, b.Kind)), w.Bonuses.Select(b => (b.Stat, b.Value, b.Kind)));
            var h = copy.Find(helm.Id)!;
            Assert.Equal(helm.Adjective, h.Adjective);
            Assert.Equal(helm.Word, h.Word);
            Assert.Equal(helm.Noun, h.Noun);
            Assert.Equal(helm.History.Select(e => (e.Day, e.Kind, e.Detail)), h.History.Select(e => (e.Day, e.Kind, e.Detail)));
            Assert.NotEqual(wolf.Id, copy.NewId());
            Assert.NotEqual(helm.Id, copy.NewId());
        }

        [Fact]
        public void BadSaveLinesAreSkippedAndAnOldSaveIsEmpty()
        {
            var copy = new ArtifactState();
            Assert.Equal(0, copy.Load(null));
            Assert.Empty(copy.Artifacts);

            var lines = new List<string>(Service().State.Save()) { "A|broken", "Z|1", "A|x|y|legendary|t|helmet|-|-|-|-|1|0|0|=|=" };
            Assert.Equal(3, copy.Load(lines));
        }

        [Fact]
        public void TwoEquippedInOneSlotLoadWithOnlyTheFirstEquipped()
        {
            var service = Service();
            var a = Grant(service, "a:helm_common");
            var b = Grant(service, "a:helm_masterwork");
            a.Equipped = true;
            b.Equipped = true;

            var copy = new ArtifactState();
            copy.Load(_state.Save());

            Assert.True(copy.Find(a.Id)!.Equipped);
            Assert.False(copy.Find(b.Id)!.Equipped);
        }

        [Fact]
        public void HistoryKeepsTheFoundLineAndDropsTheOldest()
        {
            var helm = Grant(Service(), "a:helm_common");
            for (var i = 0; i < ArtifactInstance.MaxHistory + 5; i++)
            {
                helm.Record(200 + i, ArtifactEvents.Repaired, i.ToString());
            }

            Assert.Equal(ArtifactInstance.MaxHistory, helm.History.Count);
            Assert.Equal(ArtifactEvents.Found, helm.History[0].Kind);
            Assert.Equal((ArtifactInstance.MaxHistory + 4).ToString(), helm.History.Last().Detail);
        }

        // Scripts

        [Fact]
        public void GiveArtifactAndHasArtifactWorkFromScripts()
        {
            var kit = new ScriptTestKit();
            var service = new ArtifactService(_state, _set.ArtifactTypes, _set.Artifacts, _set.ArtifactNames, kit.World, _artifactWorld, kit.Modifiers, _prestige,
                new SeededRandom(1), kit.Clock);
            var context = kit.Context();
            context.Artifacts = service;

            Assert.False(kit.Check("<Condition type=\"has_artifact\" artifact=\"a:wolf_helm\"/>", context).Passed);
            var effect = kit.Effect("<Effect type=\"give_artifact\" artifact=\"a:wolf_helm\"/>")!;
            Assert.True(effect.Apply(context).Applied);
            Assert.True(kit.Check("<Condition type=\"has_artifact\" artifact=\"a:wolf_helm\"/>", context).Passed);
            Assert.False(kit.Check("<Condition type=\"has_artifact\" artifact=\"a:wolf_helm\" equipped=\"true\"/>", context).Passed);
            service.Equip(_state.Artifacts[0].Id);
            Assert.True(kit.Check("<Condition type=\"has_artifact\" artifact=\"a:wolf_helm\" equipped=\"true\"/>", context).Passed);
            Assert.False(effect.Apply(context).Applied);
        }

        [Theory]
        [InlineData("", ArtifactRarity.Common)]
        [InlineData(" famedChance=\"1\"", ArtifactRarity.Famed)]
        [InlineData(" masterworkChance=\"1\"", ArtifactRarity.Masterwork)]
        public void GiveRandomArtifactRollsANewArtifactOfTheChosenRarity(string chances, ArtifactRarity expected)
        {
            var kit = new ScriptTestKit();
            var service = new ArtifactService(_state, _set.ArtifactTypes, _set.Artifacts, _set.ArtifactNames, kit.World, _artifactWorld, kit.Modifiers, _prestige,
                new SeededRandom(3), kit.Clock);
            var context = kit.Context();
            context.Artifacts = service;

            var effect = kit.Effect($"<Effect type=\"give_random_artifact\"{chances}/>")!;
            Assert.True(effect.Apply(context).Applied);
            Assert.True(effect.Apply(context).Applied);

            Assert.Equal(2, _state.Artifacts.Count);
            Assert.All(_state.Artifacts, artifact =>
            {
                Assert.Equal(expected, artifact.Rarity);
                Assert.NotEmpty(artifact.Bonuses);
                Assert.Null(artifact.FixedName);
            });
        }

        [Fact]
        public void GiveRandomArtifactMixesRaritiesByChanceAndChecksItsArguments()
        {
            var service = Service(seed: 11);
            var rarities = Enumerable.Range(0, 400).Select(_ => service.GrantRandom(0.2f, 0.1f, "test").Artifact!.Rarity).ToList();

            Assert.InRange(rarities.Count(r => r == ArtifactRarity.Masterwork), 20, 70);
            Assert.InRange(rarities.Count(r => r == ArtifactRarity.Famed), 50, 120);
            Assert.InRange(rarities.Count(r => r == ArtifactRarity.Common), 200, 320);
            Assert.False(Service(enabled: false).GrantRandom(0f, 0f, "test").Ok);

            var kit = new ScriptTestKit();
            Assert.Null(kit.Effect("<Effect type=\"give_random_artifact\" famedChance=\"0.8\" masterworkChance=\"0.5\"/>"));
            Assert.Null(kit.Effect("<Effect type=\"give_random_artifact\" famedChance=\"-0.1\"/>"));
        }

        [Fact]
        public void ArtifactsAtLeastCountsAnyArtifact()
        {
            var kit = new ScriptTestKit();
            var service = new ArtifactService(_state, _set.ArtifactTypes, _set.Artifacts, _set.ArtifactNames, kit.World, _artifactWorld, kit.Modifiers, _prestige,
                new SeededRandom(1), kit.Clock);
            var context = kit.Context();
            context.Artifacts = service;

            Assert.False(kit.Check("<Condition type=\"artifacts_at_least\" value=\"1\"/>", context).Passed);
            Assert.True(kit.Effect("<Effect type=\"give_artifact\" artifact=\"a:wolf_helm\"/>")!.Apply(context).Applied);
            Assert.True(kit.Check("<Condition type=\"artifacts_at_least\" value=\"1\"/>", context).Passed);
            Assert.False(kit.Check("<Condition type=\"artifacts_at_least\" value=\"2\"/>", context).Passed);
            Assert.False(kit.Check("<Condition type=\"artifacts_at_least\" value=\"1\" equipped=\"true\"/>", context).Passed);
            service.Equip(_state.Artifacts[0].Id);
            Assert.True(kit.Check("<Condition type=\"artifacts_at_least\" value=\"1\" equipped=\"true\"/>", context).Passed);
            Assert.Null(kit.Condition("<Condition type=\"artifacts_at_least\"/>"));
        }

        [Fact]
        public void ArtifactScriptsNeedTheirArguments()
        {
            var kit = new ScriptTestKit();
            Assert.Null(kit.Effect("<Effect type=\"give_artifact\"/>"));
            Assert.Null(kit.Condition("<Condition type=\"has_artifact\" artifact=\"a:x\" equipped=\"yes\"/>"));
        }

        // Shipped content

        [Fact]
        public void LoasArtifactsCoverEverySlotAndGrantCleanly()
        {
            var repo = RepoRoot();
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(repo, "src", "LOA.Content", "ModuleData", "LOA")) });
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));

            // Eleven weapon families, five armour pieces, six other types, eight hunting trophies, the university's book and five expedition finds.
            Assert.Equal("LOA/LoaArt/artifact/equipment_silhouette", set.ArtifactSilhouetteArt);
            Assert.Equal(37, set.ArtifactTypes.Entries.Count());
            Assert.Equal(8, set.ArtifactTypes.Entries.Count(e => !e.Value.RandomFinds && e.Id.StartsWith("loa:trophy_", StringComparison.Ordinal)));
            Assert.Equal(ArtifactSlots.All.OrderBy(s => s), set.ArtifactTypes.Entries.Select(e => e.Value.Slot).Distinct().OrderBy(s => s));
            // Four generated per type (148) and the written ones: uniques, the road sword and the perfumes.
            Assert.Equal(194, set.Artifacts.Entries.Count());
            Assert.Equal(148, set.Artifacts.Entries.Count(e => e.Value.IsGenerated));
            Assert.Equal(46, set.Artifacts.Entries.Count(e => e.Value.IsUnique));

            var state = new ArtifactState();
            var service = new ArtifactService(state, set.ArtifactTypes, set.Artifacts, set.ArtifactNames, _world, _artifactWorld, _modifiers, _prestige,
                new SeededRandom(11), _clock);
            foreach (var template in set.Artifacts.Entries.Select(e => e.Value))
            {
                var result = service.Grant(template.Id, "test");
                Assert.True(result.Ok, template.Id + ": " + result.Failure);
                Assert.DoesNotContain("{=", service.NameOf(result.Artifact!));
                Assert.NotEmpty(result.Artifact!.Bonuses);
            }
        }

        [Fact]
        public void WeaponFamiliesShareOneSlotAndOnlyPassTheirOwnWeaponBonuses()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA")) });
            var service = new ArtifactService(_state, set.ArtifactTypes, set.Artifacts, set.ArtifactNames, _world, _artifactWorld,
                _modifiers, _prestige, new SeededRandom(17), _clock);
            var types = set.ArtifactTypes.Entries.Select(e => e.Value).Where(t => t.WeaponFamily != null).ToList();
            Assert.Equal(ArtifactWeapons.Families.OrderBy(f => f), types.Select(t => t.WeaponFamily!).OrderBy(f => f));
            ArtifactInstance? previous = null;
            foreach (var type in types)
            {
                var artifact = Grant(service, type.Id + "_illustrious");
                Assert.Equal(ArtifactSlots.Weapon, artifact.Slot);
                Assert.Contains(artifact.Bonuses, b => ArtifactWeapons.Matches(type.WeaponFamily!, b.Stat));
                Assert.All(artifact.Bonuses, b => Assert.True(ArtifactWeapons.Allows(type.WeaponFamily!, b.Stat)));
                Assert.Same(previous, service.Equip(artifact.Id).Replaced);
                previous = artifact;
            }

            var bow = Grant(service, "loa:steppe_bow");
            Assert.True(service.Equip(bow.Id).Ok);
            var skill = _modifiers.Calculate(ArtifactWeapons.Stat("bow", "skill"));
            Assert.Equal(110f, skill.ApplyTo(100f));
            Assert.Equal(service.NameOf(bow), Assert.Single(skill.Modifiers).SourceName);
            Assert.Empty(_modifiers.Calculate(ArtifactWeapons.Stat("javelin", "skill")).Modifiers);
            Assert.True(service.Unequip(bow.Id).Ok);
            Assert.Empty(_modifiers.Calculate(ArtifactWeapons.Stat("bow", "skill")).Modifiers);
            Assert.True(service.Equip(bow.Id).Ok);
            var disabled = new ArtifactService(_state, set.ArtifactTypes, set.Artifacts, set.ArtifactNames, _world, _artifactWorld,
                _modifiers, _prestige, new SeededRandom(17), _clock, enabled: false);
            disabled.Refresh();
            Assert.Empty(_modifiers.Calculate(ArtifactWeapons.Stat("bow", "skill")).Modifiers);
            Assert.True(service.Unequip(bow.Id).Ok);

            foreach (var id in new[] { "loa:helm_common", "loa:wolfskin_mantle", "loa:armour_common", "loa:arm_guards_common", "loa:leg_guards_common" })
            {
                Assert.Null(service.Equip(Grant(service, id).Id).Replaced);
            }
            Assert.Equal(5, _state.Equipped.Count());
            var armour = _modifiers.Calculate(StatKeys.ArtifactBodyArmour);
            Assert.Equal(8f, armour.ApplyTo(0f));
            Assert.Equal("The Wolfskin Mantle", Assert.Single(armour.Modifiers).SourceName);
        }

        [Fact]
        public void LegacyBladeUsesSwordBonusesAndKeepsItsName()
        {
            var old = new ArtifactInstance("artifact_1", "loa:blade_famed", ArtifactRarity.Famed, "loa:blade", ArtifactSlots.Weapon)
            {
                Adjective = "Nord", Word = "Ash", Noun = "Blade", Equipped = true,
            };
            old.Bonuses.Add(new CampModifier(StatKeys.ThrowingSpeed, 0.138f, ModifierKind.Percent));
            old.Bonuses.Add(new CampModifier(StatKeys.BowSpeed, 0.145f, ModifierKind.Percent));
            old.Bonuses.Add(new CampModifier(StatKeys.BattleLoot, 0.125f, ModifierKind.Percent));
            var row = ArtifactState.SaveArtifact(old);
            Assert.Equal(0, _state.Load(new[] { string.Join("|", row.Split('|').Take(16)) }));
            var sword = _state.InSlot(ArtifactSlots.Weapon)!;
            Assert.Equal("The Nord Ash-Blade", PlainArtifactNamer.Instance.Name(sword));
            Assert.Equal(2, sword.Bonuses.Count);
            Assert.Contains(sword.Bonuses, b => b.Stat == ArtifactWeapons.Stat("sword", "speed") && b.Value == 0.145f);
            Assert.Contains(sword.Bonuses, b => b.Stat == StatKeys.BattleLoot && b.Value == 0.125f);
        }

        [Fact]
        public void FourTrinketsApplyTogetherAndANewPickCanReplaceAnExplicitPosition()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA")) });
            var service = new ArtifactService(_state, set.ArtifactTypes, set.Artifacts, set.ArtifactNames, _world, _artifactWorld,
                _modifiers, _prestige, new SeededRandom(17), _clock);
            var items = Enumerable.Range(0, 5).Select(_ => Grant(service, "loa:charm_common")).ToList();
            for (var index = 0; index < 4; index++)
            {
                Assert.Null(service.Equip(items[index].Id).Replaced);
                Assert.Same(items[index], service.InSlot(ArtifactSlots.Trinkets[index]));
            }

            Assert.Equal(ArtifactFailure.InvalidSlot, service.Equip(items[4].Id, ArtifactSlots.Weapon).Failure);
            Assert.Same(items[2], service.Equip(items[4].Id, ArtifactSlots.ThirdTrinket).Replaced);
            Assert.Equal(4, _state.Equipped.Count());
            foreach (var item in _state.Equipped)
            {
                Assert.Contains(_modifiers.GetActive(), modifier => modifier.SourceId == ArtifactService.BonusSource(item.Id));
            }

            Assert.DoesNotContain(_modifiers.GetActive(), modifier => modifier.SourceId == ArtifactService.BonusSource(items[2].Id));
            var reloaded = new ArtifactState();
            Assert.Equal(0, reloaded.Load(_state.Save()));
            Assert.Equal(items[4].Id, reloaded.InSlot(ArtifactSlots.ThirdTrinket)!.Id);
            Assert.Equal(4, reloaded.Equipped.Count());
            var old = string.Join("|", ArtifactState.SaveArtifact(items[0]).Split('|').Take(17));
            Assert.Equal(0, reloaded.Load(new[] { old }));
            Assert.Equal(items[0].Id, reloaded.InSlot(ArtifactSlots.Trinket)!.Id);
        }

        [Theory]
        [InlineData(false, false, "infantry", "sword")]
        [InlineData(false, true, "archers", "bow")]
        [InlineData(true, false, "cavalry", "polearm")]
        [InlineData(true, true, "horse_archers", "sling")]
        public void CompanyBonusesRequireBothTheTroopClassAndTheWeapon(bool mounted, bool ranged, string group, string family)
        {
            _modifiers.Add(new Modifier(TroopWeaponStats.Damage(group, family), 0.15f, ModifierKind.Percent, "test_damage", "Test artifact"));
            _modifiers.Add(new Modifier(TroopWeaponStats.Ammunition(group), 2f, ModifierKind.Flat, "test_ammo", "Test artifact"));
            _modifiers.Add(new Modifier(TroopWeaponStats.Ammunition("veterans"), 1f, ModifierKind.Flat, "test_veterans", "Test artifact"));
            Assert.Equal(1.15f, TroopCombat.DealtFactor(_modifiers, mounted, ranged, 3, weaponFamily: family), 3);
            Assert.Equal(1f, TroopCombat.DealtFactor(_modifiers, mounted, ranged, 3, weaponFamily: "axe"));
            Assert.Equal(1f, TroopCombat.DealtFactor(_modifiers, !mounted, ranged, 3, weaponFamily: family));
            Assert.Equal(1f, TroopCombat.DealtFactor(_modifiers, mounted, ranged, 3));
            Assert.Equal(2, TroopCombat.ExtraAmmunition(_modifiers, mounted, ranged, 3));
            Assert.Equal(3, TroopCombat.ExtraAmmunition(_modifiers, mounted, ranged, 4));
            Assert.Equal(0, TroopCombat.ExtraAmmunition(_modifiers, !mounted, ranged, 3));
        }

        [Fact]
        public void HelmsArmourBladesAndCharmsCanRollPersonalStatsThatReachTheHero()
        {
            var repo = RepoRoot();
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(repo, "src", "LOA.Content", "ModuleData", "LOA")) });
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));

            string[] Pool(string type) => set.ArtifactTypes.Find(type)!.Rolls.Select(r => r.Stat).ToArray();
            Assert.Contains(StatKeys.HeroHitPoints, Pool("loa:helm"));
            Assert.Contains(StatKeys.HeroHitPoints, Pool("loa:armour"));
            Assert.Contains(StatKeys.HeroSkillXp, Pool("loa:blade"));
            Assert.Contains(StatKeys.HeroSkillXp, Pool("loa:charm"));
            Assert.All(new[] { "loa:circlet", "loa:standard", "loa:war_table", "loa:reliquary", "loa:trophy_rack" }, type =>
            {
                Assert.DoesNotContain(StatKeys.HeroHitPoints, Pool(type));
                Assert.DoesNotContain(StatKeys.HeroSkillXp, Pool(type));
            });

            var state = new ArtifactState();
            var service = new ArtifactService(state, set.ArtifactTypes, set.Artifacts, set.ArtifactNames, _world, _artifactWorld, _modifiers, _prestige,
                new SeededRandom(3), _clock);
            var mantle = service.Grant("loa:wolfskin_mantle", "test").Artifact!;
            var axe = service.Grant("loa:varek_axe", "test").Artifact!;
            Assert.True(service.Equip(mantle.Id).Ok);
            Assert.True(service.Equip(axe.Id).Ok);

            var hitPoints = _modifiers.Calculate(StatKeys.HeroHitPoints);
            Assert.Equal(110f, hitPoints.ApplyTo(100f));
            Assert.Equal(service.NameOf(mantle), Assert.Single(hitPoints.Modifiers).SourceName);
            var skillXp = _modifiers.Calculate(StatKeys.HeroSkillXp);
            Assert.Equal(0.1f, skillXp.PercentTotal, 3);
            Assert.Equal(service.NameOf(axe), Assert.Single(skillXp.Modifiers).SourceName);

            // Every rarity of a helm rolls whole hit points of at least 1 when it rolls them.
            for (var seed = 1; seed <= 200; seed++)
            {
                var rolled = new ArtifactService(new ArtifactState(), set.ArtifactTypes, set.Artifacts, set.ArtifactNames, _world, _artifactWorld,
                    new ModifierService(_clock), _prestige, new SeededRandom(seed), _clock).Grant("loa:helm_famed", "test").Artifact!;
                foreach (var bonus in rolled.Bonuses.Where(b => b.Stat == StatKeys.HeroHitPoints))
                {
                    Assert.True(bonus.Value >= 1f && bonus.Value == (float)Math.Round(bonus.Value), bonus.Value.ToString());
                }
            }
        }

        [Fact]
        public void ArtifactWeaponSkillLabelsUseBannerlordSkillsAndShowTheirScope()
        {
            var labels = new Dictionary<string, string>
            {
                ["sword"] = "One Handed and Two Handed skill with swords",
                ["dagger"] = "One Handed skill with daggers",
                ["axe"] = "One Handed and Two Handed skill with axes",
                ["mace"] = "One Handed and Two Handed skill with maces",
                ["polearm"] = "Polearm skill",
                ["bow"] = "Bow skill",
                ["crossbow"] = "Crossbow skill",
                ["sling"] = "Throwing skill with slings",
                ["javelin"] = "Throwing skill with javelins",
                ["throwing_axe"] = "Throwing skill with axes",
                ["throwing_knife"] = "Throwing skill with knives",
            };
            foreach (var family in ArtifactWeapons.Families)
            {
                var template = CampTexts.StatNameTemplate(ArtifactWeapons.Stat(family, "skill"));
                Assert.StartsWith("{=loa_", template);
                Assert.Equal(labels[family], PlainArtifactNamer.Strip(template));
            }
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "LOA.sln")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new InvalidOperationException("Could not find LOA.sln above the test folder");
        }
    }
}

namespace LOA.Tests
{
    public sealed class WholeNumberArtifactBonusTests
    {
        [Theory]
        [InlineData(0, 2f)]
        [InlineData(1, 2f)]
        [InlineData(2, 3f)]
        [InlineData(3, 3f)]
        public void BandAndUnitCapBonusesStayWholeNumbersWhenImproved(int improvements, float expected)
        {
            var artifact = new LOA.Systems.Artifacts.ArtifactInstance("artifact_1", "a:standard", LOA.Services.Content.ArtifactRarity.Common, "a:standard", "banner")
            {
                Improvements = improvements,
            };
            artifact.Bonuses.Add(new LOA.Services.Content.CampModifier("roster_capacity", 2f, LOA.Services.Modifiers.ModifierKind.Flat));
            artifact.Bonuses.Add(new LOA.Services.Content.CampModifier("band_unit_cap", 2f, LOA.Services.Modifiers.ModifierKind.Flat));
            artifact.Bonuses.Add(new LOA.Services.Content.CampModifier("party_morale", 2f, LOA.Services.Modifiers.ModifierKind.Flat));

            var bonuses = LOA.Systems.Artifacts.ArtifactService.BonusesOf(artifact);

            Assert.Equal(expected, bonuses[0].Value);
            Assert.Equal(expected, bonuses[1].Value);
            // Other stats keep their fractions: 2 x 1.45 = 2.9.
            Assert.Equal(2f * (1f + 0.15f * improvements), bonuses[2].Value, 3);
        }
    }
}

namespace LOA.Tests
{
    public sealed class WeaponSkillBonusTests
    {
        [Fact]
        public void WeaponSkillBonusesStayWholeWhenImproved()
        {
            var sword = new LOA.Systems.Artifacts.ArtifactInstance("artifact_1", "a:sword", LOA.Services.Content.ArtifactRarity.Masterwork, "a:sword", "weapon") { Improvements = 3 };
            sword.Bonuses.Add(new LOA.Services.Content.CampModifier("artifact_sword_skill", 7f, LOA.Services.Modifiers.ModifierKind.Flat));
            sword.Bonuses.Add(new LOA.Services.Content.CampModifier("artifact_sword_damage", 0.1f, LOA.Services.Modifiers.ModifierKind.Percent));

            var bonuses = LOA.Systems.Artifacts.ArtifactService.BonusesOf(sword);

            Assert.Equal(10f, bonuses[0].Value); // 7 x 1.45 = 10.15
            Assert.Equal(0.145f, bonuses[1].Value, 3);
        }
    }
}
