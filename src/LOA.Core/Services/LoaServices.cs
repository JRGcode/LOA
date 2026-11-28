using System;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.State;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using LOA.Systems.Camp;
using LOA.Systems.Contracts;
using LOA.Systems.Paths;
using LOA.Systems.Prestige;
using LOA.Systems.Provisions;
using LOA.Systems.Rewards;

namespace LOA.Services
{
    /// <summary>
    /// Where systems reach shared services. Apart from the log, this is LOA's only static mutable state.
    /// Services are added here as their systems are built.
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
        private static ITroopWorld? _troops;
        private static BandLedger? _bandLedger;
        private static BandUnlocks? _bandUnlocks;
        private static ProvisionStore? _provisionStore;
        private static CampState? _campState;
        private static SpawnRegistry? _spawnRegistry;
        private static IPartyWorld? _parties;
        private static PrestigeStore? _prestige;
        private static ContractState? _contractState;
        private static IContractWorld? _contractWorld;
        private static IContractJournal? _contractJournal;
        private static ISettlementWorld? _settlements;
        private static RewardState? _rewardState;
        private static IRewardWorld? _rewardWorld;
        private static ArtifactState? _artifactState;
        private static IArtifactWorld? _artifactWorld;
        private static IArtifactNamer? _artifactNamer;
        private static PathState? _pathState;
        private static IPathWorld? _pathWorld;
        private static double _daysInYear = DefaultDaysInYear;

        /// <summary>Days in a campaign year in 1.5.7 (CampaignTime.DaysInYear), until the campaign sets it.</summary>
        public const double DefaultDaysInYear = 84;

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
            new ScriptContext(World, Modifiers, Adventurers, Clock, sourceId)
            {
                Library = _content,
                BandUnlocks = _bandUnlocks,
                Prestige = _prestige,
                Settlements = _settlements,
                Spawner = _parties == null || _spawnRegistry == null ? null : Spawner,
                Artifacts = ArtifactsOrNull,
                Paths = PathsOrNull,
            };

        /// <summary>The game's troops and the player's roster, as the band logic sees them.</summary>
        public static ITroopWorld Troops => _troops ?? throw new InvalidOperationException("LoaServices has no troop world.");

        /// <summary>The player's bands. Saved by BandsBehavior.</summary>
        public static BandLedger BandLedger => _bandLedger ?? throw new InvalidOperationException("LoaServices has no band ledger.");

        /// <summary>The bands the player has unlocked for camp recruitment. Saved by BandsBehavior.</summary>
        public static BandUnlocks BandUnlocks => _bandUnlocks ?? throw new InvalidOperationException("LoaServices has no band unlocks.");

        /// <summary>Band rules over the ledger and the roster. A new, stateless service each time.</summary>
        public static BandService Bands => new BandService(BandLedger, Troops, World, Modifiers, Clock, _provisionStore);

        /// <summary>The player's provisions stockpile. Saved by ProvisionsBehavior.</summary>
        public static ProvisionStore ProvisionStore => _provisionStore ?? throw new InvalidOperationException("LoaServices has no provision store.");

        /// <summary>Provision rules over the store and the party. A new, stateless service each time.</summary>
        public static ProvisionService Provisions => new ProvisionService(ProvisionStore, Troops, Modifiers);

        /// <summary>Recruiting bands from the camp. A new, stateless service each time.</summary>
        public static CampRecruitment Recruitment => new CampRecruitment(Bands, Troops, World, Modifiers, BandUnlocks, _content?.Bands);

        /// <summary>The player's camp: upgrades, the build under way and the purpose. Saved by CampBehavior.</summary>
        public static CampState CampState => _campState ?? throw new InvalidOperationException("LoaServices has no camp state.");

        /// <summary>Camp rules over the state and the content. A new, stateless service each time.</summary>
        public static CampService Camp => new CampService(CampState, _content?.CampUpgrades, _content?.CampPurposes, World, Modifiers, Clock, _daysInYear,
            _content?.CampOfficers, _partyHeroes, Settings.OfficersEnabled);

        private static LOA.Systems.Camp.IPartyHeroes? _partyHeroes;

