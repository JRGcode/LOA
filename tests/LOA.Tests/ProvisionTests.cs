using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Modifiers;
using LOA.Systems.Bands;
using LOA.Systems.Provisions;
using Xunit;

namespace LOA.Tests
{
    public class ProvisionRulesTests
    {
        [Theory]
        [InlineData(-1, 0f)]
        [InlineData(0, -10f)]
        [InlineData(1, -5f)]
        [InlineData(2, -5f)]
        [InlineData(3, 0f)]
        public void ShortageMoraleUsesFullMarchingDays(int days, float morale) =>
            Assert.Equal(morale, ProvisionRules.ShortageMoraleFor(days));

        [Theory]
        [InlineData(0, false, 2f)]
        [InlineData(1, false, 2f)]
        [InlineData(2, false, 1f)]
        [InlineData(3, false, 0f)]
        [InlineData(8, false, 0f)]
        [InlineData(0, true, 0f)]
        public void SuppliedMoraleCancelsVanillaFoodVarietyPenalty(int variety, bool warriorsDiet, float expected)
        {
            Assert.Equal(expected, ProvisionRules.SuppliedMoraleFor(variety, warriorsDiet));
        }

        [Theory]
        [InlineData(1, false, 1)]
        [InlineData(2, false, 2)]
        [InlineData(3, false, 4)]
        [InlineData(4, false, 8)]
        [InlineData(5, false, 15)]
        [InlineData(6, false, 30)]
        [InlineData(7, false, 30)]
        [InlineData(3, true, 6)]
        [InlineData(4, true, 12)]
        [InlineData(5, true, 23)]
        public void RefillPriceRisesSteeplyWithTierAndMoreForRiders(int tier, bool mounted, int expected)
        {
            Assert.Equal(expected, ProvisionRules.RefillPerMan(tier, mounted));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(10, 1)]
        [InlineData(50, 2)]
        [InlineData(100, 4)]
        public void StarvationKillsFourPercentAndAtLeastOne(int regulars, int expected)
        {
            Assert.Equal(expected, ProvisionRules.StarvationDeaths(regulars));
        }

        [Fact]
        public void RoadsAreCheapestAndHardGroundDearest()
        {
            Assert.True(ProvisionRules.GroundCost(Ground.Road) < ProvisionRules.GroundCost(Ground.Open));
            Assert.True(ProvisionRules.GroundCost(Ground.Open) < ProvisionRules.GroundCost(Ground.Rough));
            Assert.True(ProvisionRules.GroundCost(Ground.Rough) < ProvisionRules.GroundCost(Ground.Hard));
        }
    }

    public class ProvisionServiceTests
    {
        /// <summary>39 regulars and the player: 40 men.</summary>
        private static BandTestKit Kit()
        {
            var kit = new BandTestKit();
            kit.Troops.Troop("legionary", 3, "empire").Troop("cataphract", 4, "empire", mounted: true);
            kit.Troops.Party["legionary"] = 39;
            return kit;
        }

        [Fact]
        public void TheStoreNeverGoesNegativeOrNaN()
        {
            var store = new ProvisionStore { Amount = -5f };
            Assert.Equal(0f, store.Amount);

            store.Amount = float.NaN;
            Assert.Equal(0f, store.Amount);

            store.Amount = 12.7f;
            Assert.Equal(12, store.Whole);
        }

        [Fact]
        public void CapacityIsFiftySevenAndAHalfPlusThreeAndAHalfPerManThenModifiers()
        {
            var kit = Kit();
            Assert.Equal(195, kit.Provisions.Capacity);

            kit.AddModifier(StatKeys.ProvisionsCapacity, 0.25f, ModifierKind.Percent, "test:camp_stores");
            Assert.Equal(244, kit.Provisions.Capacity);
        }

        [Fact]
        public void MarchingCostsDistanceTimesGroundTimesMen()
        {
            var provisions = Kit().Provisions;

            // 10 units × 40 men × 0.002.
            Assert.Equal(0.8f, provisions.TravelCost(10f, Ground.Open, 40), 3);
            Assert.Equal(0.64f, provisions.TravelCost(10f, Ground.Road, 40), 3);
            Assert.Equal(1.2f, provisions.TravelCost(10f, Ground.Hard, 40), 3);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(-3f)]
        [InlineData(31f)]
        public void NoMoveOrATeleportCostsNothing(float distance)
        {
            Assert.Equal(0f, Kit().Provisions.TravelCost(distance, Ground.Open, 40));
        }

