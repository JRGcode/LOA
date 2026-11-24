using System;
using HarmonyLib;
using LOA.Services;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// Postfix on MapInfoVM.UpdatePlayerInfo: while provisions replace food, the map bar's food number shows
    /// provisions, with the warning when less than a day of marching is left.
    /// Why a patch: the map bar reads MobileParty.Food straight into its private _foodInfo item; no game model,
    /// campaign event or behaviour sets what it shows. A postfix only overwrites three display fields after
    /// vanilla has run, and does nothing when provisions don't apply.
    /// Checked against refs/1.5.7: ViewModelCollection.Map.MapBar/MapInfoVM.cs (_foodInfo, UpdatePlayerInfo)
    /// and MapInfoItemVM.cs (HasWarning, IntValue, Value).
    /// </summary>
    internal static class MapFoodInfoPatch
    {
        private const string SystemName = "Provisions";
        private static AccessTools.FieldRef<MapInfoVM, MapInfoItemVM>? _foodInfo;
        private static bool _loggedFailure;

        public static void Apply(Harmony harmony)
        {
            if (AccessTools.Field(typeof(MapInfoVM), "_foodInfo") == null)
            {
                LoaLog.Warn(SystemName, "MapInfoVM._foodInfo not found in this game version; the map bar keeps showing food");
                return;
            }

            _foodInfo = AccessTools.FieldRefAccess<MapInfoVM, MapInfoItemVM>("_foodInfo");
            LoaPatches.TryPostfix(harmony, SystemName, AccessTools.Method(typeof(MapInfoVM), "UpdatePlayerInfo"),
                "MapInfoVM.UpdatePlayerInfo", typeof(MapFoodInfoPatch), nameof(Postfix));
        }

        public static void Postfix(MapInfoVM __instance)
        {
            try
            {
                if (_foodInfo == null || !Upkeep.ProvisionsApplyToPlayer())
                {
                    return;
                }

                var item = _foodInfo(__instance);
                if (item == null)
                {
                    return;
                }

                var service = LoaServices.Provisions;
                var days = service.DaysLeft;
                item.HasWarning = service.Store.IsEmpty || (days >= 0 && days < 1);
                item.IntValue = service.Store.Whole;
                item.Value = item.IntValue.ToString();
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to show provisions on the map bar", ex);
                }
            }
        }
    }
}
