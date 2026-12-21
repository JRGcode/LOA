using System;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Traits;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Batch 3: the damage the player's troops (not heroes) deal and take in field battles, from troop_damage and
    /// troop_damage_taken and their troop-class stats (TroopCombat). Band troops never upgrade, so these replace troop
    /// experience in LOA's content. Wraps whichever model was registered before LOA (Sandbox's, or an overhaul's) and
    /// forwards everything else to it unchanged.
    /// Checked against refs/1.5.7: ComponentInterfaces/AgentApplyDamageModel.cs (CalculateDamage calls
    /// ApplyGeneralDamageModifiers last, before the clamp at 0), AttackInformation.cs (agent characters, origins,
    /// IsFriendlyFire, IsAttackerAgentMount, IsVictimAgentMount), IAgentOriginBase.BattleCombatant, PartyBase.MainParty,
    /// and SandBox/SandBoxSubModule.cs, which registers SandboxAgentApplyDamageModel through AddModel.
    /// </summary>
    internal sealed class LoaAgentDamageModel : AgentApplyDamageModel
    {
        private bool _loggedFailure;

        public override float ApplyGeneralDamageModifiers(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        {
            var damage = BaseModel.ApplyGeneralDamageModifiers(in attackInformation, in collisionData, baseDamage);
            if (!LoaServices.IsReady || attackInformation.IsFriendlyFire)
            {
                return damage;
            }

            try
            {
                var player = PartyBase.MainParty;
                if (player == null)
                {
                    return damage;
                }

                if (!attackInformation.IsAttackerAgentMount
                    && PlayerTroop(attackInformation.AttackerAgentCharacter, attackInformation.AttackerAgentOrigin, player) is { } attacker)
                {
                    var weaponFamily = ArtifactWeaponUsage.Family(attackInformation.AttackerWeapon.CurrentUsageItem?.WeaponClass);
                    damage *= TroopCombat.DealtFactor(LoaServices.Modifiers, attacker.IsMounted, attacker.IsRanged, attacker.Tier,
                        LoaServices.IsPlayerBanditTroop(attacker.StringId, attacker.Occupation == Occupation.Bandit), weaponFamily);
                    damage *= CampaignTraitCombat.RegularDamageFactor(attacker, MobileParty.MainParty?.MapEvent);
                }
                else if (!attackInformation.IsAttackerAgentMount
                    && attackInformation.AttackerAgentCharacter is CharacterObject { IsHero: true } hero)
                {
                    var weaponClass = attackInformation.AttackerWeapon.CurrentUsageItem?.WeaponClass;
                    if (hero.HeroObject?.IsPlayerCompanion == true)
                    {
                        damage = LoaServices.Modifiers.Calculate(StatKeys.CompanionDamage).ApplyTo(damage);
                        var protection = LoaServices.Modifiers.Calculate(StatKeys.ProtectionCompanionDamage);
                        if (!protection.IsEmpty && CampaignTraitCombat.IsProtectionBattle(MobileParty.MainParty?.MapEvent))
                        {
                            damage = protection.ApplyTo(damage);
                        }
                    }
                    else if (hero.HeroObject == Hero.MainHero)
                    {
                        // The missile record carries arrows and bolts, even after the archer switches weapons.
                        var skill = collisionData.IsMissile && weaponClass == WeaponClass.Arrow ? "Bow"
                            : collisionData.IsMissile && weaponClass == WeaponClass.Bolt ? "Crossbow"
                            : attackInformation.AttackerWeapon.CurrentUsageItem?.RelevantSkill?.StringId;
                        var artifactDamage = StatKeys.WeaponDamageOf(skill);
                        if (artifactDamage != null)
                        {
                            damage = LoaServices.Modifiers.Calculate(artifactDamage).ApplyTo(damage);
                        }

                        if (ArtifactWeaponUsage.Family(weaponClass) is string family)
                        {
                            damage = LoaServices.Modifiers.Calculate(ArtifactWeapons.Stat(family, "damage")).ApplyTo(damage);
                        }

                        if (!collisionData.IsMissile && weaponClass is WeaponClass.OneHandedSword or WeaponClass.TwoHandedSword)
                        {
                            damage = LoaServices.Modifiers.Calculate(StatKeys.SwordDamage).ApplyTo(damage);
                        }
                        else if (collisionData.IsMissile && weaponClass is WeaponClass.Arrow or WeaponClass.Bolt
                            or WeaponClass.ThrowingAxe or WeaponClass.ThrowingKnife or WeaponClass.Javelin
                            or WeaponClass.Bow or WeaponClass.Crossbow)
                        {
                            damage = LoaServices.Modifiers.Calculate(StatKeys.PersonalRangedDamage).ApplyTo(damage);
                        }
                    }
                }

                // Combat officers: melee damage by the weapon's skill, for everyone in the player's party.
                if (!attackInformation.IsAttackerAgentMount && !collisionData.IsMissile
                    && attackInformation.AttackerAgentOrigin?.BattleCombatant == player
                    && attackInformation.AttackerWeapon.CurrentUsageItem?.RelevantSkill is SkillObject weaponSkill
                    && (collisionData.StrikeType == (int)StrikeType.Swing || collisionData.StrikeType == (int)StrikeType.Thrust))
                {
                    damage *= PartyCombat.MeleeFactor(LoaServices.Modifiers, weaponSkill.StringId, collisionData.StrikeType == (int)StrikeType.Swing);
                }

                if (MobileParty.MainParty?.MapEvent?.IsFieldBattle == true)
                {
                    var terrain = CampaignTraitCombat.Terrain;
                    if (!attackInformation.IsAttackerAgentMount && attackInformation.AttackerAgentOrigin?.BattleCombatant == player)
                    {
                        damage *= TerrainCombat.DealtFactor(LoaServices.Modifiers, terrain);
                    }

                    if (!attackInformation.IsVictimAgentMount && attackInformation.VictimAgentOrigin?.BattleCombatant == player)
                    {
                        damage *= TerrainCombat.TakenFactor(LoaServices.Modifiers, terrain);
                    }
                }

                if (MobileParty.MainParty?.MapEvent?.IsNavalMapEvent == true)
                {
                    if (!attackInformation.IsAttackerAgentMount
                        && PlayerTroop(attackInformation.AttackerAgentCharacter, attackInformation.AttackerAgentOrigin, player) != null)
                    {
                        damage = LoaServices.Modifiers.Calculate(StatKeys.NavalTroopDamage).ApplyTo(damage);
                    }

                    if (!attackInformation.IsVictimAgentMount
                        && PlayerTroop(attackInformation.VictimAgentCharacter, attackInformation.VictimAgentOrigin, player) != null)
                    {
                        damage = LoaServices.Modifiers.Calculate(StatKeys.NavalTroopDamageTaken).ApplyTo(damage);
                    }
                }

                if (!attackInformation.IsVictimAgentMount
                    && PlayerTroop(attackInformation.VictimAgentCharacter, attackInformation.VictimAgentOrigin, player) is { } victim)
                {
                    damage *= TroopCombat.TakenFactor(LoaServices.Modifiers, victim.IsMounted, victim.IsRanged, victim.Tier, LoaServices.IsPlayerBanditTroop(victim.StringId, victim.Occupation == Occupation.Bandit));
                    if (victim.Tier <= 2)
                    {
                        damage = LoaServices.Modifiers.Calculate(StatKeys.RecruitDamageTaken).ApplyTo(damage);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Camp", "Failed to add LOA bonuses to troop damage", ex);
                }
            }

            return Math.Max(0f, damage);
        }

        // A troop, not a hero, fighting for the player's own party.
        private static CharacterObject? PlayerTroop(BasicCharacterObject? character, IAgentOriginBase? origin, PartyBase player) =>
            character is CharacterObject troop && !troop.IsHero && origin?.BattleCombatant == player ? troop : null;

        public override bool IsDamageIgnored(in AttackInformation attackInformation, in AttackCollisionData collisionData) =>
            BaseModel.IsDamageIgnored(in attackInformation, in collisionData);

        public override float ApplyDamageAmplifications(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) =>
            BaseModel.ApplyDamageAmplifications(in attackInformation, in collisionData, baseDamage);

        public override float ApplyDamageScaling(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) =>
            BaseModel.ApplyDamageScaling(in attackInformation, in collisionData, baseDamage);

        public override float ApplyDamageReductions(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) =>
            BaseModel.ApplyDamageReductions(in attackInformation, in collisionData, baseDamage);

        public override void DecideMissileWeaponFlags(Agent attackerAgent, in MissionWeapon missileWeapon, ref WeaponFlags missileWeaponFlags) =>
            BaseModel.DecideMissileWeaponFlags(attackerAgent, in missileWeapon, ref missileWeaponFlags);

        public override void CalculateDefendedBlowStunMultipliers(Agent attackerAgent, Agent defenderAgent, CombatCollisionResult collisionResult, WeaponComponentData attackerWeapon, WeaponComponentData defenderWeapon, ref float attackerStunPeriod, ref float defenderStunPeriod) =>
            BaseModel.CalculateDefendedBlowStunMultipliers(attackerAgent, defenderAgent, collisionResult, attackerWeapon, defenderWeapon, ref attackerStunPeriod, ref defenderStunPeriod);

        public override float CalculateStaggerThresholdDamage(Agent defenderAgent, in Blow blow) =>
            BaseModel.CalculateStaggerThresholdDamage(defenderAgent, in blow);

        public override float CalculateAlternativeAttackDamage(in AttackInformation attackInformation, in AttackCollisionData collisionData, WeaponComponentData weapon) =>
            BaseModel.CalculateAlternativeAttackDamage(in attackInformation, in collisionData, weapon);

#if GAME_1_4
        public override float CalculatePassiveAttackDamage(BasicCharacterObject attackerCharacter, in AttackCollisionData collisionData, float baseDamage) =>
            BaseModel.CalculatePassiveAttackDamage(attackerCharacter, in collisionData, baseDamage);
#else
        public override float CalculatePassiveAttackDamage(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) =>
            BaseModel.CalculatePassiveAttackDamage(in attackInformation, in collisionData, baseDamage);
#endif

        public override MeleeCollisionReaction DecidePassiveAttackCollisionReaction(Agent attacker, Agent defender, bool isFatalHit) =>
            BaseModel.DecidePassiveAttackCollisionReaction(attacker, defender, isFatalHit);

        public override void DecideWeaponCollisionReaction(in Blow registeredBlow, in AttackCollisionData collisionData, Agent attacker, Agent defender, in MissionWeapon attackerWeapon, bool isFatalHit, bool isShruggedOff, float momentumRemaining, out MeleeCollisionReaction colReaction) =>
            BaseModel.DecideWeaponCollisionReaction(in registeredBlow, in collisionData, attacker, defender, in attackerWeapon, isFatalHit, isShruggedOff, momentumRemaining, out colReaction);

        public override float CalculateShieldDamage(in AttackInformation attackInformation, float baseDamage) =>
            BaseModel.CalculateShieldDamage(in attackInformation, baseDamage);

        public override float CalculateSailFireDamage(Agent attackerAgent, IShipOrigin shipOrigin, float baseDamage, bool damageFromShipMachine) =>
            BaseModel.CalculateSailFireDamage(attackerAgent, shipOrigin, baseDamage, damageFromShipMachine);

        public override float CalculateHullFireDamage(float baseFireDamage, IShipOrigin shipOrigin) =>
            BaseModel.CalculateHullFireDamage(baseFireDamage, shipOrigin);

        public override float GetDamageMultiplierForBodyPart(BoneBodyPartType bodyPart, DamageTypes type, bool isHuman, bool isMissile) =>
            BaseModel.GetDamageMultiplierForBodyPart(bodyPart, type, isHuman, isMissile);

        public override bool CanWeaponIgnoreFriendlyFireChecks(WeaponComponentData weapon) =>
            BaseModel.CanWeaponIgnoreFriendlyFireChecks(weapon);

        public override bool CanWeaponDealSneakAttack(in AttackInformation attackInformation, WeaponComponentData weapon) =>
            BaseModel.CanWeaponDealSneakAttack(in attackInformation, weapon);

        public override bool CanWeaponDismount(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) =>
            BaseModel.CanWeaponDismount(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override bool CanWeaponKnockback(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) =>
            BaseModel.CanWeaponKnockback(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override bool CanWeaponKnockDown(Agent attackerAgent, Agent victimAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) =>
            BaseModel.CanWeaponKnockDown(attackerAgent, victimAgent, attackerWeapon, in blow, in collisionData);

        public override bool DecideCrushedThrough(Agent attackerAgent, Agent defenderAgent, float totalAttackEnergy, Agent.UsageDirection attackDirection, StrikeType strikeType, WeaponComponentData defendItem, bool isPassiveUsageHit) =>
            BaseModel.DecideCrushedThrough(attackerAgent, defenderAgent, totalAttackEnergy, attackDirection, strikeType, defendItem, isPassiveUsageHit);

        public override float CalculateRemainingMomentum(float originalMomentum, in Blow b, in AttackCollisionData collisionData, Agent attacker, Agent victim, in MissionWeapon attackerWeapon, bool isCrushThrough) =>
            BaseModel.CalculateRemainingMomentum(originalMomentum, in b, in collisionData, attacker, victim, in attackerWeapon, isCrushThrough);

        public override bool DecideAgentShrugOffBlow(Agent victimAgent, in AttackCollisionData collisionData, in Blow blow) =>
            BaseModel.DecideAgentShrugOffBlow(victimAgent, in collisionData, in blow);

        public override bool DecideAgentDismountedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow) =>
            BaseModel.DecideAgentDismountedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

        public override bool DecideAgentKnockedBackByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow) =>
            BaseModel.DecideAgentKnockedBackByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

        public override bool DecideAgentKnockedDownByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow) =>
            BaseModel.DecideAgentKnockedDownByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

        public override bool DecideMountRearedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow) =>
            BaseModel.DecideMountRearedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

        public override bool ShouldMissilePassThroughAfterShieldBreak(Agent attackerAgent, WeaponComponentData attackerWeapon) =>
            BaseModel.ShouldMissilePassThroughAfterShieldBreak(attackerAgent, attackerWeapon);

        public override float GetDismountPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) =>
            BaseModel.GetDismountPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override float GetKnockBackPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) =>
            BaseModel.GetKnockBackPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override float GetKnockDownPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow, in AttackCollisionData collisionData) =>
            BaseModel.GetKnockDownPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override float GetHorseChargePenetration() =>
            BaseModel.GetHorseChargePenetration();
    }
}
