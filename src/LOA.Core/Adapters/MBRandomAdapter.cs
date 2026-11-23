using LOA.Services;
using TaleWorlds.Core;

namespace LOA.Adapters
{
    /// <summary>
    /// <see cref="IRandom"/> backed by the game's random source. Checked against
    /// refs/1.5.7/TaleWorlds.Core/TaleWorlds.Core/MBRandom.cs and MBFastRandom.cs: RandomInt's maximum
    /// is exclusive and RandomFloat is in [0, 1), matching <see cref="IRandom"/>.
    /// </summary>
    public sealed class MBRandomAdapter : IRandom
    {
        public int Next(int maxExclusive) => MBRandom.RandomInt(maxExclusive);

        public int Next(int minInclusive, int maxExclusive) => MBRandom.RandomInt(minInclusive, maxExclusive);

        public float NextFloat() => MBRandom.RandomFloat;
    }
}
