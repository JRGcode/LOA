using System;
using HarmonyLib;
using LOA.Services;
using LOA.Services.Spawning;
using SandBox.ViewModelCollection.Nameplate;
using TaleWorlds.Library;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// Postfix on PartyNameplateVM.RefreshBinding: parties LOA spawned (contract caravans, raiders, wanted outlaws)
    /// get their own nameplate colour on the map, gold when friendly and violet when hostile, so the player can tell
    /// them from the game's own parties.
    /// Why a patch: the nameplate colour is worked out from diplomacy inside PartyNameplateVM (RefreshDynamicProperties
    /// sets _factionColorBind from NegativeIndicator, PositiveIndicator and the rest) and copied to FactionColor in
    /// RefreshBinding. No game model, campaign event or behaviour sets it. The postfix only overwrites FactionColor
    /// after vanilla has run, for parties in the spawn registry, and does nothing when the switch is off.
    /// RefreshBinding runs every frame for every nameplate, so the check is a dictionary lookup and two string compares.
    /// Checked against refs/1.5.7: SandBox.ViewModelCollection.Nameplate/PartyNameplateVM.cs (Party, RefreshBinding,
    /// NegativeIndicator, NegativeArmyIndicator) and NameplateVM.cs (FactionColor).
    /// </summary>
    internal static class SpawnedPartyNameplatePatch
    {
        private const string SystemName = "Spawner";
        private static readonly string FriendlyColour = Color.FromUint(SpawnedPartyColours.Friendly).ToString();
        private static readonly string HostileColour = Color.FromUint(SpawnedPartyColours.Hostile).ToString();
        private static bool _loggedFailure;

        public static void Apply(Harmony harmony)
        {
            LoaPatches.TryPostfix(harmony, SystemName, AccessTools.Method(typeof(PartyNameplateVM), nameof(PartyNameplateVM.RefreshBinding)),
                "PartyNameplateVM.RefreshBinding", typeof(SpawnedPartyNameplatePatch), nameof(Postfix));
        }

        public static void Postfix(PartyNameplateVM __instance)
        {
            try
            {
                var id = __instance?.Party?.StringId;
                if (id == null || !LoaServices.Settings.ContractPartyColours || !LoaServices.TryGetSpawnRegistry(out var registry)
                    || registry.Count == 0)
                {
                    return;
                }

                var colour = __instance!.FactionColor;
                var hostile = colour == PartyNameplateVM.NegativeIndicator || colour == PartyNameplateVM.NegativeArmyIndicator;
                var pick = SpawnedPartyColours.Pick(true, registry.Find(id) != null, hostile);
                if (pick != null)
                {
                    __instance.FactionColor = pick == SpawnedPartyColours.Hostile ? HostileColour : FriendlyColour;
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to colour a spawned party's nameplate", ex);
                }
            }
        }
    }
}
