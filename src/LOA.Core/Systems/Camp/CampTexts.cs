using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using TaleWorlds.Localization;

namespace LOA.Systems.Camp
{
    /// <summary>Player-facing camp text. Every string has a loa_ text id.</summary>
    internal static class CampTexts
    {
        /// <summary>A purpose's &lt;OpensBands&gt; line on its card: which bands it opens to camp recruitment.</summary>
        public static TextObject OpensBands(PurposeBands bands)
        {
            var group = bands.Group switch
            {
                "mercenary" => new TextObject("{=loa_band_group_mercenary}mercenary bands"),
                "caravan" => new TextObject("{=loa_band_group_caravan}caravan guard bands of every people"),
                "sea" => new TextObject("{=loa_band_group_sea}sea crews and pirates (War Sails)"),
                "forest" => new TextObject("{=loa_band_group_forest}forest bandit bands"),
                "regional_bandits" => new TextObject("{=loa_band_group_regional_bandits}bandit gangs"),
                "noble" => new TextObject("{=loa_band_group_noble}noble bands"),
                "militia" => new TextObject("{=loa_band_group_militia}militia bands of every people"),
                _ => new TextObject("{=loa_band_group_other}{GROUP} bands").SetTextVariable("GROUP", bands.Group),
            };
            return (bands.OwnCulture
                    ? new TextObject("{=loa_camp_purpose_opens_bands_own}Opens your own people's {GROUP} to recruitment, up to your highest troop tier.")
                    : new TextObject("{=loa_camp_purpose_opens_bands}Opens {GROUP} to recruitment, up to your highest troop tier."))
                .SetTextVariable("GROUP", group);
        }

