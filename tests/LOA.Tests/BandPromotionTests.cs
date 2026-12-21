using System.Linq;
using LOA.Systems.Bands;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Promotion by band: a shared experience pool, gold of the new rank and Prestige of 25 a tier.</summary>
    public class BandPromotionTests
    {
        private readonly BandTestKit _kit = new BandTestKit();
        private readonly PrestigeStore _prestige = new PrestigeStore { Amount = 500f };

        public BandPromotionTests()
        {
            _kit.Culture = "empire";
            _kit.Gold = 5000;
            _kit.Troops
                .Troop("imperial_recruit", 1, "empire", cost: 10)
                .Troop("imperial_infantryman", 2, "empire", cost: 50)
                .Troop("imperial_legionary", 5, "empire", cost: 100);
            _kit.Troops.Upgrades["imperial_recruit"] = new[] { "imperial_infantryman" };
            _kit.Troops.XpCost = 100;
            _kit.Add(BandTestKit.Template("test:recruits", "imperial_recruit", 10));
            _kit.Add(BandTestKit.Template("test:infantry", "imperial_infantryman", 10));
            _kit.OpenAllTiers();
        }

        private BandPromotion Promotion() => new BandPromotion(_kit.Bands, _kit.Recruitment, _kit.Troops, _kit.World, _prestige);

        private Band GiveRecruits(int xp, int battles = 99)
        {
            var result = _kit.Bands.Give(_kit.Content.Bands.Find("test:recruits")!, "test");
            _kit.Troops.Xp["imperial_recruit"] = xp;
            result.Band!.Battles = battles;
            result.Band!.RankBattles = battles;
            return result.Band!;
        }

        [Fact]
        public void ARankIsEarnedInBattlesNotJustExperience()
        {
            var band = GiveRecruits(5000, battles: 5);

            var option = Promotion().OptionsFor(band).Single();

            Assert.Equal(2 * BandBond.BattlesPerTier, option.BattlesNeeded);
            Assert.Equal(BandFailure.NotBattleTested, option.Failure);
            Assert.Equal(BandFailure.NotBattleTested, Promotion().Promote(band.Number, "imperial_infantryman").Failure);

            band.RankBattles = 6;
            Assert.True(Promotion().Promote(band.Number, "imperial_infantryman").Ok);
        }

        [Fact]
        public void APromotionResetsTheRankBattlesButKeepsTheBond()
        {
            var band = GiveRecruits(5000, battles: 40);

            Assert.True(Promotion().Promote(band.Number, "imperial_infantryman").Ok);

            Assert.Equal(0, band.RankBattles);
            Assert.Equal(40, band.Battles);
            Assert.Equal(BondLevel.Sworn, BandBond.LevelOf(band));
        }

        [Fact]
        public void OnlyRealBattlesCount()
        {
            var band = GiveRecruits(0, battles: 0);

            Assert.Equal(0, _kit.Bands.RecordBattle(enemyMen: 6, ownMen: 10));
            Assert.Equal(0, _kit.Bands.RecordBattle(enemyMen: 10, ownMen: 60));
            Assert.Equal(1, _kit.Bands.RecordBattle(enemyMen: 30, ownMen: 40));

            Assert.Equal(1, band.Battles);
            Assert.Equal(1, band.RankBattles);
        }

        [Fact]
        public void BondLevelsFollowTheBattleCount()
        {
            Assert.Equal(BondLevel.Green, BandBond.LevelFor(4));
            Assert.Equal(BondLevel.Seasoned, BandBond.LevelFor(5));
            Assert.Equal(BondLevel.Veteran, BandBond.LevelFor(15));
            Assert.Equal(BondLevel.Sworn, BandBond.LevelFor(30));
        }

        [Fact]
        public void SwornBandsGiveTheirMenTenHitPointsAndOnlyWhileOneIsSworn()
        {
            var band = GiveRecruits(0, battles: 10);

            Assert.False(_kit.Bands.ApplySworn("Sworn bands"));
            Assert.Equal(0f, LOA.Services.Modifiers.PartyCombat.TroopHitPoints(_kit.Modifiers, false, false, 1, 100f, swornBand: true));

            band.Battles = BandBond.SwornAt;
            Assert.True(_kit.Bands.ApplySworn("Sworn bands"));
            Assert.Equal(10f, LOA.Services.Modifiers.PartyCombat.TroopHitPoints(_kit.Modifiers, false, false, 1, 100f, swornBand: true));
            Assert.Equal(0f, LOA.Services.Modifiers.PartyCombat.TroopHitPoints(_kit.Modifiers, false, false, 1, 100f, swornBand: false));

            var troop = _kit.Troops.GetTroop("imperial_recruit");
            var bonus = Assert.Single(BandBonuses.For(_kit.Modifiers, troop, swornBand: true));
            Assert.Equal(LOA.Services.Modifiers.StatKeys.SwornBandHitPoints, bonus.Stat);
            Assert.Equal(10f, bonus.Value);
            Assert.Empty(BandBonuses.For(_kit.Modifiers, troop, swornBand: false));

            band.Battles = 5;
            Assert.False(_kit.Bands.ApplySworn("Sworn bands"));
            Assert.Equal(0f, LOA.Services.Modifiers.PartyCombat.TroopHitPoints(_kit.Modifiers, false, false, 1, 100f, swornBand: true));
        }

        [Fact]
        public void ASwornBandNeverWalksOut()
        {
            var sworn = GiveRecruits(0, battles: 30);
            var green = _kit.Bands.Give(_kit.Content.Bands.Find("test:infantry")!, "test").Band!;

            Assert.Same(green, BandService.WeakestBand(_kit.Ledger));

            _kit.Bands.Dismiss(green.Number);
            Assert.Null(BandService.WeakestBand(_kit.Ledger));
            Assert.NotNull(sworn);
        }

        [Fact]
        public void TheBandNeedsTheXpOfEveryManInIt()
        {
            var band = GiveRecruits(999);

            var option = Promotion().OptionsFor(band).Single();

            Assert.Equal(1000, option.XpNeeded);
            Assert.Equal(BandFailure.NotEnoughXp, option.Failure);
        }

        [Fact]
        public void APromotionTakesGoldPrestigeAndTheWholeBandMovesUp()
        {
            var band = GiveRecruits(1200);
            var gold = _kit.World.GetGold("main_hero");

            var result = Promotion().Promote(band.Number, "imperial_infantryman");

            Assert.True(result.Ok);
            Assert.Equal("imperial_infantryman", band.TroopId);
            Assert.Equal(0, _kit.Troops.GetPartyCount("imperial_recruit"));
            Assert.Equal(10, _kit.Troops.GetPartyCount("imperial_infantryman"));
            Assert.Equal(gold - 500, _kit.World.GetGold("main_hero"));
            Assert.Equal(500 - 2 * BandPromotion.PrestigePerTier, _prestige.Whole);
            Assert.Equal(200, _kit.Troops.GetPartyXp("imperial_infantryman"));
            Assert.Equal(10, band.Current);
        }

        [Fact]
        public void ThePrestigeIsTwentyFivePerTierOfTheNewRank()
        {
            Assert.Equal(25, BandPromotion.PrestigeFor(1));
            Assert.Equal(125, BandPromotion.PrestigeFor(5));
        }

        [Fact]
        public void AShortPoolPrestigeOrPurseStopsThePromotion()
        {
            var band = GiveRecruits(1000);
            _prestige.Amount = 10f;
            Assert.Equal(BandFailure.NotEnoughPrestige, Promotion().Promote(band.Number, "imperial_infantryman").Failure);

            _prestige.Amount = 500f;
            _kit.Gold = 100;
            Assert.Equal(BandFailure.NotEnoughGold, Promotion().Promote(band.Number, "imperial_infantryman").Failure);
            Assert.Equal("imperial_recruit", band.TroopId);
            Assert.Equal(500, _prestige.Whole);
        }

        [Fact]
        public void TheNewRankMustBeOpenToThePlayer()
        {
            var band = GiveRecruits(1000);
            _kit.Troops.Troop("vlandian_veteran", 3, "vlandia", cost: 70);
            _kit.Troops.Upgrades["imperial_recruit"] = new[] { "vlandian_veteran" };
            _kit.Add(BandTestKit.Template("test:vlandian", "vlandian_veteran", 10, recruitable: true, "vlandia"));

            Assert.Equal(BandFailure.TargetLocked, Promotion().Promote(band.Number, "vlandian_veteran").Failure);

            _kit.Unlocks.Unlock("test:vlandian");
            Assert.True(Promotion().Promote(band.Number, "vlandian_veteran").Ok);
        }

        [Fact]
        public void TwoBandsOfOneTypeShareTheRostersExperienceByTheirMen()
        {
            var first = GiveRecruits(1000);
            _kit.Bands.Give(_kit.Content.Bands.Find("test:recruits")!, "test");

            Assert.Equal(500, Promotion().PoolOf(first));
        }

        [Fact]
        public void AnEndOfTreeTroopHasNoPromotion()
        {
            var infantry = _kit.Bands.Give(_kit.Content.Bands.Find("test:infantry")!, "test").Band!;

            Assert.Empty(Promotion().OptionsFor(infantry));
            Assert.Equal(BandFailure.NoPromotion, Promotion().Promote(infantry.Number, "imperial_legionary").Failure);
        }
    }
}

