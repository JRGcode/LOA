using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LOA.Services;
using SandBox.GauntletUI.Map;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace LOA.Adapters
{
    /// <summary>
    /// Adds a button to the map's bottom bar, after clan, party, inventory and the rest, just before the last one (batch 5).
    /// <para>
    /// The bar lists one MapNavigationItemVM per INavigationElement in MapNavigationVM.NavigationItems, and
    /// MapBar.xml draws each with an item template, so an item added to that list gets a button, the red "!"
    /// badge when its element has an alert, and the alert's tooltip, all vanilla's own (refs/1.5.7
    /// TaleWorlds.CampaignSystem.ViewModelCollection/Map/MapBar/MapNavigationVM.cs and MapNavigationItemVM.cs;
    /// SandBox/GUI/Prefabs/Map/MapBar.xml). LOA's goes in the second-to-last place: each button's frame is the layer named
    /// after its StringId, and the last button's (vanilla's kingdom) is the bar's curved end piece, so the last button
    /// must stay last for the bar to keep its shape. Adding to the list keeps every other mod's buttons in order and
    /// needs no OverrideView, where only the last override would win. The list is reached through
    /// MapScreen.GetMapView&lt;GauntletMapBarView&gt;() (it stands in for MapBarView through [OverrideView] and is
    /// a MapView, not a MapBarView, so GetMapView&lt;MapBarView&gt; finds nothing; a subclass of it still matches).
    /// GauntletMapBarView keeps its layer in the protected field
    /// _mapBarGlobalLayer, and GauntletMapBarGlobalLayer keeps its MapBarVM in the protected field _dataSource
    /// (refs/1.5.7 SandBox.GauntletUI/Map/GauntletMapBarView.cs, GauntletMapBarGlobalLayer.cs). If either field
    /// is gone, or a mod replaced the bar with a view of its own, the button is not added and this is logged once.
    /// </para>
    /// <para>
    /// The button's frame and icon come from layers named after the element's StringId in the brushes
    /// "MapBar.Left.Button.Backgrounds" and "MapBar.Left.Icons" (IconBrushWidget.UpdateIcon reads
    /// IconBrush.GetLayer(IconID); refs/1.5.7 TaleWorlds.MountAndBlade.GauntletUI.Widgets/IconBrushWidget.cs).
    /// Brushes are shared from UIResourceManager.BrushFactory, so LOA adds those layers once, before the item, as
    /// copies of the clan button's layers with its own icon sprite. Layers lost to a brush reload come back the
    /// next time the map opens.
    /// </para>
    /// </summary>
    internal static class MapBarButtons
    {
        private const string SystemName = "Camp";
        private const string Backgrounds = "MapBar.Left.Button.Backgrounds";
        private const string Icons = "MapBar.Left.Icons";
        private const string TemplateLayer = "clan";

        private static readonly FieldInfo? GlobalLayerField = AccessTools.Field(typeof(GauntletMapBarView), "_mapBarGlobalLayer");
        private static readonly FieldInfo? DataSourceField = AccessTools.Field(typeof(GauntletMapBarGlobalLayer), "_dataSource");
        private static readonly FieldInfo? HandlerField = AccessTools.Field(typeof(GauntletMapBarGlobalLayer), "_mapNavigationHandler");

        private static bool _warned;

        /// <summary>True when the fields the button needs exist in this game version. Checked once at start-up.</summary>
        public static bool Supported => GlobalLayerField != null && DataSourceField != null;

        /// <summary>Logs at start-up whether the map bar can take LOA's button.</summary>
        public static void CheckAtStartup()
        {
            if (!Supported)
            {
                Warn("GauntletMapBarView._mapBarGlobalLayer or GauntletMapBarGlobalLayer._dataSource is missing in this game version");
            }
        }

        /// <summary>
        /// Adds <paramref name="element"/> to the map's bar just before its last button (or alone, if it has none), with <paramref name="icon"/> as its icon
        /// (the clan icon if null). Does nothing if a button with its StringId is already there. False if it couldn't.
        /// </summary>
        public static bool TryAdd(MapScreen map, INavigationElement element, Sprite? icon)
        {
            try
            {
                var layer = Layer(map);
                var items = layer == null ? null : (DataSourceField?.GetValue(layer) as MapBarVM)?.MapNavigation?.NavigationItems;
                if (items == null)
                {
                    Warn("the map bar's button list could not be found (another mod may replace the bar)");
                    return false;
                }

                if (items.Any(item => item.ItemId == element.StringId))
                {
                    return true;
                }

                var factory = UIResourceManager.BrushFactory;
                if (!CopyLayer(factory?.GetBrush(Backgrounds), element.StringId, null)
                    || !CopyLayer(factory?.GetBrush(Icons), element.StringId, icon))
                {
                    Warn($"the brushes {Backgrounds} and {Icons} have no \"{TemplateLayer}\" layer to copy");
                    return false;
                }

                items.Insert(Math.Max(0, items.Count - 1), new MapNavigationItemVM(element));
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not add the camp button to the map bar; X still opens the camp", ex);
                return false;
            }
        }

        /// <summary>
        /// The bar's own navigation handler, for MapNavigationHelper.IsNavigationBarEnabled, which must not get
        /// null (it calls handler.GetElements(); refs/1.5.7 SandBox.View/Map/Navigation/MapNavigationHelper.cs).
        /// </summary>
        public static SandBox.View.Map.Navigation.MapNavigationHandler? Handler(MapScreen map)
        {
            try
            {
                var layer = Layer(map);
                return layer == null ? null : HandlerField?.GetValue(layer) as SandBox.View.Map.Navigation.MapNavigationHandler;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static GauntletMapBarGlobalLayer? Layer(MapScreen map)
        {
            var view = Supported ? map.GetMapView<GauntletMapBarView>() : null;
            if (view == null)
            {
                return null;
            }

            return GlobalLayerField!.GetValue(view) as GauntletMapBarGlobalLayer;
        }

        /// <summary>Adds a layer named <paramref name="name"/> copied from the clan layer, unless the brush has one.</summary>
        private static bool CopyLayer(Brush? brush, string name, Sprite? sprite)
        {
            var source = brush?.GetLayer(TemplateLayer);
            if (brush == null || source == null)
            {
                return false;
            }

            if (brush.GetLayer(name) != null)
            {
                return true;
            }

            var layer = new BrushLayer();
            layer.FillFrom(source);
            layer.Name = name;
            if (sprite != null)
            {
                layer.Sprite = sprite;
            }

            brush.AddLayer(layer);
            return true;
        }

        private static void Warn(string why)
        {
            if (!_warned)
            {
                _warned = true;
                LoaLog.Warn(SystemName, $"No camp button on the map bar: {why}. X still opens the camp");
            }
        }
    }

    /// <summary>
    /// A sprite drawn from a whole texture, so LOA's own PNG art can stand in a brush layer. The game has the
    /// same thing as the internal SpriteFromTexture (refs/1.5.7 TaleWorlds.GauntletUI/BaseTypes/SpriteFromTexture.cs,
    /// used by MaskedTextureWidget); Sprite itself is public and abstract (TaleWorlds.TwoDimension/Sprite.cs).
    /// </summary>
    internal sealed class LoaTextureSprite : Sprite
    {
        private const int FallbackSize = 64;
        private readonly Texture _texture;

        public LoaTextureSprite(string name, Texture texture)
            : base(name, Size(texture.Width), Size(texture.Height), SpriteNinePatchParameters.Empty)
        {
            _texture = texture;
        }

        public override Texture Texture => _texture;

        public override Vec2 GetMinUvs() => Vec2.Zero;

        public override Vec2 GetMaxUvs() => Vec2.One;

        private static int Size(int pixels) => pixels > 0 ? pixels : FallbackSize;
    }
}
