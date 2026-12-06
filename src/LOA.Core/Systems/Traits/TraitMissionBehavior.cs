using System;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace LOA.Systems.Traits
{
    /// <summary>KillingBlow and MissionBehavior in refs/1.5.7 expose the weapon on a confirmed takedown.</summary>
    internal sealed class TraitMissionBehavior : MissionBehavior
    {
        private bool _loggedFailure;

        public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            try
            {
                if (!blow.IsValid || (agentState != AgentState.Killed && agentState != AgentState.Unconscious)
                    || (affectorAgent?.Character as CharacterObject)?.HeroObject != Hero.MainHero
                    || affectorAgent?.Team == null || affectedAgent?.Team == null || !affectorAgent.Team.IsEnemyOf(affectedAgent.Team)
                    || affectedAgent.Character is not CharacterObject { IsHero: true } opponent
                    || opponent.HeroObject == null || MobileParty.MainParty?.MapEvent?.IsFieldBattle != true)
                {
                    return;
                }

                var weapon = (WeaponClass)blow.WeaponClass;
                if (!blow.IsMissile && weapon is WeaponClass.OneHandedSword or WeaponClass.TwoHandedSword)
                {
                    TraitsBehavior.Record("sword_hero", opponent.HeroObject.StringId);
                }
                else if (blow.IsMissile && weapon is WeaponClass.Arrow or WeaponClass.Bolt or WeaponClass.ThrowingAxe
                    or WeaponClass.ThrowingKnife or WeaponClass.Javelin or WeaponClass.Bow or WeaponClass.Crossbow)
                {
                    TraitsBehavior.Record("ranged_hero", opponent.HeroObject.StringId);
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(TraitsBehavior.SystemName, "Failed to record a battle deed", ex);
                }
            }
        }
    }
}
