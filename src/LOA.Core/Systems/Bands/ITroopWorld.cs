using System.Collections.Generic;
using LOA.Services.Content;

namespace LOA.Systems.Bands
{
    /// <summary>A troop type as the band logic sees it.</summary>
    public sealed class TroopInfo
    {
        public TroopInfo(string id, string name, int tier, string? cultureId, bool isMounted = false, bool isRanged = false)
        {
            Id = id;
            Name = name;
            Tier = tier;
            CultureId = cultureId;
            IsMounted = isMounted;
            IsRanged = isRanged;
        }

        public string Id { get; }

        /// <summary>The troop's display name, already localized by the game.</summary>
        public string Name { get; }

        public int Tier { get; }

        /// <summary>The troop's culture id, e.g. "empire", or null.</summary>
        public string? CultureId { get; }

        /// <summary>True if the troop rides a horse. Mounted men cost more provisions to refill.</summary>
        public bool IsMounted { get; }

        public bool IsRanged { get; }
    }

    /// <summary>
    /// The game's troops and the player's party roster, behind an interface so the band logic runs in tests.
    /// In game it is Adapters/CampaignTroops.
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

        /// <summary>The experience pooled in the party's roster for this troop type (shared by all its men), or 0.</summary>
        int GetPartyXp(string troopId);

        /// <summary>Sets the experience pooled for this troop type. Does nothing if the party has none of it.</summary>
        void SetPartyXp(string troopId, int xp);

        /// <summary>The troop types this one upgrades to, in the game's order. Empty at the end of a tree.</summary>
        IReadOnlyList<string> UpgradeTargets(string troopId);

        /// <summary>The experience one man needs to upgrade to the target (PartyTroopUpgradeModel), 0 or more.</summary>
        int GetUpgradeXpCost(string troopId, string targetId);

        /// <summary>Everyone in the player's party, heroes and wounded included.</summary>
        int PartyMenCount { get; }

        /// <summary>The regular (non-hero) troops in the player's party and how many of each, wounded included.</summary>
        IReadOnlyList<KeyValuePair<string, int>> PartyTroops();
    }
}
