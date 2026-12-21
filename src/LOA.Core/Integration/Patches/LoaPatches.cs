using System;
using HarmonyLib;
using LOA.Services;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// Applies LOA's Harmony patches once, when the first game has initialized (GameTexts must exist first). Each patch finds its target by name through
    /// AccessTools first; a missing target is logged and that patch's feature stays off, and LOA keeps running.
    /// Harmony itself comes from the Bannerlord.Harmony module, a dependency in SubModule.xml.
    /// </summary>
    internal static class LoaPatches
    {
        private const string HarmonyId = "loa";
        private static bool _applied;

        public static void Apply()
        {
            if (_applied)
            {
                return;
            }

            _applied = true;
            Harmony harmony;
            try
            {
                harmony = new Harmony(HarmonyId);
            }
            catch (Exception ex)
            {
                LoaLog.Error("Core", "Harmony is not available; LOA's patches are off", ex);
                return;
            }

            ApplyOne("MapFoodInfoPatch", () => MapFoodInfoPatch.Apply(harmony));
            ApplyOne("PartyFoodTooltipPatch", () => PartyFoodTooltipPatch.Apply(harmony));
            ApplyOne("SpawnedPartyNameplatePatch", () => SpawnedPartyNameplatePatch.Apply(harmony));
            ApplyOne("NpcSettlementRecruitmentPatch", () => NpcSettlementRecruitmentPatch.Apply(harmony));
            ApplyOne("PartyHeroSkillPatch", () => PartyHeroSkillPatch.Apply(harmony));
#if !GAME_1_4
            // 1.4.x has no incident hint tree to patch, so the troop-effects patch is a 1.5 feature.
            ApplyOne("IncidentTroopEffectsPatch", () => IncidentTroopEffectsPatch.Apply(harmony));
#endif
            ApplyOne("MapIncidentWindowPatch", () => MapIncidentWindowPatch.Apply(harmony));
        }

        // Runs while the game loads, so one failing patch is logged and skipped, never thrown.
        private static void ApplyOne(string name, Action apply)
        {
            try
            {
                apply();
            }
            catch (Exception ex)
            {
                LoaLog.Error("Core", $"Failed to apply {name}; that feature is off", ex);
            }
        }

        /// <summary>Patches one method with a prefix, or logs why not. True if the patch is in.</summary>
        internal static bool TryPrefix(Harmony harmony, string system, System.Reflection.MethodBase? target, string targetName, Type patchType, string prefixName)
        {
            if (target == null)
            {
                LoaLog.Warn(system, $"Patch target {targetName} not found in this game version; that part of {system} is off");
                return false;
            }

            try
            {
                harmony.Patch(target, prefix: new HarmonyMethod(AccessTools.Method(patchType, prefixName)));
                LoaLog.Info(system, $"Patched {targetName}");
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(system, $"Failed to patch {targetName}; that part of {system} is off", ex);
                return false;
            }
        }

        /// <summary>Patches one method with a postfix, or logs why not. True if the patch is in.</summary>
        internal static bool TryPostfix(Harmony harmony, string system, System.Reflection.MethodBase? target, string targetName, Type patchType, string postfixName)
        {
            if (target == null)
            {
                LoaLog.Warn(system, $"Patch target {targetName} not found in this game version; that part of {system} is off");
                return false;
            }

            try
            {
                harmony.Patch(target, postfix: new HarmonyMethod(AccessTools.Method(patchType, postfixName)));
                LoaLog.Info(system, $"Patched {targetName}");
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(system, $"Failed to patch {targetName}; that part of {system} is off", ex);
                return false;
            }
        }
    }
}
