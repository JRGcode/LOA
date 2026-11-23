using System;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.State;

namespace LOA.Services
{
    /// <summary>
    /// Where systems reach shared services. Apart from the log, this is LOA's only static mutable state.
    /// Services are added here as their systems are built; the party spawner is still to come.
    /// </summary>
    public static class LoaServices
    {
        private static IRandom? _random;
        private static IGameClock? _clock;
        private static ModifierService? _modifiers;
        private static AdventurerState? _adventurers;
        private static ILoaSettings _settings = new DefaultLoaSettings();
        private static ScriptTypeRegistry? _scriptTypes;
        private static IGameWorld? _world;
        private static ContentSet? _content;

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

        /// <summary>Condition and effect types by XML name. LOA's own are registered when first used.</summary>
        public static ScriptTypeRegistry ScriptTypes => _scriptTypes ??= ScriptTypeRegistry.CreateDefault();

        /// <summary>The game as conditions and effects see it.</summary>
        public static IGameWorld World => _world ?? throw new InvalidOperationException("LoaServices has no game world.");

        /// <summary>Everything loaded from content packs, or null before the first load.</summary>
        public static ContentSet? Content => _content;

        /// <summary>Scripted conditions and effects from content packs, or null before the first load.</summary>
        public static IScriptLibrary? ScriptLibrary => _content;

        /// <summary>A fresh context for running conditions and effects, with the player as root.</summary>
        public static ScriptContext NewScriptContext(string sourceId) =>
            new ScriptContext(World, Modifiers, Adventurers, Clock, sourceId) { Library = _content };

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

        /// <summary>Sets the game world conditions and effects use. Called when a campaign starts, and by tests.</summary>
        public static void UseWorld(IGameWorld world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>Swaps in newly loaded content. Called at campaign start, by loa.reload, and by tests.</summary>
        public static void UseContent(ContentSet? content)
        {
            _content = content;
        }

        /// <summary>Sets where settings come from. Called once at module load, and by tests.</summary>
        public static void UseSettings(ILoaSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }
    }
}
