using System;
using LOA.Services;
using LOA.Systems.Bands;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Camp
{
    /// <summary>
    /// U01: the camp and bands screen, a window over the map. A map view with its own Gauntlet layer, as vanilla's
    /// GauntletMarriageOfferPopupView does in refs/1.5.7 (SandBox.GauntletUI.Map): the layer takes focus and all
    /// input, time stops and is locked while it is open, and Esc or the close button closes it. X opens it wherever
    /// the map shows, as do the camp menu and loa.camp_screen. When the camp can't act (a battle, another menu, a
    /// prisoner), the screen still opens, but its buttons are greyed out and say why (<see cref="WhyBlocked"/>).
    /// The camp menu stays as the fallback when the Camp screen switch is off.
    /// </summary>
    public sealed class CampScreenView : MapView
    {
        private const string SystemName = "Bands";
        private const string MovieName = "LoaCampScreen";

        private CampScreenVM? _dataSource;
        private GauntletLayer? _layer;
        private GauntletMovieIdentifier? _movie;
        private CampaignTimeControlMode _previousTimeMode;
        private bool _closing;

        /// <summary>Why the screen can't open now, or null if it can: it needs the switch on, a campaign and the map.</summary>
        public static string? WhyClosed()
        {
            if (!LoaServices.Settings.CampScreenEnabled)
            {
                return "The camp screen is switched off in Mod Options.";
            }

            if (!LoaServices.Settings.BandsEnabled)
            {
                return "Bands are switched off in Mod Options.";
            }

            if (!LoaServices.IsReady || Campaign.Current == null)
            {
                return "No campaign is running.";
            }

            if (!(ScreenManager.TopScreen is MapScreen))
            {
                return "The map is not showing.";
            }

            return null;
        }

        /// <summary>
        /// Why the camp's buttons are greyed out now, or null if they work: the camp menu's rules, except that the
        /// camp menu itself may be open under the screen.
        /// </summary>
        public static string? WhyBlocked()
        {
            // CampMenu.WhyClosed checks for an open menu last, so that reason means every other rule passed.
            var reason = CampMenu.WhyClosed();
            return reason == CampMenu.OtherMenuOpen && Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId == CampMenu.MenuId
                ? null
                : reason;
        }

        /// <summary>
        /// C14: why artifact and path buttons are greyed out now, or null if they work. These are the adventurer's
        /// own, not the camp's, so a town or another menu doesn't stop them (repairs need a town); only no campaign,
        /// captivity, or a battle or siege does.
        /// </summary>
        public static string? WhyPersonalBlocked()
        {
            if (!LoaServices.IsReady || Campaign.Current == null || Hero.MainHero == null || MobileParty.MainParty == null)
            {
                return new TextObject("{=loa_camp_screen_personal_no_campaign}No campaign is running.").ToString();
            }

            if (Hero.MainHero.IsPrisoner)
            {
                return new TextObject("{=loa_camp_screen_personal_prisoner}You are a prisoner.").ToString();
            }

            if (MobileParty.MainParty.MapEvent != null || MobileParty.MainParty.SiegeEvent != null)
            {
                return new TextObject("{=loa_camp_screen_personal_battle}You are in a battle or a siege.").ToString();
            }

            return null;
        }

        /// <summary>The one decision a landed lord can still take: giving up their holdings.</summary>
        internal const string AbandonRealmDecisionId = "loa:abandon_realm";

        /// <summary>
        /// Why a landed lord (a vassal, with fiefs or without, or a ruler) can't use the personal tabs, or null for an
        /// adventurer company. Decisions, secrets and artifacts are the road's own, so they lock with the camp; only
        /// <see cref="AbandonRealmDecisionId"/> stays open, as the way back to the road.
        /// </summary>
        public static string? WhyLandedLocked() =>
            LoaServices.IsReady && LoaServices.LandingOrNull is { Enabled: true, IsAdventurer: false }
                ? new TextObject("{=loa_camp_screen_personal_landed}You are sworn to a lord's duties.").ToString()
                : null;

        /// <summary>True while the screen is open.</summary>
        public static bool IsOpen => (ScreenManager.TopScreen as MapScreen)?.GetMapView<CampScreenView>() != null;

        /// <summary>Closes the screen if it is open, as its close button does. Activities use it to show the planning map.</summary>
        internal static void CloseIfOpen() => MapScreen.Instance?.GetMapView<CampScreenView>()?.Close();

        internal static void RefreshOpen() => MapScreen.Instance?.GetMapView<CampScreenView>()?._dataSource?.Refresh();

        /// <summary>
        /// Opens the screen over the map if it can, on the Purpose tab when <paramref name="showPurpose"/> is true.
        /// Returns why not, or null once it is open.
        /// </summary>
        public static string? TryOpen(bool showPurpose = false)
        {
            try
            {
                var reason = WhyClosed();
                if (reason != null)
                {
                    return reason;
                }

                var map = (MapScreen)ScreenManager.TopScreen;
                if (map.GetMapView<CampScreenView>() == null)
                {
                    map.AddMapView<CampScreenView>();
                }

                // AddMapView builds the layout before it returns (refs/1.5.7 MapScreen.AddMapView), so the tabs are there.
                if (showPurpose)
                {
                    map.GetMapView<CampScreenView>()?._dataSource?.ExecuteShowPurpose();
                }

                return null;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not open the camp screen; the camp menu still works", ex);
                return "The camp screen failed to open. See LOA.log.";
            }
        }

        protected override void CreateLayout()
        {
            base.CreateLayout();
            try
            {
                _dataSource = new CampScreenVM(Close, WhyBlocked, WhyPersonalBlocked);
                _layer = new GauntletLayer("LoaCampScreen", 203);
                Layer = _layer;
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                _layer.InputRestrictions.SetInputRestrictions();
                _layer.IsFocusLayer = true;
                ScreenManager.TrySetFocus(_layer);
                _movie = _layer.LoadMovie(MovieName, _dataSource);
                MapScreen.AddLayer(_layer);

                _previousTimeMode = Campaign.Current.TimeControlMode;
                Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
                Campaign.Current.SetTimeControlModeLock(true);
                UISoundsHelper.PlayUISound("event:/ui/panels/panel_party_open");
                LoaLog.Info(SystemName, "Opened the camp screen");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The camp screen failed to build; closing it", ex);
                Close();
            }
        }

        protected override void OnFrameTick(float dt)
        {
            base.OnFrameTick(dt);
            HandleInput();
        }

        protected override void OnMenuModeTick(float dt)
        {
            base.OnMenuModeTick(dt);
            HandleInput();
        }

        protected override void OnIdleTick(float dt)
        {
            base.OnIdleTick(dt);
            HandleInput();
        }

        protected override bool IsEscaped()
        {
            // The encyclopedia, opened from a favour's portrait, closes on Esc before the screen does.
            if (MapScreen?.EncyclopediaScreenManager?.IsEncyclopediaOpen != true)
            {
                Close();
            }

            return true;
        }

        protected override bool IsOpeningEscapeMenuOnFocusChangeAllowed() => false;

        protected override void OnFinalize()
        {
            try
            {
                if (_layer != null)
                {
                    if (_movie != null)
                    {
                        _layer.ReleaseMovie(_movie);
                    }

                    _layer.IsFocusLayer = false;
                    ScreenManager.TryLoseFocus(_layer);
                    MapScreen.RemoveLayer(_layer);
                }

                _dataSource?.OnFinalize();
                if (Campaign.Current != null)
                {
                    Campaign.Current.SetTimeControlModeLock(false);
                    Campaign.Current.TimeControlMode = _previousTimeMode;
                }

                // The camp menu under the screen shows the new state.
                CampMenu.Refresh();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The camp screen failed to close cleanly", ex);
            }

            _movie = null;
            _dataSource = null;
            _layer = null;
            Layer = null;
            base.OnFinalize();
        }

        private void HandleInput()
        {
            try
            {
                // Batch 3: a favour's portrait opens the encyclopedia over the screen; Esc closes that first.
                // MapScreen.EncyclopediaScreenManager.IsEncyclopediaOpen, checked against refs/1.5.7.
                if (MapScreen?.EncyclopediaScreenManager?.IsEncyclopediaOpen == true)
                {
                    return;
                }

                if (_layer != null && !_closing && _layer.Input.IsHotKeyReleased("Exit"))
                {
                    UISoundsHelper.PlayUISound("event:/ui/default");
                    Close();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The camp screen's input check failed; closing it", ex);
                Close();
            }
        }

        private void Close()
        {
            if (_closing)
            {
                return;
            }

            _closing = true;
            try
            {
                MapScreen.RemoveMapView(this);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not remove the camp screen", ex);
            }
        }
    }
}
