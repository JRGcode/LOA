using System;
using System.Collections.Generic;
using HarmonyLib;
using LOA.Services;
using LOA.Systems.Provisions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Localization;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// Postfix on CampaignUIHelper.GetPartyFoodTooltip: while provisions replace food, the map bar's food
    /// tooltip lists provisions, capacity, days left and what changes the use, instead of food items.
    /// Why a patch: the tooltip is built by this static helper from the party's food items; no game model,
    /// campaign event or behaviour supplies it. The postfix replaces the result only when provisions apply.
    /// Checked against refs/1.5.7: ViewModelCollection/CampaignUIHelper.cs (GetPartyFoodTooltip, the
    /// TooltipProperty title and empty-line forms it uses).
    /// </summary>
    internal static class PartyFoodTooltipPatch
    {
        private const string SystemName = "Provisions";
        private static bool _loggedFailure;

        public static void Apply(Harmony harmony) =>
            LoaPatches.TryPostfix(harmony, SystemName, AccessTools.Method(typeof(CampaignUIHelper), nameof(CampaignUIHelper.GetPartyFoodTooltip)),
                "CampaignUIHelper.GetPartyFoodTooltip", typeof(PartyFoodTooltipPatch), nameof(Postfix));

        public static void Postfix(MobileParty mainParty, ref List<TooltipProperty> __result)
        {
            try
            {
                if (!Upkeep.ProvisionsApply(mainParty))
                {
                    return;
                }

                var service = LoaServices.Provisions;
                var list = new List<TooltipProperty>
                {
                    new TooltipProperty(new TextObject("{=loa_provisions_tooltip_title}Provisions").ToString(),
                        service.Store.Whole + " / " + service.Capacity, 0, onlyShowWhenExtended: false, TooltipProperty.TooltipPropertyFlags.Title),
                };

                foreach (var line in ProvisionTexts.UseLines(service).Split('\n'))
                {
                    list.Add(new TooltipProperty(line, string.Empty, 0));
                }

                list.Add(new TooltipProperty(string.Empty, string.Empty, -1, false));
                list.Add(new TooltipProperty(ProvisionTexts.CampLine(service).ToString(), string.Empty, 0));
                __result = list;
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to build the provisions tooltip; the food tooltip shows instead", ex);
                }
            }
        }
    }
}
