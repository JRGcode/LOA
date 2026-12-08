using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Activities;
using LOA.UI.Camp;
using SandBox.GauntletUI.Map;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Activities
{
    /// <summary>
    /// The planning screen the camp's Activities decisions open (the site of the outing under way is a 3D object on
    /// the map: see ActivitySiteVisual). A map view on the nameplate layer, as ContractMapIconsView is, so the map can still
    /// be zoomed and dragged while planning; the overlay dims it, time is stopped and locked, and Esc or Cancel closes it.
    /// Checked in refs/1.5.7: MapView (OnMapScreenUpdate, IsEscaped, IsOpeningEscapeMenuOnFocusChangeAllowed),
    /// MapScreen (Instance, GetMapView, AddMapView, MapCameraView, FastMoveCameraToPosition), GauntletMapBasicView
    /// (GauntletNameplateLayer), MBWindowManager.WorldToScreenInsideUsableArea, CampaignVec2.AsVec3,
    /// Campaign.TimeControlMode and SetTimeControlModeLock, and GameTexts "str_terrain_types".
    /// </summary>
    public sealed class ActivityMapView : MapView
    {
        private const string SystemName = ActivityService.SystemName;
        private const string MovieName = "LoaActivityMap";

        /// <summary>Half the marker's width, and how far above its point its bottom sits, in unscaled UI units.</summary>
        private const float HalfWidth = 36f;
        private const float Lift = 92f;

        private static string? _requested;

        private ActivityMapVM? _dataSource;
        private GauntletLayer? _layer;
        private GauntletMovieIdentifier? _movie;
        private string? _planning;
        private List<ActivityGround> _grounds = new List<ActivityGround>();
        private ActivityGround? _selected;
        private CampaignTimeControlMode _previousTimeMode;
        private bool _broken;

        /// <summary>Adds the view to a map screen that doesn't have it yet. Called from ScreenManager.OnPushScreen.</summary>
        public static void AttachTo(ScreenBase screen)
        {
            if (!(screen is MapScreen map) || map.GetMapView<ActivityMapView>() != null)
            {
                return;
            }

            try
            {
                map.AddMapView<ActivityMapView>();
                LoaLog.Info(SystemName, "Activity map view added to the map screen");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not add the activity map view; activities can't be planned this session", ex);
            }
        }

        /// <summary>
        /// Asks for the planning screen of an activity. It opens on the next frame, once the camp screen is closed,
        /// so the camp's own close (which restores time) runs first. False when the map can't show it.
        /// </summary>
        public static bool RequestPlanning(string activityId)
        {
            var view = MapScreen.Instance?.GetMapView<ActivityMapView>();
            if (view == null || view._broken || view._planning != null)
            {
                return false;
            }

            _requested = activityId;
            return true;
        }

        /// <summary>True while the planning screen is open.</summary>
        public static bool IsPlanningOpen => MapScreen.Instance?.GetMapView<ActivityMapView>()?._planning != null;

        protected override void CreateLayout()
        {
            base.CreateLayout();
            try
            {
                _dataSource = new ActivityMapVM(Confirm, Cancel);
                var basic = MapScreen.GetMapView<GauntletMapBasicView>();
                _layer = basic?.GauntletNameplateLayer;
                if (_layer == null)
                {
                    LoaLog.Warn(SystemName, "The map has no nameplate layer, so activities can't be planned this session");
                    _broken = true;
                    return;
                }

                Layer = _layer;
                _movie = _layer.LoadMovie(MovieName, _dataSource);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not load the activity map view; activities can't be planned this session", ex);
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
                if (_requested != null && _planning == null)
                {
                    if (CampScreenView.IsOpen)
                    {
                        CampScreenView.CloseIfOpen();
                    }
                    else
                    {
                        var id = _requested;
                        _requested = null;
                        OpenPlanning(id);
                    }
                }

                if (_planning != null)
                {
                    TickPlanning();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The activity map view failed and is off this session", ex);
                ClosePlanning();
                _broken = true;
            }
        }

        protected override bool IsEscaped()
        {
            if (_planning == null)
            {
                return false;
            }

            Cancel();
            return true;
        }

        protected override bool IsOpeningEscapeMenuOnFocusChangeAllowed() => _planning == null;

        protected override void OnMapConversationStart()
        {
            base.OnMapConversationStart();
            Cancel();
        }

        protected override void OnFinalize()
        {
            ClosePlanning();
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

        private void OpenPlanning(string activityId)
        {
            var service = LoaServices.ActivitiesOrNull;
            var template = service?.Find(activityId);
            if (service == null || template == null)
            {
                return;
            }

            if (!service.CanPlan(activityId, out var why))
            {
                ActivitiesBehavior.Notify(why);
                return;
            }

            _grounds = service.Grounds(activityId).ToList();
            if (_grounds.Count == 0)
            {
                ActivitiesBehavior.Notify(new ScriptLine("{=loa_activity_no_grounds}There are no grounds within reach. Ride closer to a place this can be held and try again.", false));
                return;
            }

            _planning = activityId;
            _selected = null;
            _previousTimeMode = Campaign.Current.TimeControlMode;
            Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
            Campaign.Current.SetTimeControlModeLock(true);
            LoaServices.ActivityWorldOrNull?.HoldParty();

            var title = new TextObject(template.Title).ToString();
            _dataSource!.TitleText = new TextObject("{=loa_activity_plan_title}Plan the {ACTIVITY}").SetTextVariable("ACTIVITY", title).ToString();
            _dataSource.HelpText = new TextObject("{=loa_activity_plan_help}Choose grounds on the map. Your party will ride there and the outing begins when you arrive.").ToString();
            _dataSource.CostText = template.Cost > 0
                ? new TextObject("{=loa_activity_plan_cost}Cost: {GOLD} denars").SetTextVariable("GOLD", template.Cost.ToString("N0", CultureInfo.CurrentCulture)).ToString()
                : string.Empty;
            _dataSource.ConfirmText = new TextObject("{=loa_activity_plan_confirm}Set out").ToString();
            _dataSource.CancelText = new TextObject("{=loa_activity_plan_cancel}Cancel").ToString();
            var markers = new MBBindingList<ActivityMarkerVM>();
            foreach (var ground in _grounds)
            {
                var chosen = ground;
                markers.Add(new ActivityMarkerVM(ground.SettlementId, ground.Name, template.Art, () => GroundHint(chosen), () => Select(chosen)));
            }

            _dataSource.Grounds = markers;
            Select(null);
            _dataSource.IsPlanning = true;
            UISoundsHelper.PlayUISound("event:/ui/panels/panel_party_open");
            LoaLog.Info(SystemName, $"Planning {activityId}: {_grounds.Count} grounds within reach");
        }

        private void TickPlanning()
        {
            var service = LoaServices.ActivitiesOrNull;
            if (service == null || !service.CanPlan(_planning!, out _))
            {
                Cancel();
                return;
            }

            // The player can still click the map while planning; the party stays put until a plan is confirmed.
            LoaServices.ActivityWorldOrNull?.HoldParty();
            foreach (var marker in _dataSource!.Grounds)
            {
                var ground = _grounds.FirstOrDefault(g => g.SettlementId == marker.Key);
                Place(marker, ground?.Site);
            }
        }

        private void Select(ActivityGround? ground)
        {
            _selected = ground;
            foreach (var marker in _dataSource!.Grounds)
            {
                marker.IsSelected = ground != null && marker.Key == ground.SettlementId;
            }

            _dataSource.CanConfirm = ground != null;
            _dataSource.SelectedText = ground == null
                ? new TextObject("{=loa_activity_plan_none}No grounds chosen yet.").ToString()
                : new TextObject("{=loa_activity_plan_selected}Grounds near {SETTLEMENT}, about {DAYS} day(s) away.")
                    .SetTextVariable("SETTLEMENT", ground.Name)
                    .SetTextVariable("DAYS", Math.Max(0.1f, ground.Days).ToString("0.#", CultureInfo.CurrentCulture)).ToString();
        }

        private void Confirm()
        {
            var service = LoaServices.ActivitiesOrNull;
            if (_planning == null || _selected == null || service == null)
            {
                return;
            }

            var ground = _selected;
            var activity = _planning;
            ClosePlanning();
            if (service.Plan(activity, ground, out var reason))
            {
                UISoundsHelper.PlayUISound("event:/ui/default");
                ActivitiesBehavior.Notify(new ScriptLine("{=loa_activity_set_out}You set out for the grounds near {SETTLEMENT}.", true, ("SETTLEMENT", ground.Name)));
            }
            else
            {
                LoaLog.Warn(SystemName, $"Could not plan {activity}: {reason}");
                ActivitiesBehavior.Notify(new ScriptLine("{=loa_activity_plan_failed}The outing could not be planned: {REASON}", false, ("REASON", reason)));
            }
        }

        private void Cancel()
        {
            if (_planning == null)
            {
                return;
            }

            LoaLog.Info(SystemName, $"Planning {_planning} cancelled");
            ClosePlanning();
            LoaServices.ActivityWorldOrNull?.HoldParty();
        }

        private void ClosePlanning()
        {
            _requested = null;
            if (_planning == null)
            {
                return;
            }

            _planning = null;
            _grounds = new List<ActivityGround>();
            _selected = null;
            if (_dataSource != null)
            {
                foreach (var marker in _dataSource.Grounds.Where(m => m.IsHovered))
                {
                    marker.ExecuteEndHint();
                }

                _dataSource.IsPlanning = false;
                _dataSource.Grounds = new MBBindingList<ActivityMarkerVM>();
            }

            if (Campaign.Current != null)
            {
                Campaign.Current.SetTimeControlModeLock(false);
                Campaign.Current.TimeControlMode = _previousTimeMode;
            }
        }

        private void Place(ActivityMarkerVM marker, MapPoint? point)
        {
            var camera = MapScreen.MapCameraView?.Camera;
            if (camera == null || !(point is MapPoint at))
            {
                marker.IsVisible = false;
                return;
            }

            float x = -5000f, y = -5000f, w = -1f;
            var position = new CampaignVec2(new Vec2(at.X, at.Y), true).AsVec3();
            MBWindowManager.WorldToScreenInsideUsableArea(camera, position, ref x, ref y, ref w);
            var onScreen = w > 0f && x > -1000f && y > -1000f;
            if (onScreen)
            {
                var scale = ScreenManager.Scale;
                marker.X = x - HalfWidth * scale;
                marker.Y = y - Lift * scale;
            }

            marker.IsVisible = onScreen;
        }

        private static string GroundHint(ActivityGround ground)
        {
            var text = new StringBuilder();
            text.Append(new TextObject("{=loa_activity_ground_title}Grounds near {SETTLEMENT}").SetTextVariable("SETTLEMENT", ground.Name));
            text.Append("\n").Append(new TextObject("{=loa_activity_ground_days}About {DAYS} day(s) away")
                .SetTextVariable("DAYS", Math.Max(0.1f, ground.Days).ToString("0.#", CultureInfo.CurrentCulture)));
            var terrain = TerrainName(ground.Terrain);
            if (terrain.Length > 0)
            {
                text.Append("\n").Append(new TextObject("{=loa_activity_ground_terrain}Terrain: {TERRAIN}").SetTextVariable("TERRAIN", terrain));
            }

            text.Append("\n\n").Append(new TextObject("{=loa_activity_ground_click}Click to choose these grounds."));
            return text.ToString();
        }

        private static string TerrainName(string terrain)
        {
            if (terrain.Length == 0 || !Enum.TryParse<TerrainType>(terrain, true, out var type))
            {
                return string.Empty;
            }

            return GameTexts.FindText("str_terrain_types", type.ToString()).ToString();
        }
    }
}
