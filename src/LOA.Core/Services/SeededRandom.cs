using System;

namespace LOA.Services
{
    /// <summary>An <see cref="IRandom"/> with a fixed seed, so the same seed gives the same rolls.</summary>
    public sealed class SeededRandom : IRandom
    {
        private readonly Random _random;

        public SeededRandom(int seed)
        {
            _random = new Random(seed);
        }

        public int Next(int maxExclusive) => _random.Next(maxExclusive);

        public int Next(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);

        public float NextFloat() => (float)_random.NextDouble();
    }
}
