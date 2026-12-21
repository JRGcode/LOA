using System;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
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
                // The horse is built before its rider (Mission.SpawnAgent), so the hero's mount is here to toughen.
                if (IsMainHero(agent) && agent.MountAgent is Agent mount)
                {
                    mount.HealthLimit = PersonalStat(StatKeys.PersonalMountHitPoints, mount.HealthLimit);
                    mount.Health = mount.HealthLimit;
                }

                var player = PartyBase.MainParty;
                if (player != null && agent.IsHuman && agent.Character is CharacterObject troop && !troop.IsHero
                    && agentBuildData?.AgentOrigin?.BattleCombatant == player)
                {
                    var extra = PartyCombat.TroopHitPoints(LoaServices.Modifiers, troop.IsMounted, troop.IsRanged, troop.Tier, agent.HealthLimit, LoaServices.IsSwornBandTroop(troop.StringId));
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
            if (!LoaServices.IsReady)
            {
                return;
            }

            try
            {
                if (agent.IsHuman)
                {
                    if (IsMainHero(agent))
                    {
                        ApplyPersonalStats(agent, agentDrivenProperties);
                    }
                    return;
                }

                var player = PartyBase.MainParty;
                if (player != null && agent.RiderAgent?.Origin?.BattleCombatant == player)
                {
                    agentDrivenProperties.MountSpeed *= PartyCombat.MountSpeedFactor(LoaServices.Modifiers);
                }
                if (IsMainHero(agent.RiderAgent))
                {
                    agentDrivenProperties.MountSpeed = PersonalStat(StatKeys.PersonalMountSpeed, agentDrivenProperties.MountSpeed);
                    agentDrivenProperties.MountManeuver = PersonalStat(StatKeys.PersonalMountManeuver, agentDrivenProperties.MountManeuver);
                    agentDrivenProperties.MountChargeDamage = PersonalStat(StatKeys.PersonalMountCharge, agentDrivenProperties.MountChargeDamage);
                }
            }
            catch (Exception ex)
            {
                LogOnce("Failed to apply LOA combat stats", ex);
            }
        }

        // SandboxAgentStatCalculateModel.UpdateHumanStats and SetWeaponSkillEffectsOnAgent (refs/1.5.7):
        // use the primary weapon's current usage and adjust the respective driven properties after the base updates them.
        private static void ApplyPersonalStats(Agent agent, AgentDrivenProperties properties)
        {
            properties.HandlingMultiplier = PersonalStat(StatKeys.PersonalHandling, properties.HandlingMultiplier);
            properties.MissileSpeedMultiplier = PersonalStat(StatKeys.PersonalMissileSpeed, properties.MissileSpeedMultiplier);

            // The base model has already slowed the hero for the weapons' weight, so undo the share LOA takes off.
            var weight = PersonalGear.WeightFactor(PersonalStat(StatKeys.PersonalWeaponWeight, 1f));
            var faster = PersonalGear.SpeedForWeaponWeight(agent.Monster.Weight, properties.ArmorEncumbrance, properties.WeaponsEncumbrance, weight);
            properties.WeaponsEncumbrance *= weight;
            properties.MaxSpeedMultiplier *= faster;

            properties.ArmorHead = PersonalStat(StatKeys.ArtifactHeadArmour, properties.ArmorHead);
            properties.ArmorTorso = PersonalStat(StatKeys.ArtifactBodyArmour, properties.ArmorTorso);
            properties.ArmorArms = PersonalStat(StatKeys.ArtifactArmArmour, properties.ArmorArms);
            properties.ArmorLegs = PersonalStat(StatKeys.ArtifactLegArmour, properties.ArmorLegs);

            if (!agent.HasMount)
            {
                properties.MaxSpeedMultiplier = PersonalStat(StatKeys.PersonalFootSpeed, properties.MaxSpeedMultiplier);
                properties.CombatMaxSpeedMultiplier = PersonalStat(StatKeys.PersonalFootSpeed, properties.CombatMaxSpeedMultiplier);
            }

            var index = agent.GetPrimaryWieldedItemIndex();
            var weapon = index == EquipmentIndex.None ? null : agent.Equipment[index].CurrentUsageItem;
            var skill = weapon?.RelevantSkill?.StringId;
            var speed = StatKeys.WeaponSpeedOf(skill);
            if (speed == null)
            {
                return;
            }

            var factor = PersonalStat(speed, 1f);
            if (ArtifactWeaponUsage.Family(weapon?.WeaponClass) is string family)
            {
                factor = PersonalStat(ArtifactWeapons.Stat(family, "speed"), factor);
                properties.WeaponInaccuracy *= 2f - PersonalStat(ArtifactWeapons.Stat(family, "accuracy"), 1f);
            }
            if (skill == "Crossbow")
            {
                properties.ReloadSpeed *= factor;
                return;
            }

            properties.ThrustOrRangedReadySpeedMultiplier *= factor;
            if (skill is "OneHanded" or "TwoHanded" or "Polearm")
            {
                properties.SwingSpeedMultiplier *= factor;
            }
        }

        // SandboxAgentStatCalculateModel.InitializeMissionEquipment (refs/1.5.7) sets perk bonuses the same way.
        private static void ApplyPersonalEquipment(Agent agent)
        {
            CampaignTroopAmmunition.Add(agent, (int)Math.Round(LoaServices.Modifiers.Calculate(StatKeys.PersonalAmmunition).FlatTotal));

            var equipment = agent.Equipment;
            for (var index = 0; index < (int)EquipmentIndex.NumAllWeaponSlots; index++)
            {
                var slot = (EquipmentIndex)index;
                var weapon = equipment[slot];
                if (!weapon.IsEmpty && weapon.CurrentUsageItem is { IsShield: true })
                {
                    var points = (short)Math.Min(short.MaxValue, PersonalStat(StatKeys.PersonalShieldHitPoints, weapon.HitPoints));
                    if (points > 0 && points != weapon.HitPoints)
                    {
                        equipment.SetHitPointsOfSlot(slot, points, addOverflowToMaxHitPoints: true);
                    }
                }
            }
        }

        private static bool IsMainHero(Agent? agent) =>
            agent?.Character is CharacterObject { IsHero: true } character && character.HeroObject == Hero.MainHero;

        private static float PersonalStat(string key, float value) => LoaServices.Modifiers.Calculate(key).ApplyTo(value);

        private static float HeroStat(Agent agent, string key, float value) =>
            LoaServices.IsReady && IsMainHero(agent) ? PersonalStat(key, value) : value;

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

        public override void InitializeMissionEquipment(Agent agent)
        {
            BaseModel.InitializeMissionEquipment(agent);
            if (!LoaServices.IsReady)
            {
                return;
            }

            try
            {
                if (IsMainHero(agent))
                {
                    ApplyPersonalEquipment(agent);
                }

                if (agent.IsHuman && agent.Character is CharacterObject { IsHero: false } troop
                    && agent.Origin?.BattleCombatant is PartyBase party && party == PartyBase.MainParty)
                {
                    var extra = TroopCombat.ExtraAmmunition(LoaServices.Modifiers, troop.IsMounted, troop.IsRanged, troop.Tier);
                    CampaignTroopAmmunition.Add(agent, extra);
                }
            }
            catch (Exception ex)
            {
                LogOnce("Failed to add LOA's ammunition to a troop", ex);
            }
        }

        public override void InitializeAgentStatsAfterDeploymentFinished(Agent agent) => BaseModel.InitializeAgentStatsAfterDeploymentFinished(agent);

        public override void InitializeMissionEquipmentAfterDeploymentFinished(Agent agent) => BaseModel.InitializeMissionEquipmentAfterDeploymentFinished(agent);

        public override float GetDifficultyModifier() => BaseModel.GetDifficultyModifier();

        public override bool CanAgentRideMount(Agent agent, Agent targetMount) => BaseModel.CanAgentRideMount(agent, targetMount);

        public override bool HasHeavyArmor(Agent agent) => BaseModel.HasHeavyArmor(agent);

        public override float GetEffectiveArmorEncumbrance(Agent agent, Equipment equipment) => BaseModel.GetEffectiveArmorEncumbrance(agent, equipment);

        public override float GetEffectiveMaxHealth(Agent agent) => BaseModel.GetEffectiveMaxHealth(agent);

        public override float GetEnvironmentSpeedFactor(Agent agent) => BaseModel.GetEnvironmentSpeedFactor(agent);

        public override float GetWeaponInaccuracy(Agent agent, WeaponComponentData weapon, int weaponSkill)
        {
            var inaccuracy = BaseModel.GetWeaponInaccuracy(agent, weapon, weaponSkill);
            var stat = StatKeys.WeaponAccuracyOf(weapon?.RelevantSkill?.StringId);
            return stat != null && LoaServices.IsReady && IsMainHero(agent)
                ? inaccuracy * (2f - PersonalStat(stat, 1f))
                : inaccuracy;
        }

        public override float GetDetachmentCostMultiplierOfAgent(Agent agent, IDetachment detachment) => BaseModel.GetDetachmentCostMultiplierOfAgent(agent, detachment);

        public override float GetInteractionDistance(Agent agent) => BaseModel.GetInteractionDistance(agent);

        public override float GetMaxCameraZoom(Agent agent) => BaseModel.GetMaxCameraZoom(agent);

        public override int GetEffectiveSkill(Agent agent, SkillObject skill) => BaseModel.GetEffectiveSkill(agent, skill);

        public override int GetEffectiveSkillForWeapon(Agent agent, WeaponComponentData weapon) => BaseModel.GetEffectiveSkillForWeapon(agent, weapon);

        public override float GetWeaponDamageMultiplier(Agent agent, WeaponComponentData weapon) => BaseModel.GetWeaponDamageMultiplier(agent, weapon);

        public override float GetEquipmentStealthBonus(Agent agent) => BaseModel.GetEquipmentStealthBonus(agent);

        public override float GetSneakAttackMultiplier(Agent agent, WeaponComponentData weapon) => HeroStat(agent, StatKeys.PersonalSneakDamage, BaseModel.GetSneakAttackMultiplier(agent, weapon));

        public override float GetKnockBackResistance(Agent agent) => HeroStat(agent, StatKeys.PersonalKnockBackResistance, BaseModel.GetKnockBackResistance(agent));

        public override float GetKnockDownResistance(Agent agent, StrikeType strikeType = StrikeType.Invalid) => HeroStat(agent, StatKeys.PersonalKnockDownResistance, BaseModel.GetKnockDownResistance(agent, strikeType));

        public override float GetDismountResistance(Agent agent) => HeroStat(agent, StatKeys.PersonalDismountResistance, BaseModel.GetDismountResistance(agent));

        public override float GetBreatheHoldMaxDuration(Agent agent, float baseBreatheHoldMaxDuration) => BaseModel.GetBreatheHoldMaxDuration(agent, baseBreatheHoldMaxDuration);

        public override string GetMissionDebugInfoForAgent(Agent agent) => BaseModel.GetMissionDebugInfoForAgent(agent);
    }
}
