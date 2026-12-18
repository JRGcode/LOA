using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.State;
using LOA.Systems.Bands;
using LOA.Systems.Contracts;
using Xunit;

namespace LOA.Tests
{
    /// <summary>
    /// Band variety: the Barracks tier ladder, the clan tier gate on tier 6, the +10% price from tier 3, and the
    /// other ways a band opens (a region's lords, a camp purpose, a road offer) and the scripts behind them.
    /// </summary>
    public class BandVarietyTests
    {
        /// <summary>An imperial hero with 5000 gold, no Barracks upgrades and clan tier 0.</summary>
        private static BandTestKit Kit()
        {
            var kit = new BandTestKit();
            kit.Culture = "empire";
            kit.Gold = 5000;
            kit.Troops
                .Troop("imperial_recruit", 1, "empire", cost: 10)
                .Troop("imperial_infantryman", 2, "empire", cost: 50)
                .Troop("imperial_trained_infantryman", 3, "empire", cost: 60)
                .Troop("imperial_legionary", 5, "empire", cost: 100)
                .Troop("imperial_cataphract", 6, "empire", cost: 200)
                .Troop("vlandian_crossbowman", 3, "vlandia", cost: 60)
                .Troop("vlandian_banner_knight", 6, "vlandia", cost: 250)
                .Troop("eastern_mercenary", 3, "neutral_culture", cost: 60)
                .Troop("imperial_vigla_recruit", 2, "empire", cost: 40)
                .Troop("vlandian_squire", 2, "vlandia", cost: 40);
            kit.Add(BandTestKit.Template("test:recruits", "imperial_recruit", 13));
            kit.Add(BandTestKit.Template("test:infantry", "imperial_infantryman", 10));
            kit.Add(BandTestKit.Template("test:trained", "imperial_trained_infantryman", 10));
            kit.Add(BandTestKit.Template("test:legion", "imperial_legionary", 6));
            kit.Add(BandTestKit.Template("test:cataphracts", "imperial_cataphract", 4));
            kit.Add(BandTestKit.Template("test:crossbows", "vlandian_crossbowman", 10));
            kit.Add(BandTestKit.Template("test:banner_knights", "vlandian_banner_knight", 4));
            kit.Add(Grouped("test:mercs", "eastern_mercenary", "mercenary"));
            kit.Add(Grouped("test:vigla", "imperial_vigla_recruit", "noble"));
            kit.Add(Grouped("test:squires", "vlandian_squire", "noble"));
            return kit;
        }

        private static BandTemplate Grouped(string id, string troop, string group) =>
            new BandTemplate(id, troop, 10, false, new string[0], null, null, "test.xml", 1, group: group);

        private static string[] Open(CampRecruitment recruitment) =>
            recruitment.Choices().Where(c => c.CanRecruit).Select(c => c.Template.Id).ToArray();

        [Fact]
        public void ANewCampRecruitsTiersOneAndTwoAndGreysOutTheRest()
        {
            var kit = Kit();
            var recruitment = kit.Recruitment;

            Assert.Equal(2, recruitment.MaxTierNow);
            Assert.Equal(new[] { "test:recruits", "test:infantry" }, Open(recruitment));
            var legion = recruitment.Choice("test:legion")!;
            Assert.Equal(BandFailure.TierLocked, legion.Failure);
            Assert.Equal(2, legion.MaxTier);
            Assert.Equal(BandFailure.TierLocked, recruitment.Recruit("test:trained").Failure);
            Assert.Equal(5000, kit.Gold);
        }

        [Fact]
        public void TheListPutsRecruitableBandsFirstThenGoldShortThenLockedEachByTier()
        {
            var kit = Kit();
            kit.Gold = kit.Recruitment.Choice("test:recruits")!.Quote.Total;
            var choices = kit.Recruitment.Choices();

            int Rank(RecruitChoice c) => c.Failure == BandFailure.None ? 0 : c.Failure == BandFailure.NotEnoughGold ? 1 : 2;
            var ranks = choices.Select(Rank).ToArray();
            Assert.Equal(ranks.OrderBy(r => r), ranks);
            Assert.Equal("test:recruits", choices[0].Template.Id);
            Assert.Contains(choices, c => Rank(c) == 1);
            Assert.Contains(choices, c => Rank(c) == 2);
            foreach (var group in choices.GroupBy(c => (Rank(c), c.ByUnlock)))
            {
                var tiers = group.Select(c => c.Troop.Tier).ToArray();
                Assert.Equal(tiers.OrderBy(t => t), tiers);
            }
        }

        [Theory]
        [InlineData(1, 0, 3)]
        [InlineData(2, 0, 4)]
        [InlineData(3, 0, 5)]
        [InlineData(4, 1, 5)]
        [InlineData(4, 2, 6)]
        public void EachBarracksLevelRaisesTheTierAndTheTopTierAlsoNeedsClanTierTwo(int bonus, int clanTier, int expected)
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandMaxTier, bonus, source: "test:barracks");
            kit.ClanTier = clanTier;

