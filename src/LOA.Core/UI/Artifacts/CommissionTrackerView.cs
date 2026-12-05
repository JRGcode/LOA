using System;
using LOA.Services;
using LOA.Systems.Artifacts;
using LOA.UI.Camp;
using SandBox.GauntletUI.Map;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Artifacts
{
    /// <summary>Fixed campaign HUD overlay, on the same pinned 1.5.7 nameplate layer used by contract markers.</summary>
    public sealed class CommissionTrackerView : MapView
    {
        private readonly CommissionTrackerVM _vm = new CommissionTrackerVM();
        private GauntletLayer? _layer;
        private GauntletMovieIdentifier? _movie;
        private float _refreshIn;

        internal static void AttachTo(ScreenBase screen)
        {
            if (screen is MapScreen map && map.GetMapView<CommissionTrackerView>() == null)
            {
                try
                {
                    map.AddMapView<CommissionTrackerView>();
                }
                catch (Exception ex)
                {
                    LoaLog.Error("Artifacts", "Could not attach the expedition tracker", ex);
                }
            }
        }

        protected override void CreateLayout()
        {
            base.CreateLayout();
            _layer = MapScreen.GetMapView<GauntletMapBasicView>()?.GauntletNameplateLayer;
            if (_layer != null)
            {
                Layer = _layer;
                _movie = _layer.LoadMovie("LoaCommissionTracker", _vm);
            }
        }

        protected override void OnMapScreenUpdate(float dt)
        {
            base.OnMapScreenUpdate(dt);
            _refreshIn -= dt;
            if (_movie == null || _refreshIn > 0)
            {
                return;
            }

            _refreshIn = 0.25f;
            try
            {
                var trip = ArtifactCommissions.Enabled && Campaign.Current?.ConversationManager?.IsConversationInProgress != true
                    ? LoaServices.ArtifactCommissions.Active : null;
                _vm.Refresh(trip);
            }
            catch (Exception ex)
            {
                LoaLog.Error("Artifacts", "Could not update the expedition tracker", ex);
                _vm.Refresh(null);
                _refreshIn = float.PositiveInfinity;
            }
        }

        protected override void OnMapConversationStart()
        {
            base.OnMapConversationStart();
            _vm.Refresh(null);
        }

        protected override void OnFinalize()
        {
            if (_movie != null)
            {
                _layer?.ReleaseMovie(_movie);
            }

            _vm.OnFinalize();
            _movie = null;
            _layer = null;
            Layer = null;
            base.OnFinalize();
        }
    }

    public sealed class CommissionTrackerVM : ViewModel
    {
        private ArtifactExpedition? _trip;
        private int _days;
        private bool _paused;
        private string _typeArt = string.Empty;
        private int _steps;
        private bool _attention;
        private bool _awaitingClaim;
        private bool _hovered;

        [DataSourceProperty] public bool IsVisible => _trip != null;
        [DataSourceProperty] public bool NeedsAttention => _attention;
        [DataSourceProperty] public bool IsHovered => _hovered;
        [DataSourceProperty] public int RemainingSteps => _steps;
        [DataSourceProperty] public string TypeArt => _typeArt;
        [DataSourceProperty] public string BadgeArt { get; } = ArtOr("LOA/LoaArt/commission/badge", "LOA/LoaArt/contracts/badge");
        [DataSourceProperty] public string DilemmaArt { get; } = ArtOr("LOA/LoaArt/commission/dilemma", "LOA/LoaArt/contracts/missive");

        [DataSourceProperty]
        public string HintText
        {
            get
            {
                if (_trip == null)
                {
                    return string.Empty;
                }

                var text = ArtifactCommissions.Text(_awaitingClaim
                    ? "{=loa_commission_tracker_returned}{TRAVELER} — {TYPE}\nArtifact ready to claim or sell"
                    : _paused
                    ? "{=loa_commission_tracker_paused}{TRAVELER} — {TYPE}\nExpedition paused"
                    : _attention ? "{=loa_commission_tracker_attention}{TRAVELER} — {TYPE}\nA dilemma awaits · {DAYS} days remaining"
                    : "{=loa_commission_tracker_time}{TRAVELER} — {TYPE}\n{DAYS} days remaining", _trip);
                text.SetTextVariable("DAYS", _days);
                return text.ToString();
            }
        }

        public void ExecuteBeginHint()
        {
            _hovered = true;
            OnPropertyChangedWithValue(_hovered, nameof(IsHovered));
        }

        public void ExecuteEndHint()
        {
            _hovered = false;
            OnPropertyChangedWithValue(_hovered, nameof(IsHovered));
        }

        internal void Refresh(ArtifactExpedition? trip)
        {
            var changedTrip = !ReferenceEquals(_trip, trip);
            _trip = trip;
            if (changedTrip)
            {
                ExecuteEndHint();
                if (trip != null)
                {
                    var typeArt = LoaServices.Artifacts.FindType(trip.Type)?.Art;
                    var typeKey = trip.Type.Substring(trip.Type.IndexOf(':') + 1);
                    _typeArt = ArtOr("LOA/LoaArt/commission/" + typeKey,
                        ArtOr(typeArt, ArtOr("LOA/LoaArt/commission/default", "LOA/LoaArt/artifact/default")));
                    OnPropertyChanged(nameof(TypeArt));
                }

                OnPropertyChangedWithValue(IsVisible, nameof(IsVisible));
            }

            if (trip == null)
            {
                return;
            }

            var remaining = trip.Remaining(LoaServices.Clock.Now);
            var steps = (int)Math.Ceiling(remaining * LoaCommissionRingProvider.Steps / trip.Days);
            if (_steps != steps)
            {
                _steps = steps;
                OnPropertyChangedWithValue(_steps, nameof(RemainingSteps));
            }

            var days = (int)Math.Ceiling(remaining);
            var awaitingClaim = LoaServices.ArtifactCommissions.ReturnedArtifact != null;
            var attention = awaitingClaim || (trip.AwaitingDilemma && !trip.Paused);
            if (changedTrip || _days != days || _attention != attention || _paused != trip.Paused || _awaitingClaim != awaitingClaim)
            {
                _days = days;
                _paused = trip.Paused;
                _attention = attention;
                _awaitingClaim = awaitingClaim;
                OnPropertyChangedWithValue(_attention, nameof(NeedsAttention));
                OnPropertyChanged(nameof(HintText));
            }
        }

        private static string ArtOr(string? path, string fallback) => LoaArtCache.Exists(path) ? path! : fallback;
    }
}
