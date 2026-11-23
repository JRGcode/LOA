namespace LOA.Services
{
    /// <summary>
    /// The only source of randomness for system logic. The game uses <see cref="Adapters.MBRandomAdapter"/>;
    /// tests use <see cref="SeededRandom"/> so results repeat.
    /// </summary>
    public interface IRandom
    {
        /// <summary>A whole number from 0 up to, but not including, <paramref name="maxExclusive"/>.</summary>
        int Next(int maxExclusive);

        /// <summary>A whole number from <paramref name="minInclusive"/> up to, but not including, <paramref name="maxExclusive"/>.</summary>
        int Next(int minInclusive, int maxExclusive);

        /// <summary>A number from 0 up to, but not including, 1.</summary>
        float NextFloat();
    }
}
