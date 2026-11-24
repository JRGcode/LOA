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

        public IReadOnlyList<Band> Bands => _bands;

        public int Count => _bands.Count;

        public Band? Find(int number) => _bands.FirstOrDefault(b => b.Number == number);

        /// <summary>The bands' total full size: how many men the company has when every band is full.</summary>
        public int TotalFullSize => _bands.Sum(b => b.FullSize);

        /// <summary>Adds a band at the end, numbered after the last. Its Current starts at <paramref name="current"/>.</summary>
        public Band Add(string templateId, string troopId, int fullSize, double day, string source, int current)
        {
            var band = new Band(_bands.Count + 1, templateId, troopId, fullSize, day, source)
            {
                Current = Math.Max(0, Math.Min(current, Math.Max(1, fullSize))),
            };
            _bands.Add(band);
            return band;
        }

        /// <summary>Drops a band. The bands after it move up a number, so numbers stay 1 to n.</summary>
        public bool Remove(int number)
        {
            if (_bands.RemoveAll(b => b.Number == number) == 0)
            {
                return false;
            }

            Renumber();
            return true;
        }

        public void Clear() => _bands.Clear();

        /// <summary>
        /// Replaces the ledger with saved bands, in their saved order, numbered 1 to n. Current is 0 until the
        /// next reconcile.
        /// </summary>
        public void Restore(IEnumerable<Band> bands)
        {
            _bands.Clear();
            _bands.AddRange((bands ?? Enumerable.Empty<Band>()).OrderBy(b => b.Number));
            Renumber();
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

        private void Renumber()
        {
            for (var i = 0; i < _bands.Count; i++)
            {
                _bands[i].Number = i + 1;
            }
        }
    }
}