        [Fact]
        public void UseModifiersScaleTheWholeCostAndTerrainModifiersOnlyTheExtra()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.ProvisionsTerrainCost, -0.5f, ModifierKind.Percent, "test:pathfinder");

            // Hard ground's extra 0.5 is halved, so 1.25; open ground is untouched.
            Assert.Equal(1.25f, kit.Provisions.GroundCost(Ground.Hard), 3);
            Assert.Equal(1f, kit.Provisions.GroundCost(Ground.Open), 3);
            Assert.Equal(0.8f, kit.Provisions.GroundCost(Ground.Road), 3);

            kit.AddModifier(StatKeys.ProvisionsUse, -0.1f, ModifierKind.Percent, "test:quartermaster");
            Assert.Equal(0.72f, kit.Provisions.TravelCost(10f, Ground.Open, 40), 3);
        }

        [Fact]
        public void ChargeTakesTheCostAndStopsAtZero()
        {
            var kit = Kit();
            kit.Store.Amount = 1f;

            Assert.Equal(0.8f, kit.Provisions.Charge(10f, Ground.Open), 3);
            Assert.Equal(0.2f, kit.Store.Amount, 3);

            kit.Provisions.Charge(10f, Ground.Open);
            Assert.Equal(0f, kit.Store.Amount);
            Assert.True(kit.Store.IsEmpty);
        }

        [Theory]
        [InlineData(1, 1f)]
        [InlineData(3, 1f)]
        [InlineData(4, 1.25f)]
        [InlineData(5, 1.5f)]
        [InlineData(6, 2f)]
        [InlineData(7, 2f)]
        public void SeasonedTroopsEatMore(int tier, float rations)
        {
            Assert.Equal(rations, ProvisionRules.RationsPerMan(tier));
        }

        [Fact]
        public void HighTierMenMakeTheCompanyEatMore()
        {
            var kit = Kit();

            // 39 tier 3 legionaries and the captain eat as 40 men: 8 a day.
            Assert.Equal(40f, kit.Provisions.Rations, 3);
            Assert.Equal(0f, kit.Provisions.ExtraRations, 3);

            // 20 of them swapped for tier 4 cataphracts: 19 + 20 × 1.25 + 1 = 45, so 9 a day.
            kit.Troops.Party["legionary"] = 19;
            kit.Troops.Party["cataphract"] = 20;
            Assert.Equal(40, kit.Provisions.Men);
            Assert.Equal(45f, kit.Provisions.Rations, 3);
            Assert.Equal(5f, kit.Provisions.ExtraRations, 3);
            Assert.Equal(9f, kit.Provisions.DailyMarchCost, 3);

            kit.Store.Amount = 10f;
            Assert.Equal(0.9f, kit.Provisions.Charge(10f, Ground.Open), 3);
        }

        [Theory]
        [InlineData(0f, 17)]
        [InlineData(1000f, 28)]
        [InlineData(4000f, 63)]
        [InlineData(9000f, 92)]
        [InlineData(float.NaN, 17)]
        public void TownsSpareMoreProvisionsTheMoreProsperousTheyAre(float prosperity, int stock)
        {
            Assert.Equal(stock, ProvisionRules.TownStock(prosperity));
        }

        [Fact]
        public void BuyingEmptiesATownsStockAndItRestocksOverAWeek()
        {
            var kit = Kit();
            var provisions = kit.Provisions;

            // 4000 prosperity: 63 for sale.
            Assert.Equal(63, provisions.TownStockLeft("town_a", 4000f));
            provisions.SellFromTown("town_a", 50);
            Assert.Equal(13, provisions.TownStockLeft("town_a", 4000f));
            Assert.Equal(63, provisions.TownStockLeft("town_b", 4000f));

            // A day gives back a seventh of 63.
            provisions.RestockTowns(_ => 4000f);
            Assert.Equal(22, provisions.TownStockLeft("town_a", 4000f));

            for (var day = 0; day < 6; day++)
            {
                provisions.RestockTowns(_ => 4000f);
            }

            Assert.Equal(63, provisions.TownStockLeft("town_a", 4000f));
            Assert.Empty(kit.Store.TownSold);
        }

        [Fact]
        public void AnUnknownTownIsDroppedAndBadSavedValuesAreSkipped()
        {
            var kit = Kit();
            kit.Provisions.SellFromTown("gone", 10);
            kit.Provisions.RestockTowns(_ => null);
            Assert.Empty(kit.Store.TownSold);

            var store = new ProvisionStore();
            store.Load(5f, false, new Dictionary<string, float> { ["a"] = 4f, ["b"] = -1f, ["c"] = float.NaN, [""] = 3f });
            Assert.Equal(new[] { "a" }, store.TownSold.Keys);

            store.Load(5f, false);
            Assert.Empty(store.TownSold);
        }

        [Fact]
        public void DaysLeftAssumesAFullDayOfMarchingOnOpenGround()
        {
            var kit = Kit();
            kit.Store.Amount = 20f;

            // 100 units × 40 men × 0.002 = 8 a day.
            Assert.Equal(8f, kit.Provisions.DailyMarchCost, 3);
            Assert.Equal(2, kit.Provisions.DaysLeft);
        }

        [Fact]
        public void AddStopsAtCapacityButRewardsMayGoPast()
        {
            var kit = Kit();
            kit.Store.Amount = 190f;

            Assert.Equal(5, kit.Provisions.Add(10));
            Assert.Equal(195f, kit.Store.Amount);
            Assert.Equal(0, kit.Provisions.Room);

            kit.Provisions.AddOverCapacity(30f);
            Assert.Equal(225f, kit.Store.Amount);
        }

        [Fact]
        public void TryTakeIsAllOrNothing()
        {
            var kit = Kit();
            kit.Store.Amount = 10f;

            Assert.False(kit.Provisions.TryTake(11));
            Assert.Equal(10f, kit.Store.Amount);
            Assert.True(kit.Provisions.TryTake(10));
            Assert.Equal(0f, kit.Store.Amount);
        }

        [Fact]
        public void NoOneStarvesWhileProvisionsLast()
        {
            var kit = Kit();
            kit.Store.Amount = 0.1f;

            Assert.Empty(kit.Provisions.Starve(kit.Random));
            Assert.Equal(39, kit.Troops.Party["legionary"]);
        }

        [Fact]
        public void StarvingKillsRegularMenAndNeverHeroes()
        {
            var kit = Kit();
            kit.Troops.Party["legionary"] = 30;
            kit.Troops.Party["cataphract"] = 20;

            var dead = kit.Provisions.Starve(kit.Random);

            Assert.Equal(2, dead.Values.Sum());
            Assert.Equal(48, kit.Troops.Party.Values.Sum());
            Assert.Equal(1, kit.Troops.Heroes);
        }

        [Fact]
        public void StarvingPicksMenInProportionOverManyDays()
        {
            var lost = 0;
            var lostRiders = 0;
            for (var seed = 1; seed <= 400; seed++)
            {
                var kit = new BandTestKit(seed);
                kit.Troops.Troop("a", 1, "x").Troop("b", 1, "x");
                kit.Troops.Party["a"] = 75;
                kit.Troops.Party["b"] = 25;

                var dead = kit.Provisions.Starve(kit.Random);
                lost += dead.Values.Sum();
                lostRiders += dead.TryGetValue("b", out var b) ? b : 0;
            }

            // 4 dead a day; a quarter of the men are b.
            Assert.Equal(1600, lost);
            Assert.InRange(lostRiders / (float)lost, 0.2f, 0.3f);
        }

        [Fact]
        public void FoodIsConvertedOnceAndMayGoPastCapacity()
        {
            var kit = Kit();
            kit.Store.Amount = 160f;

            Assert.Equal(40, kit.Provisions.ConvertFood(40));
            Assert.Equal(200f, kit.Store.Amount);
            Assert.True(kit.Store.Converted);
            Assert.Equal(0, kit.Provisions.ConvertFood(40));
            Assert.Equal(200f, kit.Store.Amount);
        }

        [Fact]
        public void EndingProvisionsReturnsWholeProvisionsAsFoodAndPoolsAgainLater()
        {
            var kit = Kit();
            kit.Provisions.ConvertFood(40);
            kit.Store.Amount = 37.8f;

            Assert.Equal(37, kit.Provisions.ReturnAsFood());
            Assert.True(kit.Store.IsEmpty);
            Assert.False(kit.Store.Converted);

            // Taking to the road again pools the food again.
            Assert.Equal(37, kit.Provisions.ConvertFood(37));
            Assert.True(kit.Store.Converted);
        }

        [Fact]
        public void EndingAnEmptyStockpileReturnsNothing()
        {
            var kit = Kit();
            kit.Provisions.ConvertFood(0);

            Assert.Equal(0, kit.Provisions.ReturnAsFood());
            Assert.False(kit.Store.Converted);
        }

        [Fact]
        public void AnOldSaveLoadsAsEmptyAndNotConverted()
        {
            var store = new ProvisionStore();
            store.Load(null, false);

            Assert.Equal(0f, store.Amount);
            Assert.False(store.Converted);
        }
    }

    public class ProvisionRefillTests
    {
        private static BandTestKit Kit()
        {
            var kit = new BandTestKit();
            kit.Troops.Troop("legionary", 3, "empire", cost: 50).Troop("cataphract", 4, "empire", cost: 250, mounted: true);
            return kit;
        }

        [Fact]
        public void RefillInProvisionsPaysByTierTimesTheCompanyFactor()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console").Band!;
            kit.Troops.Party["legionary"] = 6;
            kit.Store.Amount = 20f;
            kit.Gold = 1000;
            kit.Bands.Reconcile();

            var quote = kit.Bands.QuoteRefillInProvisions(band);
            var result = kit.Bands.Refill(band.Number, RefillPayment.Provisions);

            // 4 men × 4 provisions × 1.05 = 16.8, so 17.
            Assert.Equal(4, quote.PerMan);
            Assert.Equal(17, quote.Total);
            Assert.True(result.Ok);
            Assert.Equal(4, result.Men);
            Assert.Equal(17, result.Provisions);
            Assert.Equal(0, result.Gold);
            Assert.Equal(3f, kit.Store.Amount, 3);
            Assert.Equal(1000, kit.Gold);
            Assert.Equal(10, kit.Troops.Party["legionary"]);
        }

        [Fact]
        public void MountedBandsCostHalfAsMuchAgain()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:cats", "cataphract", 5), "console").Band!;
            kit.Troops.Party["cataphract"] = 3;
            kit.Bands.Reconcile();

            // 2 men × 12 × 1.025 (one band of 5) = 24.6, so 25.
            Assert.Equal(25, kit.Bands.QuoteRefillInProvisions(band).Total);
        }

        [Fact]
        public void RefillModifiersApplyToProvisionsToo()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console").Band!;
            kit.Troops.Party["legionary"] = 0;
            kit.Bands.Reconcile();
            kit.AddModifier(StatKeys.BandRefillCost, -0.2f, ModifierKind.Percent, "test:drillmaster");

            // 10 × 4 × 1.05 = 42, less 20% = 33.6, so 34.
            Assert.Equal(34, kit.Bands.QuoteRefillInProvisions(band).Total);
        }

        [Fact]
        public void TooFewProvisionsChangesNothing()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console").Band!;
            kit.Troops.Party["legionary"] = 6;
            kit.Store.Amount = 16f;

            var result = kit.Bands.Refill(band.Number, RefillPayment.Provisions);

            Assert.Equal(BandFailure.NotEnoughProvisions, result.Failure);
            Assert.Equal(16f, kit.Store.Amount);
            Assert.Equal(6, kit.Troops.Party["legionary"]);
        }

        [Fact]
        public void RefillAllInProvisionsGoesInBandOrderWhileTheyLast()
        {
            var kit = Kit();
            kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console");
            kit.Bands.Give(BandTestKit.Template("test:cats", "cataphract", 5), "console");
            kit.Troops.Party["legionary"] = 8;
            kit.Troops.Party["cataphract"] = 0;

            // Two bands, 15 men: ×1.175. Legion: 2 × 4 × 1.175 = 9.4, so 9. Cataphracts: 5 × 12 × 1.175 = 70.5, so 71.
            var cost = kit.Bands.QuoteRefillAll(RefillPayment.Provisions, out var men);
            Assert.Equal(80, cost);
            Assert.Equal(7, men);

            kit.Store.Amount = 50f;
            var results = kit.Bands.RefillAll(RefillPayment.Provisions);

            Assert.Equal(2, results.Count);
            Assert.True(results[0].Ok);
            Assert.Equal(BandFailure.NotEnoughProvisions, results[1].Failure);
            Assert.Equal(41f, kit.Store.Amount, 3);
        }

        [Fact]
        public void WithoutAStoreProvisionRefillsFailCleanly()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console").Band!;
            kit.Troops.Party["legionary"] = 6;
            var service = new BandService(kit.Ledger, kit.Troops, kit.World, kit.Modifiers, kit.Clock);

            Assert.Equal(BandFailure.NoProvisions, service.Refill(band.Number, RefillPayment.Provisions).Failure);
        }
    }

    public class StewardXpTests
    {
        [Theory]
        [InlineData(0f, 0)]
        [InlineData(-3f, 0)]
        [InlineData(2.5f, 8)]
        [InlineData(5f, 15)]
        [InlineData(10f, 30)]
        [InlineData(40f, 30)]
        public void StewardXpGrowsWithTheDaysOfSuppliesUpToTheCap(float days, int expected)
        {
            Assert.Equal(expected, LOA.Systems.Provisions.ProvisionRules.StewardXpFor(days));
        }
    }

}
