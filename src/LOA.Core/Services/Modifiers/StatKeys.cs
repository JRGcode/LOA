using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Services.Modifiers
{
    /// <summary>The stat keys modifiers can target. New keys are added as their consumers are built.</summary>
    public static class StatKeys
    {
        public const string ArtifactHeadArmour = "artifact_head_armour";
        public const string ArtifactBodyArmour = "artifact_body_armour";
        public const string ArtifactArmArmour = "artifact_arm_armour";
        public const string ArtifactLegArmour = "artifact_leg_armour";
        /// <summary>Stats where a rise is bad for the player, such as costs and losses (C15), so tooltips colour them red.</summary>
        public static bool LowerIsBetter(string stat)
        {
            switch (stat)
            {
                case BattleDeaths:
                case BattleDeathsInfantry:
                case BattleDeathsArchers:
                case BattleDeathsCavalry:
                case BattleDeathsHorseArchers:
                case BattleDeathsVeterans:
                case TroopDamageTaken:
                case TroopDamageTakenInfantry:
                case TroopDamageTakenArchers:
                case TroopDamageTakenCavalry:
                case TroopDamageTakenHorseArchers:
                case TroopDamageTakenVeterans:
                case BandGrowCost:
                case BandRecruitCost:
                case BandRefillCost:
                case ProvisionsUse:
                case ProvisionsTerrainCost:
                case ProvisionsPrice:
                case ArtifactWear:
                case ArtifactRepairCost:
                case PersonalWeaponWeight:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The player party's map speed, read by LoaPartySpeedModel.</summary>
        public const string PartySpeed = "party_speed";

        /// <summary>Extra bands the party can hold, on top of the base 3. Flat; read by BandService.</summary>
        public const string RosterCapacity = "roster_capacity";

        /// <summary>Stats that count whole things (bands, men), so their flat bonuses are always whole numbers.</summary>
        public static bool IsWholeNumber(string stat) => stat == RosterCapacity || stat == BandUnitCap || stat == BandMaxTier || stat == SwornBandHitPoints
            || stat == PersonalAmmunition
            || (stat.StartsWith("artifact_", System.StringComparison.Ordinal) && stat.EndsWith("_skill", System.StringComparison.Ordinal));

        /// <summary>
        /// How far above tier 2 the camp can recruit band troops: 1 opens tier 3, 4 opens tier 6 (which also needs clan
        /// tier 2). Flat, whole numbers; read by CampRecruitment. The Barracks tents give it.
        /// </summary>
        public const string BandMaxTier = "band_max_tier";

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

        /// <summary>Party speed while at sea. Percent; read by LoaPartySpeedModel.</summary>
        public const string SeaSpeed = "sea_speed";

        /// <summary>Damage the player's troops (not heroes) deal in naval battles. Percent; read by LoaAgentDamageModel.</summary>
        public const string NavalTroopDamage = "naval_troop_damage";

        /// <summary>Damage the player's troops (not heroes) take in naval battles. Percent (-0.10 = 10% less); read by LoaAgentDamageModel.</summary>
        public const string NavalTroopDamageTaken = "naval_troop_damage_taken";

        /// <summary>Damage the player's ships take, from rams and from hours on the open sea. Percent (-0.10 = 10% less); read by LoaCampaignShipDamageModel.</summary>
        public const string ShipDamageTaken = "ship_damage_taken";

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
        public const string CriminalContractGold = "criminal_contract_gold";
        public const string CriminalContractPrestige = "criminal_contract_prestige";
        public const string LawfulContractPrestige = "lawful_contract_prestige";
        public const string RogueryCheck = "roguery_check";
        // Personal artifact modifiers use the main hero's weapon class and mission stats.
        public const string OneHandedDamage = "personal_one_handed_damage";
        public const string OneHandedSpeed = "personal_one_handed_speed";
        public const string TwoHandedDamage = "personal_two_handed_damage";
        public const string TwoHandedSpeed = "personal_two_handed_speed";
        public const string PolearmDamage = "personal_polearm_damage";
        public const string PolearmSpeed = "personal_polearm_speed";
        public const string BowDamage = "personal_bow_damage";
        public const string BowSpeed = "personal_bow_speed";
        public const string CrossbowDamage = "personal_crossbow_damage";
        public const string CrossbowSpeed = "personal_crossbow_speed";
        public const string ThrowingDamage = "personal_throwing_damage";
        public const string ThrowingSpeed = "personal_throwing_speed";
        public const string BowAccuracy = "personal_bow_accuracy";
        public const string CrossbowAccuracy = "personal_crossbow_accuracy";
        public const string ThrowingAccuracy = "personal_throwing_accuracy";
        public const string PersonalFootSpeed = "personal_foot_speed";
        public const string PersonalMountSpeed = "personal_mount_speed";
        public const string PersonalMountManeuver = "personal_mount_maneuver";
        // The rest of what the game's item modifiers and driven properties change, for the main hero (PersonalGear).
        public const string PersonalMissileSpeed = "personal_missile_speed";
        public const string PersonalHandling = "personal_handling";
        public const string PersonalWeaponWeight = "personal_weapon_weight";
        /// <summary>Flat: extra arrows, bolts or throwing weapons in the hero's first stack at the start of a battle.</summary>
        public const string PersonalAmmunition = "personal_ammunition";
        public const string PersonalShieldHitPoints = "personal_shield_hit_points";
        public const string PersonalMountCharge = "personal_mount_charge";
        public const string PersonalMountHitPoints = "personal_mount_hit_points";
        public const string PersonalKnockBackResistance = "personal_knockback_resistance";
        public const string PersonalKnockDownResistance = "personal_knockdown_resistance";
        public const string PersonalDismountResistance = "personal_dismount_resistance";
        public const string PersonalSneakDamage = "personal_sneak_damage";

        public const string SwordDamage = "sword_damage";
        public const string PersonalRangedDamage = "personal_ranged_damage";
        public const string PoetryCheck = "poetry_check";
        public const string PoetryRelation = "poetry_relation";
        public const string ProtectionCompanionDamage = "protection_companion_damage";
        public const string CivilEngineeringCheck = "civil_engineering_check";
        public const string HuntingCheck = "hunting_check";

        /// <summary>Flat points on a hunt's success chance (Activities): trophies, dilemmas' lasting marks.</summary>
        public const string HuntChance = "hunt_chance";
        public const string CampBuildTime = "camp_build_time";
        public const string RecruitDamageTaken = "recruit_damage_taken";
        public const string RecruitWages = "recruit_wages";
        public const string AttackFatalities = "attack_fatalities";
        public const string DefenceFatalities = "defence_fatalities";
        public const string CulturalDefenceDamage = "cultural_defence_damage";
        public const string RoughMixedDamage = "rough_mixed_damage";
        public const string FordSpeed = "ford_speed";
        public const string FordDamage = "ford_damage";
        public const string TerrainPlainsDamage = "terrain_damage_plains";
        public const string TerrainPlainsTaken = "terrain_damage_taken_plains";
        public const string TerrainForestDamage = "terrain_damage_forest";
        public const string TerrainForestTaken = "terrain_damage_taken_forest";
        public const string TerrainHillsDamage = "terrain_damage_hills";
        public const string TerrainHillsTaken = "terrain_damage_taken_hills";
        public const string TerrainSnowDamage = "terrain_damage_snow";
        public const string TerrainSnowTaken = "terrain_damage_taken_snow";
        public const string TerrainDesertDamage = "terrain_damage_desert";
        public const string TerrainDesertTaken = "terrain_damage_taken_desert";
        public const string TerrainSteppeDamage = "terrain_damage_steppe";
        public const string TerrainSteppeTaken = "terrain_damage_taken_steppe";
        public const string TerrainSwampDamage = "terrain_damage_swamp";
        public const string TerrainSwampTaken = "terrain_damage_taken_swamp";
        public const string TerrainRiverDamage = "terrain_damage_river";
        public const string TerrainRiverTaken = "terrain_damage_taken_river";
        public const string SiegeProgress = "siege_progress";
        public const string RaidProgress = "raid_progress";
        public const string RaidLoot = "raid_loot";
        public const string OrganizedMarchSpeed = "organized_march_speed";
        public const string RetreatLosses = "retreat_losses";
        public const string HuntingProvisions = "hunting_provisions";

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

        /// <summary>Flat points on the player hero's Charm, in LOA's Charm checks and in the game's persuasion (LoaPersuasionModel).</summary>
        public const string HeroSkillCharm = "hero_skill_charm";

        /// <summary>The chance of winning a persuasion argument. Percent (0.25 = 25% more likely); read by LoaPersuasionModel and LOA's Charm checks.</summary>
        public const string PersuasionChance = "persuasion_chance";

        /// <summary>The chance a persuasion argument goes critically wrong. Percent (-0.15 = 15% less likely); read by LoaPersuasionModel.</summary>
        public const string PersuasionCriticalFailure = "persuasion_critical_failure";

        public const string CompanionLimit = "companion_limit";
        public const string CompanionHitPoints = "companion_hit_points";
        public const string CompanionSkillXp = "companion_skill_xp";
        public const string CompanionDamage = "companion_damage";

        /// <summary>The daily chance in percentage points to learn a hero's secret. Flat; read by the intrigue service (C21).</summary>
        public const string SecretReveal = "secret_reveal";

        // Batch 2 note 3: bonuses for one kind of troop, on top of troop_battle_xp and battle_deaths, so barracks and
        // surgeon attachments can favour infantry, archers and so on. Percent; read by LoaCombatXpModel and
        // LoaPartyHealingModel through TroopClassKeys. Veterans are troops of tier 4 or higher, of any kind.
        public const string TroopBattleXpInfantry = "troop_battle_xp_infantry";
        public const string TroopBattleXpArchers = "troop_battle_xp_archers";
        public const string TroopBattleXpCavalry = "troop_battle_xp_cavalry";
        public const string TroopBattleXpHorseArchers = "troop_battle_xp_horse_archers";
        public const string TroopBattleXpVeterans = "troop_battle_xp_veterans";
        public const string BattleDeathsInfantry = "battle_deaths_infantry";
        public const string BattleDeathsArchers = "battle_deaths_archers";
        public const string BattleDeathsCavalry = "battle_deaths_cavalry";
        public const string BattleDeathsHorseArchers = "battle_deaths_horse_archers";
        public const string BattleDeathsVeterans = "battle_deaths_veterans";

        // Batch 3: band troops never upgrade, so experience does nothing for them. These combat stats replace
        // troop_battle_xp in LOA's content: the damage the player's troops deal and take, in field battles
        // (LoaAgentDamageModel) and in simulated ones (LoaCombatSimulationModel). Percent. The plain key is every
        // troop; the others add for one kind and, from tier 4, veterans. Heroes are not troops and get none of it.
        public const string TroopDamage = "troop_damage";
        public const string TroopDamageInfantry = "troop_damage_infantry";
        public const string TroopDamageArchers = "troop_damage_archers";
        public const string TroopDamageCavalry = "troop_damage_cavalry";
        public const string TroopDamageHorseArchers = "troop_damage_horse_archers";
        public const string BanditDamage = "bandit_damage";
        public const string BanditDamageTaken = "bandit_damage_taken";

        public const string TroopDamageVeterans = "troop_damage_veterans";
        public const string TroopDamageTaken = "troop_damage_taken";
        public const string TroopDamageTakenInfantry = "troop_damage_taken_infantry";
        public const string TroopDamageTakenArchers = "troop_damage_taken_archers";
        public const string TroopDamageTakenCavalry = "troop_damage_taken_cavalry";
        public const string TroopDamageTakenHorseArchers = "troop_damage_taken_horse_archers";
        public const string TroopDamageTakenVeterans = "troop_damage_taken_veterans";

        // Combat officers: the heroes in the player's party, the player included. Hit points are flat and count on
        // the map and in battle (LoaCharacterStatsModel). The skill stats are percent of the hero's skill, in battle
        // only (PartyHeroSkillPatch on the game's effective-skill call), and change the weapon handling and damage
        // the game works out from that skill.
        public const string PartyHeroHitPoints = "party_hero_hit_points";
        public const string PartyHeroSkillOneHanded = "party_hero_skill_one_handed";
        public const string PartyHeroSkillTwoHanded = "party_hero_skill_two_handed";
        public const string PartyHeroSkillPolearm = "party_hero_skill_polearm";
        public const string PartyHeroSkillBow = "party_hero_skill_bow";
        public const string PartyHeroSkillCrossbow = "party_hero_skill_crossbow";
        public const string PartyHeroSkillThrowing = "party_hero_skill_throwing";
        public const string PartyHeroSkillRiding = "party_hero_skill_riding";
        public const string PartyHeroSkillAthletics = "party_hero_skill_athletics";

        // Combat officers: troop hit points in field battles (LoaAgentStatModel). Flat. The plain key is every troop
        // of the player's party; the others add for one kind and, from tier 4, veterans. Heroes get none of it.
        /// <summary>Extra hit points for the men of a sworn band (BandBond), flat. Read with the troop hit points stats.</summary>
        public const string SwornBandHitPoints = "sworn_band_hit_points";

        public const string TroopHitPoints = "troop_hit_points";
        public const string TroopHitPointsInfantry = "troop_hit_points_infantry";
        public const string TroopHitPointsArchers = "troop_hit_points_archers";
        public const string TroopHitPointsCavalry = "troop_hit_points_cavalry";
        public const string TroopHitPointsHorseArchers = "troop_hit_points_horse_archers";
        public const string TroopHitPointsVeterans = "troop_hit_points_veterans";

        // Combat officers: melee damage by the weapon's skill, for everyone in the player's party, heroes and troops,
        // in field battles (LoaAgentDamageModel). Percent. Swing is a cut or bash; thrust is a stab.
        public const string SwingDamageOneHanded = "swing_damage_one_handed";
        public const string SwingDamageTwoHanded = "swing_damage_two_handed";
        public const string SwingDamagePolearm = "swing_damage_polearm";
        public const string ThrustDamagePolearm = "thrust_damage_polearm";

        /// <summary>The speed of the horses the player's party rides in battle, heroes and troops. Percent; read by LoaAgentStatModel.</summary>
        public const string CavalryMountSpeed = "cavalry_mount_speed";

        /// <summary>The party-hero skill stat for a game skill id ("OneHanded"), or null for a skill with none.</summary>
        public static string? PartyHeroSkillOf(string skillId) => skillId switch
        {
            "OneHanded" => PartyHeroSkillOneHanded,
            "TwoHanded" => PartyHeroSkillTwoHanded,
            "Polearm" => PartyHeroSkillPolearm,
            "Bow" => PartyHeroSkillBow,
            "Crossbow" => PartyHeroSkillCrossbow,
            "Throwing" => PartyHeroSkillThrowing,
            "Riding" => PartyHeroSkillRiding,
            "Athletics" => PartyHeroSkillAthletics,
            _ => null,
        };

        /// <summary>The melee damage stat for a weapon's skill id and strike, or null when none applies.</summary>
        internal static string? WeaponDamageOf(string? skillId) => skillId switch
        {
            "OneHanded" => OneHandedDamage,
            "TwoHanded" => TwoHandedDamage,
            "Polearm" => PolearmDamage,
            "Bow" => BowDamage,
            "Crossbow" => CrossbowDamage,
            "Throwing" => ThrowingDamage,
            _ => null,
        };

        internal static string? WeaponSpeedOf(string? skillId) => skillId switch
        {
            "OneHanded" => OneHandedSpeed,
            "TwoHanded" => TwoHandedSpeed,
            "Polearm" => PolearmSpeed,
            "Bow" => BowSpeed,
            "Crossbow" => CrossbowSpeed,
            "Throwing" => ThrowingSpeed,
            _ => null,
        };

        internal static string? WeaponAccuracyOf(string? skillId) => skillId switch
        {
            "Bow" => BowAccuracy,
            "Crossbow" => CrossbowAccuracy,
            "Throwing" => ThrowingAccuracy,
            _ => null,
        };

        public static string? MeleeDamageOf(string skillId, bool swing) => (skillId, swing) switch
        {
            ("OneHanded", true) => SwingDamageOneHanded,
            ("TwoHanded", true) => SwingDamageTwoHanded,
            ("Polearm", true) => SwingDamagePolearm,
            ("Polearm", false) => ThrustDamagePolearm,
            _ => null,
        };

        /// <summary>The tier from which a troop counts as a veteran for the *_veterans stats.</summary>
        public const int VeteranTier = 4;

        /// <summary>
        /// The troop-class stats that apply to one troop, for one family: the stat for its kind (infantry, archers,
        /// cavalry or horse archers) and, at tier 4 or higher, the veterans stat. <paramref name="xp"/> picks
        /// troop_battle_xp_* when true and battle_deaths_* when false.
        /// </summary>
        public static IEnumerable<string> TroopClassKeys(bool xp, bool mounted, bool ranged, int tier) =>
            TroopClassKeys(xp ? TroopStat.BattleXp : TroopStat.BattleDeaths, mounted, ranged, tier);

        /// <summary>The troop-class stats of one family that apply to one troop: its kind's stat, then veterans from tier 4.</summary>
        public static IEnumerable<string> TroopClassKeys(TroopStat family, bool mounted, bool ranged, int tier)
        {
            var keys = KeysOf(family);
            yield return keys[TroopClassIndex(mounted, ranged)];
            if (tier >= VeteranTier)
            {
                yield return keys[4];
            }
        }

        internal static int TroopClassIndex(bool mounted, bool ranged) => mounted ? (ranged ? 3 : 2) : (ranged ? 1 : 0);

        // Infantry, archers, cavalry, horse archers, veterans.
        private static string[] KeysOf(TroopStat family) => family switch
        {
            TroopStat.BattleXp => new[] { TroopBattleXpInfantry, TroopBattleXpArchers, TroopBattleXpCavalry, TroopBattleXpHorseArchers, TroopBattleXpVeterans },
            TroopStat.BattleDeaths => new[] { BattleDeathsInfantry, BattleDeathsArchers, BattleDeathsCavalry, BattleDeathsHorseArchers, BattleDeathsVeterans },
            TroopStat.Damage => new[] { TroopDamageInfantry, TroopDamageArchers, TroopDamageCavalry, TroopDamageHorseArchers, TroopDamageVeterans },
            TroopStat.HitPoints => new[] { TroopHitPointsInfantry, TroopHitPointsArchers, TroopHitPointsCavalry, TroopHitPointsHorseArchers, TroopHitPointsVeterans },
            _ => new[] { TroopDamageTakenInfantry, TroopDamageTakenArchers, TroopDamageTakenCavalry, TroopDamageTakenHorseArchers, TroopDamageTakenVeterans },
        };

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

    /// <summary>The families of troop-class stats.</summary>
    public enum TroopStat
    {
        BattleXp,
        BattleDeaths,
        Damage,
        DamageTaken,
        HitPoints,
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
            new StatDefinition(StatKeys.BandMaxTier, null),
            new StatDefinition(StatKeys.BandGrowCost, null),
            new StatDefinition(StatKeys.BandRecruitCost, null),
            new StatDefinition(StatKeys.BandRefillCost, null),
            new StatDefinition(StatKeys.ProvisionsUse, null),
            new StatDefinition(StatKeys.ProvisionsCapacity, null),
            new StatDefinition(StatKeys.ProvisionsTerrainCost, null),
            new StatDefinition(StatKeys.PartyHealing, null),
            new StatDefinition(StatKeys.BattleDeaths, null),
            new StatDefinition(StatKeys.MapSight, null),
            new StatDefinition(StatKeys.SeaSpeed, null),
            new StatDefinition(StatKeys.NavalTroopDamage, null),
            new StatDefinition(StatKeys.NavalTroopDamageTaken, null),
            new StatDefinition(StatKeys.ShipDamageTaken, null),
            new StatDefinition(StatKeys.BattleGold, null),
            new StatDefinition(StatKeys.BattleLoot, null),
            new StatDefinition(StatKeys.ContractGold, null),
            new StatDefinition(StatKeys.PrestigeGain, null),
            new StatDefinition(StatKeys.ProvisionsPrice, null),
            new StatDefinition(StatKeys.PartyMorale, null),
            new StatDefinition(StatKeys.RansomValue, null),
            new StatDefinition(StatKeys.TroopBattleXp, null),
            new StatDefinition(StatKeys.TroopBattleXpInfantry, null),
            new StatDefinition(StatKeys.TroopBattleXpArchers, null),
            new StatDefinition(StatKeys.TroopBattleXpCavalry, null),
            new StatDefinition(StatKeys.TroopBattleXpHorseArchers, null),
            new StatDefinition(StatKeys.TroopBattleXpVeterans, null),
            new StatDefinition(StatKeys.BattleDeathsInfantry, null),
            new StatDefinition(StatKeys.BattleDeathsArchers, null),
            new StatDefinition(StatKeys.BattleDeathsCavalry, null),
            new StatDefinition(StatKeys.BattleDeathsHorseArchers, null),
            new StatDefinition(StatKeys.BattleDeathsVeterans, null),
            new StatDefinition(StatKeys.TroopDamage, null),
            new StatDefinition(StatKeys.TroopDamageInfantry, null),
            new StatDefinition(StatKeys.TroopDamageArchers, null),
            new StatDefinition(StatKeys.TroopDamageCavalry, null),
            new StatDefinition(StatKeys.TroopDamageHorseArchers, null),
            new StatDefinition(StatKeys.TroopDamageVeterans, null),
            new StatDefinition(StatKeys.BanditDamage, null),
            new StatDefinition(StatKeys.BanditDamageTaken, null),
            new StatDefinition(StatKeys.TroopDamageTaken, null),
            new StatDefinition(StatKeys.TroopDamageTakenInfantry, null),
            new StatDefinition(StatKeys.TroopDamageTakenArchers, null),
            new StatDefinition(StatKeys.TroopDamageTakenCavalry, null),
            new StatDefinition(StatKeys.TroopDamageTakenHorseArchers, null),
            new StatDefinition(StatKeys.TroopDamageTakenVeterans, null),
            new StatDefinition(StatKeys.ContractPrestige, null),
            new StatDefinition(StatKeys.CriminalContractGold, null),
            new StatDefinition(StatKeys.CriminalContractPrestige, null),
            new StatDefinition(StatKeys.LawfulContractPrestige, null),
            new StatDefinition(StatKeys.RogueryCheck, null),
            new StatDefinition(StatKeys.OneHandedDamage, 0.50f),
            new StatDefinition(StatKeys.OneHandedSpeed, 0.30f),
            new StatDefinition(StatKeys.TwoHandedDamage, 0.50f),
            new StatDefinition(StatKeys.TwoHandedSpeed, 0.30f),
            new StatDefinition(StatKeys.PolearmDamage, 0.50f),
            new StatDefinition(StatKeys.PolearmSpeed, 0.30f),
            new StatDefinition(StatKeys.BowDamage, 0.50f),
            new StatDefinition(StatKeys.BowSpeed, 0.30f),
            new StatDefinition(StatKeys.CrossbowDamage, 0.50f),
            new StatDefinition(StatKeys.CrossbowSpeed, 0.30f),
            new StatDefinition(StatKeys.ThrowingDamage, 0.50f),
            new StatDefinition(StatKeys.ThrowingSpeed, 0.30f),
            new StatDefinition(StatKeys.BowAccuracy, 0.30f),
            new StatDefinition(StatKeys.CrossbowAccuracy, 0.30f),
            new StatDefinition(StatKeys.ThrowingAccuracy, 0.30f),
            new StatDefinition(StatKeys.PersonalFootSpeed, 0.25f),
            new StatDefinition(StatKeys.PersonalMountSpeed, 0.25f),
            new StatDefinition(StatKeys.PersonalMountManeuver, 0.30f),
            new StatDefinition(StatKeys.PersonalMissileSpeed, 0.30f),
            new StatDefinition(StatKeys.PersonalHandling, 0.50f),
            new StatDefinition(StatKeys.PersonalWeaponWeight, 0.50f),
            new StatDefinition(StatKeys.PersonalAmmunition, null),
            new StatDefinition(StatKeys.PersonalShieldHitPoints, 0.50f),
            new StatDefinition(StatKeys.PersonalMountCharge, 0.50f),
            new StatDefinition(StatKeys.PersonalMountHitPoints, 0.50f),
            new StatDefinition(StatKeys.PersonalKnockBackResistance, 0.50f),
            new StatDefinition(StatKeys.PersonalKnockDownResistance, 0.50f),
            new StatDefinition(StatKeys.PersonalDismountResistance, 0.50f),
            new StatDefinition(StatKeys.PersonalSneakDamage, 0.50f),
            new StatDefinition(StatKeys.SwordDamage, null),
            new StatDefinition(StatKeys.PersonalRangedDamage, null),
            new StatDefinition(StatKeys.PoetryCheck, null),
            new StatDefinition(StatKeys.PoetryRelation, null),
            new StatDefinition(StatKeys.ProtectionCompanionDamage, null),
            new StatDefinition(StatKeys.CivilEngineeringCheck, null),
            new StatDefinition(StatKeys.HuntingCheck, null),
            new StatDefinition(StatKeys.HuntChance, null),
            new StatDefinition(StatKeys.CampBuildTime, null),
            new StatDefinition(StatKeys.RecruitDamageTaken, null),
            new StatDefinition(StatKeys.RecruitWages, null),
            new StatDefinition(StatKeys.AttackFatalities, null),
            new StatDefinition(StatKeys.DefenceFatalities, null),
            new StatDefinition(StatKeys.CulturalDefenceDamage, null),
            new StatDefinition(StatKeys.RoughMixedDamage, null),
            new StatDefinition(StatKeys.FordSpeed, null),
            new StatDefinition(StatKeys.FordDamage, null),
            new StatDefinition(StatKeys.TerrainPlainsDamage, null),
            new StatDefinition(StatKeys.TerrainPlainsTaken, null),
            new StatDefinition(StatKeys.TerrainForestDamage, null),
            new StatDefinition(StatKeys.TerrainForestTaken, null),
            new StatDefinition(StatKeys.TerrainHillsDamage, null),
            new StatDefinition(StatKeys.TerrainHillsTaken, null),
            new StatDefinition(StatKeys.TerrainSnowDamage, null),
            new StatDefinition(StatKeys.TerrainSnowTaken, null),
            new StatDefinition(StatKeys.TerrainDesertDamage, null),
            new StatDefinition(StatKeys.TerrainDesertTaken, null),
            new StatDefinition(StatKeys.TerrainSteppeDamage, null),
            new StatDefinition(StatKeys.TerrainSteppeTaken, null),
            new StatDefinition(StatKeys.TerrainSwampDamage, null),
            new StatDefinition(StatKeys.TerrainSwampTaken, null),
            new StatDefinition(StatKeys.TerrainRiverDamage, null),
            new StatDefinition(StatKeys.TerrainRiverTaken, null),
            new StatDefinition(StatKeys.SiegeProgress, null),
            new StatDefinition(StatKeys.RaidProgress, null),
            new StatDefinition(StatKeys.RaidLoot, null),
            new StatDefinition(StatKeys.OrganizedMarchSpeed, null),
            new StatDefinition(StatKeys.RetreatLosses, null),
            new StatDefinition(StatKeys.HuntingProvisions, null),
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
            new StatDefinition(StatKeys.HeroSkillCharm, null),
            new StatDefinition(StatKeys.PersuasionChance, null),
            new StatDefinition(StatKeys.PersuasionCriticalFailure, null),
            new StatDefinition(StatKeys.CompanionLimit, null),
            new StatDefinition(StatKeys.CompanionHitPoints, null),
            new StatDefinition(StatKeys.CompanionSkillXp, null),
            new StatDefinition(StatKeys.CompanionDamage, null),
            new StatDefinition(StatKeys.SecretReveal, null),
            new StatDefinition(StatKeys.PartyHeroHitPoints, null),
            new StatDefinition(StatKeys.PartyHeroSkillOneHanded, 0.50f),
            new StatDefinition(StatKeys.PartyHeroSkillTwoHanded, 0.50f),
            new StatDefinition(StatKeys.PartyHeroSkillPolearm, 0.50f),
            new StatDefinition(StatKeys.PartyHeroSkillBow, 0.50f),
            new StatDefinition(StatKeys.PartyHeroSkillCrossbow, 0.50f),
            new StatDefinition(StatKeys.PartyHeroSkillThrowing, 0.50f),
            new StatDefinition(StatKeys.PartyHeroSkillRiding, 0.50f),
            new StatDefinition(StatKeys.PartyHeroSkillAthletics, 0.50f),
            new StatDefinition(StatKeys.SwornBandHitPoints, null),
            new StatDefinition(StatKeys.TroopHitPoints, null),
            new StatDefinition(StatKeys.TroopHitPointsInfantry, null),
            new StatDefinition(StatKeys.TroopHitPointsArchers, null),
            new StatDefinition(StatKeys.TroopHitPointsCavalry, null),
            new StatDefinition(StatKeys.TroopHitPointsHorseArchers, null),
            new StatDefinition(StatKeys.TroopHitPointsVeterans, null),
            new StatDefinition(StatKeys.SwingDamageOneHanded, 0.50f),
            new StatDefinition(StatKeys.SwingDamageTwoHanded, 0.50f),
            new StatDefinition(StatKeys.SwingDamagePolearm, 0.50f),
            new StatDefinition(StatKeys.ThrustDamagePolearm, 0.50f),
            new StatDefinition(StatKeys.CavalryMountSpeed, 0.25f),
            new StatDefinition(StatKeys.ArtifactHeadArmour, null),
            new StatDefinition(StatKeys.ArtifactBodyArmour, null),
            new StatDefinition(StatKeys.ArtifactArmArmour, null),
            new StatDefinition(StatKeys.ArtifactLegArmour, null),
        }.Concat(ArtifactWeapons.Definitions()).Concat(TroopWeaponStats.Definitions()).ToArray();
    }
}
