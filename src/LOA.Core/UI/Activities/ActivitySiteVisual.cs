using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Systems.Activities;
using SandBox;
using SandBox.View.Map;
using SandBox.View.Map.Visuals;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ObjectSystem;

namespace LOA.UI.Activities
{
    /// <summary>
    /// The site of the outing under way as an object on the map, built the way a battle site is: a tent with a few of
    /// the party's men and pack horses standing by. Hovering shows what the outing is, clicking sends the party there.
    /// Checked in refs/1.5.7: BattleWreckageVisual (CreateEmpty, AddSphereAsBody, VisualsOfEntities, CreateHumanAgentVisual,
    /// CreateMountAgentVisual, OnRemoved), MobilePartyVisual.AddTentEntityForParty ("map_icon_siege_camp_tent"),
    /// MapEntityVisual, ActionIndexCache (act_stand_1, act_horse_stand_1), TroopRoster.GetTroopRoster and
    /// MBInformationManager.ShowHint.
    /// </summary>
    internal sealed class ActivitySiteVisual : MapEntityVisual<ActivitySitePoint>
    {
        private const string SystemName = ActivityService.SystemName;

        /// <summary>The same scale the battle site gives its figures.</summary>
        private const float FigureScale = 0.3f;

        /// <summary>Where the figures stand around the tent, in map units: hunters first, then horses.</summary>
        private static readonly Vec2[] HunterSpots = { new Vec2(0.32f, -0.12f), new Vec2(-0.28f, -0.22f), new Vec2(0.05f, -0.36f) };
        private static readonly Vec2[] HorseSpots = { new Vec2(-0.38f, 0.18f), new Vec2(0.36f, 0.24f) };

        private readonly List<AgentVisuals> _figures = new List<AgentVisuals>();
        private readonly Random _random;
        private Scene? _scene;
        private bool _figuresAdded;

        public ActivitySiteVisual(ActivitySitePoint point)
            : base(point)
        {
            _random = new Random(point.ActivityId.GetHashCode() ^ point.Site.X.GetHashCode() ^ point.Site.Y.GetHashCode());
        }

        public GameEntity? Entity { get; private set; }

        public override CampaignVec2 InteractionPositionForPlayer => MapEntity.Position;

        public override MapEntityVisual? AttachedTo => null;

        private Scene? MapScene
        {
            get
            {
                if (_scene == null && Campaign.Current?.MapSceneWrapper is MapScene map)
                {
                    _scene = map.Scene;
                }

                return _scene;
            }
        }

        public override Vec3 GetVisualPosition() => MapEntity.Position.AsVec3();

        public override bool IsVisibleOrFadingOut() => Entity != null;

        public override void OnHover() => MBInformationManager.ShowHint(Hint());

        public override void OnHoverEnd() => MBInformationManager.HideInformations();

        public override bool OnMapClick(bool followModifierUsed)
        {
            MobileParty.MainParty.SetMoveGoToInteractablePoint(MapEntity, MobileParty.NavigationType.Default);
            return true;
        }

        public override void OnOpenEncyclopedia()
        {
        }

        public void OnStartup()
        {
            var scene = MapScene;
            if (scene == null)
            {
                return;
            }

            Entity = GameEntity.CreateEmpty(scene);
            Entity.AddSphereAsBody(new Vec3(0f, 0f, 0f, -1f), 0.7f, BodyFlags.Moveable | BodyFlags.OnlyCollideWithRaycast);
            var frame = MatrixFrame.Identity;
            frame.origin = GetVisualPosition();
            Entity.SetFrame(ref frame);
            MapScreen.VisualsOfEntities.Add(Entity.Pointer, this);

            var tent = GameEntity.CreateEmpty(scene);
            tent.AddMultiMesh(MetaMesh.GetCopy("map_icon_siege_camp_tent"));
            var tentFrame = MatrixFrame.Identity;
            tentFrame.rotation.ApplyScaleLocal(1.2f);
            tentFrame.Rotate((float)(_random.NextDouble() * Math.PI * 2), in Vec3.Up);
            tent.SetFrame(ref tentFrame);
            Entity.AddChild(tent);
        }