        private static readonly Dictionary<string, string> StatNames = new Dictionary<string, string>
        {
            [ArtifactWeapons.Stat("sword", "damage")] = "{=loa_stat_artifact_sword_damage}Sword damage",
            [ArtifactWeapons.Stat("sword", "speed")] = "{=loa_stat_artifact_sword_speed}Sword speed",
            [ArtifactWeapons.Stat("sword", "accuracy")] = "{=loa_stat_artifact_sword_accuracy}Sword accuracy",
            [ArtifactWeapons.Stat("sword", "skill")] = "{=loa_stat_artifact_sword_skill}One Handed and Two Handed skill with swords",
            [ArtifactWeapons.Stat("dagger", "damage")] = "{=loa_stat_artifact_dagger_damage}Dagger damage",
            [ArtifactWeapons.Stat("dagger", "speed")] = "{=loa_stat_artifact_dagger_speed}Dagger speed",
            [ArtifactWeapons.Stat("dagger", "accuracy")] = "{=loa_stat_artifact_dagger_accuracy}Dagger accuracy",
            [ArtifactWeapons.Stat("dagger", "skill")] = "{=loa_stat_artifact_dagger_skill}One Handed skill with daggers",
            [ArtifactWeapons.Stat("axe", "damage")] = "{=loa_stat_artifact_axe_damage}Axe damage",
            [ArtifactWeapons.Stat("axe", "speed")] = "{=loa_stat_artifact_axe_speed}Axe speed",
            [ArtifactWeapons.Stat("axe", "accuracy")] = "{=loa_stat_artifact_axe_accuracy}Axe accuracy",
            [ArtifactWeapons.Stat("axe", "skill")] = "{=loa_stat_artifact_axe_skill}One Handed and Two Handed skill with axes",
            [ArtifactWeapons.Stat("mace", "damage")] = "{=loa_stat_artifact_mace_damage}Mace damage",
            [ArtifactWeapons.Stat("mace", "speed")] = "{=loa_stat_artifact_mace_speed}Mace speed",
            [ArtifactWeapons.Stat("mace", "accuracy")] = "{=loa_stat_artifact_mace_accuracy}Mace accuracy",
            [ArtifactWeapons.Stat("mace", "skill")] = "{=loa_stat_artifact_mace_skill}One Handed and Two Handed skill with maces",
            [ArtifactWeapons.Stat("polearm", "damage")] = "{=loa_stat_artifact_polearm_damage}Spear damage",
            [ArtifactWeapons.Stat("polearm", "speed")] = "{=loa_stat_artifact_polearm_speed}Spear speed",
            [ArtifactWeapons.Stat("polearm", "accuracy")] = "{=loa_stat_artifact_polearm_accuracy}Spear accuracy",
            [ArtifactWeapons.Stat("polearm", "skill")] = "{=loa_stat_artifact_polearm_skill}Polearm skill",
            [ArtifactWeapons.Stat("bow", "damage")] = "{=loa_stat_artifact_bow_damage}Bow damage",
            [ArtifactWeapons.Stat("bow", "speed")] = "{=loa_stat_artifact_bow_speed}Bow speed",
            [ArtifactWeapons.Stat("bow", "accuracy")] = "{=loa_stat_artifact_bow_accuracy}Bow accuracy",
            [ArtifactWeapons.Stat("bow", "skill")] = "{=loa_stat_artifact_bow_skill}Bow skill",
            [ArtifactWeapons.Stat("crossbow", "damage")] = "{=loa_stat_artifact_crossbow_damage}Crossbow damage",
            [ArtifactWeapons.Stat("crossbow", "speed")] = "{=loa_stat_artifact_crossbow_speed}Crossbow reload speed",
            [ArtifactWeapons.Stat("crossbow", "accuracy")] = "{=loa_stat_artifact_crossbow_accuracy}Crossbow accuracy",
            [ArtifactWeapons.Stat("crossbow", "skill")] = "{=loa_stat_artifact_crossbow_skill}Crossbow skill",
            [ArtifactWeapons.Stat("sling", "damage")] = "{=loa_stat_artifact_sling_damage}Sling damage",
            [ArtifactWeapons.Stat("sling", "speed")] = "{=loa_stat_artifact_sling_speed}Sling speed",
            [ArtifactWeapons.Stat("sling", "accuracy")] = "{=loa_stat_artifact_sling_accuracy}Sling accuracy",
            [ArtifactWeapons.Stat("sling", "skill")] = "{=loa_stat_artifact_sling_skill}Throwing skill with slings",
            [ArtifactWeapons.Stat("javelin", "damage")] = "{=loa_stat_artifact_javelin_damage}Javelin damage",
            [ArtifactWeapons.Stat("javelin", "speed")] = "{=loa_stat_artifact_javelin_speed}Javelin speed",
            [ArtifactWeapons.Stat("javelin", "accuracy")] = "{=loa_stat_artifact_javelin_accuracy}Javelin accuracy",
            [ArtifactWeapons.Stat("javelin", "skill")] = "{=loa_stat_artifact_javelin_skill}Throwing skill with javelins",
            [ArtifactWeapons.Stat("throwing_axe", "damage")] = "{=loa_stat_artifact_throwing_axe_damage}Throwing axe damage",
            [ArtifactWeapons.Stat("throwing_axe", "speed")] = "{=loa_stat_artifact_throwing_axe_speed}Throwing axe speed",
            [ArtifactWeapons.Stat("throwing_axe", "accuracy")] = "{=loa_stat_artifact_throwing_axe_accuracy}Throwing axe accuracy",
            [ArtifactWeapons.Stat("throwing_axe", "skill")] = "{=loa_stat_artifact_throwing_axe_skill}Throwing skill with axes",
            [ArtifactWeapons.Stat("throwing_knife", "damage")] = "{=loa_stat_artifact_throwing_knife_damage}Throwing knife damage",
            [ArtifactWeapons.Stat("throwing_knife", "speed")] = "{=loa_stat_artifact_throwing_knife_speed}Throwing knife speed",
            [ArtifactWeapons.Stat("throwing_knife", "accuracy")] = "{=loa_stat_artifact_throwing_knife_accuracy}Throwing knife accuracy",
            [ArtifactWeapons.Stat("throwing_knife", "skill")] = "{=loa_stat_artifact_throwing_knife_skill}Throwing skill with knives",
            [StatKeys.ArtifactHeadArmour] = "{=loa_stat_artifact_head_armour}Head armour",
            [StatKeys.ArtifactBodyArmour] = "{=loa_stat_artifact_body_armour}Body armour",
            [StatKeys.ArtifactArmArmour] = "{=loa_stat_artifact_arm_armour}Arm armour",
            [StatKeys.ArtifactLegArmour] = "{=loa_stat_artifact_leg_armour}Leg armour",
            [StatKeys.PartySpeed] = "{=loa_stat_party_speed}Map speed",
            [StatKeys.RosterCapacity] = "{=loa_stat_roster_capacity}Bands in your company",
            [StatKeys.BandUnitCap] = "{=loa_stat_band_unit_cap}Band unit cap",
            [StatKeys.BandMaxTier] = "{=loa_stat_band_max_tier}Higher troop tiers",
            [StatKeys.BandGrowCost] = "{=loa_stat_band_grow_cost}Band growth fees",
            [StatKeys.BandRecruitCost] = "{=loa_stat_band_recruit_cost}Band recruit prices",
            [StatKeys.BandRefillCost] = "{=loa_stat_band_refill_cost}Band refill prices",
            [StatKeys.ProvisionsUse] = "{=loa_stat_provisions_use}Provisions used on the march",
            [StatKeys.ProvisionsCapacity] = "{=loa_stat_provisions_capacity}Provisions carried",
            [StatKeys.ProvisionsTerrainCost] = "{=loa_stat_provisions_terrain_cost}Extra cost of hard ground",
            [StatKeys.PartyHealing] = "{=loa_stat_party_healing}Daily healing",
            [StatKeys.BattleDeaths] = "{=loa_stat_battle_deaths}Deaths among the struck down",
            [StatKeys.MapSight] = "{=loa_stat_map_sight}Map sight",
            [StatKeys.SeaSpeed] = "{=loa_stat_sea_speed}Speed at sea",
            [StatKeys.NavalTroopDamage] = "{=loa_stat_naval_troop_damage}Troop damage in naval battles",
            [StatKeys.NavalTroopDamageTaken] = "{=loa_stat_naval_troop_damage_taken}Damage taken by troops in naval battles",
            [StatKeys.ShipDamageTaken] = "{=loa_stat_ship_damage_taken}Damage taken by your ships",
            [StatKeys.BattleGold] = "{=loa_stat_battle_gold}Share of plundered gold",
            [StatKeys.BattleLoot] = "{=loa_stat_battle_loot}Value of battle loot",
            [StatKeys.ContractGold] = "{=loa_stat_contract_gold}Contract pay",
            [StatKeys.PrestigeGain] = "{=loa_stat_prestige_gain}Prestige gained",
            [StatKeys.CampSlots] = "{=loa_stat_camp_slots}Building slots",
            [StatKeys.ProvisionsPrice] = "{=loa_stat_provisions_price}Provisions prices",
            [StatKeys.PartyMorale] = "{=loa_stat_party_morale}Party morale",
            [StatKeys.RansomValue] = "{=loa_stat_ransom_value}Prisoner ransoms",
            [StatKeys.TroopBattleXp] = "{=loa_stat_troop_battle_xp}Troop battle experience",
            [StatKeys.TroopBattleXpInfantry] = "{=loa_stat_troop_battle_xp_infantry}Infantry battle experience",
            [StatKeys.TroopBattleXpArchers] = "{=loa_stat_troop_battle_xp_archers}Archer battle experience",
            [StatKeys.TroopBattleXpCavalry] = "{=loa_stat_troop_battle_xp_cavalry}Cavalry battle experience",
            [StatKeys.TroopBattleXpHorseArchers] = "{=loa_stat_troop_battle_xp_horse_archers}Horse archer battle experience",
            [StatKeys.TroopBattleXpVeterans] = "{=loa_stat_troop_battle_xp_veterans}Veteran (tier 4+) battle experience",
            [StatKeys.BattleDeathsInfantry] = "{=loa_stat_battle_deaths_infantry}Deaths among struck-down infantry",
            [StatKeys.BattleDeathsArchers] = "{=loa_stat_battle_deaths_archers}Deaths among struck-down archers",
            [StatKeys.BattleDeathsCavalry] = "{=loa_stat_battle_deaths_cavalry}Deaths among struck-down cavalry",
            [StatKeys.BattleDeathsHorseArchers] = "{=loa_stat_battle_deaths_horse_archers}Deaths among struck-down horse archers",
            [StatKeys.BattleDeathsVeterans] = "{=loa_stat_battle_deaths_veterans}Deaths among struck-down veterans (tier 4+)",
            [StatKeys.TroopDamage] = "{=loa_stat_troop_damage}Troop damage",
            [StatKeys.TroopDamageInfantry] = "{=loa_stat_troop_damage_infantry}Infantry damage",
            [StatKeys.TroopDamageArchers] = "{=loa_stat_troop_damage_archers}Archer damage",
            [StatKeys.TroopDamageCavalry] = "{=loa_stat_troop_damage_cavalry}Cavalry damage",
            [StatKeys.TroopDamageHorseArchers] = "{=loa_stat_troop_damage_horse_archers}Horse archer damage",
            [StatKeys.BanditDamage] = "{=loa_stat_bandit_damage}Bandit damage",
            [StatKeys.BanditDamageTaken] = "{=loa_stat_bandit_damage_taken}Damage bandits take",
            [StatKeys.TroopDamageVeterans] = "{=loa_stat_troop_damage_veterans}Veteran (tier 4+) damage",
            [StatKeys.TroopDamageTaken] = "{=loa_stat_troop_damage_taken}Damage troops take",
            [StatKeys.TroopDamageTakenInfantry] = "{=loa_stat_troop_damage_taken_infantry}Damage infantry take",
            [StatKeys.TroopDamageTakenArchers] = "{=loa_stat_troop_damage_taken_archers}Damage archers take",
            [StatKeys.TroopDamageTakenCavalry] = "{=loa_stat_troop_damage_taken_cavalry}Damage cavalry take",
            [StatKeys.TroopDamageTakenHorseArchers] = "{=loa_stat_troop_damage_taken_horse_archers}Damage horse archers take",
            [StatKeys.TroopDamageTakenVeterans] = "{=loa_stat_troop_damage_taken_veterans}Damage veterans (tier 4+) take",
            [StatKeys.ContractPrestige] = "{=loa_stat_contract_prestige}Contract Prestige",
            [StatKeys.CriminalContractGold] = "{=loa_stat_criminal_contract_gold}Criminal contract pay",
            [StatKeys.CriminalContractPrestige] = "{=loa_stat_criminal_contract_prestige}Prestige from criminal contracts",
            [StatKeys.LawfulContractPrestige] = "{=loa_stat_lawful_contract_prestige}Prestige from lawful contracts",
            [StatKeys.RogueryCheck] = "{=loa_stat_roguery_check}Roguery check chance",
            [StatKeys.SwordDamage] = "{=loa_stat_sword_damage}Personal sword damage",
            [StatKeys.PersonalRangedDamage] = "{=loa_stat_personal_ranged_damage}Personal ranged damage",
            [StatKeys.PoetryCheck] = "{=loa_stat_poetry_check}Charm chance in poetry and reconciliation",
            [StatKeys.PoetryRelation] = "{=loa_stat_poetry_relation}Extra relation from poetry and reconciliation",
            [StatKeys.ProtectionCompanionDamage] = "{=loa_stat_protection_companion_damage}Companion damage in protection-contract battles",
            [StatKeys.CivilEngineeringCheck] = "{=loa_stat_civil_engineering_check}Civil Engineering check chance",
            [StatKeys.HuntingCheck] = "{=loa_stat_hunting_check}Hunting check chance",
            [StatKeys.HuntChance] = "{=loa_stat_hunt_chance}Hunt success chance",
            [StatKeys.CampBuildTime] = "{=loa_stat_camp_build_time}Camp construction time",
            [StatKeys.RecruitDamageTaken] = "{=loa_stat_recruit_damage_taken}Damage taken by tier 1–2 troops",
            [StatKeys.RecruitWages] = "{=loa_stat_recruit_wages}Tier 1–2 troop wages",
            [StatKeys.AttackFatalities] = "{=loa_stat_attack_fatalities}Enemy fatal casualties when attacking",
            [StatKeys.DefenceFatalities] = "{=loa_stat_defence_fatalities}Friendly fatal casualties when defending",
            [StatKeys.CulturalDefenceDamage] = "{=loa_stat_cultural_defence_damage}Sworn-culture troop damage when defending your homeland",
            [StatKeys.RoughMixedDamage] = "{=loa_stat_rough_mixed_damage}Mixed-army damage when attacking rough ground",
            [StatKeys.FordSpeed] = "{=loa_stat_ford_speed}Map speed on fords",
            [StatKeys.FordDamage] = "{=loa_stat_ford_damage}Troop damage at fords",
            [StatKeys.TerrainPlainsDamage] = "{=loa_stat_terrain_plains}Damage dealt in field battles (open ground)",
            [StatKeys.TerrainPlainsTaken] = "{=loa_stat_terrain_taken_plains}Damage taken in field battles (open ground)",
            [StatKeys.TerrainForestDamage] = "{=loa_stat_terrain_forest}Damage dealt in field battles (forest)",
            [StatKeys.TerrainForestTaken] = "{=loa_stat_terrain_taken_forest}Damage taken in field battles (forest)",
            [StatKeys.TerrainHillsDamage] = "{=loa_stat_terrain_hills}Damage dealt in field battles (mountain)",
            [StatKeys.TerrainHillsTaken] = "{=loa_stat_terrain_taken_hills}Damage taken in field battles (mountain)",
            [StatKeys.TerrainSnowDamage] = "{=loa_stat_terrain_snow}Damage dealt in field battles (snow)",
            [StatKeys.TerrainSnowTaken] = "{=loa_stat_terrain_taken_snow}Damage taken in field battles (snow)",
            [StatKeys.TerrainDesertDamage] = "{=loa_stat_terrain_desert}Damage dealt in field battles (desert)",
            [StatKeys.TerrainDesertTaken] = "{=loa_stat_terrain_taken_desert}Damage taken in field battles (desert)",
            [StatKeys.TerrainSteppeDamage] = "{=loa_stat_terrain_steppe}Damage dealt in field battles (steppe)",
            [StatKeys.TerrainSteppeTaken] = "{=loa_stat_terrain_taken_steppe}Damage taken in field battles (steppe)",
            [StatKeys.TerrainSwampDamage] = "{=loa_stat_terrain_swamp}Damage dealt in field battles (swamp)",
            [StatKeys.TerrainSwampTaken] = "{=loa_stat_terrain_taken_swamp}Damage taken in field battles (swamp)",
            [StatKeys.TerrainRiverDamage] = "{=loa_stat_terrain_river}Damage dealt in field battles (river crossing)",
            [StatKeys.TerrainRiverTaken] = "{=loa_stat_terrain_taken_river}Damage taken in field battles (river crossing)",
            [StatKeys.SiegeProgress] = "{=loa_stat_siege_progress}Siege engine construction speed",
            [StatKeys.RaidProgress] = "{=loa_stat_raid_progress}Raid progress",
            [StatKeys.RaidLoot] = "{=loa_stat_raid_loot}Raid spoils",
            [StatKeys.OrganizedMarchSpeed] = "{=loa_stat_organized_march_speed}Campaign speed with a formed company",
            [StatKeys.RetreatLosses] = "{=loa_stat_retreat_losses}Troops lost when breaking away",
            [StatKeys.HuntingProvisions] = "{=loa_stat_hunting_provisions}Extra provisions from hunts",
            [StatKeys.ContractGoldBeatParties] = "{=loa_stat_contract_gold_beat_parties}Pay from fighting contracts",
            [StatKeys.ContractGoldDeliver] = "{=loa_stat_contract_gold_deliver}Pay from delivery contracts",
            [StatKeys.ContractGoldEscort] = "{=loa_stat_contract_gold_escort}Pay from escort contracts",
            [StatKeys.ContractGoldMissive] = "{=loa_stat_contract_gold_missive}Pay from missive contracts",
            [StatKeys.ContractPrestigeBeatParties] = "{=loa_stat_contract_prestige_beat_parties}Prestige from fighting contracts",
            [StatKeys.ContractPrestigeDeliver] = "{=loa_stat_contract_prestige_deliver}Prestige from delivery contracts",
            [StatKeys.ContractPrestigeEscort] = "{=loa_stat_contract_prestige_escort}Prestige from escort contracts",
            [StatKeys.ContractPrestigeMissive] = "{=loa_stat_contract_prestige_missive}Prestige from missive contracts",
            [StatKeys.ArtifactWear] = "{=loa_stat_artifact_wear}Artifact wear",
            [StatKeys.ArtifactRepairCost] = "{=loa_stat_artifact_repair_cost}Artifact repair prices",
            [StatKeys.PrestigeDaily] = "{=loa_stat_prestige_daily}Prestige each day",
            [StatKeys.HeroHitPoints] = "{=loa_stat_hero_hit_points}Your hit points",
            [StatKeys.HeroSkillXp] = "{=loa_stat_hero_skill_xp}Your skill experience",
            [StatKeys.HeroSkillCharm] = "{=loa_stat_hero_skill_charm}Your Charm",
            [StatKeys.PersuasionChance] = "{=loa_stat_persuasion_chance}Persuasion chance",
            [StatKeys.PersuasionCriticalFailure] = "{=loa_stat_persuasion_critical_failure}Critical failure chance in persuasion",
            [StatKeys.CompanionLimit] = "{=loa_stat_companion_limit}Companion limit",
            [StatKeys.CompanionHitPoints] = "{=loa_stat_companion_hit_points}Companion hit points",
            [StatKeys.CompanionSkillXp] = "{=loa_stat_companion_skill_xp}Companion skill experience",
            [StatKeys.CompanionDamage] = "{=loa_stat_companion_damage}Companion damage in battle",
            [StatKeys.SecretReveal] = "{=loa_stat_secret_reveal}Daily chance to learn a secret",
            [StatKeys.PartyHeroHitPoints] = "{=loa_stat_party_hero_hit_points}Hit points of heroes in your party",
            [StatKeys.PartyHeroSkillOneHanded] = "{=loa_stat_party_hero_skill_one_handed}Party heroes' one-handed skill in battle",
            [StatKeys.PartyHeroSkillTwoHanded] = "{=loa_stat_party_hero_skill_two_handed}Party heroes' two-handed skill in battle",
            [StatKeys.PartyHeroSkillPolearm] = "{=loa_stat_party_hero_skill_polearm}Party heroes' polearm skill in battle",
            [StatKeys.PartyHeroSkillBow] = "{=loa_stat_party_hero_skill_bow}Party heroes' bow skill in battle",
            [StatKeys.PartyHeroSkillCrossbow] = "{=loa_stat_party_hero_skill_crossbow}Party heroes' crossbow skill in battle",
            [StatKeys.PartyHeroSkillThrowing] = "{=loa_stat_party_hero_skill_throwing}Party heroes' throwing skill in battle",
            [StatKeys.PartyHeroSkillRiding] = "{=loa_stat_party_hero_skill_riding}Party heroes' riding skill in battle",
            [StatKeys.PartyHeroSkillAthletics] = "{=loa_stat_party_hero_skill_athletics}Party heroes' athletics skill in battle",
            [StatKeys.SwornBandHitPoints] = "{=loa_stat_sworn_band_hit_points}Sworn band hit points in battle",
            [StatKeys.TroopHitPoints] = "{=loa_stat_troop_hit_points_battle}Troop hit points in battle",
            [StatKeys.TroopHitPointsInfantry] = "{=loa_stat_troop_hit_points_infantry}Infantry hit points in battle",
            [StatKeys.TroopHitPointsArchers] = "{=loa_stat_troop_hit_points_archers}Archer hit points in battle",
            [StatKeys.TroopHitPointsCavalry] = "{=loa_stat_troop_hit_points_cavalry}Cavalry hit points in battle",
            [StatKeys.TroopHitPointsHorseArchers] = "{=loa_stat_troop_hit_points_horse_archers}Horse archer hit points in battle",
            [StatKeys.TroopHitPointsVeterans] = "{=loa_stat_troop_hit_points_veterans}Veteran (tier 4+) hit points in battle",
            [StatKeys.OneHandedDamage] = "{=loa_stat_personal_one_handed_damage}One-handed damage",
            [StatKeys.OneHandedSpeed] = "{=loa_stat_personal_one_handed_speed}One-handed weapon speed",
            [StatKeys.TwoHandedDamage] = "{=loa_stat_personal_two_handed_damage}Two-handed damage",
            [StatKeys.TwoHandedSpeed] = "{=loa_stat_personal_two_handed_speed}Two-handed weapon speed",
            [StatKeys.PolearmDamage] = "{=loa_stat_personal_polearm_damage}Polearm damage",
            [StatKeys.PolearmSpeed] = "{=loa_stat_personal_polearm_speed}Polearm weapon speed",
            [StatKeys.BowDamage] = "{=loa_stat_personal_bow_damage}Bow damage",
            [StatKeys.BowSpeed] = "{=loa_stat_personal_bow_speed}Bow weapon speed",
            [StatKeys.CrossbowDamage] = "{=loa_stat_personal_crossbow_damage}Crossbow damage",
            [StatKeys.CrossbowSpeed] = "{=loa_stat_personal_crossbow_speed}Crossbow reload speed",
            [StatKeys.ThrowingDamage] = "{=loa_stat_personal_throwing_damage}Throwing damage",
            [StatKeys.ThrowingSpeed] = "{=loa_stat_personal_throwing_speed}Throwing weapon speed",
            [StatKeys.BowAccuracy] = "{=loa_stat_personal_bow_accuracy}Bow accuracy",
            [StatKeys.CrossbowAccuracy] = "{=loa_stat_personal_crossbow_accuracy}Crossbow accuracy",
            [StatKeys.ThrowingAccuracy] = "{=loa_stat_personal_throwing_accuracy}Throwing accuracy",
            [StatKeys.PersonalFootSpeed] = "{=loa_stat_personal_foot_speed}Movement speed on foot",
            [StatKeys.PersonalMountSpeed] = "{=loa_stat_personal_mount_speed}Personal mount speed",
            [StatKeys.PersonalMountManeuver] = "{=loa_stat_personal_mount_maneuver}Personal mount maneuverability",
            [StatKeys.PersonalMissileSpeed] = "{=loa_stat_personal_missile_speed}Missile speed",
            [StatKeys.PersonalHandling] = "{=loa_stat_personal_handling}Weapon handling",
            [StatKeys.PersonalWeaponWeight] = "{=loa_stat_personal_weapon_weight}Weight of carried weapons",
            [StatKeys.PersonalAmmunition] = "{=loa_stat_personal_ammunition}Extra ammunition",
            [StatKeys.PersonalShieldHitPoints] = "{=loa_stat_personal_shield_hit_points}Shield hit points",
            [StatKeys.PersonalMountCharge] = "{=loa_stat_personal_mount_charge}Personal mount charge damage",
            [StatKeys.PersonalMountHitPoints] = "{=loa_stat_personal_mount_hit_points}Personal mount hit points",
            [StatKeys.PersonalKnockBackResistance] = "{=loa_stat_personal_knockback_resistance}Knockback resistance",
            [StatKeys.PersonalKnockDownResistance] = "{=loa_stat_personal_knockdown_resistance}Knockdown resistance",
            [StatKeys.PersonalDismountResistance] = "{=loa_stat_personal_dismount_resistance}Dismount resistance",
            [StatKeys.PersonalSneakDamage] = "{=loa_stat_personal_sneak_damage}Sneak attack damage",
            [StatKeys.SwingDamageOneHanded] = "{=loa_stat_swing_damage_one_handed}Swing damage with one-handed weapons",
            [StatKeys.SwingDamageTwoHanded] = "{=loa_stat_swing_damage_two_handed}Swing damage with two-handed weapons",
            [StatKeys.SwingDamagePolearm] = "{=loa_stat_swing_damage_polearm}Swing damage with polearms",
            [StatKeys.ThrustDamagePolearm] = "{=loa_stat_thrust_damage_polearm}Thrust damage with polearms",
            [StatKeys.CavalryMountSpeed] = "{=loa_stat_cavalry_mount_speed}Speed of your party's horses in battle",
        };

