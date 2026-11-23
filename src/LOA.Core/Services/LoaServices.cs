using System;
using LOA.Services.Modifiers;
using LOA.State;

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
        private static AdventurerState? _adventurers;
        private static ILoaSettings _settings = new DefaultLoaSettings();

        /// <summary>The random source for system logic. Never call MBRandom directly.</summary>
        public static IRandom Random => _random ?? throw new InvalidOperationException("LoaServices is not initialized.");

        /// <summary>The campaign clock, in days.</summary>
        public static IGameClock Clock => _clock ?? throw new InvalidOperationException("LoaServices has no clock.");

        /// <summary>The bonus stack. Every LOA bonus goes through it so it shows in tooltips.</summary>
        public static ModifierService Modifiers => _modifiers ?? throw new InvalidOperationException("LoaServices has no modifier service.");

        /// <summary>Which clans are adventurers in this campaign.</summary>
        public static AdventurerState Adventurers => _adventurers ?? throw new InvalidOperationException("LoaServices has no adventurer state.");

        /// <summary>The user's switches. Defaults until the MCM source is set.</summary>
        public static ILoaSettings Settings => _settings;

        /// <summary>True once a campaign (or a test) has set up the full set of services.</summary>
        public static bool IsReady => _random != null && _clock != null && _modifiers != null && _adventurers != null;

        /// <summary>Sets only the random source. Used by tests that need nothing else.</summary>
        public static void Initialize(IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>
        /// Called by <see cref="SubModule"/> when a campaign starts, and by tests with fakes.
        /// Starts a fresh bonus stack and adventurer state; saved data is loaded into them afterwards.
        /// </summary>
        public static void Initialize(IRandom random, IGameClock clock)
        {
            Initialize(random);
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _modifiers = new ModifierService(clock);
            _adventurers = new AdventurerState();
        }

        /// <summary>Sets where settings come from. Called once at module load, and by tests.</summary>
        public static void UseSettings(ILoaSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }
    }
}
