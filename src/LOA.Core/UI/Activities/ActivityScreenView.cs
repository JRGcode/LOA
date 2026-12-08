using System;
using LOA.Services;
using LOA.Systems.Activities;
using LOA.Systems.Events;
using LOA.UI.Camp;
using LOA.UI.Events;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Activities
{
    /// <summary>
    /// The activity window: once the party rides into the site it holds the player there, as a battle site's search
    /// does, until the outing ends. Time runs while it waits for the next dilemma, so the world goes on around the
    /// party; each dilemma comes up in the same window with time stopped, and the chance of success sits at its foot.
    /// It ends on a conclusion page with what the outing won and a button back to the map.
    /// A map view on every map screen (added from ScreenManager.OnPushScreen) that opens and closes its own Gauntlet
    /// layer. The layer takes focus and blocks input to the map, so the player can't ride off; Esc opens the game's
    /// escape menu while it waits, and continues past an outcome while a dilemma shows. A battle, a conversation, a
    /// menu or captivity closes it, and it opens again once the party is back at the site and free.
    /// Checked in refs/1.5.7: MapView (OnMapScreenUpdate, IsEscaped, IsOpeningEscapeMenuOnFocusChangeAllowed,
    /// OnMainPartyEncounter, OnMapConversationStart), MapScreen (OnFrameTick calls OnMapScreenUpdate every frame;
    /// OpenEscapeMenu, IsEscapeMenuOpened, IsInMenu, AddLayer, RemoveLayer), MapState.OnMapModeTick (the campaign
    /// ticks whatever layer has focus), Campaign.TimeControlMode (ignored while locked) and SetTimeControlModeLock,
    /// GetSimplifiedTimeControlMode (UnstoppablePlay runs even while the party waits), PlayerEncounter.Current,
    /// ConversationManager.IsConversationInProgress, and GauntletLayer.LoadMovie and ReleaseMovie.
    /// </summary>
    public sealed class ActivityScreenView : MapView
    {
        private const string SystemName = ActivityService.SystemName;
        private const string MovieName = "LoaActivityScreen";
        private const string EventMovieName = "LoaActivityEvent";

        /// <summary>How often the service is ticked while the window waits, in seconds.</summary>
        private const float TickGap = 0.25f;

        private const int EscapeGapMs = 250;

        private ActivityScreenVM? _dataSource;
        private GauntletLayer? _layer;
        private GauntletMovieIdentifier? _movie;
        private EventScreenVM? _event;
        private GauntletMovieIdentifier? _eventMovie;
        private PendingEvent? _held;
        private ScreenLayer? _previousFocus;
        private bool _openRequested;
        private bool _broken;
        private float _sinceTick;
        private int _lastEscape;

        private static ActivityScreenView? View => MapScreen.Instance?.GetMapView<ActivityScreenView>();

        /// <summary>True while the window is up.</summary>
        public static bool IsOpen => View?._layer != null;

        /// <summary>True while a dilemma, or the pursuit or outcome event, shows in the window.</summary>
        public static bool IsShowingEvent => View?._event != null;

        /// <summary>The event handed to the window and not shown yet, or null.</summary>
        public static string? HeldEventId => View?._held?.Template.Id;

        /// <summary>Adds the view to a map screen that doesn't have it yet. Called from ScreenManager.OnPushScreen.</summary>
        public static void AttachTo(ScreenBase screen)
        {
            if (!(screen is MapScreen map) || map.GetMapView<ActivityScreenView>() != null)
            {
                return;
            }

            try
            {
                map.AddMapView<ActivityScreenView>();
                LoaLog.Info(SystemName, "Activity window added to the map screen");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not add the activity window; outings can't run this session", ex);
            }
        }

        /// <summary>The party rode into the site: open the window on the next frame, even if the party stopped a little short.</summary>
        public static void RequestOpen()
        {
            var view = View;
            if (view != null)
            {
                view._openRequested = true;
            }
        }

        /// <summary>Hands an event to the open window, which shows it on its next frame. False if it can't take one now.</summary>
        public static bool Offer(PendingEvent pending, out string reason)
        {
            var view = View;
            if (view == null || view._broken || view._layer == null)
            {
                reason = "the activity window is not open";
                return false;
            }

            if (view._held != null || view._event != null)
            {
                reason = "another event is up in the activity window";
                return false;
            }

            view._held = pending;
            reason = string.Empty;
            return true;
        }

        protected override void OnMapScreenUpdate(float dt)
        {
            base.OnMapScreenUpdate(dt);
            if (_broken)
            {
                return;
            }

            try
            {
                if (_layer == null)
                {
                    TryOpen();
                }
                else
                {
                    TickOpen(dt);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The activity window failed and is off this session", ex);
                Close();
                _broken = true;
            }
        }

        protected override bool IsEscaped()
        {
            if (_layer == null)
            {
                return false;
            }

            Escape();
            return true;
        }

        protected override bool IsOpeningEscapeMenuOnFocusChangeAllowed() => _layer == null;

        protected override void OnMainPartyEncounter()
        {
            base.OnMainPartyEncounter();
            Close();
        }

        protected override void OnMapConversationStart()
        {
            base.OnMapConversationStart();
            Close();
        }

        protected override void OnFinalize()
        {
            Close();
            base.OnFinalize();
        }

        private void TryOpen()
        {
            var service = LoaServices.ActivitiesOrNull;
            var run = service?.Run;
            if (service == null || run == null || !run.IsAtSite)
            {
                _openRequested = false;
                return;
            }

            if (Blocker() != null)
            {
                return;
            }

            var distance = LoaServices.ActivityWorldOrNull?.PlayerPosition is LOA.Services.Spawning.MapPoint at ? at.DistanceTo(run.Site) : float.MaxValue;
            var reach = _openRequested ? ActivityService.LeaveRadius : ActivityService.ArriveRadius;
            if (distance > reach)
            {
                return;
            }

            _openRequested = false;
            Open(service);
        }

        private void Open(ActivityService service)
        {
            _dataSource = new ActivityScreenVM(Finish, Abandon);
            _layer = new GauntletLayer("LoaActivityScreen", 204);
            Layer = _layer;
            _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
            _layer.InputRestrictions.SetInputRestrictions();
            _layer.IsFocusLayer = true;
            _previousFocus = ScreenManager.FocusedLayer;
            ScreenManager.TrySetFocus(_layer);
            _movie = _layer.LoadMovie(MovieName, _dataSource);
            MapScreen.AddLayer(_layer);

            LoaServices.ActivityWorldOrNull?.HoldParty();
            _sinceTick = TickGap;
            _dataSource.Refresh(false);
            SetTime();
            UISoundsHelper.PlayUISound("event:/ui/panels/panel_party_open");
            LoaLog.Info(SystemName, $"Opened the activity window for {service.Run?.ActivityId} ({service.Run?.Stage})");

            // Puts up the awaited event at once, rather than a quarter second later.
            service.Tick();
        }

        private void TickOpen(float dt)
        {
            var service = LoaServices.ActivitiesOrNull;
            var run = service?.Run;
            if (service == null || run == null || !run.IsAtSite)
            {
                Close();
                return;
            }

            var blocker = Blocker();
            if (blocker != null)
            {
                LoaLog.Info(SystemName, $"Activity window closed for now: {blocker}");
                Close();
                return;
            }

            Refocus();
            LoaServices.ActivityWorldOrNull?.HoldParty();
            _event?.Tick();
            if (_layer == null)
            {
                return;
            }

            if (_layer.Input.IsHotKeyReleased("Exit"))
            {
                Escape();
            }

            if (_event == null && _layer.Input.IsKeyReleased(InputKey.Space))
            {
                _dataSource?.TogglePause();
            }

            if (_event == null && _held != null && !InformationManager.IsAnyInquiryActive())
            {
                ShowHeld(service);
            }

            _sinceTick += dt;
            if (_event == null && _held == null && _sinceTick >= TickGap)
            {
                _sinceTick = 0f;
                service.Tick();
                if (service.Run == null)
                {
                    Close();
                    return;
                }

                if (_held != null && !InformationManager.IsAnyInquiryActive())
                {
                    ShowHeld(service);
                }
            }

            _dataSource?.Refresh(_event != null);
            SetTime();
        }

        private void ShowHeld(ActivityService service)
        {
            var pending = _held!;
            _held = null;
            if (pending.StillAvailable?.Invoke() == false || !LoaServices.Events.BeginDisplay(pending, null))
            {
                LoaLog.Info(SystemName, $"{pending.Template.Id} is no longer wanted; not shown");
                return;
            }

            var events = LoaServices.Events;
            var options = events.Options(pending);
            _event = new EventScreenVM(pending, options, id => events.Resolve(pending, id), CloseEvent);
            _eventMovie = _layer!.LoadMovie(EventMovieName, _event);
            _event.BeginEntrance();
            _dataSource?.Refresh(true);
            SetTime();
            UISoundsHelper.PlayUISound("event:/ui/notification/quest_start");
            LoaLog.Info(SystemName, $"Showing {pending.Template.Id} in the activity window ({service.Run?.Stage})");
        }

        /// <summary>The event slid out after its outcome: back to waiting, or on to the conclusion.</summary>
        private void CloseEvent()
        {
            ReleaseEvent();
            _sinceTick = TickGap;
            _dataSource?.Refresh(false);
            SetTime();
        }

        private void ReleaseEvent()
        {
            if (_layer != null && _eventMovie != null)
            {
                _layer.ReleaseMovie(_eventMovie);
            }

            _event?.OnFinalize();
            _event = null;
            _eventMovie = null;
        }

        /// <summary>
        /// Time stops while an event or the conclusion shows. While the window waits for the next dilemma it runs at the
        /// speed picked in the window: paused, play or fast forward (Campaign.SpeedUpMultiplier, 4 by default).
        /// Unstoppable modes, because the held party is not moving and the stoppable ones would halt.
        /// </summary>
        private void SetTime()
        {
            var campaign = Campaign.Current;
            if (campaign == null || _layer == null)
            {
                return;
            }

            var waiting = _event == null && _held == null && LoaServices.ActivitiesOrNull?.Run?.Stage == ActivityStage.Dilemmas;
            var speed = _dataSource?.Speed ?? ActivitySpeed.Play;
            var mode = !waiting || speed == ActivitySpeed.Paused ? CampaignTimeControlMode.Stop
                : speed == ActivitySpeed.Fast ? CampaignTimeControlMode.UnstoppableFastForward
                : CampaignTimeControlMode.UnstoppablePlay;
            if (campaign.TimeControlMode == mode && campaign.TimeControlModeLock)
            {
                return;
            }

            campaign.SetTimeControlModeLock(false);
            campaign.TimeControlMode = mode;
            campaign.SetTimeControlModeLock(true);
        }

        /// <summary>Takes focus back from the escape menu or a confirmation once they close.</summary>
        private void Refocus()
        {
            if (_layer == null || ScreenManager.FocusedLayer == _layer || MapScreen.IsEscapeMenuOpened || InformationManager.IsAnyInquiryActive())
            {
                return;
            }

            ScreenManager.TrySetFocus(_layer);
        }

        /// <summary>Esc: continue past an event's outcome; while waiting or on the conclusion, the game's escape menu.</summary>
        private void Escape()
        {
            var now = Environment.TickCount;
            if (_lastEscape != 0 && unchecked(now - _lastEscape) < EscapeGapMs)
            {
                return;
            }

            _lastEscape = now;
            if (_event != null)
            {
                if (_event.IsResult && !_event.IsTurning)
                {
                    UISoundsHelper.PlayUISound("event:/ui/default");
                    _event.ExecuteContinue();
                }

                return;
            }

            if (!MapScreen.IsEscapeMenuOpened && !InformationManager.IsAnyInquiryActive())
            {
                MapScreen.OpenEscapeMenu();
            }
        }

        /// <summary>Why the window can't be up now, or null when it can.</summary>
        private string? Blocker()
        {
            var map = MapScreen;
            var party = MobileParty.MainParty;
            if (Campaign.Current == null || map == null || ScreenManager.TopScreen != map || party == null)
            {
                return "the map is not showing";
            }

            if (PlayerEncounter.Current != null || party.MapEvent != null || party.SiegeEvent != null)
            {
                return "the party is in an encounter";
            }

            if (Hero.MainHero == null || Hero.MainHero.IsPrisoner || !party.IsActive)
            {
                return "the player is not free";
            }

            if (party.CurrentSettlement != null || map.IsInMenu || Campaign.Current.CurrentMenuContext != null)
            {
                return "a menu is open";
            }

            if (Campaign.Current.ConversationManager?.IsConversationInProgress == true)
            {
                return "a conversation is under way";
            }

            if (_layer == null && (CampScreenView.IsOpen || EventScreenView.IsOpen || ActivityMapView.IsPlanningOpen || map.IsEscapeMenuOpened
                || InformationManager.IsAnyInquiryActive()))
            {
                return "another window is open";
            }

            return null;
        }

        /// <summary>Return on the conclusion page: the run ends and the player is back on the map.</summary>
        private void Finish()
        {
            LoaServices.ActivitiesOrNull?.Finish();
            UISoundsHelper.PlayUISound("event:/ui/default");
            Close();
        }

        private void Abandon()
        {
            if (LoaServices.ActivitiesOrNull?.Abandon() == true)
            {
                Close();
            }
        }

        private void Close()
        {
            _held = null;
            if (_layer == null)
            {
                return;
            }

            try
            {
                ReleaseEvent();
                if (_movie != null)
                {
                    _layer.ReleaseMovie(_movie);
                }

                _layer.InputRestrictions.ResetInputRestrictions();
                _layer.IsFocusLayer = false;
                ScreenManager.TryLoseFocus(_layer);
                MapScreen.RemoveLayer(_layer);
                if (_previousFocus != null && _previousFocus != _layer)
                {
                    ScreenManager.TrySetFocus(_previousFocus);
                }

                if (Campaign.Current != null)
                {
                    Campaign.Current.SetTimeControlModeLock(false);
                    Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The activity window failed to close cleanly", ex);
            }

            _dataSource?.OnFinalize();
            _dataSource = null;
            _movie = null;
            _layer = null;
            Layer = null;
            _previousFocus = null;
            LoaLog.Info(SystemName, "Closed the activity window");
        }
    }
}
