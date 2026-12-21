using System;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using LOA.UI.Camp;
using SandBox.View.Map;
using SandBox.View.Map.Navigation;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.ScreenSystem;

namespace LOA.Integration
{
    /// <summary>
    /// Batch 5: the Camp button on the map's bottom bar, just before its last button, so the bar keeps its curved end. It opens what X
    /// opens (<see cref="CampHotkey.Open"/>) and shows the bar's red "!" while artifact commission requests wait in
    /// the camp. The bar reads IsActive, HasAlert and Permission every frame (refs/1.5.7
    /// MapNavigationVM.Tick, MapNavigationItemVM.RefreshStates), so those are worked out at most four times a second.
    /// The commission state belongs to the commissions feature and is only read here.
    /// </summary>
    internal sealed class CampMapButton : INavigationElement
    {
        public const string Id = "loa_camp";
        private const string SystemName = "Camp";
        // The bar's own icon (docs/art-needed.md row 174); the camp tab's picture stands in until it is painted.
        private const string IconPath = "LOA/LoaArt/ui/mapbar_camp";
        private const string FallbackIconPath = "LOA/LoaArt/ui/tab_camp";
        private const int RefreshMilliseconds = 250;

        private static bool _failed;

        private readonly MapNavigationHandler? _handler;
        private int _refreshedAt;
        private bool _hasRefreshed;
        private NavigationPermissionItem _permission;
        private int _waiting;
        private int _expiring;
        private const int ArtifactWarningDays = 3;

        private CampMapButton(MapNavigationHandler? handler)
        {
            _handler = handler;
        }

        public string StringId => Id;

        public NavigationPermissionItem Permission
        {
            get
            {
                Refresh();
                return _permission;
            }
        }

        public bool IsLockingNavigation => false;

        public bool IsActive => CampScreenView.IsOpen;

        public bool HasAlert
        {
            get
            {
                Refresh();
                return _waiting > 0 || _expiring > 0;
            }
        }

        public TextObject Tooltip
        {
            get
            {
                var text = GameTexts.FindText("str_hotkey_with_hint");
                text.SetTextVariable("TEXT", new TextObject("{=loa_camp_button_tooltip}Camp").ToString());
                text.SetTextVariable("HOTKEY", CampHotkey.Key.ToString());
                return text;
            }
        }

        public TextObject AlertTooltip
        {
            get
            {
                Refresh();
                var commissions = new TextObject("{=loa_camp_button_alert}Artifact commission requests are waiting in camp: {COUNT}")
                    .SetTextVariable("COUNT", _waiting);
                var wear = new TextObject("{=loa_camp_button_artifact_wear}Equipped artifacts expected to break within {DAYS} days: {COUNT}")
                    .SetTextVariable("DAYS", ArtifactWarningDays).SetTextVariable("COUNT", _expiring);
                if (_waiting == 0)
                {
                    return wear;
                }

                return _expiring == 0 ? commissions : new TextObject("{=loa_camp_button_alert_both}{COMMISSIONS}\n{WEAR}")
                    .SetTextVariable("COMMISSIONS", commissions).SetTextVariable("WEAR", wear);
            }
        }

        /// <summary>Adds the button to a map screen's bar. Called from ScreenManager.OnPushScreen, after the bar is built.</summary>
        public static void AttachTo(ScreenBase screen)
        {
            if (_failed || !(screen is MapScreen map) || Campaign.Current == null || !LoaServices.IsReady
                || !LoaServices.Settings.CampMapButtonEnabled)
            {
                return;
            }

            try
            {
                var art = LoaArtCache.Get(LoaArtCache.Exists(IconPath) ? IconPath : FallbackIconPath);
                var icon = art == null ? null : new LoaTextureSprite(Id, art);
                if (MapBarButtons.TryAdd(map, new CampMapButton(MapBarButtons.Handler(map)), icon))
                {
                    LoaLog.Info(SystemName, "Camp button added to the map bar");
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                LoaLog.Error(SystemName, "Could not add the camp button to the map bar; X still opens the camp", ex);
            }
        }

        public void OpenView()
        {
            try
            {
                var map = MapScreen.Instance;
                if (map == null || !CampHotkey.Usable || CampScreenView.IsOpen)
                {
                    return;
                }

                var reason = CampHotkey.Open(map);
                if (reason != null)
                {
                    LoaLog.Info(SystemName, $"Camp button: {reason}");
                    CampMenu.Message(new TextObject("{=loa_camp_button_closed}The camp can't be opened right now."));
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The camp button failed to open the camp", ex);
            }
        }

        public void OpenView(params object[] parameters) => OpenView();

        public void GoToLink() => OpenView();

        private void Refresh()
        {
            var now = Environment.TickCount;
            if (_hasRefreshed && unchecked(now - _refreshedAt) < RefreshMilliseconds)
            {
                return;
            }

            _hasRefreshed = true;
            _refreshedAt = now;
            try
            {
                _permission = WorkOutPermission();
                _waiting = WaitingCommissions();
                var artifacts = LoaServices.ArtifactsOrNull;
                _expiring = artifacts?.Enabled == true ? artifacts.State.Equipped.Count(artifact =>
                    !artifact.IsBroken && artifacts.RemainingServiceDays(artifact) <= ArtifactWarningDays) : 0;
            }
            catch (Exception ex)
            {
                // Logged once; the button then stays greyed out rather than failing every frame.
                if (!_failed)
                {
                    LoaLog.Error(SystemName, "The camp button could not check the camp; it is greyed out", ex);
                }

                _failed = true;
                _permission = new NavigationPermissionItem(false, null);
                _waiting = 0;
                _expiring = 0;
            }
        }

        private NavigationPermissionItem WorkOutPermission()
        {
            if (_failed || !CampHotkey.Usable)
            {
                return new NavigationPermissionItem(false, new TextObject("{=loa_camp_button_off}The camp is switched off in LOA's settings."));
            }

            var map = MapScreen.Instance;
            if (map == null || CampScreenView.IsOpen || ScreenManager.TopScreen != map
                || (_handler != null && !MapNavigationHelper.IsNavigationBarEnabled(_handler)))
            {
                return new NavigationPermissionItem(false, null);
            }

            // Only the camp screen opens inside a town or village menu; the camp menus need the open map.
            var lord = LoaServices.Settings.LandingEnabled && !GameClans.IsAdventurer(Clan.PlayerClan);
            var screen = LoaServices.Settings.CampScreenEnabled && LoaServices.Settings.BandsEnabled;
            if (map.IsInMenu && ((lord && !screen) || !LoaServices.Settings.CampScreenEnabled))
            {
                return new NavigationPermissionItem(false, new TextObject("{=loa_camp_button_leave_menu}Leave this menu to open the camp."));
            }

            return new NavigationPermissionItem(true, null);
        }

        private static int WaitingCommissions()
        {
            if (!LoaServices.IsReady || !ArtifactCommissions.Enabled)
            {
                return 0;
            }

            var now = LoaServices.Clock.Now;
            return LoaServices.ArtifactCommissions.Requests.Count(request => request.ExpiresDay > now);
        }
    }
}