namespace LOA.Tests
{
    /// <summary>The band-loss dilemmas' pieces: lose_band, band_strength_at_most and morale_at_most.</summary>
    public class BandLossScriptTests
    {
        private readonly BandTestKit _bands = new BandTestKit();
        private readonly ScriptTestKit _script = new ScriptTestKit();

        public BandLossScriptTests()
        {
            _bands.Culture = "empire";
            _bands.Gold = 5000;
            _bands.Troops.Troop("imperial_recruit", 1, "empire", cost: 10).Troop("imperial_infantryman", 2, "empire", cost: 50);
            _bands.Add(BandTestKit.Template("test:recruits", "imperial_recruit", 10));
            _bands.Add(BandTestKit.Template("test:infantry", "imperial_infantryman", 10));
        }

        private LOA.Services.Scripting.ScriptContext Context(float morale = 50f)
        {
            var context = _script.Context();
            context.Bands = _bands.Bands;
            context.PlayerParty = new FakePlayerParty { Morale = morale };
            return context;
        }

        [Fact]
        public void LoseBandDropsTheWeakestBandAndItsMen()
        {
            var service = _bands.Bands;
            service.Give(_bands.Content.Bands.Find("test:recruits")!, "test");
            service.Give(_bands.Content.Bands.Find("test:infantry")!, "test");
            _bands.Troops.Party["imperial_infantryman"] = 3;

            var result = _script.Effect("<Effect type=\"lose_band\" />")!.Apply(Context());

            Assert.True(result.Applied);
            Assert.Single(service.Ledger.Bands);
            Assert.Equal("imperial_recruit", service.Ledger.Bands[0].TroopId);
            Assert.Equal(0, _bands.Troops.GetPartyCount("imperial_infantryman"));
        }

        [Fact]
        public void LoseBandWithNoBandsDoesNothing()
        {
            Assert.False(_script.Effect("<Effect type=\"lose_band\" />")!.Apply(Context()).Applied);
        }

        [Theory]
        [InlineData(3, 50, true)]
        [InlineData(6, 50, false)]
        [InlineData(10, 99, false)]
        public void BandStrengthAtMostLooksAtTheWeakestBand(int men, int percent, bool expected)
        {
            _bands.Bands.Give(_bands.Content.Bands.Find("test:recruits")!, "test");
            _bands.Troops.Party["imperial_recruit"] = men;
            var context = Context();

            Assert.Equal(expected, _script.Check($"<Condition type=\"band_strength_at_most\" value=\"{percent}\" />", context).Passed);
        }

        [Theory]
        [InlineData(15f, true)]
        [InlineData(20f, true)]
        [InlineData(21f, false)]
        public void MoraleAtMostReadsThePartysMorale(float morale, bool expected)
        {
            Assert.Equal(expected, _script.Check("<Condition type=\"morale_at_most\" value=\"20\" />", Context(morale)).Passed);
        }
    }
}