        /// <summary>The heroes in the party who can hold officer posts (U01), or null outside a campaign.</summary>
        public static LOA.Systems.Camp.IPartyHeroes? PartyHeroes => _partyHeroes;

        /// <summary>Sets the party heroes officer posts read. Called when a campaign starts, and by tests.</summary>
        public static void UsePartyHeroes(LOA.Systems.Camp.IPartyHeroes? heroes)
        {
            _partyHeroes = heroes;
        }

        /// <summary>The parties the spawner put on the map. Saved by SpawnBehavior.</summary>
        public static SpawnRegistry SpawnRegistry => _spawnRegistry ?? throw new InvalidOperationException("LoaServices has no spawn registry.");

        /// <summary>The spawn registry without throwing, for code that runs every frame outside a campaign (the nameplate patch).</summary>
        public static bool TryGetSpawnRegistry(out SpawnRegistry registry)
        {
            registry = _spawnRegistry!;
            return _spawnRegistry != null;
        }

        /// <summary>The game's parties, as the spawner sees them.</summary>
        public static IPartyWorld Parties => _parties ?? throw new InvalidOperationException("LoaServices has no party world.");

        /// <summary>Spawning, driving and removing template parties. A new, stateless service each time.</summary>
        public static PartySpawner Spawner => new PartySpawner(SpawnRegistry, _content?.Spawns, Parties, Random, Clock);

        /// <summary>The player's Prestige. Saved by PrestigeBehavior.</summary>
        public static PrestigeStore Prestige => _prestige ?? throw new InvalidOperationException("LoaServices has no Prestige store.");

        /// <summary>The contract board's offers and the player's contracts. Saved by ContractsBehavior.</summary>
        public static ContractState ContractState => _contractState ?? throw new InvalidOperationException("LoaServices has no contract state.");

        /// <summary>Notables, villages, relations and gold, as contracts see them.</summary>
        public static IContractWorld ContractWorld => _contractWorld ?? throw new InvalidOperationException("LoaServices has no contract world.");

        /// <summary>The quest log entries for contracts.</summary>
        public static IContractJournal ContractJournal => _contractJournal ?? throw new InvalidOperationException("LoaServices has no contract journal.");

        /// <summary>Contract rules over the state, the spawner and the quest log. A new, stateless service each time.</summary>
        public static ContractService Contracts => new ContractService(ContractState, _content?.Contracts, ContractWorld, ContractJournal, Spawner,
            Prestige, Modifiers, Random, Clock, _campState?.PurposeId, NewScriptContext, _settings.RewardPicksEnabled ? RewardsOrNull : null);

        /// <summary>The reward picks waiting for the player (C11). Saved by RewardsBehavior.</summary>
        public static RewardState RewardState => _rewardState ?? throw new InvalidOperationException("LoaServices has no reward state.");

        /// <summary>Reward tables, draws and grants. A new, stateless service each time. Band rewards need Bands on.</summary>
        public static RewardService Rewards => new RewardService(RewardState, _content?.RewardTables, _content?.Bands,
            _rewardWorld ?? throw new InvalidOperationException("LoaServices has no reward world."), World,
            _settings.BandsEnabled && _troops != null && _bandLedger != null ? Bands : null, Prestige, Modifiers, Random, Clock,
            ArtifactsOrNull, PathsOrNull);

        /// <summary><see cref="Rewards"/>, or null when the reward world isn't set (tests that don't use rewards).</summary>
        public static RewardService? RewardsOrNull => _rewardWorld == null || _world == null ? null : Rewards;

        /// <summary>The player's artifacts. Saved by ArtifactsBehavior.</summary>
        public static ArtifactState ArtifactState => _artifactState ?? throw new InvalidOperationException("LoaServices has no artifact state.");

        /// <summary>Artifact rules over the state and the content. A new, stateless service each time.</summary>
        public static ArtifactService Artifacts => new ArtifactService(ArtifactState, _content?.ArtifactTypes, _content?.Artifacts, _content?.ArtifactNames,
            World, _artifactWorld, Modifiers, _prestige, Random, Clock, _artifactNamer, PathsOrNull, _settings.ArtifactsEnabled);