        /// <summary>Why a company name was refused, for the rename box.</summary>
        public static string CompanyNameFailureText(CompanyNameFailure failure)
        {
            switch (failure)
            {
                case CompanyNameFailure.Empty:
                    return new TextObject("{=loa_company_name_empty}Give your company a name.").ToString();
                case CompanyNameFailure.TooLong:
                    return new TextObject("{=loa_company_name_too_long}The name can be at most {MAX} letters long.").SetTextVariable("MAX", CompanyName.MaxLength).ToString();
                case CompanyNameFailure.BadCharacters:
                    return new TextObject("{=loa_company_name_bad_characters}The name can't hold braces or angle brackets.").ToString();
                default:
                    return string.Empty;
            }
        }

        public static string StatNameTemplate(string stat) => StatNames.TryGetValue(stat, out var text) ? text : stat;

        public static string StatName(string stat)
        {
            var template = StatNameTemplate(stat);
            if (template != stat)
            {
                return new TextObject(template).ToString();
            }

            if (!TroopWeaponStats.TryDescribe(stat, out var scoped))
            {
                return stat;
            }

            var group = new TextObject(scoped.Group switch
            {
                "infantry" => "{=loa_stat_company_infantry}Company infantry",
                "archers" => "{=loa_stat_company_archers}Company archers",
                "cavalry" => "{=loa_stat_company_cavalry}Company cavalry",
                "horse_archers" => "{=loa_stat_company_horse_archers}Company horse archers",
                _ => "{=loa_stat_company_veterans}Company veterans",
            });
            return scoped.Family is string family
                ? new TextObject("{=loa_stat_company_weapon_damage}{GROUP}: {DAMAGE}")
                    .SetTextVariable("DAMAGE", StatName(ArtifactWeapons.Stat(family, "damage"))).SetTextVariable("GROUP", group).ToString()
                : new TextObject("{=loa_stat_company_ammunition}{GROUP}: ammunition").SetTextVariable("GROUP", group).ToString();
        }

