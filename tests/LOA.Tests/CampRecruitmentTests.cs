using System.Linq;
using LOA.Services.Modifiers;
using LOA.State;
using LOA.Systems.Bands;
using Xunit;

namespace LOA.Tests
{
    public class CampRecruitmentTests
    {
        /// <summary>An imperial hero with 5000 gold, a full Barracks, clan tier 2, and bands of three cultures and every tier.</summary>
        private static BandTestKit Kit() => NewCampKit().OpenAllTiers();

        /// <summary>The same hero and bands with no Barracks upgrades and clan tier 0.</summary>
        private static BandTestKit NewCampKit()
        {
            var kit = new BandTestKit();
            kit.Culture = "empire";
            kit.Gold = 5000;
            kit.Troops
                .Troop("imperial_recruit", 1, "empire", cost: 10)
                .Troop("imperial_infantryman", 2, "empire", cost: 50)
                .Troop("imperial_legionary", 5, "empire", cost: 100)
                .Troop("imperial_cataphract", 6, "empire", cost: 200)
                .Troop("vlandian_crossbowman", 3, "vlandia", cost: 60)
                .Troop("khuzait_khans_guard", 6, "khuzait", cost: 250);
            kit.Add(BandTestKit.Template("test:recruits", "imperial_recruit", 10));
            kit.Add(BandTestKit.Template("test:infantry", "imperial_infantryman", 10));
            kit.Add(BandTestKit.Template("test:legion", "imperial_legionary", 10));
            kit.Add(BandTestKit.Template("test:cataphracts", "imperial_cataphract", 5));
            kit.Add(BandTestKit.Template("test:crossbows", "vlandian_crossbowman", 10));
            kit.Add(BandTestKit.Template("test:khans_guard", "khuzait_khans_guard", 5, recruitable: false));
            return kit;
        }

        [Fact]
        public void AFullBarracksOffersTheHerosOwnCultureFromTierOneToSix()
        {
            var kit = Kit();

            var choices = kit.Recruitment.Choices();

            Assert.Equal(new[] { "test:recruits", "test:infantry", "test:legion", "test:cataphracts" }, choices.Select(c => c.Template.Id).ToArray());
            Assert.All(choices, c => Assert.False(c.ByUnlock));
            Assert.All(choices, c => Assert.True(c.CanRecruit));
        }

        [Fact]
        public void MarriageAccessOpensRecruitableBandsButKeepsTierAndRewardRestrictions()
        {
            var kit = Kit();
            var recruitment = new CampRecruitment(kit.Bands, kit.Troops, kit.World, kit.Modifiers, kit.Unlocks, kit.Content.Bands, () => "vlandia");

            Assert.True(recruitment.Choice("test:crossbows")!.CanRecruit);
            Assert.True(recruitment.Choice("test:crossbows")!.ByUnlock);
            Assert.True(recruitment.Choice("test:crossbows")!.ByMarriage);
            Assert.Equal(BandFailure.NotRecruitable, recruitment.Choice("test:khans_guard")!.Failure);
            Assert.True(recruitment.Recruit("test:crossbows").Ok);
        }

        [Fact]
        public void FounderAndBandsConditionsFollowTheCampaignRecordAndSetting()
        {
            var kit = new ScriptTestKit();
            var unlocks = new BandUnlocks();
            var context = kit.Context();
            context.BandUnlocks = unlocks;
            const string founder = "<Condition type=\"campaign_founder_is_female\" />";
            const string bands = "<Condition type=\"bands_enabled\" />";

            Assert.False(kit.Check(founder, context).Passed);
            unlocks.RecordFounder(false);
            unlocks.RecordFounder(true, fromCharacterCreation: true);
            unlocks.RecordFounder(false);
            Assert.True(kit.Check(founder, context).Passed);
            Assert.True(kit.Check(bands, context).Passed);
            context.BandsEnabled = false;
            Assert.False(kit.Check(bands, context).Passed);
        }

        [Fact]
        public void AnUnlockOpensAnotherCulturesOrATierSixOrARewardOnlyBand()
        {
            var kit = Kit();
            kit.Unlocks.Unlock("test:khans_guard");
            kit.Unlocks.Unlock("test:crossbows");
            kit.Unlocks.Unlock("test:not_loaded");

            var choices = kit.Recruitment.Choices();

            Assert.Equal(new[] { "test:recruits", "test:infantry", "test:legion", "test:cataphracts", "test:crossbows", "test:khans_guard" },
                choices.Select(c => c.Template.Id).ToArray());
            Assert.True(choices.Single(c => c.Template.Id == "test:khans_guard").ByUnlock);
            Assert.True(kit.Recruitment.Recruit("test:khans_guard").Ok);
        }