        /// <summary>The figures are made on the first tick, as the battle site makes its own.</summary>
        public void Tick()
        {
            if (_figuresAdded || Entity == null)
            {
                return;
            }

            _figuresAdded = true;
            try
            {
                var hunters = Hunters();
                for (var i = 0; i < HunterSpots.Length && hunters.Count > 0; i++)
                {
                    if (Spot(HunterSpots[i]) is MatrixFrame frame && HumanFigure(frame, hunters[i % hunters.Count]) is AgentVisuals figure)
                    {
                        _figures.Add(figure);
                    }
                }

                foreach (var spot in HorseSpots)
                {
                    if (Spot(spot) is MatrixFrame frame && HorseFigure(frame) is AgentVisuals horse)
                    {
                        _figures.Add(horse);
                    }
                }
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not put figures at the site: {ex.Message}");
            }
        }

        public void OnRemoved()
        {
            if (Entity != null)
            {
                MapScreen.VisualsOfEntities.Remove(Entity.Pointer);
            }

            foreach (var figure in _figures)
            {
                figure.Reset();
            }

            _figures.Clear();
            Entity?.RemoveAllChildren();
            Entity?.Remove(111);
            Entity = null;
        }

        /// <summary>What hovering over the site says: the outing, its grounds, the pursuit and chance, and what to do.</summary>
        internal static string Hint()
        {
            try
            {
                var service = LoaServices.ActivitiesOrNull;
                var run = service?.Run;
                var template = service?.RunTemplate;
                if (service == null || run == null || template == null)
                {
                    return string.Empty;
                }

                var text = new StringBuilder();
                text.Append(new TextObject(template.Title));
                var settlement = Settlement.Find(run.GroundId);
                if (settlement != null)
                {
                    text.Append("\n").Append(new TextObject("{=loa_activity_ground_title}Grounds near {SETTLEMENT}").SetTextVariable("SETTLEMENT", settlement.Name));
                }

                if (service.RunPursuit is LOA.Services.Content.PursuitTemplate pursuit)
                {
                    var label = template.Texts.PursuitLabel.Length > 0 ? new TextObject(template.Texts.PursuitLabel) : new TextObject("{=loa_activity_pursuit_label}Pursuit");
                    text.Append("\n").Append(new TextObject("{=loa_activity_site_pursuit}{LABEL}: {PURSUIT}").SetTextVariable("LABEL", label)
                        .SetTextVariable("PURSUIT", new TextObject(pursuit.Name)));
                    var meter = template.Result == LOA.Services.Content.ActivityResultMode.Meter;
                    var chanceLabel = template.Texts.ChanceLabel.Length > 0 ? new TextObject(template.Texts.ChanceLabel)
                        : meter ? new TextObject("{=loa_activity_meter_label}Progress")
                        : new TextObject("{=loa_activity_chance_label}Chance of success");
                    var shown = service.ShownChance().ToString(CultureInfo.CurrentCulture);
                    text.Append("\n").Append((meter
                            ? new TextObject("{=loa_activity_window_meter}{LABEL}: {VALUE} of 100").SetTextVariable("VALUE", shown)
                            : new TextObject("{=loa_activity_window_chance}{LABEL}: {CHANCE}%").SetTextVariable("CHANCE", shown))
                        .SetTextVariable("LABEL", chanceLabel));
                }

                text.Append("\n\n").Append(run.Stage == ActivityStage.Travelling
                    ? new TextObject("{=loa_activity_site_ride}Click the camp to ride there. The outing begins when you arrive.")
                    : new TextObject("{=loa_activity_site_return}The outing is under way. Click the camp to ride back to it."));
                return text.ToString();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not write the site hint", ex);
                return string.Empty;
            }
        }