        public static string NameOf(CampUpgradeTemplate upgrade) => upgrade.Name == null ? upgrade.Id : new TextObject(upgrade.Name).ToString();

        public static string NameOf(CampPurposeTemplate purpose) => purpose.Name == null ? purpose.Id : new TextObject(purpose.Name).ToString();

        public static string NameOfUpgrade(string id, CampService camp)
        {
            var upgrade = camp.FindUpgrade(id);
            return upgrade == null ? id : NameOf(upgrade);
        }

        public static string NameOf(CampAttachmentTemplate attachment) => attachment.Name == null ? attachment.Id : new TextObject(attachment.Name).ToString();

        public static string NameOf(CampOfficerTemplate post) => post.Name == null ? post.Id : new TextObject(post.Name).ToString();

        public static string NameOfAttachment(string id, CampService camp)
        {
            var attachment = camp.FindAttachment(id);
            return attachment == null ? id : NameOf(attachment);
        }

        /// <summary>What a build makes: the attachment's name, or the upgrade's.</summary>
        public static string NameOfBuild(CampBuild build, CampService camp) =>
            build.IsAttachment ? NameOfAttachment(build.AttachmentId!, camp) : NameOfUpgrade(build.UpgradeId, camp);

        /// <summary>"Contract pay +2% to +15%": an officer post's bonus from aptitude 0 to 100.</summary>
        public static string OfficerRange(CampOfficerTemplate post) =>
            string.Join(", ", post.Modifiers.Select(m => new TextObject("{=loa_camp_officer_range}{STAT} {MIN} to {MAX}")
                .SetTextVariable("STAT", StatName(m.Stat))
                .SetTextVariable("MIN", Value(m.Min, m.Kind))
                .SetTextVariable("MAX", Value(m.Max, m.Kind)).ToString()));