            Assert.Equal(expected, kit.Recruitment.MaxTierNow);
        }

        [Fact]
        public void TheClanGateIsNamedOnTheTopTierHint()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandMaxTier, 4, source: "test:barracks");
            kit.ClanTier = 1;

            var cataphracts = kit.Recruitment.Choice("test:cataphracts")!;
            Assert.Equal(BandFailure.TierLocked, cataphracts.Failure);
            Assert.True(cataphracts.TopTierNeedsClan);
            Assert.True(kit.Recruitment.Choice("test:legion")!.CanRecruit);

            kit.ClanTier = 2;
            Assert.True(kit.Recruitment.Recruit("test:cataphracts").Ok);
        }

        [Fact]
        public void TheCampsTierStaysBetweenOneAndSix()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandMaxTier, 20, source: "test:lots");
            kit.ClanTier = 6;
            Assert.Equal(CampRecruitment.MaxTier, kit.Recruitment.MaxTierNow);

            var low = Kit();
            low.AddModifier(StatKeys.BandMaxTier, -20, source: "test:none");
            Assert.Equal(CampRecruitment.MinTier, low.Recruitment.MaxTierNow);
        }

        [Fact]
        public void TroopsFromTierThreeCostTenPercentMoreAndTheTooltipSaysSo()
        {
            Assert.Equal(1d, PriceQuote.TierMarkupFor(1));
            Assert.Equal(1d, PriceQuote.TierMarkupFor(2));
            Assert.Equal(1.1d, PriceQuote.TierMarkupFor(3), 6);
            Assert.Equal(1.1d, PriceQuote.TierMarkupFor(6), 6);

            var kit = Kit();
            kit.AddModifier(StatKeys.BandMaxTier, 4, source: "test:barracks");
            var infantry = kit.Recruitment.Choice("test:infantry")!.Quote;
            var trained = kit.Recruitment.Choice("test:trained")!.Quote;

            // Same men (10), same company (none yet), 50 vs 60 denars a man: only the tier markup differs.
            Assert.Equal(1d, infantry.TierMarkup);
            Assert.Equal(1.1d, trained.TierMarkup, 6);
            Assert.Equal(System.Math.Round(infantry.Total * 60 / 50.0 * 1.1), trained.Total, 0);
        }

        [Fact]
        public void ARegionsBandsOpenAtEveryTierTheBarracksAllows()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandMaxTier, 1, source: "test:barracks");
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Choice("test:crossbows")!.Failure);

            Assert.True(kit.Unlocks.UnlockCulture("culture:vlandia"));
            Assert.False(kit.Unlocks.UnlockCulture("Vlandia"));

            var crossbows = kit.Recruitment.Choice("test:crossbows")!;
            Assert.True(crossbows.CanRecruit);
            Assert.Equal(BandOpening.Region, crossbows.OpenedBy);
            Assert.True(crossbows.ByUnlock);
            Assert.Equal(BandFailure.TierLocked, kit.Recruitment.Choice("test:banner_knights")!.Failure);
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Choice("test:squires")!.Failure);
        }

        [Fact]
        public void APurposeOpensItsGroupAndOwnCultureKeepsToTheHerosPeople()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandMaxTier, 1, source: "test:barracks");
            Assert.DoesNotContain("test:mercs", Open(kit.Recruitment));

            kit.Access.PurposeBands = () => new[] { new PurposeBands("mercenary", false) };
            var mercs = kit.Recruitment.Choice("test:mercs")!;
            Assert.True(mercs.CanRecruit);
            Assert.Equal(BandOpening.Purpose, mercs.OpenedBy);

            kit.Access.PurposeBands = () => new[] { new PurposeBands("noble", true) };
            Assert.True(kit.Recruitment.Choice("test:vigla")!.CanRecruit);
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Choice("test:squires")!.Failure);
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Choice("test:mercs")!.Failure);
        }

        [Fact]
        public void OwnCultureOpensBanditGangsByTheCulturesTheyAreTaggedWith()
        {
            var kit = Kit();
            kit.Troops
                .Troop("steppe_bandits_bandit", 2, "steppe_bandits", cost: 30)
                .Troop("forest_bandits_bandit", 2, "forest_bandits", cost: 30);
            kit.Add(new BandTemplate("test:steppe_gang", "steppe_bandits_bandit", 11, false, new[] { "khuzait" }, null, null, "test.xml", 1, bandit: true, group: "regional_bandits"));
            kit.Add(new BandTemplate("test:forest_gang", "forest_bandits_bandit", 11, false, new[] { "battania" }, null, null, "test.xml", 1, bandit: true, group: "regional_bandits"));
            kit.Access.PurposeBands = () => new[] { new PurposeBands("regional_bandits", true) };

            // An imperial hero's homeland has neither gang.
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Choice("test:steppe_gang")!.Failure);
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Choice("test:forest_gang")!.Failure);

            kit.Culture = "khuzait";
            var steppe = kit.Recruitment.Choice("test:steppe_gang")!;
            Assert.True(steppe.CanRecruit);
            Assert.Equal(BandOpening.Purpose, steppe.OpenedBy);
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Choice("test:forest_gang")!.Failure);

            // Without the purpose, the culture tag alone opens nothing: the gangs stay locked.
            kit.Access.PurposeBands = () => new PurposeBands[0];
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Choice("test:steppe_gang")!.Failure);
        }

        [Fact]
        public void RoadOffersAreTheLocalCulturesBandsWithinTheTierLimit()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.BandMaxTier, 1, source: "test:barracks");
            kit.Access.LocalCulture = () => "vlandia";

            var offers = kit.Recruitment.Offers();

            Assert.Equal(new[] { "test:crossbows" }, offers.Select(o => o.Template.Id).ToArray());
            Assert.Equal(BandOpening.Offer, offers[0].OpenedBy);
            Assert.Equal(BandFailure.NotRecruitable, kit.Recruitment.Recruit("test:crossbows").Failure);
            Assert.True(kit.Recruitment.Recruit("test:crossbows", offered: true).Ok);
        }

        [Fact]
        public void WithNoKnownPlaceOffersFallBackToTheCampsOwnChoices()
        {
            var kit = Kit();

            Assert.Equal(new[] { "test:recruits", "test:infantry" }, kit.Recruitment.Offers().Select(o => o.Template.Id).ToArray());
        }

        [Fact]
        public void CultureUnlocksAreSavedWithTheBandUnlocks()
        {
            var unlocks = new BandUnlocks();
            unlocks.UnlockCulture("aserai");
            unlocks.Unlock("loa:ghilman_tier_1");

            Assert.True(unlocks.IsCultureUnlocked("culture:aserai"));
            Assert.Equal(new[] { "aserai" }, unlocks.UnlockedCultures.ToArray());
            Assert.False(unlocks.IsUnlocked("loa:aserai_recruit"));
        }

        [Fact]
        public void LordContractsAtLeastCountsOneCulturesLords()
        {
            var kit = new ScriptTestKit();
            var context = kit.Context();
            const string xml = "<Condition type=\"lord_contracts_at_least\" culture=\"culture:vlandia\" value=\"2\" />";

            Assert.False(kit.Check(xml, context).Passed);
            var progress = new ContractState();
            context.ContractProgress = progress;
            progress.RecordSuccess(false, "vlandia");
            progress.RecordSuccess(false, "empire");
            Assert.False(kit.Check(xml, context).Passed);
            progress.RecordSuccess(false, "vlandia");
            Assert.True(kit.Check(xml, context).Passed);
        }

        [Fact]
        public void LordContractsAtLeastNeedsAPositiveCount()
        {
            var kit = new ScriptTestKit();

            Assert.Null(kit.Condition("<Condition type=\"lord_contracts_at_least\" culture=\"vlandia\" value=\"0\" />"));
            Assert.Null(kit.Condition("<Condition type=\"lord_contracts_at_least\" value=\"3\" />"));
        }

        [Fact]
        public void UnlockCultureBandsOpensTheCultureOnce()
        {
            var kit = new ScriptTestKit();
            var context = kit.Context();
            var effect = kit.Effect("<Effect type=\"unlock_culture_bands\" culture=\"khuzait\" />")!;

            Assert.False(effect.Apply(context).Applied);
            var unlocks = new BandUnlocks();
            context.BandUnlocks = unlocks;
            Assert.True(effect.Apply(context).Applied);
            Assert.True(unlocks.IsCultureUnlocked("khuzait"));
            Assert.True(effect.Apply(context).Applied);
        }

        [Fact]
        public void ClanRelationAtLeastAsksTheClansLivingLeader()
        {
            var kit = new ScriptTestKit();
            var heroes = new FakeHeroWorld();
            var context = kit.Context();
            context.Heroes = heroes;
            const string xml = "<Condition type=\"clan_relation_at_least\" clan=\"clan:ghilman\" value=\"90\" />";

            Assert.False(kit.Check(xml, context).Passed);
            heroes.ClanLeaders["ghilman"] = "hero:ghilman_leader";
            heroes.Relations["hero:ghilman_leader"] = 89;
            Assert.False(kit.Check(xml, context).Passed);
            heroes.Relations["hero:ghilman_leader"] = 90;
            Assert.True(kit.Check(xml, context).Passed);
            Assert.Null(kit.Condition("<Condition type=\"clan_relation_at_least\" clan=\"ghilman\" value=\"101\" />"));
        }
    }
}
