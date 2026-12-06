using System;

namespace LOA.Services.Scripting
{
    /// <summary>A number a settlement has, for settlement_stat and change_settlement.</summary>
    public enum SettlementStat
    {
        /// <summary>A town's or castle's security, 0 to 100.</summary>
        Security,

        /// <summary>A town's or castle's loyalty, 0 to 100.</summary>
        Loyalty,

        /// <summary>A town's or castle's food stocks.</summary>
        Food,

        /// <summary>A town's or castle's prosperity.</summary>
        Prosperity,

        /// <summary>A village's hearths.</summary>
        Hearth,

        /// <summary>Any settlement's militia.</summary>
        Militia,
    }

    /// <summary>
    /// Settlements for conditions and effects (C08): their numbers, nearby bandits, raids, war and the power of
    /// notables. Settlements and heroes are named by their StringId. Adapters/CampaignSettlements is the game's
    /// version; tests use a fake.
    /// </summary>
    public interface ISettlementWorld
    {
        bool SettlementExists(string settlementId);

        /// <summary>The native culture ID of a town, or null for castles, villages and missing settlements.</summary>
        string? TownCultureId(string settlementId);

        /// <summary>The stat's value. False when the settlement doesn't have that stat, e.g. hearths in a town.</summary>
        bool TryGetStat(string settlementId, SettlementStat stat, out float value);

        /// <summary>Changes the stat by this much, kept in the game's limits. False when the settlement doesn't have it.</summary>
        bool ChangeStat(string settlementId, SettlementStat stat, float amount, out float after);

        /// <summary>Bandit parties within this distance of the settlement.</summary>
        int BanditPartiesNear(string settlementId, float distance);

        /// <summary>For a town or castle, its bound villages that are raided or being raided now; 0 otherwise.</summary>
        int RaidedVillages(string settlementId);

        /// <summary>True when the settlement's faction is at war with any kingdom.</summary>
        bool AtWar(string settlementId);

        /// <summary>A notable's power, 0 for anyone else.</summary>
        float HeroPower(string heroId);

        /// <summary>Adds to a notable's power. False if the hero isn't a notable.</summary>
        bool ChangeHeroPower(string heroId, float amount);

        /// <summary>The clan that holds a town or castle, or null for a village, a hideout or no such settlement.</summary>
        string? OwnerClanId(string settlementId);

        /// <summary>A clan's leader, or null when there is no such clan, it is gone or it has no leader.</summary>
        string? ClanLeaderId(string clanId);

        /// <summary>
        /// Hands a town or castle, with its villages, to the hero's clan. False, with a reason, when it can't: not a town
        /// or castle, a hero with no clan, the clan already holds it, or a siege is on.
        /// </summary>
        bool ChangeOwner(string settlementId, string heroId, out string reason);
    }

    public static class SettlementStats
    {
        /// <summary>The stat's XML name, lower case.</summary>
        public static string Name(SettlementStat stat) => stat.ToString().ToLowerInvariant();

        public static bool TryParse(string? text, out SettlementStat stat)
        {
            foreach (SettlementStat value in Enum.GetValues(typeof(SettlementStat)))
            {
                if (string.Equals(Name(value), text, StringComparison.Ordinal))
                {
                    stat = value;
                    return true;
                }
            }

            stat = SettlementStat.Security;
            return false;
        }
    }
}
