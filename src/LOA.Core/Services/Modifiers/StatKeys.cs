using System.Collections.Generic;

namespace LOA.Services.Modifiers
{
    /// <summary>The stat keys modifiers can target. New keys are added as their consumers are built.</summary>
    public static class StatKeys
    {
        /// <summary>The player party's map speed, read by LoaPartySpeedModel.</summary>
        public const string PartySpeed = "party_speed";

        /// <summary>Extra bands the party can hold, on top of the base 3. Flat; read by BandService.</summary>
        public const string RosterCapacity = "roster_capacity";

        /// <summary>The price of recruiting a band from the camp. Percent (-0.10 = 10% cheaper); read by CampRecruitment.</summary>
        public const string BandRecruitCost = "band_recruit_cost";

        /// <summary>The price of refilling a band's missing men. Percent; read by BandService.</summary>
        public const string BandRefillCost = "band_refill_cost";

        /// <summary>Provisions used on the march. Percent (-0.05 = 5% less); read by ProvisionService.</summary>
        public const string ProvisionsUse = "provisions_use";

        /// <summary>How many provisions the party can carry. Percent; flat adds provisions. Read by ProvisionService.</summary>
        public const string ProvisionsCapacity = "provisions_capacity";

        /// <summary>The extra cost of rough and hard ground. Percent (-0.25 = a quarter less); read by ProvisionService.</summary>
        public const string ProvisionsTerrainCost = "provisions_terrain_cost";

        /// <summary>The party's daily healing, regulars and heroes. Percent; read by LoaPartyHealingModel.</summary>
        public const string PartyHealing = "party_healing";

        /// <summary>The chance a wounded man dies instead of being wounded. Percent (-0.10 = 10% fewer deaths); read by LoaPartyHealingModel.</summary>
        public const string BattleDeaths = "battle_deaths";

        /// <summary>How far the party sees on the map. Flat (map units, 12 by day); read by LoaMapVisibilityModel.</summary>
        public const string MapSight = "map_sight";

        /// <summary>The party's share of gold plundered from beaten parties. Percent; read by LoaBattleRewardModel.</summary>
        public const string BattleGold = "battle_gold";

        /// <summary>The value of items looted from the fallen after a battle. Percent; read by LoaBattleRewardModel.</summary>
        public const string BattleLoot = "battle_loot";

        /// <summary>The gold a finished contract pays. Percent; read by ContractService.</summary>
        public const string ContractGold = "contract_gold";

        /// <summary>Prestige gained from any source. Percent; read by PrestigeStore.</summary>
        public const string PrestigeGain = "prestige_gain";
    }

    /// <summary>A stat's rules. For now only the cap on LOA's summed percent bonus.</summary>
    public sealed class StatDefinition
    {
        public StatDefinition(string key, float? percentCap)
        {
            Key = key;
            PercentCap = percentCap;
        }

        public string Key { get; }

        /// <summary>Most LOA's percent modifiers on this stat can add together (0.40 = +40%), or null for no cap.</summary>
        public float? PercentCap { get; }
    }

    /// <summary>
    /// The known stats and their caps. Lives in C# until the content-pack loader exists, then moves to XML.
    /// Caps are from the design doc, "Troops and rewards", The bonus stack.
    /// </summary>
    public static class StatCatalog
    {
        public static IReadOnlyList<StatDefinition> Defaults { get; } = new[]
        {
            new StatDefinition(StatKeys.PartySpeed, 0.40f),
            new StatDefinition(StatKeys.RosterCapacity, null),
            new StatDefinition(StatKeys.BandRecruitCost, null),
            new StatDefinition(StatKeys.BandRefillCost, null),
            new StatDefinition(StatKeys.ProvisionsUse, null),
            new StatDefinition(StatKeys.ProvisionsCapacity, null),
            new StatDefinition(StatKeys.ProvisionsTerrainCost, null),
            new StatDefinition(StatKeys.PartyHealing, null),
            new StatDefinition(StatKeys.BattleDeaths, null),
            new StatDefinition(StatKeys.MapSight, null),
            new StatDefinition(StatKeys.BattleGold, null),
            new StatDefinition(StatKeys.BattleLoot, null),
            new StatDefinition(StatKeys.ContractGold, null),
            new StatDefinition(StatKeys.PrestigeGain, null),
        };
    }
}
