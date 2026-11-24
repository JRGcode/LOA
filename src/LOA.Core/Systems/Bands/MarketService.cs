using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// The mercenary market: each town's weekly offers, their prices and buying them. Holds no state of its
    /// own (the offers live on the <see cref="MarketBoard"/>), so LoaServices makes one on demand.
    /// Design: "Troops and rewards", Unit acquisition. Decisions are in docs/tasks/C02-mercenary-market.md.
    /// </summary>
    public sealed class MarketService
    {
        private readonly MarketBoard _board;
        private readonly BandService _bands;
        private readonly ITroopWorld _troops;
        private readonly IGameWorld _world;
        private readonly ModifierService _modifiers;
        private readonly IGameClock _clock;
        private readonly IRandom _random;
        private readonly ContentRegistry<BandTemplate>? _templates;

        public MarketService(MarketBoard board, BandService bands, ITroopWorld troops, IGameWorld world, ModifierService modifiers,
            IGameClock clock, IRandom random, ContentRegistry<BandTemplate>? templates)
        {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _bands = bands ?? throw new ArgumentNullException(nameof(bands));
            _troops = troops ?? throw new ArgumentNullException(nameof(troops));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _templates = templates;
        }

        public int CurrentWeek => MarketRules.WeekOf(_clock.Now);

        public MarketBoard Board => _board;

        /// <summary>The town's offers this week, rolled now if this is the first look this week. Empty for an unknown town.</summary>
        public IReadOnlyList<MarketOffer> OffersFor(string townId)
        {
            var week = CurrentWeek;
            if (_board.TryGet(townId, week, out var offers))
            {
                return offers;
            }

            return Roll(townId);
        }

        /// <summary>Rolls the town's offers for this week, replacing any it had.</summary>
        public IReadOnlyList<MarketOffer> Roll(string townId)
        {
            var week = CurrentWeek;
            var town = _troops.GetTown(townId);
            if (town == null)
            {
                return Array.Empty<MarketOffer>();
            }

            var eligible = MarketRules.Eligible(_templates?.Entries.Select(e => e.Value) ?? Enumerable.Empty<BandTemplate>(), town, _troops.GetTroop);
            var count = MarketRules.OfferCount(town.Prosperity, _modifiers.Calculate(StatKeys.MarketOffers));
            var picked = MarketRules.Pick(eligible, count, _random);
            var offers = picked.Select((t, slot) => new MarketOffer(townId, week, slot, t.Id)).ToList();
            _board.Set(townId, week, offers);
            return offers;
        }

        public BandTemplate? TemplateOf(MarketOffer offer) => _templates?.Find(offer.TemplateId);

        /// <summary>The offer's price now, or null if its template or town is gone.</summary>
        public PriceQuote? Quote(MarketOffer offer)
        {
            var template = TemplateOf(offer);
            var town = _troops.GetTown(offer.TownId);
            if (template == null || town == null)
            {
                return null;
            }

            return MarketRules.Price(template, _troops.GetRecruitCost(template.TroopId), town.OwnerRelation, _modifiers.Calculate(StatKeys.MarketBandPrice));
        }

        /// <summary>
        /// Why an offer can't be bought now, or <see cref="BandFailure.None"/>. Checks sold, capacity and
        /// gold, in that order, so the menu shows the first reason.
        /// </summary>
        public BandFailure CanBuy(MarketOffer offer, out PriceQuote? quote)
        {
            quote = null;
            if (offer.Sold)
            {
                return BandFailure.AlreadySold;
            }

            var template = TemplateOf(offer);
            if (template == null || _troops.GetTroop(template.TroopId) == null)
            {
                return BandFailure.NoTroop;
            }

            quote = Quote(offer);
            if (quote == null)
            {
                return BandFailure.NoOffer;
            }

            if (!_bands.HasRoom)
            {
                return BandFailure.OverCapacity;
            }

            var hero = _world.MainHeroId;
            if (string.IsNullOrEmpty(hero))
            {
                return BandFailure.NoPlayer;
            }

            return _world.GetGold(hero!) < quote.Total ? BandFailure.NotEnoughGold : BandFailure.None;
        }

        /// <summary>Buys this week's offer in a slot of a town: takes the gold, adds the band, marks it sold.</summary>
        public BandResult Buy(string townId, int slot)
        {
            var offer = OffersFor(townId).FirstOrDefault(o => o.Slot == slot);
            if (offer == null)
            {
                return BandResult.Fail(BandFailure.NoOffer);
            }

            _bands.Reconcile();
            var failure = CanBuy(offer, out var quote);
            if (failure != BandFailure.None)
            {
                return BandResult.Fail(failure);
            }

            if (!_bands.TryPay(quote!.Total, out failure))
            {
                return BandResult.Fail(failure);
            }

            var given = _bands.Give(TemplateOf(offer)!, "market:" + townId);
            if (!given.Ok)
            {
                // Nothing joined, so hand the gold back.
                _world.ChangeGold(_world.MainHeroId!, quote.Total);
                return given;
            }

            offer.Sold = true;
            return BandResult.Done(given.Band!, given.Men, quote.Total, given.OverCapacity);
        }
    }
}
