using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Integration;
using LOA.Services;
using LOA.Systems.Contracts;
using SandBox.GauntletUI.Map;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Contracts
{
    /// <summary>
    /// C09: big icons above towns that have contract work on offer, in their own widget apart from the town's
    /// nameplate. A map view, added to the map screen when it is pushed (no Harmony patch). It follows vanilla's
    /// GauntletMapTrackersView (refs/1.5.7 SandBox.GauntletUI.Map): it loads its movie on the nameplate layer of
    /// GauntletMapBasicView and places each icon every frame with MBWindowManager.WorldToScreenInsideUsableArea.
    /// </summary>
    public sealed class ContractMapIconsView : MapView
    {
        private const string SystemName = ContractService.SystemName;
        private const string MovieName = "LoaContractMapIcons";

        /// <summary>How often the icons are matched to the offers, in real seconds. Positions move every frame.</summary>
        private const float RefreshSeconds = 0.5f;

        /// <summary>Half the icon's width, and how far above the town's gate its bottom sits, in unscaled UI units.</summary>
        private const float HalfWidth = 45f;
        private const float Lift = 170f;

        private ContractMapIconsVM? _dataSource;
        private GauntletLayer? _layer;
        private GauntletMovieIdentifier? _movie;
        private IReadOnlyList<ContractMarker> _markers = Array.Empty<ContractMarker>();
        private float _sinceRefresh = RefreshSeconds;
        private bool _broken;

        /// <summary>Adds the view to a map screen that doesn't have it yet. Called from ScreenManager.OnPushScreen.</summary>
        public static void AttachTo(ScreenBase screen)
        {
            if (!(screen is MapScreen map) || map.GetMapView<ContractMapIconsView>() != null)
            {
                return;
            }

            try
            {
                map.AddMapView<ContractMapIconsView>();
                LoaLog.Info(SystemName, "Contract map icons added to the map screen");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not add the contract map icons; the map works without them", ex);
            }
        }

        protected override void CreateLayout()
        {
            base.CreateLayout();
            try
            {
                _dataSource = new ContractMapIconsVM();
                var basic = MapScreen.GetMapView<GauntletMapBasicView>();
                _layer = basic?.GauntletNameplateLayer;
                if (_layer == null)
                {
                    LoaLog.Warn(SystemName, "The map has no nameplate layer, so contract icons are off this session");
                    _broken = true;
                    return;
                }

                Layer = _layer;
                _movie = _layer.LoadMovie(MovieName, _dataSource);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not load the contract map icons; they are off this session", ex);
                _broken = true;
            }
        }

        protected override void OnMapScreenUpdate(float dt)
        {
            base.OnMapScreenUpdate(dt);
            if (_broken || _dataSource == null)
            {
                return;
            }

            try
            {
                _sinceRefresh += dt;
                if (_sinceRefresh >= RefreshSeconds)
                {
                    _sinceRefresh = 0f;
                    Refresh();
                }

                Place(dt);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The contract map icons failed and are off this session", ex);
                _broken = true;
                _dataSource.Icons.Clear();
            }
        }

        protected override void OnMapConversationStart()
        {
            base.OnMapConversationStart();
            if (_dataSource != null)
            {
                foreach (var icon in _dataSource.Icons)
                {
                    icon.IsVisible = false;
                }
            }
        }

        protected override void OnFinalize()
        {
            if (_layer != null && _movie != null)
            {
                _layer.ReleaseMovie(_movie);
            }

            _dataSource?.OnFinalize();
            _dataSource = null;
            _movie = null;
            _layer = null;
            Layer = null;
            base.OnFinalize();
        }

        /// <summary>Shown only to an adventurer with contracts running and the icons switched on.</summary>
        private static bool Showing =>
            LoaServices.IsReady
            && LoaServices.Settings.ContractMapIcons
            && ContractsBehavior.Running
            && Clan.PlayerClan != null
            && GameClans.IsAdventurer(Clan.PlayerClan);

        private void Refresh()
        {
            IReadOnlyList<ContractMarker> markers = Array.Empty<ContractMarker>();
            if (Showing)
            {
                var service = LoaServices.Contracts;
                markers = ContractMapMarkers.Build(service.State.Offers, service.Template);
            }

            if (!ContractMapMarkers.Changed(_markers, markers))
            {
                return;
            }

            _markers = markers;
            var oldIcons = new Dictionary<string, ContractMapIconVM>(StringComparer.Ordinal);
            foreach (var old in _dataSource!.Icons)
            {
                oldIcons[old.Marker.TownId] = old;
            }

            var icons = new MBBindingList<ContractMapIconVM>();
            foreach (var marker in markers)
            {
                var townId = marker.TownId;
                var icon = new ContractMapIconVM(marker, () => Hint(marker), () => GoTo(townId));
                if (oldIcons.TryGetValue(townId, out var previous))
                {
                    // A town whose icon was leaving gets work again: it pops back up from where it had got to.
                    icon.Pop.Age = previous.Pop.Age;
                    oldIcons.Remove(townId);
                }

                icons.Add(icon);
            }

            // Batch 5: a town with no work left keeps its icon until the pop-up has played backwards (see Place).
            foreach (var gone in oldIcons.Values)
            {
                gone.Pop.IsLeaving = true;
                icons.Add(gone);
            }

            _dataSource!.Icons = icons;
        }

        private void Place(float dt)
        {
            var camera = MapScreen.MapCameraView?.Camera;
            var scale = ScreenManager.Scale;
            List<ContractMapIconVM>? left = null;
            foreach (var icon in _dataSource!.Icons)
            {
                var settlement = CampaignContracts.FindSettlement(icon.Marker.TownId);
                if (camera == null || settlement == null)
                {
                    icon.IsVisible = false;
                    if (icon.Pop.IsLeaving)
                    {
                        (left ??= new List<ContractMapIconVM>()).Add(icon);
                    }

                    continue;
                }

                float x = -5000f, y = -5000f, w = -1f;
                MBWindowManager.WorldToScreenInsideUsableArea(camera, settlement.GatePosition.AsVec3(), ref x, ref y, ref w);
                var onScreen = w > 0f && x > -1000f && y > -1000f;

                // A new icon pops up once it is on screen; a leaving one plays it backwards on screen or off, so
                // it is always removed.
                var offset = onScreen || icon.Pop.IsLeaving ? icon.Pop.Advance(dt) : 0f;
                if (onScreen)
                {
                    icon.X = x - HalfWidth * scale;
                    icon.Y = y - (Lift - offset) * scale;
                }

                icon.IsVisible = onScreen && !icon.Pop.HasLeft;
                if (icon.Pop.HasLeft)
                {
                    (left ??= new List<ContractMapIconVM>()).Add(icon);
                }
            }

            if (left != null)
            {
                foreach (var icon in left)
                {
                    if (icon.IsHovered)
                    {
                        icon.ExecuteEndHint();
                    }

                    _dataSource.Icons.Remove(icon);
                }
            }
        }

        private void GoTo(string townId)
        {
            var settlement = CampaignContracts.FindSettlement(townId);
            if (settlement != null)
            {
                MapScreen.FastMoveCameraToPosition(settlement.GatePosition);
            }
        }

        /// <summary>The hover text: the town, then the offer as the board shows it.</summary>
        private static string Hint(ContractMarker marker)
        {
            try
            {
                var service = LoaServices.Contracts;
                var offer = service.State.FindOffer(marker.OfferId);
                var quote = offer == null ? null : service.Quote(offer);
                if (offer == null || quote == null)
                {
                    return string.Empty;
                }

                var text = new StringBuilder();
                text.Append(new TextObject("{=loa_contract_map_icon_title}Work in {TOWN}")
                    .SetTextVariable("TOWN", ContractTexts.SettlementName(offer.TownId)));
                text.Append("\n").Append(ContractTexts.OfferLine(offer, quote));
                text.Append("\n\n").Append(ContractTexts.OfferHint(offer, quote));
                text.Append("\n\n").Append(new TextObject("{=loa_contract_map_icon_go}Go to the town to take it. Click the icon to move the camera there."));
                return text.ToString();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Could not write the hint for {marker.OfferId}", ex);
                return string.Empty;
            }
        }
    }
}
