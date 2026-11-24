using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Bands;
using Xunit;

namespace LOA.Tests
{
    public class MarketRulesTests
    {
        private static StatBreakdown None() => new StatBreakdown(StatKeys.MarketOffers, new List<Modifier>(), 0f, 0f, 0f);

        private static StatBreakdown Flat(float value) => new StatBreakdown(StatKeys.MarketOffers, new List<Modifier>(), value, 0f, 0f);

        private static StatBreakdown Percent(float value) => new StatBreakdown(StatKeys.MarketBandPrice, new List<Modifier>(), 0f, value, 0f);

        [Theory]
        [InlineData(0d, 0)]
        [InlineData(6.99d, 0)]
        [InlineData(7d, 1)]
        [InlineData(84.5d, 12)]
        [InlineData(-3d, 0)]
        public void WeekOfIsTheDayOverSevenRoundedDown(double day, int week) => Assert.Equal(week, MarketRules.WeekOf(day));

        [Theory]
        [InlineData(1000f, 0f, 3)]
        [InlineData(3999f, 0f, 3)]
        [InlineData(4000f, 0f, 4)]
        [InlineData(7000f, 0f, 5)]
        [InlineData(7000f, 2f, 7)]
        [InlineData(7000f, 10f, MarketRules.MaxOffers)]
        [InlineData(1000f, -10f, MarketRules.MinOffers)]
        public void OfferCountGrowsWithProsperityAndMarketOffers(float prosperity, float bonus, int expected)
            => Assert.Equal(expected, MarketRules.OfferCount(prosperity, Flat(bonus)));

        [Theory]
        [InlineData(0f, 3)]
        [InlineData(2999f, 3)]
        [InlineData(3000f, 4)]
        [InlineData(5999f, 4)]
        [InlineData(6000f, 5)]
        [InlineData(20000f, 5)]
        public void MaxTierFollowsProsperityAndStopsAtFive(float prosperity, int tier) => Assert.Equal(tier, MarketRules.MaxTier(prosperity));

        [Fact]
        public void EligibleFiltersByMarketWeightTroopTierAndCultureAndSortsById()
        {
            var troops = new FakeTroopWorld()
                .Troop("e_t3", 3, "empire").Troop("e_t4", 4, "empire").Troop("e_t6", 6, "empire").Troop("v_t3", 3, "vlandia");
            var town = new TownInfo("town_e", "Town", "empire", 3500f, 0);
            var templates = new[]
            {
                BandTestKit.Template("test:z_local", "e_t3"),
                BandTestKit.Template("test:a_tier4", "e_t4"),
                BandTestKit.Template("test:elite", "e_t6"),                       // tier 6 is above the town's max
                BandTestKit.Template("test:reward", "e_t3", market: false),        // reward only
                BandTestKit.Template("test:never", "e_t3", weight: 0),            // weight 0
                BandTestKit.Template("test:ghost", "missing"),                    // no such troop
                BandTestKit.Template("test:foreign", "v_t3"),                     // vlandian troop, own culture only
                BandTestKit.Template("test:hired_abroad", "v_t3", 10, true, 10, "empire"),
                BandTestKit.Template("test:anywhere", "v_t3", 10, true, 10, BandTemplate.AnyCulture),
                BandTestKit.Template("test:elsewhere", "e_t3", 10, true, 10, "battania"),
            };

            var eligible = MarketRules.Eligible(templates, town, troops.GetTroop);

            Assert.Equal(new[] { "test:a_tier4", "test:anywhere", "test:hired_abroad", "test:z_local" }, eligible.Select(t => t.Id).ToArray());
        }

        [Fact]
        public void PickNeverRepeatsAndStopsWhenThePoolRunsOut()
        {
            var pool = new[] { BandTestKit.Template("test:a", "t"), BandTestKit.Template("test:b", "t"), BandTestKit.Template("test:c", "t", weight: 0) };

            var picked = MarketRules.Pick(pool, 5, new SeededRandom(3));

            Assert.Equal(2, picked.Count);
            Assert.Equal(new[] { "test:a", "test:b" }, picked.Select(t => t.Id).OrderBy(id => id).ToArray());
        }

        [Fact]
        public void PickFollowsTheWeights()
        {
            var pool = new[] { BandTestKit.Template("test:common", "t", weight: 30), BandTestKit.Template("test:rare", "t", weight: 10) };
            var random = new SeededRandom(42);
            const int rolls = 4000;

            var common = Enumerable.Range(0, rolls).Count(_ => MarketRules.Pick(pool, 1, random)[0].Id == "test:common");

            Assert.InRange(common / (double)rolls, 0.72, 0.78);
        }

