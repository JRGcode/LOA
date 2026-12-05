using System;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace LOA.Integration.Models
{
    /// <summary>
    /// U01: adds LOA's troop_battle_xp modifiers (the Master-at-arms officer) to the experience the player's
    /// troops, not heroes, earn from hits in real and simulated battles, plus the troop-class stats
    /// (troop_battle_xp_infantry and so on, batch 2 note 3) for the attacker's kind and tier. Wraps whichever model was registered before LOA.
    /// Checked against refs/1.5.7: ComponentInterfaces/CombatXpModel.cs (GetXpFromHit, MissionTypeEnum) and
    /// GameComponents/DefaultCombatXpModel.cs.
    /// </summary>
    internal sealed class LoaCombatXpModel : CombatXpModel
    {
        private bool _loggedFailure;

        public override float CaptainRadius => BaseModel.CaptainRadius;

        public override SkillObject GetSkillForWeapon(WeaponComponentData weapon, bool isSiegeEngineHit) =>
            BaseModel.GetSkillForWeapon(weapon, isSiegeEngineHit);

        public override float GetXpMultiplierFromShotDifficulty(float shotDifficulty) =>
            BaseModel.GetXpMultiplierFromShotDifficulty(shotDifficulty);

        public override ExplainedNumber GetXpFromHit(CharacterObject attackerTroop, CharacterObject captain, CharacterObject attackedTroop,
            PartyBase attackerParty, int damage, bool isFatal, MissionTypeEnum missionType)
        {
            var result = BaseModel.GetXpFromHit(attackerTroop, captain, attackedTroop, attackerParty, damage, isFatal, missionType);
            if (attackerTroop == null || attackerTroop.IsHero || attackerParty == null || !LoaServices.IsReady
                || (missionType != MissionTypeEnum.Battle && missionType != MissionTypeEnum.SimulationBattle)
                || attackerParty != MobileParty.MainParty?.Party)
            {
                return result;
            }

            try
            {
                var breakdown = LoaServices.Modifiers.Calculate(StatKeys.TroopBattleXp);
                if (!breakdown.IsEmpty)
                {
                    LoaExplained.AddTo(ref result, breakdown);
                }

                // Batch 2 note 3: the bonus for this troop's kind and, from tier 4, for veterans.
                foreach (var key in StatKeys.TroopClassKeys(true, attackerTroop.IsMounted, attackerTroop.IsRanged, attackerTroop.Tier))
                {
                    var forClass = LoaServices.Modifiers.Calculate(key);
                    if (!forClass.IsEmpty)
                    {
                        LoaExplained.AddTo(ref result, forClass);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Camp", "Failed to add LOA bonuses to troop battle experience", ex);
                }
            }

            return result;
        }
    }
}
