using System;
using HarmonyLib;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using SandBox.GameComponents;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// Combat officers: the party_hero_skill_* stats raise the weapon skills of the heroes in the player's party in
    /// battle. Why a patch: SandboxAgentStatCalculateModel works out swing speed, accuracy, weapon damage and riding
    /// from its own GetEffectiveSkill (this.GetEffectiveSkill inside UpdateHumanStats, UpdateHorseStats and
    /// GetWeaponDamageMultiplier), so a wrapping AgentStatCalculateModel never sees those calls, and no campaign
    /// event or other model sets a hero's battle skill. A postfix on that one method reaches every caller, the game's
    /// own and the outside ones (Agent.GetWeaponInaccuracy, Agent.CheckSkillForMounting), and only adds to its result.
    /// Checked against refs/1.5.7 SandBox/SandBox.GameComponents/SandboxAgentStatCalculateModel.cs (GetEffectiveSkill,
    /// overriding the virtual AgentStatCalculateModel.GetEffectiveSkill). An overhaul whose own model does not derive
    /// from Sandbox's leaves these stats without effect in battle.
    /// </summary>
    internal static class PartyHeroSkillPatch
    {
        private const string SystemName = "Camp";
        private static bool _loggedFailure;

        public static void Apply(Harmony harmony)
        {
            var target = AccessTools.Method(typeof(SandboxAgentStatCalculateModel), nameof(SandboxAgentStatCalculateModel.GetEffectiveSkill),
                new[] { typeof(Agent), typeof(SkillObject) });
            LoaPatches.TryPostfix(harmony, SystemName, target, "SandboxAgentStatCalculateModel.GetEffectiveSkill", typeof(PartyHeroSkillPatch), nameof(Postfix));
        }

        public static void Postfix(Agent agent, SkillObject skill, ref int __result)
        {
            if (!LoaServices.IsReady || Campaign.Current == null || skill == null || agent == null)
            {
                return;
            }

            try
            {
                if (agent.Character is CharacterObject { IsHero: true } character && agent.Origin?.BattleCombatant is PartyBase party && party == PartyBase.MainParty)
                {
                    __result = PartyCombat.HeroSkill(LoaServices.Modifiers, skill.StringId, __result);
                    if (character.HeroObject == Hero.MainHero)
                    {
                        var index = agent.GetPrimaryWieldedItemIndex();
                        var weapon = index == EquipmentIndex.None ? null : agent.Equipment[index].CurrentUsageItem;
                        if (weapon?.RelevantSkill == skill && ArtifactWeaponUsage.Family(weapon.WeaponClass) is string family)
                        {
                            var adjusted = LoaServices.Modifiers.Calculate(ArtifactWeapons.Stat(family, "skill")).ApplyTo(__result);
                            __result = Math.Max(0, (int)Math.Round(adjusted));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to add LOA's skill bonus to a party hero", ex);
                }
            }
        }
    }
}