        [Fact]
        public void TheSameSeedPicksTheSameBands()
        {
            var pool = Enumerable.Range(0, 10).Select(i => BandTestKit.Template("test:b" + i, "t", weight: i + 1)).ToList();

            var first = MarketRules.Pick(pool, 4, new SeededRandom(9)).Select(t => t.Id);
            var second = MarketRules.Pick(pool, 4, new SeededRandom(9)).Select(t => t.Id);

            Assert.Equal(first, second);
        }

        [Theory]
        [InlineData(0, 1000)]
        [InlineData(100, 750)]
        [InlineData(-100, 1250)]
        [InlineData(40, 900)]
        [InlineData(300, 750)]
        public void PriceIsRecruitPriceTimesSizeTimesRelation(int relation, int total)
        {
            var quote = MarketRules.Price(BandTestKit.Template("test:a", "t", 10), 100, relation, None());

            Assert.Equal(1000, quote.BaseCost);
            Assert.Equal(total, quote.Total);
            Assert.False(quote.FloorApplied);
        }

        [Fact]
        public void PriceModifiersStackWithRelationButNotBelowHalf()
        {
            var template = BandTestKit.Template("test:a", "t", 10);

            Assert.Equal(600, MarketRules.Price(template, 100, 0, Percent(-0.4f)).Total);
            var floored = MarketRules.Price(template, 100, 100, Percent(-0.5f));
            Assert.Equal(500, floored.Total);
            Assert.True(floored.FloorApplied);
            Assert.Equal(1500, MarketRules.Price(template, 100, 0, Percent(0.5f)).Total);
        }

        [Fact]
        public void AFreeBandIsNeverFlaggedAsFloored()
        {
            var quote = PriceQuote.Create(0, 10, 0.75f, Percent(-0.9f));

            Assert.Equal(0, quote.Total);
            Assert.False(quote.FloorApplied);
        }
    }

    public class MarketBoardTests
    {
        private static MarketOffer Offer(string town, int week, int slot, string id = "test:a") => new MarketOffer(town, week, slot, id);

        [Fact]
        public void ATownHasOffersOnlyForTheWeekItWasRolled()
        {
            var board = new MarketBoard();
            Assert.False(board.TryGet("town_a", 3, out _));

            board.Set("town_a", 3, new[] { Offer("town_a", 3, 1), Offer("town_a", 3, 0), Offer("town_a", 2, 2) });

            Assert.True(board.TryGet("town_a", 3, out var offers));
            Assert.Equal(new[] { 0, 1 }, offers.Select(o => o.Slot).ToArray());
            Assert.False(board.TryGet("town_a", 4, out _));
        }

        [Fact]
        public void ATownRolledWithNothingStillCountsAsRolled()
        {
            var board = new MarketBoard();

            board.Set("town_a", 3, new MarketOffer[0]);

            Assert.True(board.TryGet("town_a", 3, out var offers));
            Assert.Empty(offers);
        }

        [Fact]
        public void RestoreKeepsOnlyThisWeekAndTheFirstOfARepeatedSlot()
        {
            var board = new MarketBoard();
            board.Set("town_old", 5, new[] { Offer("town_old", 5, 0) });

            board.Restore(new[]
            {
                Offer("town_a", 5, 0, "test:first"),
                Offer("town_a", 5, 0, "test:repeat"),
                Offer("town_a", 5, 1),
                Offer("town_b", 4, 0),
            }, 5);

            Assert.Equal(1, board.TownCount);
            Assert.True(board.TryGet("town_a", 5, out var offers));
            Assert.Equal(new[] { "test:first", "test:a" }, offers.Select(o => o.TemplateId).ToArray());
            Assert.Equal(2, board.ToList(5).Count);
            Assert.Empty(board.ToList(4));
        }
    }

    public class MarketServiceTests
    {
        private static BandTestKit Kit(float prosperity = 2000f, int relation = 0)
        {
            var kit = new BandTestKit(seed: 7);
            kit.Troops.Town("town_e", "empire", prosperity, relation);
            for (var i = 0; i < 6; i++)
            {
                kit.Troops.Troop("e_troop" + i, 3, "empire", cost: 50);
                kit.Add(BandTestKit.Template("test:band" + i, "e_troop" + i, size: 10));
            }

            return kit;
        }

