using System.Collections.Generic;
using LOA.Systems.Bands;

namespace LOA.Systems.NpcAdventurers
{
    /// <summary>What a company is doing, for its leader's encyclopedia entry.</summary>
    public enum NpcActivity
    {
        Resting,

        Riding,

        ToJob,

        Working,

        Hired,
    }

    /// <summary>
    /// What a company's leader's encyclopedia entry shows (the notes batch after C25): its goal, what it is doing now
    /// and its record, so the player can see companies going about their own business.
    /// </summary>
    public sealed class NpcProfile
    {
        /// <summary>The goal's name text ("{=loa_...}Fortune hunter").</summary>
        public string GoalName { get; set; } = string.Empty;

        /// <summary>The goal's description text.</summary>
        public string GoalDescription { get; set; } = string.Empty;

        public NpcActivity Activity { get; set; }

        /// <summary>The town it is in, riding to or working at, or null.</summary>
        public string? TownId { get; set; }

        /// <summary>The job's name text, with {TOWN}, while riding to or doing a job.</summary>
        public string? JobName { get; set; }

        public int Done { get; set; }

        public int Failed { get; set; }
    }

    /// <summary>What a new company is made from. Null fields are the adapter's choice.</summary>
    public sealed class NpcSpawnSpec
    {
        /// <summary>The culture id ("empire"), or null for a random main culture.</summary>
        public string? CultureId { get; set; }

        /// <summary>The leader's name text ("{=loa_...}Name"), or null for one from the culture's names.</summary>
        public string? HeroName { get; set; }

        /// <summary>The company's name text, or null for a generic nickname.</summary>
        public string? CompanyName { get; set; }

        /// <summary>The settlement it appears at, or null for a town near the player.</summary>
        public string? NearSettlementId { get; set; }

        /// <summary>
        /// With no <see cref="NearSettlementId"/>: true for a random town of the company's culture (any town if it has none),
        /// so daily spawns spread over the map; false for the town nearest the player.
        /// </summary>
        public bool AnyTown { get; set; }

        /// <summary>Use a male hero template for the company leader.</summary>
        public bool MaleLeader { get; set; }

        public int Gold { get; set; }

        /// <summary>The men it starts with, as (troop id, count). Empty for the adapter's default: the culture's basic troops.</summary>
        public List<(string TroopId, int Count)> Troops { get; } = new List<(string, int)>();

        /// <summary>How many men to start with when <see cref="Troops"/> is empty.</summary>
        public int DefaultMen { get; set; }
    }

    /// <summary>The game objects a new company was given.</summary>
    public sealed class NpcCreated
    {
        public NpcCreated(string heroId, string clanId, string partyId, string cultureId)
        {
            HeroId = heroId;
            ClanId = clanId;
            PartyId = partyId;
            CultureId = cultureId;
        }

        public string HeroId { get; }

        public string ClanId { get; }

        public string PartyId { get; }

        public string CultureId { get; }
    }

    /// <summary>
    /// The game, as NPC companies see it. The campaign version is Adapters/CampaignNpcAdventurers; tests use a fake map.
    /// Party creation and orders change between game versions, so they stay behind this interface.
    /// </summary>
    /// <summary>A companion or grown family member riding with the player, who could lead a sponsored company (batch 7 note 5).</summary>
    public sealed class SponsorCandidate
    {
        public SponsorCandidate(string heroId, string name, bool isCompanion, string? cultureId = null)
        {
            HeroId = heroId;
            Name = name;
            IsCompanion = isCompanion;
            CultureId = cultureId;
        }

        public string? CultureId { get; }

        public string HeroId { get; }

        public string Name { get; }

        public bool IsCompanion { get; }
    }

    public interface INpcWorld
    {
        /// <summary>
        /// Batch 7 note 5: the companions and grown family members in the player's party, free to lead a party of the
        /// player's clan.
        /// </summary>
        IReadOnlyList<SponsorCandidate> SponsorCandidates();

        /// <summary>True when the player's clan may field another party (the game's commander limit).</summary>
        bool ClanHasPartyRoom { get; }

        /// <summary>
        /// Puts this hero at the head of a new party of the player's clan with the spec's troops and gold, run by LOA's
        /// planner like any company. Null, with a reason, if it can't.
        /// </summary>
        NpcCreated? CreateSponsored(string heroId, NpcSpawnSpec spec, out string reason);

        /// <summary>Lets the game's own AI run the party again: an ended sponsored company becomes an ordinary clan party.</summary>
        void Unlock(string partyId);

        /// <summary>The party's name, for a sponsored company, whose clan is the player's.</summary>
        string PartyName(string partyId);

        /// <summary>Asks the player to pick who leads the sponsored company; <paramref name="chosen"/> gets the hero id.</summary>
        void AskSponsor(IReadOnlyList<SponsorCandidate> candidates, int gold, int prestige, System.Action<string> chosen);

