using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// The player's bands, in the order they joined, and their reconcile with the party roster. Plain C#,
    /// so tests reach every rule. Reconcile hands each troop type's count in the roster to that type's bands
    /// in band order, each up to its full size; any men left over are unbanded (vanilla troops, upgrades,
    /// men who were in the party before the band).
    /// </summary>
    public sealed class BandLedger
    {
        private readonly List<Band> _bands = new List<Band>();
        private int _nextNumber = 1;

        public IReadOnlyList<Band> Bands => _bands;

        public int Count => _bands.Count;

        public Band? Find(int number) => _bands.FirstOrDefault(b => b.Number == number);

        /// <summary>Adds a band with the next free number. Its Current starts at <paramref name="current"/>.</summary>
        public Band Add(string templateId, string troopId, int fullSize, double day, string source, int current)
        {
            var band = new Band(_nextNumber++, templateId, troopId, fullSize, day, source)
            {
                Current = Math.Max(0, Math.Min(current, Math.Max(1, fullSize))),
            };
            _bands.Add(band);
            return band;
        }

        public bool Remove(int number) => _bands.RemoveAll(b => b.Number == number) > 0;

        public void Clear()
        {
            _bands.Clear();
            _nextNumber = 1;
        }

        /// <summary>
        /// Replaces the ledger with saved bands. Bands with a repeated number are skipped and named in
        /// <paramref name="skipped"/>. Current is 0 until the next reconcile.
        /// </summary>
        public void Restore(IEnumerable<Band> bands, out List<string> skipped)
        {
            skipped = new List<string>();
            _bands.Clear();
            foreach (var band in (bands ?? Enumerable.Empty<Band>()).OrderBy(b => b.Number))
            {
                if (_bands.Any(b => b.Number == band.Number))
                {
                    skipped.Add($"band #{band.Number} ({band.TemplateId}) has the same number as another band");
                    continue;
                }

                _bands.Add(band);
            }

            _nextNumber = _bands.Count == 0 ? 1 : _bands.Max(b => b.Number) + 1;
        }

        /// <summary>
        /// Sets each band's Current from the roster. <paramref name="partyCount"/> gives the roster's count
        /// for a troop id, wounded included. Returns the unbanded men left over, per troop id, for troop
        /// types that have a band.
        /// </summary>
        public IReadOnlyDictionary<string, int> Reconcile(Func<string, int> partyCount)
        {
            if (partyCount == null)
            {
                throw new ArgumentNullException(nameof(partyCount));
            }

            var unbanded = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var group in _bands.GroupBy(b => b.TroopId, StringComparer.Ordinal))
            {
                var left = Math.Max(0, partyCount(group.Key));
                foreach (var band in group.OrderBy(b => b.Number))
                {
                    var take = Math.Min(left, band.FullSize);
                    band.Current = take;
                    left -= take;
                }

                if (left > 0)
                {
                    unbanded[group.Key] = left;
                }
            }

            return unbanded;
        }
    }
}
