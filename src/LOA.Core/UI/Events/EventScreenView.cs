using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Systems.Events;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Events
{
    /// <summary>What the event window needs: the event, its options, what choosing does, and what closing does.</summary>
    public sealed class EventWindowRequest
    {
        public EventWindowRequest(PendingEvent pending, IReadOnlyList<EventOptionView> options, Func<string, EventOutcome?> choose, Action closed,
            Func<EventWindowPage?>? next = null)
        {
            Pending = pending;
            Options = options;
            Choose = choose;
            Closed = closed;
            Next = next;
        }

        /// <summary>
        /// For a dialogue played in the window (C22): asked for the next page after each choice. Null, or a call that
        /// returns null, closes the window as an event does.
        /// </summary>
        public Func<EventWindowPage?>? Next { get; }

        public PendingEvent Pending { get; }

        public IReadOnlyList<EventOptionView> Options { get; }

        public Func<string, EventOutcome?> Choose { get; }

        /// <summary>Called once when the window goes, whether or not an option was chosen.</summary>
        public Action Closed { get; }
    }

    /// <summary>One more page of a window that pages, as a dialogue node (C22): its own text, options and choice.</summary>
    public sealed class EventWindowPage
    {
        public EventWindowPage(PendingEvent pending, IReadOnlyList<EventOptionView> options, Func<string, EventOutcome?> choose)
        {
            Pending = pending;
            Options = options;
            Choose = choose;
        }

        public PendingEvent Pending { get; }

        public IReadOnlyList<EventOptionView> Options { get; }

        public Func<string, EventOutcome?> Choose { get; }
    }

    /// <summary>
    /// The event window over the map (C15). A map view with its own Gauntlet layer, as CampScreenView and vanilla's
    /// GauntletMarriageOfferPopupView do. The request comes in through the constructor: MapScreen.AddMapView passes
    /// its arguments to SandBoxViewCreator.CreateMapView, which calls Activator.CreateInstance with them (refs/1.5.7
    /// SandBox.View/MapScreen.cs and SandBoxViewCreator.cs). Time stops while it is open. Esc does nothing until a
    /// choice is made, as in CK3, then closes the outcome.
    /// </summary>
    public sealed class EventScreenView : MapView
    {
        private const string MovieName = "LoaEventScreen";

        private readonly EventWindowRequest? _request;
        private EventScreenVM? _dataSource;
        private GauntletLayer? _layer;
        private GauntletMovieIdentifier? _movie;
        private CampaignTimeControlMode _previousTimeMode;
        private bool _ownedTimeLock;
        private ScreenLayer? _previousFocus;
        private bool _closing;
        private bool _closedCalled;
        private int _lastEscape;

        private const int EscapeGapMs = 250;

        /// <summary>For the new() constraint on AddMapView. Never used: the window always has a request.</summary>
        public EventScreenView()
        {
        }

        public EventScreenView(EventWindowRequest request)
        {
            _request = request;
        }

        public static bool IsOpen => (ScreenManager.TopScreen as MapScreen)?.GetMapView<EventScreenView>() != null;

        /// <summary>Opens the window over the map. False if the map isn't showing or the window failed to build.</summary>
        public static bool TryOpen(EventWindowRequest request)
        {
            try
            {
                if (!(ScreenManager.TopScreen is MapScreen map) || map.GetMapView<EventScreenView>() != null)
                {
                    return false;
                }

                var view = map.AddMapView<EventScreenView>(request) as EventScreenView;
                return view != null && view._dataSource != null;
            }
            catch (Exception ex)
            {
                LoaLog.Error(EventService.SystemName, "Could not open the event window", ex);
                return false;
            }
        }

        protected override void CreateLayout()
        {
            base.CreateLayout();
            try
            {
                if (_request == null)
                {
                    Close();
                    return;
                }

                _dataSource = new EventScreenVM(_request.Pending, _request.Options, _request.Choose, Close, _request.Next);
                _layer = new GauntletLayer("LoaEventScreen", 204);
                Layer = _layer;
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                _layer.InputRestrictions.SetInputRestrictions();
                _layer.IsFocusLayer = true;
                _previousFocus = ScreenManager.FocusedLayer;
                ScreenManager.TrySetFocus(_layer);
                _movie = _layer.LoadMovie(MovieName, _dataSource);
                MapScreen.AddLayer(_layer);

                _previousTimeMode = Campaign.Current.TimeControlMode;
                if (!Campaign.Current.TimeControlModeLock)
                {
                    Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
                    Campaign.Current.SetTimeControlModeLock(true);
                    _ownedTimeLock = true;
                }
                UISoundsHelper.PlayUISound("event:/ui/notification/quest_start");
                _dataSource.BeginEntrance();
                LoaLog.Info(EventService.SystemName, $"Opened the event window for {_request.Pending.Template.Id}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(EventService.SystemName, "The event window failed to build; closing it", ex);
                _dataSource = null;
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
            // On an outcome Esc is Continue: it closes an event, or turns a dialogue's page.
            if (!_closing && _dataSource is { IsResult: true, IsTurning: false })
            {
                EscapeContinue();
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
                    if (_previousFocus != null)
                    {
                        ScreenManager.TrySetFocus(_previousFocus);
                    }

                    if (_ownedTimeLock && Campaign.Current != null)
                    {
                        Campaign.Current.SetTimeControlModeLock(false);
                        Campaign.Current.TimeControlMode = _previousTimeMode;
                    }
                }

                _dataSource?.OnFinalize();
            }
            catch (Exception ex)
            {
                LoaLog.Error(EventService.SystemName, "The event window failed to close cleanly", ex);
            }

            _movie = null;
            _dataSource = null;
            _layer = null;
            Layer = null;
            CallClosed();
            base.OnFinalize();
        }

        private void HandleInput()
        {
            try
            {
                // MapScreen may tick a view more than once a frame. The slide runs on
                // the wall clock, so that does no harm.
                _dataSource?.Tick();
                if (_layer != null && !_closing && _dataSource is { IsResult: true, IsTurning: false } && _layer.Input.IsHotKeyReleased("Exit"))
                {
                    UISoundsHelper.PlayUISound("event:/ui/default");
                    EscapeContinue();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(EventService.SystemName, "The event window's input check failed; closing it", ex);
                Close();
            }
        }

        /// <summary>
        /// Continue from Esc. One press can reach both IsEscaped and the hotkey check, so a second within a moment is
        /// ignored rather than turning two dialogue pages.
        /// </summary>
        private void EscapeContinue()
        {
            var now = Environment.TickCount;
            if (_lastEscape != 0 && unchecked(now - _lastEscape) < EscapeGapMs)
            {
                return;
            }

            _lastEscape = now;
            _dataSource?.ExecuteContinue();
        }

        private void CallClosed()
        {
            if (_closedCalled || _request == null)
            {
                return;
            }

            _closedCalled = true;
            try
            {
                _request.Closed();
            }
            catch (Exception ex)
            {
                LoaLog.Error(EventService.SystemName, "The event window's close handler failed", ex);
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
                LoaLog.Error(EventService.SystemName, "Could not remove the event window", ex);
                CallClosed();
            }
        }
    }
}