        [Fact]
        public void ATownIsRolledOnceAWeek()
        {
            var kit = Kit();
            var market = kit.Market;

            var first = market.OffersFor("town_e");
            var again = market.OffersFor("town_e");
            kit.Clock.Now += MarketRules.DaysPerWeek;
            var nextWeek = market.OffersFor("town_e");

            Assert.Equal(3, first.Count);
            Assert.Equal(3, first.Select(o => o.TemplateId).Distinct().Count());
            Assert.Equal(first, again); // the same offer objects, so a purchase marks the stored offer sold
            Assert.NotSame(first[0], nextWeek[0]);
            Assert.All(nextWeek, o => Assert.Equal(market.CurrentWeek, o.Week));
        }

        [Fact]
        public void AnUnknownTownHasNoOffers()
        {
            Assert.Empty(Kit().Market.OffersFor("town_nowhere"));
        }

        [Fact]
        public void MarketOffersAddToTheCount()
        {
            var kit = Kit();
            kit.AddModifier(StatKeys.MarketOffers, 2f);

            Assert.Equal(5, kit.Market.OffersFor("town_e").Count);
        }

        [Fact]
        public void QuoteUsesTheOwnersRelation()
        {
            var kit = Kit(relation: 100);
            var offer = kit.Market.OffersFor("town_e")[0];

            var quote = kit.Market.Quote(offer)!;

            Assert.Equal(500, quote.BaseCost);
            Assert.Equal(375, quote.Total);
        }

        [Fact]
        public void BuyingTakesTheGoldAddsTheBandAndMarksItSold()
        {
            var kit = Kit();
            kit.Gold = 1200;
            var market = kit.Market;
            var offer = market.OffersFor("town_e")[1];

            var result = market.Buy("town_e", 1);

            Assert.True(result.Ok, result.Failure.ToString());
            Assert.Equal(500, result.Gold);
            Assert.Equal(700, kit.Gold);
            Assert.True(offer.Sold);
            var band = Assert.Single(kit.Ledger.Bands);
            Assert.Equal(offer.TemplateId, band.TemplateId);
            Assert.Equal("market:town_e", band.Source);
            Assert.Equal(10, band.Current);
            Assert.Equal(BandFailure.AlreadySold, market.Buy("town_e", 1).Failure);
            Assert.Equal(700, kit.Gold);
        }

        [Fact]
        public void BuyingNeedsRoomAndGold()
        {
            var kit = Kit();
            var market = kit.Market;
            market.OffersFor("town_e");

            kit.Gold = 499;
            Assert.Equal(BandFailure.NotEnoughGold, market.Buy("town_e", 0).Failure);

            kit.Gold = 5000;
            kit.AddModifier(StatKeys.RosterCapacity, -3f);
            Assert.Equal(BandFailure.OverCapacity, market.CanBuy(market.OffersFor("town_e")[0], out var quote));
            Assert.NotNull(quote);
            Assert.Equal(BandFailure.OverCapacity, market.Buy("town_e", 0).Failure);
            Assert.Equal(5000, kit.Gold);
            Assert.Equal(0, kit.Ledger.Count);
        }

        [Fact]
        public void IfNoMenJoinTheGoldIsHandedBack()
        {
            var kit = Kit();
            kit.Gold = 1000;
            kit.Troops.RefuseMen = true;
            var market = kit.Market;

            var result = market.Buy("town_e", 0);

            Assert.Equal(BandFailure.NoMenAdded, result.Failure);
            Assert.Equal(1000, kit.Gold);
            Assert.False(market.OffersFor("town_e")[0].Sold);
        }

        [Fact]
        public void ABadSlotIsNoOffer()
        {
            var kit = Kit();
            kit.Gold = 1000;

            Assert.Equal(BandFailure.NoOffer, kit.Market.Buy("town_e", 7).Failure);
        }

        [Fact]
        public void AnOfferWhoseTroopIsGoneCannotBeBought()
        {
            var kit = Kit();
            kit.Gold = 1000;
            var offer = kit.Market.OffersFor("town_e")[0];
            kit.Troops.Troops.Remove(kit.Market.TemplateOf(offer)!.TroopId);

            Assert.Equal(BandFailure.NoTroop, kit.Market.CanBuy(offer, out _));
        }
    }
}