        /// <summary>The party's own men, so the site shows who rode out. Falls back to the first common troop.</summary>
        private static List<CharacterObject> Hunters()
        {
            var men = MobileParty.MainParty?.MemberRoster?.GetTroopRoster()
                .Where(e => e.Character != null && !e.Character.IsHero && e.Number > 0)
                .OrderByDescending(e => e.Number)
                .Select(e => e.Character)
                .Take(HunterSpots.Length)
                .ToList() ?? new List<CharacterObject>();
            if (men.Count == 0 && CharacterObject.FindFirst(c => !c.IsHero) is CharacterObject anyone)
            {
                men.Add(anyone);
            }

            return men;
        }

        /// <summary>A frame on the ground at an offset from the site, turned at random; null if the ground there is off the map.</summary>
        private MatrixFrame? Spot(Vec2 offset)
        {
            var at = MapEntity.Position;
            at.AddVec2(offset);
            if (!at.IsValid())
            {
                return null;
            }

            var frame = MatrixFrame.Identity;
            frame.origin = at.AsVec3();
            frame.Rotate((float)(_random.NextDouble() * Math.PI * 2), in Vec3.Up);
            return frame;
        }

        private AgentVisuals? HumanFigure(MatrixFrame frame, CharacterObject character)
        {
            var equipment = character.Equipment.Clone();
            var monster = TaleWorlds.Core.FaceGen.GetBaseMonsterFromRace(character.Race);
            var actionSet = MBGlobals.GetActionSet("as_human_warrior");
            var figure = AgentVisuals.Create(new AgentVisualsData().UseMorphAnims(true).Equipment(equipment)
                .BodyProperties(character.GetBodyProperties(character.Equipment))
                .SkeletonType(character.IsFemale ? SkeletonType.Female : SkeletonType.Male)
                .Scale(FigureScale)
                .Frame(frame)
                .ActionSet(actionSet)
                .Scene(MapScene)
                .Monster(monster)
                .PrepareImmediately(false)
                .HasClippingPlane(true)
                .UseScaledWeapons(true)
                .ClothColor1(4291609515u)
                .ClothColor2(4291609515u)
                .CharacterObjectStringId(character.StringId)
                .Race(character.Race), "LoaActivitySite " + character.Name, false, false, false);
            if (figure != null)
            {
                var entity = figure.GetWeakEntity();
                entity.Skeleton.SetAgentActionChannel(0, in ActionIndexCache.act_stand_1, (float)_random.NextDouble());
                figure.Tick(null, 0.0001f, false, 0.25f);
                entity.Skeleton.ForceUpdateBoneFrames();
            }

            return figure;
        }

        private AgentVisuals? HorseFigure(MatrixFrame frame)
        {
            var horse = MBObjectManager.Instance.GetObject<ItemObject>("sumpter_horse");
            var harness = MBObjectManager.Instance.GetObject<ItemObject>("light_harness");
            if (horse?.HorseComponent == null)
            {
                return null;
            }

            var equipment = new Equipment();
            equipment[EquipmentIndex.ArmorItemEndSlot] = new EquipmentElement(horse);
            if (harness != null)
            {
                equipment[EquipmentIndex.HorseHarness] = new EquipmentElement(harness);
            }

            var figure = AgentVisuals.Create(new AgentVisualsData().Equipment(equipment)
                .Scale(horse.ScaleFactor * FigureScale)
                .Frame(frame)
                .ActionSet(MBGlobals.GetActionSet("as_horse"))
                .Scene(MapScene)
                .Monster(horse.HorseComponent.Monster)
                .PrepareImmediately(false)
                .UseScaledWeapons(true)
                .HasClippingPlane(true)
                .MountCreationKey(MountCreationKey.GetRandomMountKeyString(horse, _random.Next())), "LoaActivitySite horse", false, false, false);
            if (figure != null)
            {
                var entity = figure.GetWeakEntity();
                entity.Skeleton.SetAgentActionChannel(0, in ActionIndexCache.act_horse_stand_1, (float)_random.NextDouble());
                entity.Skeleton.ForceUpdateBoneFrames();
            }

            return figure;
        }
    }
}
