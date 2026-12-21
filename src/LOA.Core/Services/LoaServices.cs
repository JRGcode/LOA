using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Adapters;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.State;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using LOA.Systems.Camp;
using LOA.Systems.Contracts;
using LOA.Systems.Decisions;
using LOA.Systems.Events;
using LOA.Systems.Prestige;
using LOA.Systems.Provisions;
using LOA.Systems.Rewards;
using LOA.Systems.Traits;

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
        private static HashSet<string> _banditTroops = new HashSet<string>(StringComparer.Ordinal);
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
        internal static ArtifactCommissionState ArtifactCommissions { get; private set; } = new ArtifactCommissionState();
        internal static ArtifactForgeState ArtifactForge { get; private set; } = new ArtifactForgeState();
        private static IArtifactWorld? _artifactWorld;
        private static IArtifactNamer? _artifactNamer;
        private static double _daysInYear = DefaultDaysInYear;
        private static EventState? _eventState;
        private static FlagStore? _flags;
        private static LOA.Systems.Decisions.PetState? _pet;
        public static LOA.Systems.Decisions.PetState Pet => _pet ?? throw new InvalidOperationException("LoaServices has no pet state.");

        private static LOA.Systems.Decisions.DecisionState? _decisionState;
        internal static CompanionSearchState CompanionSearch { get; private set; } = new CompanionSearchState();
        internal static LeveledTraitState LeveledTraitState { get; private set; } = new LeveledTraitState();
        private static LOA.Systems.Chains.ChainState? _chainState;
        private static LOA.Systems.Chains.WhereaboutsCache? _whereabouts;
        private static LOA.Systems.Intrigue.IntrigueState? _intrigueState;
        private static LOA.Systems.Intrigue.IIntrigueWorld? _intrigueWorld;
        private static Action<ScriptLine>? _intrigueNotify;
        private static IHeroWorld? _heroes;
        private static IPlayerPartyWorld? _playerParty;
        private static LOA.Systems.Starts.PendingStart? _pendingStart;
        private static LOA.Systems.Landing.IRealmWorld? _realm;
        private static Action<ScriptLine>? _landingNotify;
        private static LOA.Systems.Succession.SuccessionState? _successionState;
        private static LOA.Systems.Succession.IHeirWorld? _heirs;
        private static Action<ScriptLine>? _successionNotify;
        private static LOA.Systems.Restoration.IRestorationWorld? _restoration;
        private static Action<ScriptLine>? _restorationNotify;
        private static LOA.Systems.NpcAdventurers.NpcAdventurerState? _npcState;
        private static LOA.Systems.NpcAdventurers.INpcWorld? _npcWorld;
        private static Action<ScriptLine>? _npcNotify;
        private static Func<ContractOffer, string>? _npcOfferName;
        private static LOA.Systems.Activities.ActivityState? _activityState;
        private static LOA.Systems.Activities.IActivityWorld? _activityWorld;
        private static LOA.Systems.Activities.IActivityEvents? _activityEvents;
        private static Action<ScriptLine>? _activityNotify;
        private static Func<string, bool>? _openActivityPlanning;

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
        public static LeveledTraitService? LeveledTraitsOrNull => _content == null || _modifiers == null || _world == null
            ? null : new LeveledTraitService(_content.LeveledTraits, LeveledTraitState, _modifiers, _world.MainHeroId, _settings.TraitBonusesEnabled);

        /// <summary>Scripted conditions and effects from content packs, or null before the first load.</summary>
        public static IScriptLibrary? ScriptLibrary => _content;

        /// <summary>A fresh context for running conditions and effects, with the player as root.</summary>
        public static ScriptContext NewScriptContext(string sourceId) =>
            new ScriptContext(World, Modifiers, Adventurers, Clock, sourceId)
            {
                Library = _content,
                Random = _random,
                BandUnlocks = _bandUnlocks,
                BandsEnabled = _settings.BandsEnabled,
                Recruitment = _bandLedger == null || _troops == null ? (Func<LOA.Systems.Bands.CampRecruitment>?)null : () => Recruitment,
                StartEscape = LOA.Adapters.StealthEscape.Request,
                CanSummonSibling = LOA.Adapters.CampaignSibling.CanSummon,
                SummonSibling = LOA.Adapters.CampaignSibling.Summon,
                RemoveStranger = LOA.Adapters.CampaignSibling.Remove,
                IsCompanion = LOA.Adapters.CampaignCompanions.IsCompanion,
                DismissCompanion = LOA.Adapters.CampaignCompanions.Dismiss,
                AddTownCrime = _contractWorld == null ? null : (Func<string, float, bool>)_contractWorld.AddCrimeAtTown,
                LeaveHideout = LOA.Adapters.HideoutBribe.Leave,
                Life = new LOA.Adapters.CampaignLife(),
                Gear = _rewardWorld as LOA.Systems.Rewards.IGearWorld,
                Workshop = LOA.Adapters.CampaignWorkshops.Offer,
                BuyWorkshop = LOA.Adapters.CampaignWorkshops.Buy,
                StartDuel = LOA.Adapters.DuelChallenge.Request,
                StartAmbush = LOA.Adapters.TownAmbush.Request,
                AmbushAvailable = LOA.Adapters.TownAmbush.IsAvailable,
                DuelAvailable = LOA.Adapters.DuelChallenge.IsAvailable,
                EscapeAvailable = LOA.Adapters.StealthEscape.IsAvailable,
                Prestige = _prestige,
                Settlements = _settlements,
                Spawner = _parties == null || _spawnRegistry == null ? null : Spawner,
                Artifacts = ArtifactsOrNull,
                Forge = ForgeOrNull,
                CompanionSearch = CompanionSearchOrNull,
                Pet = _settings.DecisionsEnabled ? _pet : null,
                OpenPetAdoption = _settings.DecisionsEnabled ? (Func<ScriptContext, bool>)CampaignPets.OpenAdoption : null,
                HealPlayer = CampaignPets.HealPlayer,
                OpenArtifactCraft = ArtifactsOrNull == null ? null : (Func<ScriptContext, ArtifactCraftPrices, bool>)CampaignArtifactCraft.Open,
                ContractAction = _contractWorld == null ? null : (Func<string, string, bool>)((owner, action) => Contracts.RunAction(owner, action)),
                Heroes = _heroes,
                Flags = _flags,
                ContractProgress = _settings.ContractsEnabled ? _contractState : null,
                RefreshFactionHostility = LOA.Adapters.CampaignRealm.RefreshFactionHostility,
                Events = EventsOrNull,
                EventsEnabled = _settings.EventsEnabled,
                Chains = ChainsOrNull,
                ChainsEnabled = _settings.ChainsEnabled,
                Intrigue = IntrigueOrNull,
                PlayerParty = _playerParty,
                Provisions = _provisionStore == null || _troops == null ? null : Provisions,
                ProvisionsEnabled = _settings.ProvisionsEnabled,
                TownProsperity = CampaignProvisions.TownProsperity,
                Bands = _troops == null || !_settings.BandsEnabled ? null : Bands,
                Landing = LandingOrNull,
                Succession = SuccessionOrNull,
                Restoration = RestorationOrNull,
                NpcAdventurers = NpcAdventurersOrNull,
                Activities = ActivitiesOrNull,
                OpenActivityPlanning = _settings.ActivitiesEnabled && _settings.DecisionsEnabled ? _openActivityPlanning : null,
                LeveledTraits = LeveledTraitsOrNull,
                EndContract = _settings.ContractsEnabled && _settings.SpawnerEnabled ? EndContractNow : (Func<string, ContractOutcome, bool>?)null,
            };

        // A task contract's dilemma settles it. Built on use, since a contract service's own effects need a script context.
        private static bool EndContractNow(string contractId, ContractOutcome outcome) =>
            _contractState != null && _contractWorld != null && _contractJournal != null && _parties != null
            && Contracts.End(contractId, outcome, outcome switch
            {
                ContractOutcome.Succeeded => "its task was done",
                ContractOutcome.Cancelled => "its task was declined",
                _ => "its task went wrong",
            });

        /// <summary>The game's troops and the player's roster, as the band logic sees them.</summary>
        public static ITroopWorld Troops => _troops ?? throw new InvalidOperationException("LoaServices has no troop world.");

        /// <summary>A troop's culture id from its troop id, for the starts' band offers. Null when there is no troop world.</summary>
        public static Func<string, string?>? TroopCulture =>
            _troops is ITroopWorld troops ? id => troops.GetTroop(id)?.CultureId : (Func<string, string?>?)null;

        /// <summary>Whether the game has a skill, for start rolls. Null when there is no game world or hero yet.</summary>
        public static Func<string, bool>? SkillExists =>
            _world is IGameWorld world && world.MainHeroId is string hero ? id => world.TryGetSkill(hero, id, out _) : (Func<string, bool>?)null;

        /// <summary>The player's bands. Saved by BandsBehavior.</summary>
        public static BandLedger BandLedger => _bandLedger ?? throw new InvalidOperationException("LoaServices has no band ledger.");

        /// <summary>The bands the player has unlocked for camp recruitment. Saved by BandsBehavior.</summary>
        public static BandUnlocks BandUnlocks => _bandUnlocks ?? throw new InvalidOperationException("LoaServices has no band unlocks.");

        /// <summary>Band rules over the ledger and the roster. A new, stateless service each time.</summary>
        public static BandPromotion Promotion => new BandPromotion(Bands, Recruitment, Troops, World, Prestige);

        public static BandService Bands => new BandService(BandLedger, Troops, World, Modifiers, Clock, _provisionStore);

        /// <summary>The player's provisions stockpile. Saved by ProvisionsBehavior.</summary>
        public static ProvisionStore ProvisionStore => _provisionStore ?? throw new InvalidOperationException("LoaServices has no provision store.");

        /// <summary>Provision rules over the store and the party. A new, stateless service each time.</summary>
        public static ProvisionService Provisions => new ProvisionService(ProvisionStore, Troops, Modifiers);

        /// <summary>Recruiting bands from the camp. A new, stateless service each time.</summary>
        public static CampRecruitment Recruitment => new CampRecruitment(Bands, Troops, World, Modifiers, BandUnlocks, _content?.Bands,
            LOA.Adapters.CampaignWorld.MarriageRecruitmentCulture, NobleBandUnlocked,
            PlayerIsOutlaw ? LOA.Adapters.CampaignTroops.IsBanditBand : null,
            new RecruitmentAccess
            {
                ClanTier = LOA.Adapters.CampaignWorld.PlayerClanTier,
                LocalCulture = LOA.Adapters.CampaignWorld.LocalCulture,
                PurposeBands = PurposeBands,
            });

        private static IReadOnlyList<PurposeBands> PurposeBands() =>
            _settings.CampEnabled && _campState != null ? Camp.Purpose?.OpensBands ?? Array.Empty<PurposeBands>() : Array.Empty<PurposeBands>();

        internal const string OutlawFlag = "loa:embraced_banditry";
        internal static bool PlayerIsOutlaw => IsReady && _settings.BandsEnabled && _flags?.Has(OutlawFlag, Clock.Now) == true;

        /// <summary>True when a sworn band (BandBond) is made of this troop: its men fight with extra hit points.</summary>
        internal static bool IsSwornBandTroop(string troopId) => IsReady && _settings.BandsEnabled && _bandLedger != null
            && _bandLedger.Bands.Any(b => b.TroopId == troopId && BandBond.NeverWalksOut(b));

        internal static bool IsPlayerBanditTroop(string troopId, bool nativeBandit) => PlayerIsOutlaw
            && (nativeBandit || _banditTroops.Contains(troopId));

        private static bool NobleBandUnlocked(string troopId) => _settings.ContractsEnabled && _contractState != null
            && Troops.GetTroop(troopId)?.CultureId is string culture && _contractState.LordContracts(culture) >= 30
            && LOA.Adapters.CampaignTroops.IsNobleBand(troopId);

        /// <summary>The player's camp: upgrades, the build under way and the purpose. Saved by CampBehavior.</summary>
        public static CampState CampState => _campState ?? throw new InvalidOperationException("LoaServices has no camp state.");

        /// <summary>Camp rules over the state and the content. A new, stateless service each time.</summary>
        public static CampService Camp => new CampService(CampState, _content?.CampUpgrades, _content?.CampPurposes, World, Modifiers, Clock, CampService.PurposeChangeDays,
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
        public static PartySpawner Spawner => new PartySpawner(SpawnRegistry, _content?.Spawns, Parties, Random, Clock)
        {
            ContractStrength = _settings.ContractStrength,
            PlayerPrestige = _prestige?.Whole ?? 0,
        };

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
            Prestige, Modifiers, Random, Clock, _campState?.PurposeId, NewScriptContext, _settings.RewardPicksEnabled ? RewardsOrNull : null)
            {
                VisitDays = Math.Max(0, _settings.ContractVisitDays),
                Gear = GearWorld,
            };

        /// <summary>The reward picks waiting for the player (C11). Saved by RewardsBehavior.</summary>
        public static RewardState RewardState => _rewardState ?? throw new InvalidOperationException("LoaServices has no reward state.");

        /// <summary>Reward tables, draws and grants. A new, stateless service each time. Band rewards need Bands on.</summary>
        public static RewardService Rewards => new RewardService(RewardState, _content?.RewardTables, _content?.Bands,
            _rewardWorld ?? throw new InvalidOperationException("LoaServices has no reward world."), World,
            _settings.BandsEnabled && _troops != null && _bandLedger != null ? Bands : null, Prestige, Modifiers, Random, Clock,
            ArtifactsOrNull);

        /// <summary><see cref="Rewards"/>, or null when the reward world isn't set (tests that don't use rewards).</summary>
        /// <summary>The game's items, for gear rewards. Null without the game.</summary>
        public static LOA.Systems.Rewards.IGearWorld? GearWorld => _rewardWorld as LOA.Systems.Rewards.IGearWorld;

        public static RewardService? RewardsOrNull => _rewardWorld == null || _world == null ? null : Rewards;

        /// <summary>The player's artifacts. Saved by ArtifactsBehavior.</summary>
        public static ArtifactState ArtifactState => _artifactState ?? throw new InvalidOperationException("LoaServices has no artifact state.");

        /// <summary>Artifact rules over the state and the content. A new, stateless service each time.</summary>
        public static ArtifactService Artifacts => new ArtifactService(ArtifactState, _content?.ArtifactTypes, _content?.Artifacts, _content?.ArtifactNames,
            World, _artifactWorld, Modifiers, _prestige, Random, Clock, _artifactNamer, _settings.ArtifactsEnabled, _daysInYear)
        {
            SlotAvailable = slot => slot != ArtifactSlots.Figurehead || LOA.Adapters.WarSails.Active,
        };

        /// <summary><see cref="Artifacts"/>, or null before the services and the world are set.</summary>
        public static ArtifactService? ArtifactsOrNull => _artifactState == null || _world == null || _modifiers == null ? null : Artifacts;

        /// <summary>The game's side of artifacts (towns, items), or null outside a campaign.</summary>
        public static IArtifactWorld? ArtifactWorld => _artifactWorld;
        public static ArtifactForgeService? ForgeOrNull =>
            _artifactWorld is IArtifactForgeWorld forge && _world != null && _clock != null && ArtifactsOrNull is ArtifactService artifacts
                ? new ArtifactForgeService(ArtifactForge, artifacts, forge, _world, _clock) : null;

        /// <summary>Event cooldowns and the follow-up queue (C15). Saved by EventsBehavior.</summary>
        public static EventState EventState => _eventState ?? throw new InvalidOperationException("LoaServices has no event state.");

        /// <summary>Story flags set by events and chains (C15). Saved by EventsBehavior.</summary>
        public static FlagStore Flags => _flags ?? throw new InvalidOperationException("LoaServices has no flag store.");

        /// <summary>The events engine over the content and the state. A new, stateless service each time.</summary>
        public static EventService Events => new EventService(_content?.Events, _content?.EventCategories, EventState, Random, Clock, NewScriptContext,
            _settings.EventFrequency);

        /// <summary><see cref="Events"/>, or null before the event state and the world are set.</summary>
        public static EventService? EventsOrNull => _eventState == null || _world == null || _modifiers == null ? null : Events;

        /// <summary>When each decision was last taken (C16). Saved by DecisionsBehavior.</summary>
        public static LOA.Systems.Decisions.DecisionState DecisionState => _decisionState ?? throw new InvalidOperationException("LoaServices has no decision state.");
        public static CompanionSearchService? CompanionSearchOrNull =>
            _heroes is ICompanionSearchWorld world && _content != null && _clock != null && _random != null
                ? new CompanionSearchService(CompanionSearch, _content.CompanionArchetypes, world, _clock, _random) : null;

        /// <summary>Decisions over the content and the state. A new, stateless service each time.</summary>
        public static LOA.Systems.Decisions.DecisionService Decisions =>
            new LOA.Systems.Decisions.DecisionService(_content?.Decisions, DecisionState, Clock, NewScriptContext, _settings.DecisionsEnabled);

        /// <summary>The running and ended chains (C17). Saved by ChainsBehavior.</summary>
        public static LOA.Systems.Chains.ChainState ChainState => _chainState ?? throw new InvalidOperationException("LoaServices has no chain state.");

        /// <summary>Batch 4 note 2: where the heroes a story asks for were heard of today. Not saved.</summary>
        public static LOA.Systems.Chains.WhereaboutsCache Whereabouts => _whereabouts ?? throw new InvalidOperationException("LoaServices has no whereabouts.");

        /// <summary>Chains over the content and the state. A new, stateless service each time.</summary>
        public static LOA.Systems.Chains.ChainService Chains =>
            new LOA.Systems.Chains.ChainService(_content?.Chains, ChainState, Random, Clock, NewScriptContext, EventsOrNull, _settings.ChainsEnabled);

        /// <summary><see cref="Chains"/>, or null before the chain state and the world are set.</summary>
        public static LOA.Systems.Chains.ChainService? ChainsOrNull => _chainState == null || _world == null || _modifiers == null || _random == null ? null : Chains;

        /// <summary>Secrets and favours (C21). Saved by IntrigueBehavior.</summary>
        public static LOA.Systems.Intrigue.IntrigueState IntrigueState => _intrigueState ?? throw new InvalidOperationException("LoaServices has no intrigue state.");

        /// <summary>Intrigue over the content and the state. A new, stateless service each time.</summary>
        public static LOA.Systems.Intrigue.IntrigueService Intrigue =>
            new LOA.Systems.Intrigue.IntrigueService(_content, IntrigueState, World, _heroes, _intrigueWorld, Modifiers, Random, Clock, NewScriptContext,
                _intrigueNotify, _settings.IntrigueEnabled);

        /// <summary><see cref="Intrigue"/>, or null before the intrigue state and the world are set.</summary>
        public static LOA.Systems.Intrigue.IntrigueService? IntrigueOrNull =>
            _intrigueState == null || _world == null || _modifiers == null || _random == null || _clock == null ? null : Intrigue;

        /// <summary>Sets the game side of intrigue and where its messages go. Called when a campaign starts, and by tests.</summary>
        public static void UseIntrigue(LOA.Systems.Intrigue.IIntrigueWorld? world, Action<ScriptLine>? notify)
        {
            _intrigueWorld = world;
            _intrigueNotify = notify;
        }

        /// <summary>
        /// Trait bonuses (C23) over the content and the modifier service, reading the player's traits from the game.
        /// Null before the content and the modifier service are set. Tests build <see cref="LOA.Systems.Traits.TraitBonusService"/> themselves.
        /// </summary>
        public static LOA.Systems.Traits.TraitBonusService? TraitBonusesOrNull =>
            _content == null || _modifiers == null
                ? null
                : new LOA.Systems.Traits.TraitBonusService(_content, _modifiers, LOA.Adapters.CampaignHeroes.PlayerTraitLevel, LOA.Adapters.CampaignHeroes.TraitLevelName);

        /// <summary>
        /// Founding and abandoning a realm (C24), over the realm world and the adventurer flag. Men without a band leave on
        /// abandoning only while bands are on. Null before the realm world and the adventurer state are set.
        /// </summary>
        public static LOA.Systems.Landing.LandingService? LandingOrNull =>
            _realm == null || _adventurers == null
                ? null
                : new LOA.Systems.Landing.LandingService(_realm, _adventurers, _settings.LandingEnabled,
                    _settings.BandsEnabled ? _bandLedger : null, _settings.BandsEnabled ? _troops : null, _landingNotify);

        /// <summary>Sets the player's clan and kingdom as landing sees them, and where its messages go. Called when a campaign starts, and by tests.</summary>
        public static void UseRealm(LOA.Systems.Landing.IRealmWorld? realm, Action<ScriptLine>? notify)
        {
            _realm = realm;
            _landingNotify = notify;
        }

        /// <summary>The named heir (batch 6). Saved by SuccessionBehavior.</summary>
        public static LOA.Systems.Succession.SuccessionState SuccessionState =>
            _successionState ?? throw new InvalidOperationException("LoaServices has no succession state.");

        /// <summary>Naming an heir and handing the camp on at the player's death (batch 6). Null before the heir world is set.</summary>
        public static LOA.Systems.Succession.SuccessionService? SuccessionOrNull =>
            _heirs == null || _successionState == null
                ? null
                : new LOA.Systems.Succession.SuccessionService(_heirs, _successionState, _settings.HeirsEnabled, _successionNotify);

        /// <summary>Sets the player's family and companions as the heir rules see them, and where their messages go. Called when a campaign starts, and by tests.</summary>
        public static void UseHeirs(LOA.Systems.Succession.IHeirWorld? heirs, Action<ScriptLine>? notify)
        {
            _heirs = heirs;
            _successionNotify = notify;
        }

        /// <summary>Culture restorations (batch 6): war on the holders of a fallen realm's lands, and its restoration. Null before the restoration world is set.</summary>
        public static LOA.Systems.Restoration.RestorationService? RestorationOrNull =>
            _restoration == null
                ? null
                : new LOA.Systems.Restoration.RestorationService(_restoration, _settings.RestorationEnabled, _restorationNotify);

        /// <summary>Sets the kingdoms and clans as the culture restorations see them, and where their messages go. Called when a campaign starts, and by tests.</summary>
        public static void UseRestoration(LOA.Systems.Restoration.IRestorationWorld? world, Action<ScriptLine>? notify)
        {
            _restoration = world;
            _restorationNotify = notify;
        }

        /// <summary>Every NPC adventurer company (C25). Saved by NpcAdventurerBehavior.</summary>
        public static LOA.Systems.NpcAdventurers.NpcAdventurerState NpcAdventurerState =>
            _npcState ?? throw new InvalidOperationException("LoaServices has no NPC adventurer state.");

        /// <summary>
        /// NPC adventurer companies (C25): spawning, the daily planner, hiring. They see the contract board only while contracts are on
        /// and the contract world is set. A rival taking an offer the player saw schedules the rival event. Null before the NPC world is set.
        /// </summary>
        public static LOA.Systems.NpcAdventurers.NpcAdventurerService? NpcAdventurersOrNull =>
            _npcState == null || _npcWorld == null || _random == null || _clock == null
                ? null
                : new LOA.Systems.NpcAdventurers.NpcAdventurerService(_npcState, _content, _npcWorld,
                    _settings.ContractsEnabled && _contractState != null && _contractWorld != null && _contractJournal != null && _parties != null
                        ? new LOA.Systems.NpcAdventurers.ContractBoardForNpcs(Contracts, _npcOfferName)
                        : null,
                    _random, _clock, _settings.NpcAdventurersEnabled, _settings.NpcAdventurerCap, _npcNotify, ScheduleRivalEvent, _settings.BandsEnabled);

        /// <summary>Activities' saved state: the outing under way and the cooldowns. Saved by ActivitiesBehavior.</summary>
        public static LOA.Systems.Activities.ActivityState ActivityState =>
            _activityState ?? throw new InvalidOperationException("LoaServices has no activity state.");

        /// <summary>The hunt's own switch sits under the activities switch; other activities have only that one.</summary>
        public const string HuntActivityId = "loa:hunt";

        /// <summary>Activities such as the hunt. Null before the activity world is set.</summary>
        public static LOA.Systems.Activities.ActivityService? ActivitiesOrNull =>
            _activityState == null || _activityWorld == null || _world == null || _modifiers == null || _random == null || _clock == null
                ? null
                : new LOA.Systems.Activities.ActivityService(_activityState, _content, _activityWorld, _activityEvents, _world, _heroes, _modifiers,
                    _random, _clock, ActivityOn, _settings.ActivityDilemmas, _activityNotify);

        /// <summary>The game as activities see it, for the planning map. Null before it is set.</summary>
        public static LOA.Systems.Activities.IActivityWorld? ActivityWorldOrNull => _activityWorld;

        private static bool ActivityOn(string activityId) =>
            _settings.ActivitiesEnabled && (activityId != HuntActivityId || _settings.HuntEnabled);

        /// <summary>Sets the game as activities see it, how they put up events, where messages go and how the planning map opens. Called when a campaign starts, and by tests.</summary>
        public static void UseActivities(LOA.Systems.Activities.IActivityWorld? world, LOA.Systems.Activities.IActivityEvents? events,
            Action<ScriptLine>? notify, Func<string, bool>? openPlanning)
        {
            _activityWorld = world;
            _activityEvents = events;
            _activityNotify = notify;
            _openActivityPlanning = openPlanning;
        }

        /// <summary>Sets the game as NPC companies see it, where their messages go and how offers are named. Called when a campaign starts, and by tests.</summary>
        public static void UseNpcAdventurers(LOA.Systems.NpcAdventurers.INpcWorld? world, Action<ScriptLine>? notify, Func<ContractOffer, string>? offerName = null)
        {
            _npcWorld = world;
            _npcNotify = notify;
            _npcOfferName = offerName;
        }

        private static void ScheduleRivalEvent(LOA.Systems.NpcAdventurers.NpcCompany company, LOA.Systems.NpcAdventurers.NpcOffer offer)
        {
            var events = EventsOrNull;
            if (events == null || !events.Exists(LOA.Systems.NpcAdventurers.NpcAdventurerService.RivalEventId))
            {
                return;
            }

            var heroes = new Dictionary<string, string> { ["rival"] = company.HeroId };
            var settlements = new Dictionary<string, string> { ["town"] = offer.TownId };
            if (!events.Schedule(LOA.Systems.NpcAdventurers.NpcAdventurerService.RivalEventId, 0, null, heroes, settlements, out var reason))
            {
                LoaLog.Warn(LOA.Systems.NpcAdventurers.NpcAdventurerService.SystemName, "The rival event was not scheduled: " + reason);
            }
        }

        /// <summary>Heroes' traits, relations and scope picks, or null outside a campaign.</summary>
        public static IHeroWorld? Heroes => _heroes;

        /// <summary>The player's party on the map for event scripts, or null outside a campaign.</summary>
        public static IPlayerPartyWorld? PlayerParty => _playerParty;

        /// <summary>Sets the heroes and the player's party events use. Called when a campaign starts, and by tests.</summary>
        public static void UseEvents(IHeroWorld heroes, IPlayerPartyWorld? playerParty)
        {
            _heroes = heroes ?? throw new ArgumentNullException(nameof(heroes));
            _playerParty = playerParty;
        }

        /// <summary>
        /// The start chosen on LOA's start screen (Phase 6), kept from the main menu until the new game's character
        /// creation takes it. <see cref="Initialize(IRandom, IGameClock)"/> leaves it alone, since the campaign starts
        /// after it is chosen.
        /// </summary>
        public static LOA.Systems.Starts.PendingStart? PendingStart => _pendingStart;

        /// <summary>Queues a start for the next new game, or clears it with null.</summary>
        public static void QueueStart(LOA.Systems.Starts.PendingStart? start) => _pendingStart = start;

        /// <summary>Takes the queued start, leaving none, so a later game doesn't pick it up again.</summary>
        public static LOA.Systems.Starts.PendingStart? TakePendingStart()
        {
            var start = _pendingStart;
            _pendingStart = null;
            return start;
        }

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
            ArtifactCommissions = new ArtifactCommissionState();
            ArtifactForge = new ArtifactForgeState();
            _eventState = new EventState();
            _flags = new FlagStore();
            _pet = new LOA.Systems.Decisions.PetState();
            _decisionState = new LOA.Systems.Decisions.DecisionState();
            CompanionSearch = new CompanionSearchState();
            LeveledTraitState = new LeveledTraitState();
            _chainState = new LOA.Systems.Chains.ChainState();
            _whereabouts = new LOA.Systems.Chains.WhereaboutsCache();
            _intrigueState = new LOA.Systems.Intrigue.IntrigueState();
            _npcState = new LOA.Systems.NpcAdventurers.NpcAdventurerState();
            _activityState = new LOA.Systems.Activities.ActivityState();
            _successionState = new LOA.Systems.Succession.SuccessionState();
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

        /// <summary>Swaps in newly loaded content. Called at campaign start, by loa.reload, and by tests.</summary>
        public static void UseContent(ContentSet? content)
        {
            _content = content;
            _banditTroops = new HashSet<string>(content?.Bands.Entries.Where(entry => entry.Value.Bandit)
                .Select(entry => entry.Value.TroopId) ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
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
