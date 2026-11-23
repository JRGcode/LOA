using System;

namespace LOA.Services
{
    /// <summary>
    /// Where systems reach shared services. Apart from the log, this is LOA's only static mutable state.
    /// Services are added here as their systems are built: the modifier service, registries,
    /// conditions and effects, and the party spawner.
    /// </summary>
    public static class LoaServices
    {
        private static IRandom? _random;

        /// <summary>The random source for system logic. Never call MBRandom directly.</summary>
        public static IRandom Random => _random ?? throw new InvalidOperationException("LoaServices is not initialized.");

        /// <summary>Called by <see cref="SubModule"/> when a campaign starts, and by tests with fakes.</summary>
        public static void Initialize(IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }
    }
}
