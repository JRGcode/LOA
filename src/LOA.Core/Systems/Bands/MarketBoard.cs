using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// Every town's offers this week. A town is rolled the first time it is looked at in a new week, so
    /// towns nobody visits cost nothing. Only the current week's offers are worth saving.
    /// </summary>
    public sealed class MarketBoard
    {
        private readonly Dictionary<string, Stock> _towns = new Dictionary<string, Stock>(StringComparer.Ordinal);

        public int TownCount => _towns.Count;

        /// <summary>
        /// The town's offers if they were rolled in <paramref name="week"/>. A town rolled with nothing to sell
        /// still counts as rolled, so it isn't rolled again all week.
        /// </summary>
        public bool TryGet(string townId, int week, out IReadOnlyList<MarketOffer> offers)
        {
            if (_towns.TryGetValue(townId, out var stock) && stock.Week == week)
            {
                offers = stock.Offers;
                return true;
            }

            offers = Array.Empty<MarketOffer>();
            return false;
        }

        /// <summary>Replaces a town's offers for <paramref name="week"/>. Offers from other weeks are ignored.</summary>
        public void Set(string townId, int week, IEnumerable<MarketOffer> offers)
        {
            var list = (offers ?? Enumerable.Empty<MarketOffer>()).Where(o => o.Week == week).OrderBy(o => o.Slot).ToList();
            _towns[townId] = new Stock(week, list);
        }

        public bool Remove(string townId) => _towns.Remove(townId);

        public void Clear() => _towns.Clear();

        /// <summary>Loads saved offers. Offers from weeks other than <paramref name="week"/>, and repeated slots, are dropped.</summary>
        public void Restore(IEnumerable<MarketOffer> offers, int week)
        {
            Clear();
            foreach (var group in (offers ?? Enumerable.Empty<MarketOffer>()).Where(o => o.Week == week).GroupBy(o => o.TownId, StringComparer.Ordinal))
            {
                var slots = new HashSet<int>();
                Set(group.Key, week, group.Where(o => slots.Add(o.Slot)).ToList());
            }
        }

        /// <summary>Every offer from <paramref name="week"/>, for saving.</summary>
        public List<MarketOffer> ToList(int week) =>
            _towns.Values.Where(s => s.Week == week).SelectMany(s => s.Offers).ToList();

        private sealed class Stock
        {
            public Stock(int week, List<MarketOffer> offers)
            {
                Week = week;
                Offers = offers;
            }

            public int Week { get; }

            public List<MarketOffer> Offers { get; }
        }
    }
}