        /// <summary>An officer post's bonus at one aptitude, "Contract pay +8.5%".</summary>
        public static string OfficerEffects(CampOfficerTemplate post, int aptitude) =>
            Effects(post.Modifiers.Select(m => new CampModifier(m.Stat, m.At(aptitude), m.Kind)));

        /// <summary>"Learns each day: Steward +30 XP, Scouting +15 XP", or empty if the post teaches nothing.</summary>
        public static string OfficerLessons(CampOfficerTemplate post, CampService camp)
        {
            var lessons = string.Join(", ", camp.Lessons(post).Select(l => new TextObject("{=loa_camp_officer_lesson}{SKILL} +{XP} XP")
                .SetTextVariable("SKILL", camp.Heroes?.SkillName(l.Key) ?? l.Key)
                .SetTextVariable("XP", l.Value).ToString()));
            return lessons.Length == 0
                ? string.Empty
                : new TextObject("{=loa_camp_officer_learns}Learns each day: {LESSONS}").SetTextVariable("LESSONS", lessons).ToString();
        }

        private static string Value(float value, ModifierKind kind) => kind == ModifierKind.Percent
            ? (value * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%"
            : value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);

        public static string StepName(AptitudeStep step)
        {
            switch (step)
            {
                case AptitudeStep.Terrible:
                    return new TextObject("{=loa_aptitude_terrible}Terrible").ToString();
                case AptitudeStep.Poor:
                    return new TextObject("{=loa_aptitude_poor}Poor").ToString();
                case AptitudeStep.Average:
                    return new TextObject("{=loa_aptitude_average}Average").ToString();
                case AptitudeStep.Good:
                    return new TextObject("{=loa_aptitude_good}Good").ToString();
                default:
                    return new TextObject("{=loa_aptitude_excellent}Excellent").ToString();
            }
        }

