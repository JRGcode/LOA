using System;
using System.Collections.Generic;

namespace LOA.Systems.Chains
{
    /// <summary>Where a hero is, as far as the story tab's daily hint goes (batch 4 note 2).</summary>
    public enum WhereaboutsKind
    {
        /// <summary>No trace: dead, gone, or nowhere the map can say.</summary>
        Unknown,

        /// <summary>Inside a town, castle or village.</summary>
        In,

        /// <summary>On the road, near a town, castle or village.</summary>
        Near,

        /// <summary>Held prisoner, in or near a place.</summary>
        Prisoner,
    }

    /// <summary>A hero's whereabouts: the kind and the place's name (empty for Unknown).</summary>
    public readonly struct HeroWhereabouts
    {
        public HeroWhereabouts(WhereaboutsKind kind, string place)
        {
            Kind = string.IsNullOrEmpty(place) ? WhereaboutsKind.Unknown : kind;
            Place = place ?? string.Empty;
        }

        public WhereaboutsKind Kind { get; }

        public string Place { get; }

        public static HeroWhereabouts Unknown => new HeroWhereabouts(WhereaboutsKind.Unknown, string.Empty);
    }

    /// <summary>
    /// Batch 4 note 2: word of a hero's whereabouts reaches the player once a day. The first look on a game day finds
    /// where the hero is; every later look that day gets the same answer, so the story tab's hint moves day by day, not
    /// hour by hour. Plain C#, not saved: after a load the next look finds the hero afresh.
    /// </summary>
    public sealed class WhereaboutsCache
    {
        private readonly Dictionary<string, (int Day, HeroWhereabouts Where)> _seen = new Dictionary<string, (int, HeroWhereabouts)>(StringComparer.Ordinal);

        /// <summary>The hero's whereabouts as last heard today, finding them with <paramref name="locate"/> on the first look of the day.</summary>
        public HeroWhereabouts Get(string heroId, double now, Func<string, HeroWhereabouts> locate)
        {
            if (string.IsNullOrEmpty(heroId) || locate == null)
            {
                return HeroWhereabouts.Unknown;
            }

            var day = (int)Math.Floor(now);
            if (_seen.TryGetValue(heroId, out var seen) && seen.Day == day)
            {
                return seen.Where;
            }

            var where = locate(heroId);
            _seen[heroId] = (day, where);
            return where;
        }

        public void Clear() => _seen.Clear();
    }
}
