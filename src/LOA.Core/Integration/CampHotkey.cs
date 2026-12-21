using System;
using LOA.Services;
using LOA.Systems.Bands;
using LOA.UI.Camp;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace LOA.Integration
{
    /// <summary>
    /// Opens the camp screen (U01) when X is pressed while the campaign map shows, in a menu too: the screen
    /// opens and greys out what can't be done there. With the Camp screen switch off, X opens the camp menu as
    /// before, which only opens on the open map. SubModule.OnApplicationTick calls Tick each frame. The key is
    /// read from the map's scene layer, as vanilla's own map keys are, also in menus (refs/1.5.7
    /// SandBox.View/Map/MapScreen.cs, TickNavigationInput from AfterWaitTick). It is ignored while a layer of
    /// another screen has focus or the focused layer is typing into a text box. No vanilla map hotkey uses X.
    /// </summary>
    internal static class CampHotkey
    {
        public const InputKey Key = InputKey.X;

        private static bool _failed;

        /// <summary>
        /// True when the camp key, or the camp button on the map bar, has something to open. Batch 4 note 1: a
        /// landed lord's camp key opens the lord's camp, which needs Landing, not Bands.
        /// </summary>
        public static bool Usable =>
            Campaign.Current != null && LoaServices.IsReady
            && (LoaServices.Settings.BandsEnabled || (LoaServices.Settings.LandingEnabled && !GameClans.IsAdventurer(Clan.PlayerClan)));

        /// <summary>
        /// Opens the camp the player has: the lord's camp menu for a landed lord, else the camp screen, or the camp
        /// menu with the camp screen switch off. The menus only open on the open map. Returns why nothing opened, or
        /// null. Shared by the X key and the map bar's camp button (batch 5), so both open the same thing.
        /// </summary>
        public static string? Open(MapScreen map)
        {
            // A landed lord sees the camp screen too, read-only (its buttons grey out), with the way back to the road
            // on its Decisions tab. Only without the screen does the lord's small menu open instead.
            var lord = LoaServices.Settings.LandingEnabled && !GameClans.IsAdventurer(Clan.PlayerClan);
            var screen = LoaServices.Settings.CampScreenEnabled && LoaServices.Settings.BandsEnabled;
            return lord && !screen
                ? map.IsInMenu ? null : LOA.Systems.Landing.LordCampMenu.TryOpen()
                : LoaServices.Settings.CampScreenEnabled
                    ? CampScreenView.TryOpen()
                    : map.IsInMenu ? null : CampMenu.TryOpen();
        }

        public static void Tick()
        {
            if (_failed)
            {
                return;
            }

            try
            {
                if (!Usable)
                {
                    return;
                }

                var map = MapScreen.Instance;
                if (map == null || !map.IsActive || map.SceneLayer == null || ScreenManager.TopScreen != map)
                {
                    return;
                }

                var focused = ScreenManager.FocusedLayer;
                if (focused == null || focused.IsFocusedOnInput() || !(focused == map.SceneLayer || (map.IsInMenu && map.Layers.Contains(focused))))
                {
                    return;
                }

                if (!map.SceneLayer.Input.IsKeyReleased(Key) || CampScreenView.IsOpen)
                {
                    return;
                }

                var reason = Open(map);
                if (reason != null)
                {
                    LoaLog.Info("Bands", $"Camp hotkey: {reason}");
                }
            }
            catch (Exception ex)
            {
                // Logged once, then the hotkey stays off for the session rather than failing every frame.
                _failed = true;
                LoaLog.Error("Bands", "The camp hotkey failed and is off until the game restarts", ex);
            }
        }
    }
}
