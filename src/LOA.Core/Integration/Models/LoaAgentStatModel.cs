using System;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Combat officers: extra hit points for the player's troops (troop_hit_points and its troop-class stats) and faster
    /// horses under anyone in the player's party (cavalry_mount_speed), in field battles. Wraps whichever model was
    /// registered before LOA and forwards everything else to it unchanged.
    /// Checked against refs/1.5.7: AgentStatCalculateModel.cs (members, the private AI level a tournament sets),
    /// SandBox.GameComponents/SandboxAgentStatCalculateModel.cs (InitializeAgentStats sets a troop's HealthLimit and
    /// Health, then calls MissionGameModels.Current.AgentStatCalculateModel.UpdateAgentStats, which is this model;
    /// UpdateHorseStats sets MountSpeed again on every update, so multiplying after the base is safe), Agent.cs
    /// (HealthLimit, Health, IsHuman, RiderAgent, Origin) and AgentBuildData.AgentOrigin.
    /// </summary>
    internal sealed class LoaAgentStatModel : AgentStatCalculateModel
    {
        private bool _loggedFailure;

        public override void InitializeAgentStats(Agent agent, Equipment spawnEquipment, AgentDrivenProperties agentDrivenProperties, AgentBuildData agentBuildData)
        {
            SyncAiLevel();
            BaseModel.InitializeAgentStats(agent, spawnEquipment, agentDrivenProperties, agentBuildData);
            if (!LoaServices.IsReady)
            {
                return;
            }

            try
            {
                var player = PartyBase.MainParty;
                if (player != null && agent.IsHuman && agent.Character is CharacterObject troop && !troop.IsHero
                    && agentBuildData?.AgentOrigin?.BattleCombatant == player)
                {
                    var extra = PartyCombat.TroopHitPoints(LoaServices.Modifiers, troop.IsMounted, troop.IsRanged, troop.Tier);
                    if (extra > 0f)
                    {
                        agent.HealthLimit += extra;
                        agent.Health = agent.HealthLimit;
                    }
                }
            }
            catch (Exception ex)
            {
                LogOnce("Failed to add LOA's hit points to a troop", ex);
            }
        }

        public override void UpdateAgentStats(Agent agent, AgentDrivenProperties agentDrivenProperties)
        {
            SyncAiLevel();
            BaseModel.UpdateAgentStats(agent, agentDrivenProperties);
            if (!LoaServices.IsReady || agent.IsHuman)
            {
                return;
            }

            try
            {
                var player = PartyBase.MainParty;
                if (player != null && agent.RiderAgent?.Origin?.BattleCombatant == player)
                {
                    agentDrivenProperties.MountSpeed *= PartyCombat.MountSpeedFactor(LoaServices.Modifiers);
                }
            }
            catch (Exception ex)
            {
                LogOnce("Failed to add LOA's horse speed", ex);
            }
        }

        // A tournament sets the AI level on this model, the outermost one; the model doing the work must have it too.
        private void SyncAiLevel()
        {
            var level = AgentStatModelFields.AiLevelOf(this);
            if (Math.Abs(level - AgentStatModelFields.AiLevelOf(BaseModel)) > 0.0001f)
            {
                BaseModel.SetAILevelMultiplier(level);
            }
        }

        private void LogOnce(string message, Exception ex)
        {
            if (!_loggedFailure)
            {
                _loggedFailure = true;
                LoaLog.Error("Camp", message, ex);
            }
        }

        public override void InitializeMissionEquipment(Agent agent) => BaseModel.InitializeMissionEquipment(agent);

        public override void InitializeAgentStatsAfterDeploymentFinished(Agent agent) => BaseModel.InitializeAgentStatsAfterDeploymentFinished(agent);

        public override void InitializeMissionEquipmentAfterDeploymentFinished(Agent agent) => BaseModel.InitializeMissionEquipmentAfterDeploymentFinished(agent);

        public override float GetDifficultyModifier() => BaseModel.GetDifficultyModifier();

        public override bool CanAgentRideMount(Agent agent, Agent targetMount) => BaseModel.CanAgentRideMount(agent, targetMount);

        public override bool HasHeavyArmor(Agent agent) => BaseModel.HasHeavyArmor(agent);

        public override float GetEffectiveArmorEncumbrance(Agent agent, Equipment equipment) => BaseModel.GetEffectiveArmorEncumbrance(agent, equipment);

        public override float GetEffectiveMaxHealth(Agent agent) => BaseModel.GetEffectiveMaxHealth(agent);

        public override float GetEnvironmentSpeedFactor(Agent agent) => BaseModel.GetEnvironmentSpeedFactor(agent);

        public override float GetWeaponInaccuracy(Agent agent, WeaponComponentData weapon, int weaponSkill) => BaseModel.GetWeaponInaccuracy(agent, weapon, weaponSkill);

        public override float GetDetachmentCostMultiplierOfAgent(Agent agent, IDetachment detachment) => BaseModel.GetDetachmentCostMultiplierOfAgent(agent, detachment);

        public override float GetInteractionDistance(Agent agent) => BaseModel.GetInteractionDistance(agent);

        public override float GetMaxCameraZoom(Agent agent) => BaseModel.GetMaxCameraZoom(agent);

        public override int GetEffectiveSkill(Agent agent, SkillObject skill) => BaseModel.GetEffectiveSkill(agent, skill);

        public override int GetEffectiveSkillForWeapon(Agent agent, WeaponComponentData weapon) => BaseModel.GetEffectiveSkillForWeapon(agent, weapon);

        public override float GetWeaponDamageMultiplier(Agent agent, WeaponComponentData weapon) => BaseModel.GetWeaponDamageMultiplier(agent, weapon);

        public override float GetEquipmentStealthBonus(Agent agent) => BaseModel.GetEquipmentStealthBonus(agent);

        public override float GetSneakAttackMultiplier(Agent agent, WeaponComponentData weapon) => BaseModel.GetSneakAttackMultiplier(agent, weapon);

        public override float GetKnockBackResistance(Agent agent) => BaseModel.GetKnockBackResistance(agent);

        public override float GetKnockDownResistance(Agent agent, StrikeType strikeType = StrikeType.Invalid) => BaseModel.GetKnockDownResistance(agent, strikeType);

        public override float GetDismountResistance(Agent agent) => BaseModel.GetDismountResistance(agent);

        public override float GetBreatheHoldMaxDuration(Agent agent, float baseBreatheHoldMaxDuration) => BaseModel.GetBreatheHoldMaxDuration(agent, baseBreatheHoldMaxDuration);

        public override string GetMissionDebugInfoForAgent(Agent agent) => BaseModel.GetMissionDebugInfoForAgent(agent);
    }
}
