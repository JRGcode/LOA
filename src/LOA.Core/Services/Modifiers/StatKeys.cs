using System.Collections.Generic;
using LOA.Services.Content;

namespace LOA.Services.Modifiers
{
    /// <summary>The stat keys modifiers can target. New keys are added as their consumers are built.</summary>
    public static class StatKeys
    {
        /// <summary>Stats where a rise is bad for the player, such as costs and losses (C15), so tooltips colour them red.</summary>
        public static bool LowerIsBetter(string stat)
        {
            switch (stat)
            {
                case BattleDeaths:
                case BandGrowCost:
                case BandRecruitCost:
                case BandRefillCost:
                case ProvisionsUse:
                case ProvisionsTerrainCost:
                case ProvisionsPrice:
                case ArtifactWear:
                case ArtifactRepairCost:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The player party's map speed, read by LoaPartySpeedModel.</summary>
        public const string PartySpeed = "party_speed";

        /// <summary>Extra bands the party can hold, on top of the base 3. Flat; read by BandService.</summary>
        public const string RosterCapacity = "roster_capacity";

        /// <summary>How many times its base size a band can grow to, on top of the base 2. Flat; read by BandService.</summary>
        public const string BandUnitCap = "band_unit_cap";

        /// <summary>The fee for growing a band by one base size. Percent; read by BandService.</summary>
        public const string BandGrowCost = "band_grow_cost";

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

        /// <summary>Building slots in the camp, on top of the base 1. Flat; given by the central building's tiers, read by CampService.</summary>
        public const string CampSlots = "camp_slots";

        /// <summary>The price of provisions in towns. Percent (-0.10 = 10% cheaper); read by ProvisionsBehavior (U01).</summary>
        public const string ProvisionsPrice = "provisions_price";

        /// <summary>The party's morale. Flat points; read by LoaPartyMoraleModel (U01).</summary>
        public const string PartyMorale = "party_morale";

        /// <summary>The gold the player gets for selling prisoners. Percent; read by LoaRansomValueModel (U01).</summary>
        public const string RansomValue = "ransom_value";

        /// <summary>The battle experience the party's troops earn from hits. Percent; read by LoaCombatXpModel (U01).</summary>
        public const string TroopBattleXp = "troop_battle_xp";

        /// <summary>The Prestige a finished contract gives. Percent; read by ContractService (U01).</summary>
        public const string ContractPrestige = "contract_prestige";

        // U01: pay and Prestige from one kind of contract, on top of contract_gold and contract_prestige. Percent;
        // read by ContractService through ContractGoldOf and ContractPrestigeOf.
        public const string ContractGoldBeatParties = "contract_gold_beat_parties";
        public const string ContractGoldDeliver = "contract_gold_deliver";
        public const string ContractGoldEscort = "contract_gold_escort";
        public const string ContractGoldMissive = "contract_gold_missive";
        public const string ContractPrestigeBeatParties = "contract_prestige_beat_parties";
        public const string ContractPrestigeDeliver = "contract_prestige_deliver";
        public const string ContractPrestigeEscort = "contract_prestige_escort";
        public const string ContractPrestigeMissive = "contract_prestige_missive";

        /// <summary>How fast artifacts wear down. Percent (-0.25 = a quarter slower); read by ArtifactService (C12).</summary>
        public const string ArtifactWear = "artifact_wear";

        /// <summary>The gold an artifact repair costs. Percent; read by ArtifactService (C12).</summary>
        public const string ArtifactRepairCost = "artifact_repair_cost";

        /// <summary>Prestige gained each day, from fame such as famed artifacts. Flat; paid by ArtifactsBehavior (C12).</summary>
        public const string PrestigeDaily = "prestige_daily";

        /// <summary>The player hero's maximum hit points, in battle too. Flat; read by LoaCharacterStatsModel.</summary>
        public const string HeroHitPoints = "hero_hit_points";

        /// <summary>The skill experience the player hero earns, in every skill. Percent; read by LoaGenericXpModel.</summary>
        public const string HeroSkillXp = "hero_skill_xp";

        /// <summary>The daily chance in percentage points to learn a hero's secret. Flat; read by the intrigue service (C21).</summary>
        public const string SecretReveal = "secret_reveal";
        /// <summary>The stat for the pay from one kind of contract.</summary>
        public static string ContractGoldOf(ContractType type) => type switch
        {
            ContractType.Deliver => ContractGoldDeliver,
            ContractType.Escort => ContractGoldEscort,
            ContractType.Missive => ContractGoldMissive,
            _ => ContractGoldBeatParties,
        };

        /// <summary>The stat for the Prestige from one kind of contract.</summary>
        public static string ContractPrestigeOf(ContractType type) => type switch
        {
            ContractType.Deliver => ContractPrestigeDeliver,
            ContractType.Escort => ContractPrestigeEscort,
            ContractType.Missive => ContractPrestigeMissive,
            _ => ContractPrestigeBeatParties,
        };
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
            new StatDefinition(StatKeys.CampSlots, null),
            new StatDefinition(StatKeys.BandUnitCap, null),
            new StatDefinition(StatKeys.BandGrowCost, null),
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
            new StatDefinition(StatKeys.ProvisionsPrice, null),
            new StatDefinition(StatKeys.PartyMorale, null),
            new StatDefinition(StatKeys.RansomValue, null),
            new StatDefinition(StatKeys.TroopBattleXp, null),
            new StatDefinition(StatKeys.ContractPrestige, null),
            new StatDefinition(StatKeys.ContractGoldBeatParties, null),
            new StatDefinition(StatKeys.ContractGoldDeliver, null),
            new StatDefinition(StatKeys.ContractGoldEscort, null),
            new StatDefinition(StatKeys.ContractGoldMissive, null),
            new StatDefinition(StatKeys.ContractPrestigeBeatParties, null),
            new StatDefinition(StatKeys.ContractPrestigeDeliver, null),
            new StatDefinition(StatKeys.ContractPrestigeEscort, null),
            new StatDefinition(StatKeys.ContractPrestigeMissive, null),
            new StatDefinition(StatKeys.ArtifactWear, null),
            new StatDefinition(StatKeys.ArtifactRepairCost, null),
            new StatDefinition(StatKeys.PrestigeDaily, null),
            new StatDefinition(StatKeys.HeroHitPoints, null),
            new StatDefinition(StatKeys.HeroSkillXp, null),
            new StatDefinition(StatKeys.SecretReveal, null),
        };
    }
}
