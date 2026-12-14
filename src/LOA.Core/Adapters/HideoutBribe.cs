using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Adapters
{
    /// <summary>
    /// The hideout approach. The encounter is closed once the event window has, as the hideout menu's own Leave does
    /// (PlayerEncounter.Finish, HideoutCampaignBehavior in refs/1.5.7). Nothing is saved.
    /// </summary>
    internal static class HideoutBribe
    {
        public const string MenuId = "hideout_place";
        private static bool _leaving;

        public static bool AtHideout => Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId == MenuId
            && Settlement.CurrentSettlement?.IsHideout == true;

        public static bool Leave()
        {
            if (Settlement.CurrentSettlement is not { IsHideout: true } hideout)
            {
                return false;
            }

            if (LoaServices.Settings.ContractsEnabled)
            {
                LoaServices.Contracts.FailHideout(hideout.StringId);
            }

            _leaving = true;
            return true;
        }

        public static void Reset() => _leaving = false;

        /// <summary>Closes the encounter if the player agreed to go. True while it did.</summary>
        public static bool TryLeave()
        {
            if (!_leaving)
            {
                return false;
            }

            _leaving = false;
            if (PlayerEncounter.Current != null && Settlement.CurrentSettlement?.IsHideout == true)
            {
                PlayerEncounter.Finish();
            }

            return true;
        }
    }
}
