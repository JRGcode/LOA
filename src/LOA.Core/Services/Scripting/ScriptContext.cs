using System;
using System.Collections.Generic;
using LOA.Services.Modifiers;
using LOA.State;

namespace LOA.Services.Scripting
{
    /// <summary>
    /// Everything a condition or effect runs against: the game world, LOA's services, the named scopes and
    /// who is running it. Made fresh for each run. Scopes hold hero ids, so a chain can save them later.
    /// </summary>
    public sealed class ScriptContext
    {
        /// <summary>The scope that means the player. A condition with no scope attribute uses it.</summary>
        public const string Root = "root";

        /// <summary>How deep scripted blocks may call each other before LOA assumes a loop.</summary>
        public const int MaxDepth = 16;

        /// <summary>The settlement scope a settlement script uses when it names none: the town a contract is in.</summary>
        public const string DefaultSettlementScope = "town";

        private readonly Dictionary<string, string> _scopes = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _settlements = new Dictionary<string, string>(StringComparer.Ordinal);

        public ScriptContext(IGameWorld world, ModifierService modifiers, AdventurerState adventurers, IGameClock clock, string sourceId)
        {
            World = world ?? throw new ArgumentNullException(nameof(world));
            Modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            Adventurers = adventurers ?? throw new ArgumentNullException(nameof(adventurers));
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            SourceId = string.IsNullOrWhiteSpace(sourceId) ? throw new ArgumentException("A source id is needed.", nameof(sourceId)) : sourceId;
        }

        public IGameWorld World { get; }

        public ModifierService Modifiers { get; }

        public AdventurerState Adventurers { get; }

        public IGameClock Clock { get; }

        public IRandom? Random { get; set; }

        /// <summary>Who is running the script, e.g. an event id. Effects use it as the default modifier source.</summary>
        public string SourceId { get; }

        /// <summary>Scripted conditions and effects loaded from content packs, or null when none are loaded.</summary>
        public IScriptLibrary? Library { get; set; }

        /// <summary>The player's unlocked bands, for unlock_band and band_unlocked, or null where bands aren't set up.</summary>
        public BandUnlocks? BandUnlocks { get; set; }

        public bool BandsEnabled { get; set; } = true;

        /// <summary>The player's Prestige, for add_prestige and prestige_at_least, or null where it isn't set up.</summary>
        public LOA.Systems.Prestige.PrestigeStore? Prestige { get; set; }

        /// <summary>Settlements, for the settlement scripts, or null where they aren't set up.</summary>
        public ISettlementWorld? Settlements { get; set; }

        /// <summary>The party spawner, for spawn_patrol, or null where it isn't set up.</summary>
        public LOA.Services.Spawning.PartySpawner? Spawner { get; set; }

        /// <summary>The player's artifacts (C12), for give_artifact and has_artifact. Null outside a campaign.</summary>
        public LOA.Systems.Artifacts.ArtifactService? Artifacts { get; set; }
        public LOA.Systems.Artifacts.ArtifactForgeService? Forge { get; set; }
        internal LOA.Systems.Artifacts.SmithStock? SmithStock { get; set; }
        public LOA.Systems.Decisions.PetState? Pet { get; set; }
        public Func<ScriptContext, bool>? OpenPetAdoption { get; set; }

        /// <summary>Opens the smith's made-to-order pages (artifact_craft), or null where the game isn't running.</summary>
        public Func<ScriptContext, LOA.Systems.Artifacts.ArtifactCraftPrices, bool>? OpenArtifactCraft { get; set; }
        public Func<int, int>? HealPlayer { get; set; }
        public Func<string, string, bool>? ContractAction { get; set; }

        public LOA.Systems.Decisions.CompanionSearchService? CompanionSearch { get; set; }

        /// <summary>Hero traits, relations and scope candidates (C15), or null where they aren't set up.</summary>
        public IHeroWorld? Heroes { get; set; }
        public LOA.Systems.Traits.LeveledTraitService? LeveledTraits { get; set; }

        /// <summary>Story flags (C15), for set_flag and has_flag, or null where they aren't set up.</summary>
        public FlagStore? Flags { get; set; }

        /// <summary>Queues follow-up events (C15), for start_event, or null where events aren't set up.</summary>
        public IEventScheduler? Events { get; set; }
        public bool EventsEnabled { get; set; } = true;

        /// <summary>Starts and asks about chains (C17), for start_chain, chain_active and chain_ended, or null where chains aren't set up.</summary>
        public IChainStarter? Chains { get; set; }
        public bool ChainsEnabled { get; set; } = true;

        /// <summary>Secrets and favours (C21), or null where intrigue isn't set up.</summary>
        public IIntrigue? Intrigue { get; set; }

