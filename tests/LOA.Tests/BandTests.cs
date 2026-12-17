using System.Linq;
using LOA.Services.Modifiers;
using LOA.Systems.Bands;
using Xunit;

namespace LOA.Tests
{
    public class BandLedgerTests
    {
        [Fact]
        public void BandsAreNumberedOneToNAndCloseUpWhenOneLeaves()
        {
            var ledger = new BandLedger();

            var a = ledger.Add("test:a", "troop_a", 10, 5, "console", 10);
            var b = ledger.Add("test:b", "troop_b", 8, 6, "console", 8);
            var c = ledger.Add("test:c", "troop_c", 8, 7, "console", 8);
            Assert.Equal(new[] { 1, 2, 3 }, new[] { a.Number, b.Number, c.Number });

            Assert.True(ledger.Remove(1));
            var d = ledger.Add("test:d", "troop_d", 8, 8, "console", 8);

            Assert.Equal(1, b.Number);
            Assert.Equal(2, c.Number);
            Assert.Equal(3, d.Number);
            Assert.Same(b, ledger.Find(1));
            Assert.Null(ledger.Find(4));
            Assert.False(ledger.Remove(4));
        }

        [Fact]
        public void TotalFullSizeSumsEveryBandWhateverItsCurrentStrength()
        {
            var ledger = new BandLedger();
            ledger.Add("test:a", "t", 10, 0, "x", 0);
            ledger.Add("test:b", "t", 12, 0, "x", 3);

            Assert.Equal(22, ledger.TotalFullSize);
        }

        [Fact]
        public void AddClampsCurrentToTheFullSize()
        {
            var ledger = new BandLedger();

            Assert.Equal(10, ledger.Add("test:a", "t", 10, 0, "x", 50).Current);
            Assert.Equal(0, ledger.Add("test:b", "t", 10, 0, "x", -3).Current);
        }

        [Fact]
        public void ClearStartsNumberingAgain()
        {
            var ledger = new BandLedger();
            ledger.Add("test:a", "t", 10, 0, "x", 10);
            ledger.Add("test:b", "t", 10, 0, "x", 10);

            ledger.Clear();

            Assert.Equal(1, ledger.Add("test:c", "t", 10, 0, "x", 10).Number);
        }

        [Fact]
        public void RestoreKeepsTheSavedOrderAndRenumbersOneToN()
        {
            var ledger = new BandLedger();

            // A C01 or C02 save can hold gaps and, in theory, repeats. Every band is kept.
            ledger.Restore(new[]
            {
                new Band(7, "test:a", "t", 10, 1, "x"),
                new Band(2, "test:b", "t", 10, 1, "x"),
                new Band(7, "test:c", "t", 10, 1, "x"),
            });

            Assert.Equal(new[] { "test:b", "test:a", "test:c" }, ledger.Bands.Select(b => b.TemplateId).ToArray());
            Assert.Equal(new[] { 1, 2, 3 }, ledger.Bands.Select(b => b.Number).ToArray());
            Assert.All(ledger.Bands, b => Assert.Equal(0, b.Current));
            Assert.Equal(4, ledger.Add("test:d", "t", 10, 1, "x", 10).Number);
        }

        [Fact]
        public void RestoreNothingEmptiesTheLedger()
        {
            var ledger = new BandLedger();
            ledger.Add("test:a", "t", 10, 0, "x", 10);

            ledger.Restore(null!);

            Assert.Equal(0, ledger.Count);
            Assert.Equal(1, ledger.Add("test:b", "t", 10, 0, "x", 10).Number);
        }