        /// <summary>"Leadership 120: +24. Tactics 60: +6. Valor: +5. Aptitude 35 (Poor)."</summary>
        public static string AptitudeBreakdown(CampOfficerTemplate post, string heroId, CampService camp)
        {
            var aptitude = camp.Aptitude(post, heroId);
            var heroes = camp.Heroes;
            var lines = new List<string>
            {
                new TextObject("{=loa_aptitude_main}{SKILL} {LEVEL}: +{POINTS} (1 per 5, up to {MAX})")
                    .SetTextVariable("SKILL", heroes?.SkillName(post.Skill) ?? post.Skill)
                    .SetTextVariable("LEVEL", heroes?.SkillOf(heroId, post.Skill) ?? 0)
                    .SetTextVariable("POINTS", aptitude.Main)
                    .SetTextVariable("MAX", OfficerAptitude.MainMax).ToString(),
            };
            if (post.SecondSkill != null)
            {
                lines.Add(new TextObject("{=loa_aptitude_second}{SKILL} {LEVEL}: +{POINTS} (1 per 10, up to {MAX})")
                    .SetTextVariable("SKILL", heroes?.SkillName(post.SecondSkill) ?? post.SecondSkill)
                    .SetTextVariable("LEVEL", heroes?.SkillOf(heroId, post.SecondSkill) ?? 0)
                    .SetTextVariable("POINTS", aptitude.Second)
                    .SetTextVariable("MAX", OfficerAptitude.SecondMax).ToString());
            }

            foreach (var trait in post.Traits)
            {
                var level = heroes?.TraitOf(heroId, trait.Trait) ?? 0;
                var points = (trait.Reversed ? -level : level) * OfficerAptitude.PointsPerTraitLevel;
                lines.Add(new TextObject("{=loa_aptitude_trait}{TRAIT} {LEVEL}: {POINTS}")
                    .SetTextVariable("TRAIT", TraitName(trait, heroes))
                    .SetTextVariable("LEVEL", level.ToString("+0;-0;0", CultureInfo.InvariantCulture))
                    .SetTextVariable("POINTS", points.ToString("+0;-0;0", CultureInfo.InvariantCulture)).ToString());
            }

            lines.Add(new TextObject("{=loa_aptitude_total}Aptitude {APTITUDE} of 100: {STEP}")
                .SetTextVariable("APTITUDE", aptitude.Total)
                .SetTextVariable("STEP", StepName(aptitude.Step)).ToString());
            return string.Join("\n", lines);
        }

        private static string TraitName(CampOfficerTrait trait, IPartyHeroes? heroes)
        {
            var text = heroes?.TraitName(trait.Trait) ?? trait.Trait;
            return trait.Reversed
                ? new TextObject("{=loa_aptitude_trait_against}{TRAIT} (against)").SetTextVariable("TRAIT", text).ToString()
                : text;
        }

        /// <summary>Why an attachment can't be built, with the purpose it needs when that is why.</summary>
        public static TextObject AttachmentFailure(CampFailure failure, CampAttachmentTemplate? attachment, CampService camp)
        {
            if (failure == CampFailure.WrongPurpose && attachment?.Purpose != null)
            {
                var purpose = camp.FindPurpose(attachment.Purpose);
                return new TextObject("{=loa_camp_fail_att_purpose}Needs the {PURPOSE} purpose.")
                    .SetTextVariable("PURPOSE", purpose == null ? attachment.Purpose : NameOf(purpose));
            }

            if (failure == CampFailure.NotBuilt && attachment != null)
            {
                return new TextObject("{=loa_camp_fail_att_not_built}Build the {UPGRADE} first.")
                    .SetTextVariable("UPGRADE", NameOfUpgrade(attachment.UpgradeId, camp));
            }

            return Failure(failure);
        }

