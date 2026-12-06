using System.Linq;
using LOA.Services.Modifiers;
using LOA.Systems.Bands;
using LOA.Systems.Camp;
using Xunit;

namespace LOA.Tests
{
    /// <summary>U01: shrinking a band by one base size, the per-band bonus list and the company name check.</summary>
    public class BandShrinkTests
    {
        private static BandTestKit Kit()
        {
            var kit = new BandTestKit();
            kit.Troops.Troop("horseman", 4, "empire", cost: 100);
            kit.Gold = 1_000_000;
            return kit;
        }

        private static Band GrownBand(BandTestKit kit, int levels)
        {
            kit.AddModifier(StatKeys.BandUnitCap, 8f, source: "test:barracks");
            var band = kit.Bands.Give(BandTestKit.Template("test:horse", "horseman", 10), "console").Band!;
            for (var i = 1; i < levels; i++)
            {
                Assert.True(kit.Bands.Grow(band.Number).Ok);
            }

            kit.Bands.Refill(band.Number);
            return band;
        }

        [Fact]
        public void ABandAtItsBaseSizeCannotShrink()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:horse", "horseman", 10), "console").Band!;

            Assert.False(kit.Bands.CanShrink(band));
            var result = kit.Bands.Shrink(band.Number);
            Assert.Equal(BandFailure.AtBaseSize, result.Failure);
            Assert.Equal(10, band.FullSize);
            Assert.Equal(10, kit.Troops.Party["horseman"]);
        }

        [Fact]
        public void ShrinkingDropsOneBaseSizeAndTheExtraMenLeave()
        {
            var kit = Kit();
            var band = GrownBand(kit, 3);
            Assert.Equal(30, band.Current);
            var gold = kit.Gold;

            var result = kit.Bands.Shrink(band.Number);

            Assert.True(result.Ok, result.Failure.ToString());
            Assert.Equal(20, band.FullSize);
            Assert.Equal(2, band.SizeLevel);
            Assert.Equal(10, result.Men);
            Assert.Equal(20, kit.Troops.Party["horseman"]);
            Assert.Equal(20, band.Current);
            Assert.Equal(gold, kit.Gold);
        }

        [Fact]
        public void ShrinkingAShortBandSendsNoOneAway()
        {
            var kit = Kit();
            var band = GrownBand(kit, 3);
            kit.Troops.RemoveFromParty("horseman", 15);
            kit.Bands.Reconcile();
            Assert.Equal(15, band.Current);

            var result = kit.Bands.Shrink(band.Number);

            Assert.True(result.Ok);
            Assert.Equal(0, result.Men);
            Assert.Equal(15, kit.Troops.Party["horseman"]);
            Assert.Equal(5, band.Missing);
        }

        [Fact]
        public void MenOutsideAnyBandStayWhenABandShrinks()
        {
            var kit = Kit();
            var band = GrownBand(kit, 2);
            kit.Troops.AddToParty("horseman", 4);
            Assert.Equal(4, kit.Bands.Reconcile()["horseman"]);

            var result = kit.Bands.Shrink(band.Number);

            Assert.True(result.Ok);
            Assert.Equal(10, result.Men);
            Assert.Equal(14, kit.Troops.Party["horseman"]);
            Assert.Equal(4, kit.Bands.Reconcile()["horseman"]);
        }

        [Fact]
        public void AShortBandOfTheSameTroopKeepsMenAShrinkLetsGo()
        {
            var kit = Kit();
            var big = GrownBand(kit, 2);
            var small = kit.Bands.Give(BandTestKit.Template("test:horse", "horseman", 10), "console").Band!;
            kit.Troops.RemoveFromParty("horseman", 6);
            kit.Bands.Reconcile();
            Assert.Equal(20, big.Current);
            Assert.Equal(4, small.Current);

            var result = kit.Bands.Shrink(big.Number);

            // Of the 10 men the big band lets go, 6 fill the small band and 4 leave.
            Assert.True(result.Ok);
            Assert.Equal(4, result.Men);
            Assert.Equal(10, big.Current);
            Assert.Equal(10, small.Current);
            Assert.Equal(20, kit.Troops.Party["horseman"]);
        }

        [Fact]
        public void ShrinkingAMissingBandFails()
        {
            Assert.Equal(BandFailure.NotFound, Kit().Bands.Shrink(7).Failure);
        }

        [Fact]
        public void TheBonusListTotalsOnlyTheTroopsApplicableBonuses()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandUnitCap, 1f, source: "test:barracks");
            kit.AddModifier(StatKeys.BandRefillCost, -0.15f, ModifierKind.Percent, source: "test:wagons");
            kit.AddModifier(StatKeys.PartyHealing, 0.10f, ModifierKind.Percent, source: "test:doctor");
            kit.AddModifier(StatKeys.TroopDamageHorseArchers, 0.10f, ModifierKind.Percent, source: "test:officer");
            kit.AddModifier(StatKeys.TroopDamageHorseArchers, 0.08f, ModifierKind.Percent, source: "test:artifact");

            var rider = new TroopInfo("rider", "Horse archer", 4, null, isMounted: true, isRanged: true);
            var archer = new TroopInfo("archer", "Archer", 4, null, isRanged: true);
            var bonus = Assert.Single(BandBonuses.For(kit.Modifiers, rider));
            Assert.Equal(StatKeys.TroopDamageHorseArchers, bonus.Stat);
            Assert.Equal("+18%", bonus.ValueText);
            Assert.Equal(new[] { "test:officer", "test:artifact" }, bonus.Sources.Select(m => m.SourceId));
            Assert.True(bonus.IsGood);
            Assert.Empty(BandBonuses.For(kit.Modifiers, archer));
        }

        [Theory]
        [InlineData("  The   Iron  Hounds ", "The Iron Hounds", CompanyNameFailure.None)]
        [InlineData("   ", "", CompanyNameFailure.Empty)]
        [InlineData(null, "", CompanyNameFailure.Empty)]
        [InlineData("The {PARTY} Company", "The {PARTY} Company", CompanyNameFailure.BadCharacters)]
        [InlineData("<b>Bold</b>", "<b>Bold</b>", CompanyNameFailure.BadCharacters)]
        [InlineData("An extremely long company name for testing", "An extremely long company name for testing", CompanyNameFailure.TooLong)]
        public void CompanyNamesAreTrimmedAndChecked(string? typed, string clean, CompanyNameFailure failure)
        {
            Assert.Equal(clean, CompanyName.Clean(typed));
            Assert.Equal(failure, CompanyName.Check(typed));
        }
    }
}