        [Theory]
        [InlineData(0, 0, 0, 0)]
        [InlineData(4, 4, 0, 0)]
        [InlineData(15, 10, 5, 0)]
        [InlineData(20, 10, 10, 0)]
        [InlineData(26, 10, 10, 6)]
        public void ReconcileFillsBandsOfATroopInNumberOrder(int inRoster, int first, int second, int unbanded)
        {
            var ledger = new BandLedger();
            var a = ledger.Add("test:a", "legionary", 10, 0, "x", 0);
            var b = ledger.Add("test:b", "legionary", 10, 0, "x", 0);

            var left = ledger.Reconcile(id => id == "legionary" ? inRoster : 0);

            Assert.Equal(first, a.Current);
            Assert.Equal(second, b.Current);
            Assert.Equal(unbanded, left.TryGetValue("legionary", out var n) ? n : 0);
        }

        [Fact]
        public void ReconcileKeepsTroopTypesApart()
        {
            var ledger = new BandLedger();
            var archers = ledger.Add("test:archers", "archer", 12, 0, "x", 0);
            var spears = ledger.Add("test:spears", "spearman", 12, 0, "x", 0);

            ledger.Reconcile(id => id == "archer" ? 3 : 30);

            Assert.Equal(3, archers.Current);
            Assert.Equal(12, spears.Current);
            Assert.Equal(9, archers.Missing);
            Assert.True(spears.IsFull);
        }
    }

    public class BandServiceTests
    {
        private static BandTestKit Kit()
        {
            var kit = new BandTestKit();
            kit.Troops.Troop("legionary", 5, "empire", cost: 100).Troop("archer", 3, "empire", cost: 40);
            return kit;
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(2, 0)]
        [InlineData(3, 1)]
        [InlineData(4, 2)]
        [InlineData(6, 4)]
        public void ClanTierThreeAndUpRaisesTheBandUnitCap(int tier, int bonus)
        {
            var kit = Kit();
            Assert.Equal(bonus, kit.Bands.ApplyClanTier(tier, "Clan tier"));
            Assert.Equal(bonus, kit.Modifiers.Calculate(StatKeys.BandUnitCap).FlatTotal, 3);

            // Applying again replaces the bonus rather than stacking it.
            kit.Bands.ApplyClanTier(tier, "Clan tier");
            Assert.Equal(bonus, kit.Modifiers.Calculate(StatKeys.BandUnitCap).FlatTotal, 3);
            kit.Bands.ApplyClanTier(0, "Clan tier");
            Assert.DoesNotContain(kit.Modifiers.GetActive(), m => m.SourceId == BandService.ClanTierSourceId);
        }

        [Fact]
        public void CapacityIsTwoPlusRosterCapacityAndNeverNegative()
        {
            var kit = Kit();
            Assert.Equal(BandService.BaseCapacity, kit.Bands.Capacity);

            kit.AddModifier(StatKeys.RosterCapacity, 2f, source: "test:camp");
            Assert.Equal(4, kit.Bands.Capacity);
            Assert.Equal("test:camp", Assert.Single(kit.Bands.CapacityBreakdown.Modifiers).SourceId);

            kit.AddModifier(StatKeys.RosterCapacity, -20f, source: "test:curse");
            Assert.Equal(0, kit.Bands.Capacity);
            Assert.False(kit.Bands.HasRoom);
        }

        [Fact]
        public void GiveAddsTheMenAndTheBand()
        {
            var kit = Kit();

            var result = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 8), "console");