        /// <summary>Why a post can't be filled, with what opens it when it is closed.</summary>
        public static TextObject OfficerFailure(CampFailure failure, CampOfficerTemplate? post, CampService camp) =>
            failure == CampFailure.PostClosed && post != null ? PostOpener(post, camp) : Failure(failure);

        /// <summary>"Opened by Reserve stores (Quartermaster's wagons)" or "Opened by Command tent, tier 2".</summary>
        public static TextObject PostOpener(CampOfficerTemplate post, CampService camp)
        {
            if (!camp.FitsPurpose(post))
            {
                return PostPurposes(post, camp);
            }

            var openers = camp.OpenersOf(post).Select(a => new TextObject("{=loa_camp_officer_opener_att}{ATTACHMENT} ({UPGRADE})")
                .SetTextVariable("ATTACHMENT", NameOf(a))
                .SetTextVariable("UPGRADE", NameOfUpgrade(a.UpgradeId, camp)).ToString()).ToList();
            if (post.UpgradeId != null)
            {
                openers.Add(new TextObject("{=loa_camp_officer_opener_tier}{UPGRADE}, tier {TIER}")
                    .SetTextVariable("UPGRADE", NameOfUpgrade(post.UpgradeId, camp))
                    .SetTextVariable("TIER", System.Math.Max(1, post.Tier)).ToString());
            }

            var text = new TextObject("{=loa_camp_officer_opener}Opened by {LIST}.").SetTextVariable("LIST", string.Join(", ", openers));
            var inactive = camp.OpenersOf(post).FirstOrDefault(a => camp.IsAttachmentBuilt(a.Id) && !camp.IsAttachmentActive(a));
            if (inactive?.Purpose != null)
            {
                var purpose = camp.FindPurpose(inactive.Purpose);
                text = new TextObject("{=loa_camp_officer_opener_purpose}{TEXT} {ATTACHMENT} works only under the {PURPOSE} purpose.")
                    .SetTextVariable("TEXT", text.ToString())
                    .SetTextVariable("ATTACHMENT", NameOf(inactive))
                    .SetTextVariable("PURPOSE", purpose == null ? inactive.Purpose : NameOf(purpose));
            }

            return text;
        }

        /// <summary>"Only a company with the Mercenary or Legitimist purpose has this post."</summary>
        public static TextObject PostPurposes(CampOfficerTemplate post, CampService camp) =>
            new TextObject("{=loa_camp_officer_purpose_only}Only a company with the {LIST} purpose has this post.")
                .SetTextVariable("LIST", PurposeList(post, camp));

        /// <summary>The names of the purposes a post works under, "Mercenary or Legitimist".</summary>
        public static string PurposeList(CampOfficerTemplate post, CampService camp)
        {
            var names = post.Purposes.Select(id => camp.FindPurpose(id) is { } purpose ? NameOf(purpose) : id).ToList();
            if (names.Count <= 1)
            {
                return names.FirstOrDefault() ?? string.Empty;
            }

            return new TextObject("{=loa_camp_officer_purpose_or}{FIRST} or {LAST}")
                .SetTextVariable("FIRST", string.Join(", ", names.Take(names.Count - 1)))
                .SetTextVariable("LAST", names[names.Count - 1]).ToString();
        }

