using System;
using LOA.Services;
using LOA.Systems.Camp;
using LOA.UI.Camp;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ScreenSystem;

namespace LOA.Integration
{
    /// <summary>
    /// U01: asks the player to choose the company's purpose. It comes up once per loaded game, a few seconds after
    /// the open map first shows, while the camp applies (Camp and Camp screen switches on, an adventurer) and no
    /// purpose is chosen. "Choose now" opens the camp screen on its Purpose tab; "Later" waits for the next load.
    /// It is vanilla's inquiry popup (refs/1.5.7 TaleWorlds.Library InformationManager.ShowInquiry, InquiryData), not a
    /// map notice: map notices are written into the save (CampaignInformationManager._mapNotices), and this needs
    /// nothing saved. SubModule.OnApplicationTick calls Tick each frame.
    /// </summary>
    internal static class PurposePrompt
    {
        private const string SystemName = "Camp";

        /// <summary>Seconds of open map before it asks, so it doesn't land on top of the game's own start popups.</summary>
        private const float DelaySeconds = 3f;

        // The loaded game it has asked in. Weak, so a game that has been left can be collected.
        private static WeakReference<Campaign>? _askedIn;
        private static float _mapSeconds;
        private static bool _failed;

        public static void Tick(float dt)
        {
            if (_failed)
            {
                return;
            }

            try
            {
                var campaign = Campaign.Current;
                if (campaign == null || !LoaServices.IsReady || AskedIn(campaign) || !MapIsFree())
                {
                    _mapSeconds = 0f;
                    return;
                }

                if (!Wanted())
                {
                    return;
                }

                _mapSeconds += dt;
                if (_mapSeconds < DelaySeconds)
                {
                    return;
                }

                _askedIn = new WeakReference<Campaign>(campaign);
                Show();
            }
            catch (Exception ex)
            {
                // Logged once, then it stays off for the session rather than failing every frame.
                _failed = true;
                LoaLog.Error(SystemName, "The purpose prompt failed and is off until the game restarts", ex);
            }
        }

        /// <summary>True while the camp applies, its screen is on, the company has no purpose yet and no start is still asking its questions.</summary>
        public static bool Wanted() =>
            !LOA.Systems.Starts.StartsBehavior.Busy && LoaServices.Settings.CampScreenEnabled && LoaServices.Settings.BandsEnabled && CampUpgradeMenu.Applies()
            && CampMath.NeedsPurpose(LoaServices.Camp.State.PurposeId, LoaServices.Camp.Purposes.Count);

        /// <summary>Shows the prompt now. loa.purpose_prompt calls this to test it.</summary>
        public static void Show()
        {
            var text = new TextObject("{=loa_camp_purpose_prompt_text}When people see your banner, what would you like them to know you for? Choose a purpose to shape your company's bonuses and the contracts most likely to reach it. Your first choice is free.\n\nIf you need longer to decide, open the Purpose tab of your camp screen ({KEY}) whenever you are ready.")
                .SetTextVariable("KEY", CampHotkey.Key.ToString());
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_camp_purpose_prompt_title}Choose your company's purpose").ToString(),
                text.ToString(),
                true,
                true,
                new TextObject("{=loa_camp_purpose_prompt_choose}Choose now").ToString(),
                new TextObject("{=loa_camp_purpose_prompt_later}Later").ToString(),
                OpenPurposeTab,
                null), pauseGameActiveState: true);
            LoaLog.Info(SystemName, "Asked the player to choose a purpose");
        }

        private static void OpenPurposeTab()
        {
            try
            {
                var reason = CampScreenView.TryOpen(showPurpose: true);
                if (reason != null)
                {
                    LoaLog.Info(SystemName, $"Purpose prompt: the camp screen can't open: {reason}");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The purpose prompt could not open the camp screen", ex);
            }
        }

        private static bool AskedIn(Campaign campaign) =>
            _askedIn != null && _askedIn.TryGetTarget(out var asked) && ReferenceEquals(asked, campaign);

        /// <summary>The open map shows with nothing over it: no menu, conversation, battle, popup or camp screen.</summary>
        internal static bool MapIsFree()
        {
            var map = MapScreen.Instance;
            return map != null && map.IsActive && ScreenManager.TopScreen == map && !map.IsInMenu && map.SceneLayer != null
                && ScreenManager.FocusedLayer == map.SceneLayer && !CampScreenView.IsOpen && !InformationManager.IsAnyInquiryActive()
                && MobileParty.MainParty != null && MobileParty.MainParty.MapEvent == null && Campaign.Current.ConversationManager?.IsConversationInProgress != true;
        }
    }
}