            Assert.True(result.Ok);
            Assert.Equal(8, result.Men);
            Assert.Equal(8, kit.Troops.Party["legionary"]);
            var band = Assert.Single(kit.Ledger.Bands);
            Assert.Equal("test:legion", band.TemplateId);
            Assert.Equal(8, band.Current);
            Assert.Equal(kit.Clock.Now, band.AcquiredDay);
            Assert.Equal("console", band.Source);
            Assert.False(result.OverCapacity);
        }

        [Fact]
        public void GiveDoesNotCountMenAlreadyInThePartyAsTheNewBand()
        {
            var kit = Kit();
            kit.Troops.Party["legionary"] = 3;
            var first = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 8), "console").Band!;

            // Band 1 now holds 8 of the 11 men; 3 are unbanded vanilla troops.
            Assert.Equal(8, first.Current);
            Assert.Equal(3, kit.Bands.Reconcile()["legionary"]);
        }

        [Fact]
        public void GiveGoesOverCapacityAndSaysSo()
        {
            var kit = Kit();
            var template = BandTestKit.Template("test:archers", "archer", 5);
            for (var i = 0; i < BandService.BaseCapacity; i++)
            {
                Assert.False(kit.Bands.Give(template, "console").OverCapacity);
            }

            var over = kit.Bands.Give(template, "reward");

            Assert.True(over.Ok);
            Assert.True(over.OverCapacity);
            Assert.Equal(3, kit.Ledger.Count);
        }

        [Fact]
        public void GiveFailsForAMissingTroopOrWhenNoMenJoin()
        {
            var kit = Kit();

            Assert.Equal(BandFailure.NoTroop, kit.Bands.Give(BandTestKit.Template("test:ghosts", "ghost"), "console").Failure);
            kit.Troops.RefuseMen = true;
            Assert.Equal(BandFailure.NoMenAdded, kit.Bands.Give(BandTestKit.Template("test:legion", "legionary"), "console").Failure);
            Assert.Equal(0, kit.Ledger.Count);
        }

        [Fact]
        public void DismissRemovesOnlyTheBandsOwnMen()
        {
            var kit = Kit();
            kit.Troops.Party["legionary"] = 2;
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 8), "console").Band!;

            var result = kit.Bands.Dismiss(band.Number);

            Assert.True(result.Ok);
            Assert.Equal(8, result.Men);
            Assert.Equal(2, kit.Troops.Party["legionary"]);
            Assert.Equal(0, kit.Ledger.Count);
            Assert.Equal(BandFailure.NotFound, kit.Bands.Dismiss(band.Number).Failure);
        }

        [Fact]
        public void RefillPaysTheRecruitPriceForEachMissingManTimesTheCompanyFactor()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console").Band!;
            kit.Troops.Party["legionary"] = 6;
            kit.Gold = 1000;
            kit.Bands.Reconcile();

            var quote = kit.Bands.QuoteRefill(band);
            var result = kit.Bands.Refill(band.Number);

            // 4 men × 100 × 1.05 (one band of 10) × 1.25 markup × 1.1 (tier 3 and up).
            Assert.Equal(400, quote.BaseCost);
            Assert.Equal(1.05f, quote.CompanyFactor, 3);
            Assert.Equal(578, quote.Total);
            Assert.True(result.Ok);
            Assert.Equal(4, result.Men);
            Assert.Equal(578, result.Gold);
            Assert.Equal(422, kit.Gold);
            Assert.Equal(10, kit.Troops.Party["legionary"]);
            Assert.Equal(BandFailure.AlreadyFull, kit.Bands.Refill(band.Number).Failure);
        }

        [Fact]
        public void RefillCostModifiersApplyAndAreFlooredAtHalfPrice()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console").Band!;
            kit.Troops.Party["legionary"] = 6;
            kit.Bands.Reconcile();

            kit.AddModifier(StatKeys.BandRefillCost, -0.25f, ModifierKind.Percent, "test:quartermaster");
            var discounted = kit.Bands.QuoteRefill(band);
            Assert.Equal(433, discounted.Total);
            Assert.False(discounted.FloorApplied);
            Assert.Equal("test:quartermaster", Assert.Single(discounted.Modifiers.Modifiers).SourceId);

            kit.AddModifier(StatKeys.BandRefillCost, -0.6f, ModifierKind.Percent, "test:blessing");
            var floored = kit.Bands.QuoteRefill(band);
            Assert.Equal(289, floored.Total);
            Assert.True(floored.FloorApplied);
        }

        [Fact]
        public void RefillWithoutEnoughGoldChangesNothing()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console").Band!;
            kit.Troops.Party["legionary"] = 6;
            kit.Gold = 419;

            Assert.Equal(BandFailure.NotEnoughGold, kit.Bands.Refill(band.Number).Failure);
            Assert.Equal(419, kit.Gold);
            Assert.Equal(6, kit.Troops.Party["legionary"]);
        }

        [Fact]
        public void RefillWithNoPlayerFails()
        {
            var kit = Kit();
            var band = kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console").Band!;
            kit.Troops.Party["legionary"] = 6;
            kit.World.MainHeroId = null;

            Assert.Equal(BandFailure.NoPlayer, kit.Bands.Refill(band.Number).Failure);
        }

        [Fact]
        public void RefillAllGoesInBandOrderWhileTheGoldLasts()
        {
            var kit = Kit();
            var template = BandTestKit.Template("test:legion", "legionary", 10);
            kit.Bands.Give(template, "console");
            kit.Bands.Give(template, "console");
            kit.Bands.Give(BandTestKit.Template("test:archers", "archer", 5), "console");
            kit.Troops.Party["legionary"] = 12; // band 1 full, band 2 has 2 of 10
            kit.Gold = 1533;

            // 3 bands, 25 men at full size: ×1.325, and the 1.25 markup. Band 2's 8 men are 800 × 1.325 × 1.25 × 1.1 (tier 3 and up) = 1458.
            var cost = kit.Bands.QuoteRefillAll(out var men);
            var results = kit.Bands.RefillAll();

            Assert.Equal(1458, cost);
            Assert.Equal(8, men);
            var only = Assert.Single(results);
            Assert.True(only.Ok);
            Assert.Equal(2, only.Band!.Number);
            Assert.Equal(75, kit.Gold);

            // Band 1 needs 911 and band 2 needs 1822, but the archers' 5 men are 200 × 1.325 × 1.25 × 1.1 = 364.
            kit.Troops.Party["legionary"] = 5;
            kit.Troops.Party["archer"] = 0;
            kit.Gold = 364;
            var second = kit.Bands.RefillAll();
            Assert.Equal(new[] { BandFailure.NotEnoughGold, BandFailure.NotEnoughGold, BandFailure.None }, second.Select(r => r.Failure).ToArray());
            Assert.Equal(0, kit.Gold);
        }

        [Fact]
        public void EmptyBandsKeepTheirPlaceUntilDismissed()
        {
            var kit = Kit();
            kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 10), "console");
            kit.Bands.Give(BandTestKit.Template("test:archers", "archer", 5), "console");
            kit.Troops.Party["legionary"] = 0;
            kit.Troops.Party["archer"] = 0;

            kit.Bands.Reconcile();

            Assert.Equal(2, kit.Ledger.Count);
            Assert.All(kit.Ledger.Bands, b => Assert.Equal(0, b.Current));

            var dismissed = kit.Bands.Dismiss(1);
            Assert.True(dismissed.Ok);
            Assert.Equal(0, dismissed.Men);
            var left = Assert.Single(kit.Ledger.Bands);
            Assert.Equal("test:archers", left.TemplateId);
            Assert.Equal(1, left.Number);
        }

        [Theory]
        [InlineData(0, 0, 1f)]
        [InlineData(1, 10, 1.05f)]
        [InlineData(3, 36, 1.38f)]
        [InlineData(6, 60, 1.8f)]
        public void CompanyFactorGrowsWithBandsAndMen(int bands, int fullSize, float expected)
        {
            Assert.Equal(expected, BandService.CompanyFactorFor(bands, fullSize), 3);
        }

        [Fact]
        public void CompanyFactorReadsTheLedger()
        {
            var kit = Kit();
            Assert.Equal(1f, kit.Bands.CompanyFactor, 3);

            kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 12), "console");
            kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 12), "console");
            kit.Bands.Give(BandTestKit.Template("test:legion", "legionary", 12), "console");

            Assert.Equal(1.38f, kit.Bands.CompanyFactor, 3);
        }
    }
}