        /// <summary>The player's party on the map (C15): terrain, settlement, wounds. Null where it isn't set up.</summary>
        public IPlayerPartyWorld? PlayerParty { get; set; }

        /// <summary>The player's provisions (C15), for add_provisions and provisions_at_least, or null.</summary>
        public LOA.Systems.Provisions.ProvisionService? Provisions { get; set; }

        /// <summary>A town's prosperity by settlement id, or null for none. Sets what its market can spare in provisions.</summary>
        public Func<string, float?>? TownProsperity { get; set; }

        /// <summary>True while the Provisions switch is on in Mod Options. Tests leave it on.</summary>
        public bool ProvisionsEnabled { get; set; } = true;

        /// <summary>The player's bands, or null when Bands are off or not set up. For effects that lose a band.</summary>
        public LOA.Systems.Bands.BandService? Bands { get; set; }

        /// <summary>Founding and abandoning a realm (C24), or null where landing isn't set up.</summary>
        public LOA.Systems.Landing.LandingService? Landing { get; set; }

        /// <summary>Naming an heir (batch 6), or null where heirs aren't set up.</summary>
        public LOA.Systems.Succession.SuccessionService? Succession { get; set; }

        /// <summary>Culture restorations (batch 6), or null outside a campaign.</summary>
        public LOA.Systems.Restoration.RestorationService? Restoration { get; set; }

        /// <summary>
        /// Ends a contract by id with the requested outcome. Returns false if it had
        /// already ended. Null where contracts are off or not set up.
        /// </summary>
        public LOA.Systems.Contracts.ContractState? ContractProgress { get; set; }
        public Action? RefreshFactionHostility { get; set; }

        public Func<string, LOA.Systems.Contracts.ContractOutcome, bool>? EndContract { get; set; }

        /// <summary>NPC adventurer companies (C25), or null where they aren't set up.</summary>
        public LOA.Systems.NpcAdventurers.NpcAdventurerService? NpcAdventurers { get; set; }

        /// <summary>Activities such as the hunt, or null where they aren't set up.</summary>
        public LOA.Systems.Activities.ActivityService? Activities { get; set; }

        /// <summary>Opens the planning map for an activity by id. Null where activities are off or there is no map.</summary>
        public Func<string, bool>? OpenActivityPlanning { get; set; }

        /// <summary>
        /// The scope a hero script uses when it names none. Null means the player. A chain's SaveScope sets it to the
        /// candidate while it checks its conditions, so &lt;Condition type="trait_at_least" trait="honor" value="1"/&gt;
        /// there means "the candidate is honourable" (C17).
        /// </summary>
        public string? DefaultScope { get; set; }

        /// <summary>Who owns parties spawn_party makes, so they can be cleaned up with their event or chain. Defaults to "script:" and the source.</summary>
        public string? SpawnOwner { get; set; }

        /// <summary>Every named hero scope that is set, for saving an event's scopes with its follow-up.</summary>
        public IReadOnlyDictionary<string, string> HeroScopes => _scopes;

        /// <summary>Every named settlement scope that is set.</summary>
        public IReadOnlyDictionary<string, string> SettlementScopes => _settlements;

        /// <summary>How many scripted blocks deep the current run is.</summary>
        public int Depth { get; set; }

        /// <summary>Strips the optional "scope:" prefix, so scope="scope:witness" and scope="witness" match.</summary>
        public static string NormalizeScopeName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return Root;
            }

