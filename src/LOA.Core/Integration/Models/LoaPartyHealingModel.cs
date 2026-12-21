using System;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Modifiers;
using LOA.Systems.Camp;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Adds LOA's party_healing modifiers to the player party's daily healing (regulars and heroes), one
    /// tooltip line per source, and scales the chance a struck-down man dies by battle_deaths. Wraps
    /// whichever PartyHealingModel was registered before LOA (BaseModel).
    /// Checked against refs/1.5.7: ComponentInterfaces/PartyHealingModel.cs, GameComponents/DefaultPartyHealingModel.cs
    /// (GetSurvivalChance returns 1 when the blow can't kill), and MapEventSide, which calls GetSurvivalChance
    /// with the struck troop's party.
    /// </summary>
    internal sealed class LoaPartyHealingModel : PartyHealingModel
    {
        private const string SystemName = "Camp";
        private bool _loggedFailure;

        public override float GetSurgeryChance(PartyBase party) => BaseModel.GetSurgeryChance(party);

        public override int GetSkillXpFromHealingTroop(PartyBase party) => BaseModel.GetSkillXpFromHealingTroop(party);

#if GAME_1_4
        public override int GetHeroesEffectedHealingAmount(Hero hero, float healingRate) => BaseModel.GetHeroesEffectedHealingAmount(hero, healingRate);
#endif

        public override float GetSiegeBombardmentHitSurgeryChance(PartyBase party) => BaseModel.GetSiegeBombardmentHitSurgeryChance(party);

        public override ExplainedNumber GetBattleEndHealingAmount(PartyBase partyBase, Hero hero) => BaseModel.GetBattleEndHealingAmount(partyBase, hero);

        public override float GetSurvivalChance(PartyBase party, CharacterObject agentCharacter, DamageTypes damageType, bool canDamageKillEvenIfBlunt, PartyBase? enemyParty = null)
        {
            var survival = BaseModel.GetSurvivalChance(party, agentCharacter, damageType, canDamageKillEvenIfBlunt, enemyParty);
            var main = IsMain(party);
            var enemyIsMain = IsMain(enemyParty);
            if (!main && !enemyIsMain)
            {
                return survival;
            }

            try
            {
                var battle = MobileParty.MainParty?.MapEvent;
                if (!main)
                {
                    var attacking = battle?.IsFieldBattle == true && CampaignTraitCombat.Commands(battle, BattleSideEnum.Attacker);
                    return attacking && agentCharacter?.IsHero == false
                        ? CampMath.SurvivalWithDeaths(survival, LoaServices.Modifiers.Calculate(StatKeys.AttackFatalities).PercentTotal)
                        : survival;
                }

                var percent = LoaServices.Modifiers.Calculate(StatKeys.BattleDeaths).PercentTotal;
                if (agentCharacter != null && !agentCharacter.IsHero)
                {
                    if (CampaignTraitCombat.Commands(battle, BattleSideEnum.Defender))
                    {
                        percent += LoaServices.Modifiers.Calculate(StatKeys.DefenceFatalities).PercentTotal;
                    }
                    // Batch 2 note 3: battle_deaths_infantry and so on, for this troop's kind and, from tier 4, veterans.
                    foreach (var key in StatKeys.TroopClassKeys(false, agentCharacter.IsMounted, agentCharacter.IsRanged, agentCharacter.Tier))
                    {
                        percent += LoaServices.Modifiers.Calculate(key).PercentTotal;
                    }
                }

                return CampMath.SurvivalWithDeaths(survival, percent);
            }
            catch (Exception ex)
            {
                LogOnce(ex);
                return survival;
            }
        }

        public override ExplainedNumber GetDailyHealingForRegulars(PartyBase partyBase, bool isPrisoner, bool includeDescriptions = false)
        {
            var result = BaseModel.GetDailyHealingForRegulars(partyBase, isPrisoner, includeDescriptions);
            return isPrisoner ? result : AddHealing(partyBase, result);
        }

        public override ExplainedNumber GetDailyHealingHpForHeroes(PartyBase partyBase, bool isPrisoners, bool includeDescriptions = false)
        {
            var result = BaseModel.GetDailyHealingHpForHeroes(partyBase, isPrisoners, includeDescriptions);
            return isPrisoners ? result : AddHealing(partyBase, result);
        }

        private ExplainedNumber AddHealing(PartyBase party, ExplainedNumber result)
        {
            if (!IsMain(party))
            {
                return result;
            }

            try
            {
                LoaExplained.AddTo(ref result, LoaServices.Modifiers.Calculate(StatKeys.PartyHealing));
            }
            catch (Exception ex)
            {
                LogOnce(ex);
            }

            return result;
        }

        private static bool IsMain(PartyBase? party) => party?.MobileParty != null && party.MobileParty.IsMainParty && LoaServices.IsReady;

        private void LogOnce(Exception ex)
        {
            // LOA never throws into the game loop. This runs often, so log once.
            if (!_loggedFailure)
            {
                _loggedFailure = true;
                LoaLog.Error(SystemName, "Failed to add LOA bonuses to party healing", ex);
            }
        }
    }
}