        [Fact]
        public void OutlawRecruitmentReplacesCultureAndPatronageOffers()
        {
            var kit = Kit();
            kit.Troops.Troop("looter", 2, "looters", cost: 50);
            kit.Add(BandTestKit.Template("test:looters", "looter", 10, recruitable: false));
            kit.Unlocks.Unlock("test:khans_guard");
            var recruitment = new CampRecruitment(kit.Bands, kit.Troops, kit.World, kit.Modifiers, kit.Unlocks, kit.Content.Bands,
                () => "vlandia", troop => troop == "imperial_cataphract", troop => troop == "looter");

            Assert.Equal("test:looters", Assert.Single(recruitment.Choices()).Template.Id);
            Assert.Equal(BandFailure.NotRecruitable, recruitment.Recruit("test:legion").Failure);
            Assert.Equal(BandFailure.NotRecruitable, recruitment.Recruit("test:cataphracts").Failure);
            Assert.True(recruitment.Recruit("test:looters").Ok);
        }

        [Fact]
        public void ATemplatesCultureListOrAnyOverridesTheTroopsCulture()
        {
            var kit = Kit();
            kit.Add(BandTestKit.Template("test:sellswords", "vlandian_crossbowman", 8, true, "any"));
            kit.Add(BandTestKit.Template("test:border_bows", "vlandian_crossbowman", 8, true, "empire", "vlandia"));
            kit.Add(BandTestKit.Template("test:vlandian_legion", "imperial_legionary", 8, true, "vlandia"));

            var ids = kit.Recruitment.Choices().Select(c => c.Template.Id).ToList();

            Assert.Contains("test:sellswords", ids);
            Assert.Contains("test:border_bows", ids);
            Assert.DoesNotContain("test:vlandian_legion", ids);
        }

        [Fact]
        public void AHeroWithNoCultureGetsOnlyUnlockedBands()
        {
            var kit = Kit();
            kit.Culture = null;
            Assert.Empty(kit.Recruitment.Choices());

            kit.Unlocks.Unlock("test:legion");
            Assert.Equal("test:legion", Assert.Single(kit.Recruitment.Choices()).Template.Id);
        }

        [Fact]
        public void RecruitingTakesTheGoldAndAddsAFullBand()
        {
            var kit = Kit();

            var result = kit.Recruitment.Recruit("test:legion");

            // 10 men × 100 × 1.05 (a company of one band of 10) × 1.875 markup × 1.1 (tier 3 and up).
            Assert.True(result.Ok);
            Assert.Equal(2166, result.Gold);
            Assert.Equal(10, result.Men);
            Assert.Equal(2834, kit.Gold);
            Assert.Equal(10, kit.Troops.Party["imperial_legionary"]);
            var band = Assert.Single(kit.Ledger.Bands);
            Assert.Equal(1, band.Number);
            Assert.Equal(CampRecruitment.Source, band.Source);
        }

        [Fact]
        public void ThePriceCountsTheCompanyWithTheNewBandInIt()
        {
            var kit = Kit();
            kit.Recruitment.Recruit("test:legion");

            var quote = kit.Recruitment.Quote(kit.Content.Bands.Find("test:legion")!);

            // Two bands, 20 men: 1 + 0.10 + 0.10 = ×1.2.
            Assert.Equal(1000, quote.BaseCost);
            Assert.Equal(1.2f, quote.CompanyFactor, 3);
            Assert.Equal(2475, quote.Total);
        }

        [Fact]
        public void DisbandingAndRecruitingAgainIsNeverCheaperThanRefilling()
        {
            var kit = Kit();
            kit.Recruitment.Recruit("test:legion");
            kit.Recruitment.Recruit("test:infantry");
            kit.Troops.Party["imperial_legionary"] = 0;
            kit.Bands.Reconcile();
            var legion = kit.Ledger.Bands.Single(b => b.TemplateId == "test:legion");

            var refill = kit.Bands.QuoteRefill(legion).Total;
            kit.Bands.Dismiss(legion.Number);
            var recruit = kit.Recruitment.Quote(kit.Content.Bands.Find("test:legion")!).Total;

            Assert.True(recruit >= refill, $"recruit {recruit} < refill {refill}");
        }

        [Fact]
        public void RecruitCostModifiersShowTheirSourceAndStopAtHalfPrice()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandRecruitCost, -0.2f, ModifierKind.Percent, "test:banner");

            var quote = kit.Recruitment.Choice("test:legion")!.Quote;
            Assert.Equal(1733, quote.Total);
            Assert.Equal("test:banner", Assert.Single(quote.Modifiers.Modifiers).SourceId);