            var trimmed = name!.Trim();
            return trimmed.StartsWith("scope:", StringComparison.Ordinal) ? trimmed.Substring("scope:".Length) : trimmed;
        }

        /// <summary>Camp recruitment, for the recruitable_band scope. Null when bands are not set up.</summary>
        public Func<LOA.Systems.Bands.CampRecruitment>? Recruitment { get; set; }

        /// <summary>The band id each recruitable_band scope picked, by scope name.</summary>
        public Dictionary<string, string> BandPicks { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Starts the stealth escape mission; the ids are the follow-ups for getting out and being caught.</summary>
        public Func<string, string, bool>? StartEscape { get; set; }

        /// <summary>Whether the escape mission can run now. Null or false hides the option that starts it.</summary>
        public Func<bool>? EscapeAvailable { get; set; }

        /// <summary>Starts an arena duel; the ids are the follow-ups for winning and losing, the last the script's owner.</summary>
        public Func<string, string, string?, bool>? StartDuel { get; set; }

        /// <summary>Whether a duel can be fought here and now.</summary>
        public Func<bool>? DuelAvailable { get; set; }

        /// <summary>Starts a street ambush; the ids are the follow-ups for winning and losing.</summary>
        public Func<string, string, bool>? StartAmbush { get; set; }

        /// <summary>Whether an ambush can happen here and now.</summary>
        public Func<bool>? AmbushAvailable { get; set; }

        /// <summary>The place an acknowledgement event is about, for claim_location.</summary>
        public LOA.Services.Content.LocationTemplate? Location { get; set; }

        /// <summary>Weather, caravans, marriage and ships.</summary>
        public LOA.Systems.Events.ILifeWorld? Life { get; set; }

        /// <summary>The game's items, for gear rewards. Null without the game.</summary>
        public LOA.Systems.Rewards.IGearWorld? Gear { get; set; }

        /// <summary>The workshop a town would sell the player, by town id.</summary>
        public Func<string, LOA.Systems.Events.WorkshopOffer?>? Workshop { get; set; }

        /// <summary>Takes over that town's workshop for this much gold.</summary>
        public Func<string, int, bool>? BuyWorkshop { get; set; }

        /// <summary>Adds crime rating with the faction that governs a town.</summary>
        public Func<string, float, bool>? AddTownCrime { get; set; }

        /// <summary>Lets the hideout the player is at be: fails its contracts and turns away from it.</summary>
        public Func<bool>? LeaveHideout { get; set; }

        /// <summary>Whether a hero is one of the player's companions.</summary>
        public Func<string, bool>? IsCompanion { get; set; }

        /// <summary>Sends a companion away.</summary>
        public Func<string, bool>? DismissCompanion { get; set; }

        /// <summary>Whether a look-alike sibling can turn up here.</summary>
        public Func<bool>? CanSummonSibling { get; set; }

        /// <summary>Creates a look-alike sibling and returns their hero id.</summary>
        public Func<string?>? SummonSibling { get; set; }

        /// <summary>Removes a hero who belongs to no company.</summary>
        public Func<string, bool>? RemoveStranger { get; set; }

        /// <summary>Removes a hero scope. True if it was set.</summary>
        public bool ClearScope(string name) => _scopes.Remove(NormalizeScopeName(name));

        /// <summary>Points a named scope at a hero, e.g. "giver" for the lord who offered a contract.</summary>
        public void SetScope(string name, string heroId)
        {
            var key = NormalizeScopeName(name);
            if (key == Root)
            {
                throw new ArgumentException("The root scope is always the player.", nameof(name));
            }

            _scopes[key] = heroId ?? throw new ArgumentNullException(nameof(heroId));
        }

        /// <summary>Finds the hero a scope names. False, with a reason, if the scope is unset or the hero is gone.</summary>
        public bool TryGetHero(string? scope, out string heroId, out string reason)
        {
            var key = string.IsNullOrWhiteSpace(scope) && DefaultScope != null ? NormalizeScopeName(DefaultScope) : NormalizeScopeName(scope);
            string? id;
            if (key == Root)
            {
                id = World.MainHeroId;
                if (id == null)
                {
                    heroId = string.Empty;
                    reason = "there is no player hero";
                    return false;
                }
            }
            else if (!_scopes.TryGetValue(key, out id))
            {
                heroId = string.Empty;
                reason = $"scope \"{key}\" is not set here";
                return false;
            }

            if (!World.HeroExists(id))
            {
                heroId = string.Empty;
                reason = $"scope \"{key}\" points at hero \"{id}\", who no longer exists";
                return false;
            }

            heroId = id;
            reason = string.Empty;
            return true;
        }

        /// <summary>Points a named settlement scope at a settlement, e.g. "town" for the town a contract is in.</summary>
        public void SetSettlementScope(string name, string settlementId)
        {
            _settlements[NormalizeScopeName(name)] = settlementId ?? throw new ArgumentNullException(nameof(settlementId));
        }

        /// <summary>Finds the settlement a settlement scope names. False, with a reason, if it is unset or gone.</summary>
        public bool TryGetSettlement(string? scope, out string settlementId, out string reason)
        {
            settlementId = string.Empty;
            var key = string.IsNullOrWhiteSpace(scope) ? DefaultSettlementScope : NormalizeScopeName(scope);
            if (Settlements == null)
            {
                reason = "settlements are not set up in this context";
                return false;
            }

            if (!_settlements.TryGetValue(key, out var id))
            {
                reason = $"settlement scope \"{key}\" is not set here";
                return false;
            }

            if (!Settlements.SettlementExists(id))
            {
                reason = $"settlement scope \"{key}\" points at \"{id}\", which doesn't exist";
                return false;
            }

            settlementId = id;
            reason = string.Empty;
            return true;
        }
    }

    /// <summary>Looks up scripted conditions and effects by id. The content loader provides it.</summary>
    public interface IScriptLibrary
    {
        ICondition? FindCondition(string id);

        IReadOnlyList<IEffect>? FindEffect(string id);
    }
}
