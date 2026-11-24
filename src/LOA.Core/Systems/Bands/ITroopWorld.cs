using LOA.Services.Content;

namespace LOA.Systems.Bands
{
    /// <summary>A troop type as the band and market logic sees it.</summary>
    public sealed class TroopInfo
    {
        public TroopInfo(string id, string name, int tier, string? cultureId)
        {
            Id = id;
            Name = name;
            Tier = tier;
            CultureId = cultureId;
        }

        public string Id { get; }

        /// <summary>The troop's display name, already localized by the game.</summary>
        public string Name { get; }

        public int Tier { get; }

        /// <summary>The troop's culture id, e.g. "empire", or null.</summary>
        public string? CultureId { get; }
    }

    /// <summary>A town as the market sees it.</summary>
    public sealed class TownInfo
    {
        public TownInfo(string id, string name, string? cultureId, float prosperity, int ownerRelation, string? ownerName = null)
        {
            OwnerName = ownerName;
            Id = id;
            Name = name;
            CultureId = cultureId;
            Prosperity = prosperity;
            OwnerRelation = ownerRelation;
        }

        /// <summary>The settlement's string id, e.g. "town_EN1".</summary>
        public string Id { get; }

        public string Name { get; }

        public string? CultureId { get; }

        public float Prosperity { get; }

        /// <summary>The player's relation with the leader of the clan that owns the town, from -100 to 100.</summary>
        public int OwnerRelation { get; }

        /// <summary>The name of the owning clan's leader, for the price tooltip, or null.</summary>
        public string? OwnerName { get; }
    }

    /// <summary>
    /// The game's troops, the player's party roster and towns, behind an interface so the band and market
    /// logic runs in tests. In game it is Adapters/CampaignTroops.
    /// </summary>
    public interface ITroopWorld : ITroopCatalog
    {
        /// <summary>The troop, or null if there is no non-hero troop with this id.</summary>
        TroopInfo? GetTroop(string troopId);

        /// <summary>How many of this troop the player's party has, wounded included.</summary>
        int GetPartyCount(string troopId);

        /// <summary>Adds healthy men to the player's party. Returns how many were added.</summary>
        int AddToParty(string troopId, int count);

        /// <summary>Removes men from the player's party, healthy ones first. Returns how many were removed.</summary>
        int RemoveFromParty(string troopId, int count);

        /// <summary>The game's price to recruit one of this troop for the player (PartyWageModel), 0 or more.</summary>
        int GetRecruitCost(string troopId);

        /// <summary>The town the player is in now, or null.</summary>
        string? CurrentTownId { get; }

        /// <summary>The town, or null if there is no town with this id.</summary>
        TownInfo? GetTown(string townId);
    }
}