            kit.AddModifier(StatKeys.BandRecruitCost, -0.9f, ModifierKind.Percent, "test:miracle");
            var floored = kit.Recruitment.Choice("test:legion")!.Quote;
            Assert.Equal(1083, floored.Total);
            Assert.True(floored.FloorApplied);
        }

        [Fact]
        public void TooLittleGoldGreysTheBandOutAndChangesNothing()
        {
            var kit = Kit();
            kit.Gold = 1049;

            Assert.Equal(BandFailure.NotEnoughGold, kit.Recruitment.Choice("test:legion")!.Failure);
            Assert.Equal(BandFailure.NotEnoughGold, kit.Recruitment.Recruit("test:legion").Failure);
            Assert.Equal(1049, kit.Gold);
            Assert.Equal(0, kit.Ledger.Count);
            Assert.True(kit.Recruitment.Choice("test:infantry")!.CanRecruit);
        }

        [Fact]
        public void AFullCompanyGreysEveryBandOut()
        {
            var kit = Kit();
            for (var i = 0; i < BandService.BaseCapacity; i++)
            {
                Assert.True(kit.Recruitment.Recruit("test:infantry").Ok);
            }

            Assert.All(kit.Recruitment.Choices(), c => Assert.Equal(BandFailure.OverCapacity, c.Failure));
            Assert.Equal(BandFailure.OverCapacity, kit.Recruitment.Recruit("test:legion").Failure);

            kit.AddModifier(StatKeys.RosterCapacity, 1f, source: "test:camp");
            Assert.True(kit.Recruitment.Recruit("test:legion").Ok);
        }

        [Fact]
        public void ClosedOrUnknownBandsCantBeRecruited()
        {
            var kit = Kit();

            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Recruit("test:crossbows").Failure);
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Recruit("test:khans_guard").Failure);
            Assert.Equal(BandFailure.UnknownBand, kit.Recruitment.Recruit("test:nothing").Failure);
            Assert.Null(kit.Recruitment.Choice("test:nothing"));
            Assert.Equal(5000, kit.Gold);
        }

        [Fact]
        public void TheGoldComesBackIfNoMenJoin()
        {
            var kit = Kit();
            kit.Troops.RefuseMen = true;

            var result = kit.Recruitment.Recruit("test:legion");

            Assert.Equal(BandFailure.NoMenAdded, result.Failure);
            Assert.Equal(5000, kit.Gold);
            Assert.Equal(0, kit.Ledger.Count);
        }

        [Fact]
        public void ABandWhoseTroopIsMissingIsLeftOut()
        {
            var kit = Kit();
            kit.Add(BandTestKit.Template("test:ghosts", "imperial_ghost", 10, true, "empire"));

            Assert.DoesNotContain(kit.Recruitment.Choices(), c => c.Template.Id == "test:ghosts");
            Assert.Equal(BandFailure.NoTroop, kit.Recruitment.Recruit("test:ghosts").Failure);
        }
    }

    public class BandUnlockTests
    {
        private readonly ScriptTestKit _kit = new ScriptTestKit();

        [Fact]
        public void UnlocksAddOnceTrimAndSortForSaving()
        {
            var unlocks = new BandUnlocks();

            Assert.True(unlocks.Unlock(" loa:b "));
            Assert.True(unlocks.Unlock("loa:a"));
            Assert.False(unlocks.Unlock("loa:b"));

            Assert.True(unlocks.IsUnlocked("loa:b"));
            Assert.False(unlocks.IsUnlocked(null));
            Assert.Equal(new[] { "loa:a", "loa:b" }, unlocks.ToList().ToArray());
            Assert.True(unlocks.Lock("loa:a"));
            Assert.False(unlocks.Lock("loa:a"));
        }

        [Fact]
        public void LoadReplacesTheSetAndSkipsBlanks()
        {
            var unlocks = new BandUnlocks();
            unlocks.Unlock("loa:old");

            unlocks.Load(new[] { "loa:x", " ", null!, "loa:y" });
            Assert.Equal(new[] { "loa:x", "loa:y" }, unlocks.ToList().ToArray());

            unlocks.Load(null);
            Assert.Equal(0, unlocks.Count);
        }

        [Fact]
        public void TheUnlockBandEffectUnlocksAndThenSaysItWasAlreadyUnlocked()
        {
            var effect = _kit.Effect("<Effect type=\"unlock_band\" band=\"loa:khuzait_khans_guard\"/>");
            Assert.NotNull(effect);
            var context = _kit.Context();
            context.BandUnlocks = new BandUnlocks();

            var first = effect!.Apply(context);
            var second = effect.Apply(context);

            Assert.True(first.Applied);
            Assert.Contains("unlocked band loa:khuzait_khans_guard", first.Message);
            Assert.True(second.Applied);
            Assert.Contains("already", second.Message);
            Assert.True(context.BandUnlocks.IsUnlocked("loa:khuzait_khans_guard"));
        }

        [Fact]
        public void TheUnlockBandEffectSkipsWithoutBands()
        {
            var effect = _kit.Effect("<Effect type=\"unlock_band\" band=\"loa:a\"/>")!;

            Assert.False(effect.Apply(_kit.Context()).Applied);
        }

        [Fact]
        public void TheBandUnlockedConditionChecksTheSet()
        {
            var context = _kit.Context();
            context.BandUnlocks = new BandUnlocks();
            const string Xml = "<Condition type=\"band_unlocked\" band=\"loa:a\"/>";

            Assert.False(_kit.Check(Xml, context).Passed);
            context.BandUnlocks.Unlock("loa:a");
            Assert.True(_kit.Check(Xml, context).Passed);
            Assert.False(_kit.Check(Xml).Passed);
        }

        [Fact]
        public void BothNeedABand()
        {
            Assert.Null(_kit.Effect("<Effect type=\"unlock_band\"/>"));
            Assert.Null(_kit.Condition("<Condition type=\"band_unlocked\"/>"));
            Assert.Contains(_kit.Issues, i => i.Message.Contains("band"));
        }
    }
}
