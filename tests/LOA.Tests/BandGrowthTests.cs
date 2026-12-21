using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using LOA.Services.Modifiers;
using LOA.State;
using LOA.Systems.Bands;
using Xunit;

namespace LOA.Tests
{
    /// <summary>U01: band growth. A band grows by its base size for a fee, up to its base size × the unit cap.</summary>
    public class BandGrowthTests
    {
        private static BandTestKit Kit()
        {
            var kit = new BandTestKit();
            kit.Troops.Troop("horseman", 4, "empire", cost: 100);
            return kit;
        }

        private static Band GiveHorsemen(BandTestKit kit) =>
            kit.Bands.Give(BandTestKit.Template("test:horse", "horseman", 10), "console").Band!;

        [Fact]
        public void UnitCapIsOnePlusBandUnitCapAndNeverBelowOne()
        {
            var kit = Kit();
            Assert.Equal(BandService.BaseUnitCap, kit.Bands.UnitCap);

            kit.AddModifier(StatKeys.BandUnitCap, 9f, source: "test:barracks");
            Assert.Equal(10, kit.Bands.UnitCap);
            Assert.Equal("test:barracks", kit.Bands.UnitCapBreakdown.Modifiers.Single().SourceId);

            kit.AddModifier(StatKeys.BandUnitCap, -50f, source: "test:curse");
            Assert.Equal(1, kit.Bands.UnitCap);
        }

        [Fact]
        public void ABandOfTenUnderACapOfTenGrowsToAHundredAndNoFurther()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandUnitCap, 9f, source: "test:barracks");
            kit.Gold = 1_000_000;
            var band = GiveHorsemen(kit);
            Assert.Equal(100, kit.Bands.MaxSizeOf(band));

            for (var i = 2; i <= 10; i++)
            {
                var result = kit.Bands.Grow(band.Number);
                Assert.True(result.Ok, result.Failure.ToString());
                Assert.Equal(10, result.Men);
                Assert.Equal(10 * i, band.FullSize);
                Assert.Equal(i, band.SizeLevel);
            }

            Assert.False(kit.Bands.CanGrowInSize(band));
            Assert.Equal(BandFailure.AtUnitCap, kit.Bands.Grow(band.Number).Failure);
            Assert.Equal(100, band.FullSize);
        }

        [Fact]
        public void GrowingChargesTheFeeAndLeavesTheNewPlacesForARefill()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandUnitCap, 1f);
            kit.Gold = 10_000;
            var band = GiveHorsemen(kit);

            var fee = kit.Bands.QuoteGrow(band);
            var result = kit.Bands.Grow(band.Number);

            // Half of 100 per man × 10 men in the band × 1.05 (one band of 10, before it grew) × 1.25 markup × 1.1 (tier 3 and up).
            Assert.Equal(50, fee.PerMan);
            Assert.Equal(10, fee.Men);
            Assert.Equal(722, fee.Total);
            Assert.True(result.Ok);
            Assert.Equal(722, result.Gold);
            Assert.Equal(10_000 - 722, kit.Gold);
            Assert.Equal(10, kit.Troops.Party["horseman"]);
            Assert.Equal(10, band.Current);
            Assert.Equal(20, band.FullSize);
            Assert.Equal(10, band.Missing);

            var refill = kit.Bands.Refill(band.Number);
            Assert.True(refill.Ok);
            Assert.Equal(10, refill.Men);
            Assert.Equal(20, kit.Troops.Party["horseman"]);
            Assert.True(band.IsFull);
        }

        [Fact]
        public void EachStepCostsMoreAndTheCompanyFactorCountsTheGrownBand()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandUnitCap, 2f, source: "test:barracks");
            kit.Gold = 100_000;
            var band = GiveHorsemen(kit);
            var factorBefore = kit.Bands.CompanyFactor;
            var first = kit.Bands.QuoteGrow(band).Total;

            Assert.True(kit.Bands.Grow(band.Number).Ok);

            Assert.True(kit.Bands.CompanyFactor > factorBefore);
            Assert.True(kit.Bands.QuoteGrow(band).Total > first);
        }

        [Fact]
        public void GrowWithoutEnoughGoldChangesNothing()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandUnitCap, 1f);
            kit.Gold = 524;
            var band = GiveHorsemen(kit);

            Assert.Equal(BandFailure.NotEnoughGold, kit.Bands.Grow(band.Number).Failure);
            Assert.Equal(524, kit.Gold);
            Assert.Equal(10, band.FullSize);
        }

        [Fact]
        public void GrowCostModifiersApply()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandGrowCost, -0.20f, ModifierKind.Percent, "test:path");
            var band = GiveHorsemen(kit);

            Assert.Equal(577, kit.Bands.QuoteGrow(band).Total);
        }

        [Fact]
        public void GrowAnUnknownBandFails()
        {
            Assert.Equal(BandFailure.NotFound, Kit().Bands.Grow(3).Failure);
        }

        [Fact]
        public void AGrownBandKeepsItsBaseSizeThroughASave()
        {
            var band = new Band(2, "loa:horse", "horseman", 30, 5, "camp", baseSize: 10);

            Assert.True(SavedBand.From(band).TryRestore(out var restored, out var error), error);

            Assert.Equal(30, restored!.FullSize);
            Assert.Equal(10, restored.BaseSize);
            Assert.Equal(3, restored.SizeLevel);
        }

        [Fact]
        public void ABandFromAnOldSaveHasItsFullSizeAsItsBaseSize()
        {
            // Saves from before U01 have no field 7, so it loads as 0.
            var old = new SavedBand(1, "loa:horse", "horseman", 12, 5, "camp");

            Assert.True(old.TryRestore(out var band, out var error), error);

            Assert.Equal(12, band!.BaseSize);
            Assert.Equal(1, band.SizeLevel);
        }

        [Fact]
        public void SavedBandKeepsItsNineNumberedFields()
        {
            // The game's save assembly can't load in tests, so this reads the source, as CampScreenPrefabTests does.
            var source = File.ReadAllText(Path.Combine(ShippedContent.LoaPack, "..", "..", "..", "LOA.Core", "State", "SavedBand.cs"));
            var ids = Regex.Matches(source, @"\[SaveableField\((\d+)\)\]").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToArray();

            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }, ids);
            Assert.Equal(9, typeof(SavedBand).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Length);
        }
    }
}
