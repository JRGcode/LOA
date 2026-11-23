using System;
using LOA.Services.Modifiers;

namespace LOA.Services
{
    /// <summary>
    /// Where systems reach shared services. Apart from the log, this is LOA's only static mutable state.
    /// Services are added here as their systems are built: registries, conditions and effects, and the
    /// party spawner still to come.
    /// </summary>
    public static class LoaServices
    {
        private static IRandom? _random;
        private static IGameClock? _clock;
        private static ModifierService? _modifiers;

        /// <summary>The random source for system logic. Never call MBRandom directly.</summary>
        public static IRandom Random => _random ?? throw new InvalidOperationException("LoaServices is not initialized.");

        /// <summary>The campaign clock, in days.</summary>
        public static IGameClock Clock => _clock ?? throw new InvalidOperationException("LoaServices has no clock.");

        /// <summary>The bonus stack. Every LOA bonus goes through it so it shows in tooltips.</summary>
        public static ModifierService Modifiers => _modifiers ?? throw new InvalidOperationException("LoaServices has no modifier service.");

        /// <summary>True once a campaign (or a test) has set up the full set of services.</summary>
        public static bool IsReady => _random != null && _clock != null && _modifiers != null;

        /// <summary>Sets only the random source. Used by tests that need nothing else.</summary>
        public static void Initialize(IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>Called by <see cref="SubModule"/> when a campaign starts, and by tests with fakes. Starts a fresh bonus stack.</summary>
        public static void Initialize(IRandom random, IGameClock clock)
        {
            Initialize(random);
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _modifiers = new ModifierService(clock);
        }
    }
}
