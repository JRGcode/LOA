using HarmonyLib;
using LOA.Services;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// RecruitmentCampaignBehavior.CheckRecruiting directly draws from the tavern's stock for AI lord parties.
    /// The volunteer model only covers notables. There is no model or event that can veto the tavern purchase.
    /// Skip the settlement recruitment pass for LOA companies with the bands and recruitment lockdown switches on.
    /// </summary>
    internal static class NpcSettlementRecruitmentPatch
    {
        public static void Apply(Harmony harmony)
        {
            var target = AccessTools.Method(typeof(RecruitmentCampaignBehavior), "CheckRecruiting", new[] { typeof(MobileParty), typeof(Settlement) });
            if (target == null)
            {
                LoaLog.Warn("Recruitment", "CheckRecruiting was unavailable; NPC settlement recruitment stays vanilla");
                return;
            }

            harmony.Patch(target, prefix: new HarmonyMethod(AccessTools.Method(typeof(NpcSettlementRecruitmentPatch), nameof(Prefix))));
        }

        public static bool Prefix(MobileParty __0) => !GameClans.ClosesNpcSettlementRecruitment(__0?.Party);
    }
}
