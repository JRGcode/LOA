using System;
using LOA.Adapters;
using LOA.Services;
using LOA.Systems.Activities;
using SandBox.View;
using SandBox.View.Map;
using SandBox.View.Map.Managers;
using SandBox.View.Map.Visuals;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Activities
{
    /// <summary>
    /// Keeps the site of the outing under way on the map as an <see cref="ActivitySiteVisual"/>, with the circle the
    /// game draws under a battle site the party is heading for or the mouse is over. Checked in refs/1.5.7:
    /// BattleWreckagesVisualManager (OnTick, OnVisualTick decals, OnVisualIntersected, OnFinalize), EntityVisualManagerBase,
    /// SandBoxViewVisualManager (GetEntityComponent, AddEntityComponent) and MapScreen.InitializeVisuals, which adds the
    /// vanilla managers when the map screen is made; this one is added when the map screen is pushed.
    /// </summary>
    internal sealed class ActivitySiteVisualManager : EntityVisualManagerBase<ActivitySitePoint>
    {
        private const string SystemName = ActivityService.SystemName;

        private ActivitySiteVisual? _visual;
        private MapScreen.DecalEntity _target;
        private MapScreen.DecalEntity _hover;
        private bool _hasDecals;
        private bool _broken;

        public override int Priority => 76;

        /// <summary>Adds the manager once per game. Called from ScreenManager.OnPushScreen.</summary>
        public static void AttachTo(ScreenBase screen)
        {
            try
            {
                if (screen is MapScreen && SandBoxViewSubModule.SandBoxViewVisualManager is SandBoxViewVisualManager visuals
                    && visuals.GetEntityComponent<ActivitySiteVisualManager>() == null)
                {
                    visuals.AddEntityComponent<ActivitySiteVisualManager>();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not add the activity site to the map", ex);
            }
        }

        public override MapEntityVisual<ActivitySitePoint>? GetVisualOfEntity(ActivitySitePoint entity) =>
            _visual != null && ReferenceEquals(_visual.MapEntity, entity) ? _visual : null;

        protected override void OnInitialize()
        {
            base.OnInitialize();
            try
            {
                if (MapScene != null)
                {
                    _target = MapScreen.DecalEntity.Create(MapScene, "map_circle_decal", "LoaActivitySiteTarget");
                    _hover = MapScreen.DecalEntity.Create(MapScene, "map_circle_decal", "LoaActivitySiteHover");
                    _hasDecals = true;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not make the site's map circles: {ex.Message}");
            }
        }

        public override void OnTick(float realDt, float dt)
        {
            if (_broken)
            {
                return;
            }

            try
            {
                var point = ActivitiesBehavior.Current?.SitePoint;
                if (_visual != null && !ReferenceEquals(_visual.MapEntity, point))
                {
                    _visual.OnRemoved();
                    _visual = null;
                }

                if (_visual == null && point != null)
                {
                    _visual = new ActivitySiteVisual(point);
                    _visual.OnStartup();
                }

                _visual?.Tick();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The activity site on the map failed and is off this session", ex);
                _broken = true;
                Remove();
            }
        }

        public override void OnVisualTick(MapScreen screen, float realDt, float dt)
        {
            if (!_hasDecals)
            {
                return;
            }

            var visual = _visual?.Entity != null ? _visual : null;
            var heading = visual != null && MobileParty.MainParty?.Ai?.AiBehaviorInteractable is ActivitySitePoint point
                && ReferenceEquals(point, visual.MapEntity);
            var hovered = visual != null && !heading && ReferenceEquals(screen.CurrentVisualOfTooltip, visual);
            Show(_target, heading ? visual : null);
            Show(_hover, hovered ? visual : null);
        }

        public override bool OnVisualIntersected(Ray mouseRay, UIntPtr[] intersectedEntityIDs, Intersection[] intersectionInfos, int entityCount,
            Vec3 worldMouseNear, Vec3 worldMouseFar, Vec3 terrainIntersectionPoint, ref MapEntityVisual hoveredVisual, ref MapEntityVisual selectedVisual)
        {
            for (var i = entityCount - 1; i >= 0; i--)
            {
                var id = intersectedEntityIDs[i];
                if (id != UIntPtr.Zero && MapScreen.VisualsOfEntities.TryGetValue(id, out var visual) && visual is ActivitySiteVisual && visual.IsVisibleOrFadingOut())
                {
                    hoveredVisual = visual;
                    selectedVisual = visual;
                }
            }

            return selectedVisual != null;
        }

        protected override void OnFinalize()
        {
            Remove();
            base.OnFinalize();
        }

        private static void Show(MapScreen.DecalEntity decal, ActivitySiteVisual? visual)
        {
            if (visual == null)
            {
                decal.GameEntity.SetVisibilityExcludeParents(false);
                return;
            }

            var frame = MatrixFrame.Identity;
            frame.origin = visual.GetVisualPosition();
            frame.Scale(Vec3.One * 1.25f);
            decal.GameEntity.SetVisibilityExcludeParents(true);
            decal.Decal.SetVectorArgument(0.166f, 1f, 0.83f, 0f);
            decal.Decal.SetFactor1Linear(4291596077u);
            decal.GameEntity.SetGlobalFrame(in frame);
        }

        private void Remove()
        {
            try
            {
                _visual?.OnRemoved();
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not clear the site from the map: {ex.Message}");
            }

            _visual = null;
            if (_hasDecals)
            {
                _target.GameEntity?.SetVisibilityExcludeParents(false);
                _hover.GameEntity?.SetVisibilityExcludeParents(false);
            }
        }
    }
}