        /// <summary>"Provisions carried +25%, Provisions used on the march -5%".</summary>
        public static string Effects(IEnumerable<CampModifier> modifiers, string separator = ", ")
        {
            return string.Join(separator, modifiers.Select(m =>
            {
                var name = StatName(m.Stat);
                var value = m.Kind == ModifierKind.Percent
                    ? (m.Value * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%"
                    : m.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
                return new TextObject("{=loa_camp_effect}{STAT} {VALUE}").SetTextVariable("STAT", name).SetTextVariable("VALUE", value).ToString();
            }));
        }

        /// <summary>One bonus per line, each starting with a bullet: "• Provisions carried +25%\n• Party speed +2%".</summary>
        public static string BulletedEffects(IEnumerable<CampModifier> modifiers)
        {
            var lines = Effects(modifiers, "\n• ");
            return lines.Length == 0 ? lines : "• " + lines;
        }

        // ---- The camp menu header ----

        public static string HeaderLines(CampService camp)
        {
            var text = new StringBuilder();
            var build = camp.State.Build;
            if (build != null && build.IsAttachment)
            {
                text.Append(new TextObject("{=loa_camp_building_att}Building: {ATTACHMENT}. {DAYS} day(s) left.")
                    .SetTextVariable("ATTACHMENT", NameOfBuild(build, camp))
                    .SetTextVariable("DAYS", build.DaysLeft));
            }
            else if (build != null)
            {
                text.Append(new TextObject("{=loa_camp_building}Building: {UPGRADE}, tier {TIER}. {DAYS} day(s) left.")
                    .SetTextVariable("UPGRADE", NameOfUpgrade(build.UpgradeId, camp))
                    .SetTextVariable("TIER", build.Tier)
                    .SetTextVariable("DAYS", build.DaysLeft));
            }
            else
            {
                text.Append(new TextObject("{=loa_camp_not_building}Nothing is being built."));
            }

            var built = camp.Upgrades.Where(u => camp.TierOf(u.Id) > 0)
                .Select(u => new TextObject("{=loa_camp_built_item}{UPGRADE} (tier {TIER} of {MAX})")
                    .SetTextVariable("UPGRADE", NameOf(u))
                    .SetTextVariable("TIER", camp.TierOf(u.Id))
                    .SetTextVariable("MAX", u.Tiers.Count).ToString())
                .ToList();
            text.Append('\n');
            text.Append(built.Count == 0
                ? new TextObject("{=loa_camp_built_none}No upgrades built yet.")
                : new TextObject("{=loa_camp_built}Built: {LIST}.").SetTextVariable("LIST", string.Join(", ", built)));

            var purpose = camp.Purpose;
            text.Append('\n');
            if (purpose == null)
            {
                text.Append(new TextObject("{=loa_camp_purpose_none}Your company has no purpose yet. The first choice is free."));
            }
            else
            {
                text.Append(new TextObject("{=loa_camp_purpose_line}Purpose: {PURPOSE}.").SetTextVariable("PURPOSE", NameOf(purpose)));
            }

            return text.ToString();
        }

        // ---- Upgrades ----

        public static string UpgradeTitle(CampUpgradeChoice choice)
        {
            var name = NameOf(choice.Template);
            if (choice.Next == null)
            {
                return new TextObject("{=loa_camp_upgrade_full}{UPGRADE}: fully built (tier {TIER})")
                    .SetTextVariable("UPGRADE", name).SetTextVariable("TIER", choice.Tier).ToString();
            }

            return new TextObject("{=loa_camp_upgrade_item}{UPGRADE}, tier {TIER} of {MAX}: {GOLD} denars, {DAYS} day(s)")
                .SetTextVariable("UPGRADE", name)
                .SetTextVariable("TIER", choice.Tier + 1)
                .SetTextVariable("MAX", choice.Template.Tiers.Count)
                .SetTextVariable("GOLD", choice.Next.Gold)
                .SetTextVariable("DAYS", choice.Next.Days)
                .ToString();
        }

        public static string UpgradeHint(CampUpgradeChoice choice)
        {
            var lines = new List<string>();
            if (choice.Template.Description != null)
            {
                lines.Add(new TextObject(choice.Template.Description).ToString());
            }

            var now = choice.Template.Tier(choice.Tier);
            lines.Add(now == null
                ? new TextObject("{=loa_camp_upgrade_now_none}Now: not built.").ToString()
                : new TextObject("{=loa_camp_upgrade_now}Now: {EFFECTS}.").SetTextVariable("EFFECTS", Effects(now.Modifiers)).ToString());
            if (choice.Next != null)
            {
                lines.Add(new TextObject("{=loa_camp_upgrade_next}Next tier: {EFFECTS}.").SetTextVariable("EFFECTS", Effects(choice.Next.Modifiers)).ToString());
            }

            if (!choice.CanBuild && choice.Failure != CampFailure.MaxTier)
            {
                lines.Add(Failure(choice.Failure).ToString());
            }

            return string.Join("\n", lines);
        }

        // ---- Purposes ----

        public static string PurposeTitle(CampPurposeTemplate purpose, bool current)
        {
            var name = NameOf(purpose);
            return current ? new TextObject("{=loa_camp_purpose_current}{PURPOSE} (your purpose)").SetTextVariable("PURPOSE", name).ToString() : name;
        }

        public static string PurposeHint(CampPurposeTemplate purpose, CampService camp)
        {
            var lines = new List<string>();
            if (purpose.Description != null)
            {
                lines.Add(new TextObject(purpose.Description).ToString());
            }

            if (purpose.Upcoming)
            {
                lines.Add(new TextObject("{=loa_camp_purpose_upcoming}No bonus yet.").ToString());
            }
            else if (purpose.Modifiers.Count > 0)
            {
                lines.Add(new TextObject("{=loa_camp_purpose_bonus}Bonus: {EFFECTS}.").SetTextVariable("EFFECTS", Effects(purpose.Modifiers)).ToString());
            }

            if (purpose.Contracts != null)
            {
                lines.Add(new TextObject("{=loa_camp_purpose_contracts}Favours: {CONTRACTS}.").SetTextVariable("CONTRACTS", new TextObject(purpose.Contracts).ToString()).ToString());
            }

            var failure = camp.WhyNotPurpose(purpose.Id);
            if (failure != CampFailure.None && failure != CampFailure.SamePurpose)
            {
                lines.Add(PurposeFailure(failure, camp).ToString());
            }

            return string.Join("\n", lines);
        }

        public static TextObject PurposeOption(CampService camp) => camp.State.PurposeId == null
            ? new TextObject("{=loa_camp_purpose_choose}Choose your company's purpose (free)")
            : new TextObject("{=loa_camp_purpose_change}Change your company's purpose ({GOLD} denars)").SetTextVariable("GOLD", camp.PurposeCost);

        public static TextObject PurposeFailure(CampFailure failure, CampService camp) => failure == CampFailure.PurposeCooldown
            ? new TextObject("{=loa_camp_fail_cooldown}Your company changed its purpose too recently. It can change again in {DAYS} day(s).")
                .SetTextVariable("DAYS", (int)System.Math.Ceiling(camp.PurposeCooldownLeft))
            : Failure(failure);

        public static TextObject Failure(CampFailure failure)
        {
            switch (failure)
            {
                case CampFailure.NotFound:
                    return new TextObject("{=loa_camp_fail_not_found}That is no longer in the camp's content.");
                case CampFailure.BuildInProgress:
                    return new TextObject("{=loa_camp_fail_building}Your camp is already building something. Finish or cancel it first.");
                case CampFailure.MaxTier:
                    return new TextObject("{=loa_camp_fail_max}It is fully built.");
                case CampFailure.NotEnoughGold:
                    return new TextObject("{=loa_camp_fail_gold}You don't have enough gold.");
                case CampFailure.NoBuild:
                    return new TextObject("{=loa_camp_fail_no_build}Nothing is being built.");
                case CampFailure.SamePurpose:
                    return new TextObject("{=loa_camp_fail_same}That is already your company's purpose.");
                case CampFailure.PurposeCooldown:
                    return new TextObject("{=loa_camp_fail_cooldown_short}Your company changed its purpose too recently.");
                case CampFailure.NoFreeSlot:
                    return new TextObject("{=loa_camp_fail_slots}Every building slot in your camp is taken. Raise the camp's central tent for more.");
                case CampFailure.AlreadyBuilt:
                    return new TextObject("{=loa_camp_fail_att_built}It is already built.");
                case CampFailure.NotBuilt:
                    return new TextObject("{=loa_camp_fail_not_built}It isn't built.");
                case CampFailure.WrongPurpose:
                    return new TextObject("{=loa_camp_fail_wrong_purpose}Your company's purpose doesn't allow it.");
                case CampFailure.NoAttachmentSlot:
                    return new TextObject("{=loa_camp_fail_att_slots}The building holds as many attachments as its tier, and has no room for another. Raise its tier for more.");
                case CampFailure.PostClosed:
                    return new TextObject("{=loa_camp_fail_post_closed}That post isn't open.");
                case CampFailure.HeroUnavailable:
                    return new TextObject("{=loa_camp_fail_hero}That hero isn't in your party, or can't serve now.");
                case CampFailure.NoOfficer:
                    return new TextObject("{=loa_camp_fail_no_officer}No one holds that post.");
                default:
                    return new TextObject("{=loa_camp_fail_unknown}That can't be done now.");
            }
        }
    }
}