        /// <summary>Makes the hero, clan and party. Null, with a reason, if it can't.</summary>
        NpcCreated? Create(NpcSpawnSpec spec, out string reason);

        /// <summary>True while the hero is alive and not a prisoner.</summary>
        bool HeroActive(string heroId);

        /// <summary>The id of the party the hero leads now, or null if they lead none.</summary>
        string? PartyOf(string heroId);

        /// <summary>Men in the party, wounded included. 0 if the party is gone.</summary>
        int Men(string partyId);

        int Gold(string heroId);

        void ChangeGold(string heroId, int amount);

        int PlayerGold { get; }

        void ChangePlayerGold(int amount);

        /// <summary>The town the party is in, or null.</summary>
        string? TownOf(string partyId);

        /// <summary>Map distance from the party to the settlement, or a large number if either is missing.</summary>
        float Distance(string partyId, string settlementId);

        /// <summary>Map distance from the party to the player's party, or a large number.</summary>
        float DistanceToPlayer(string partyId);

        /// <summary>The towns nearest the party that it may enter (not held by a faction at war with it), nearest first.</summary>
        IReadOnlyList<string> TownsNear(string partyId, int count);

        /// <summary>Orders the party to ride to the settlement and enter it.</summary>
        void GoTo(string partyId, string settlementId);

        /// <summary>Orders the party to follow the player and join their battles.</summary>
        void FollowPlayer(string partyId);

        /// <summary>
        /// The company's war with the player started or ended: has the game rebuild its lists of who is at war with whom,
        /// and redraw the company's party and fiefs.
        /// </summary>
        void RefreshWarWithPlayer(string clanId);

        /// <summary>Stops following the player and holds where it is (or patrols its town).</summary>
        void Release(string partyId, string? nearTownId);

        /// <summary>Puts LOA's control back on a loaded party: no AI decisions of its own, quest-owned.</summary>
        void Relock(string partyId);

        bool AddTroops(string partyId, string troopId, int count);

        int TroopCount(string partyId, string troopId);

        /// <summary>Loses about this share of the party's regular men (a failed contract).</summary>
        void LoseMen(string partyId, float share);

        /// <summary>
        /// Removes regular men the company's bands don't cover: any troop not in <paramref name="allowed"/>, and any above
        /// its count there. Catches men who joined some other way, such as freed prisoners. Returns how many left.
        /// </summary>
        int TrimToBands(string partyId, IReadOnlyDictionary<string, int> allowed);

        /// <summary>A troop's recruit price.</summary>
        int TroopCost(string heroId, string troopId);

        TroopInfo? Troop(string troopId);

        /// <summary>The culture ids a generated company can have.</summary>
        IReadOnlyList<string> Cultures();

        void AddRenown(string clanId, float amount);

        /// <summary>The leader's name, for messages.</summary>
        string HeroName(string heroId);

        /// <summary>The company's (clan's) name, for messages.</summary>
        string CompanyName(string clanId);

        /// <summary>A settlement's name, for messages.</summary>
        string SettlementName(string settlementId);

        /// <summary>Writes the company's profile into its leader's encyclopedia entry.</summary>
        void SetProfile(string heroId, NpcProfile profile);

        /// <summary>
        /// Takes the company out of the game: removes its party, then its hero unless they are a prisoner, then its
        /// clan once nobody is left in it.
        /// </summary>
        void Remove(string heroId, string clanId, string partyId);
    }

    /// <summary>An offer on the board, as a company weighs it.</summary>
    public sealed class NpcOffer
    {
        public NpcOffer(string id, string townId, string templateId, int tier, int gold, int prestige, int enemyMen, bool seenByPlayer, string name = "")
        {
            Name = name.Length > 0 ? name : templateId;
            Id = id;
            TownId = townId;
            TemplateId = templateId;
            Tier = tier;
            Gold = gold;
            Prestige = prestige;
            EnemyMen = enemyMen;
            SeenByPlayer = seenByPlayer;
        }

        public string Id { get; }

        public string TownId { get; }

        public string TemplateId { get; }

        public int Tier { get; }

        /// <summary>The base pay, without the player's own bonuses.</summary>
        public int Gold { get; }

        public int Prestige { get; }

        public int EnemyMen { get; }

        /// <summary>True if the player has looked at a board that listed it.</summary>
        public bool SeenByPlayer { get; }

        /// <summary>The contract's title as the board shows it, for messages.</summary>
        public string Name { get; }
    }

    /// <summary>The contract board the player uses, as companies see it. The campaign version wraps ContractService.</summary>
    public interface INpcBoard
    {
        /// <summary>Every offer still posted.</summary>
        IReadOnlyList<NpcOffer> Offers();

        /// <summary>Takes the offer off the board for a company. Null if it is gone.</summary>
        NpcOffer? Take(string offerId);
    }
}