        /// <summary><see cref="Artifacts"/>, or null before the services and the world are set.</summary>
        public static ArtifactService? ArtifactsOrNull => _artifactState == null || _world == null || _modifiers == null ? null : Artifacts;

        /// <summary>The game's side of artifacts (towns, items), or null outside a campaign.</summary>
        public static IArtifactWorld? ArtifactWorld => _artifactWorld;

        /// <summary>The adventurer's paths. Saved by PathsBehavior.</summary>
        public static PathState PathState => _pathState ?? throw new InvalidOperationException("LoaServices has no path state.");

        /// <summary>Path rules over the state and the content. A new, stateless service each time.</summary>
        public static PathService Paths => new PathService(PathState, _content?.Paths, Modifiers, Clock, _daysInYear, _settings.PathsEnabled);

        /// <summary><see cref="Paths"/>, or null before the services are set.</summary>
        public static PathService? PathsOrNull => _pathState == null || _modifiers == null || _clock == null ? null : Paths;

        /// <summary>The player's attributes for the paths' daily XP, or null outside a campaign.</summary>
        public static IPathWorld? PathWorld => _pathWorld;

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
            _bandLedger = new BandLedger();
            _bandUnlocks = new BandUnlocks();
            _provisionStore = new ProvisionStore();
            _campState = new CampState();
            _spawnRegistry = new SpawnRegistry();
            _prestige = new PrestigeStore();
            _contractState = new ContractState();
            _rewardState = new RewardState();
            _artifactState = new ArtifactState();
            _pathState = new PathState();
        }

        /// <summary>Sets the game world conditions and effects use. Called when a campaign starts, and by tests.</summary>
        public static void UseWorld(IGameWorld world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>Sets the troop world the band logic uses. Called when a campaign starts, and by tests.</summary>
        public static void UseTroops(ITroopWorld troops)
        {
            _troops = troops ?? throw new ArgumentNullException(nameof(troops));
        }

        /// <summary>Sets the party world the spawner uses. Called when a campaign starts, and by tests.</summary>
        public static void UseParties(IPartyWorld parties)
        {
            _parties = parties ?? throw new ArgumentNullException(nameof(parties));
        }

        /// <summary>Sets the notables, villages and quest log contracts use. Called when a campaign starts, and by tests.</summary>
        public static void UseContracts(IContractWorld world, IContractJournal journal)
        {
            _contractWorld = world ?? throw new ArgumentNullException(nameof(world));
            _contractJournal = journal ?? throw new ArgumentNullException(nameof(journal));
        }

        /// <summary>Sets the hero development reward picks use. Called when a campaign starts, and by tests.</summary>
        public static void UseRewards(IRewardWorld world)
        {
            _rewardWorld = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>Sets the settlements the settlement scripts use. Called when a campaign starts, and by tests.</summary>
        public static void UseSettlements(ISettlementWorld settlements)
        {
            _settlements = settlements ?? throw new ArgumentNullException(nameof(settlements));
        }

        /// <summary>Sets the towns, items and names artifacts use. Called when a campaign starts, and by tests.</summary>
        public static void UseArtifacts(IArtifactWorld world, IArtifactNamer? namer = null)
        {
            _artifactWorld = world ?? throw new ArgumentNullException(nameof(world));
            _artifactNamer = namer;
        }

        /// <summary>Sets the attributes paths read. Called when a campaign starts, and by tests.</summary>
        public static void UsePaths(IPathWorld world)
        {
            _pathWorld = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>Swaps in newly loaded content. Called at campaign start, by loa.reload, and by tests.</summary>
        public static void UseContent(ContentSet? content)
        {
            _content = content;
        }

        /// <summary>Sets the campaign's days in a year, the purpose cooldown. Called at session launch.</summary>
        public static void UseDaysInYear(double days)
        {
            _daysInYear = days > 0 ? days : DefaultDaysInYear;
        }

        /// <summary>Sets where settings come from. Called once at module load, and by tests.</summary>
        public static void UseSettings(ILoaSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }
    }
}
