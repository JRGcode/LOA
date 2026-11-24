using System;
using LOA.Services;
using LOA.Systems.Bands;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace LOA.Integration
{
    /// <summary>
    /// Opens the camp menu when X is pressed on the campaign map. SubModule.OnApplicationTick calls Tick each
    /// frame. It only reads the key while the map's scene layer has focus and no menu, conversation or
    /// battle is open, so X typed in a text box or another screen is ignored. No vanilla map hotkey uses X
    /// (checked in refs/1.5.7 SandBox.View/Map/MapScreen.cs). The key is fixed for now; the Gauntlet camp
    /// screen brings a rebindable one.
    /// </summary>
    internal static class CampHotkey
    {
        public const InputKey Key = InputKey.X;

        private static bool _failed;

        public static void Tick()
        {
            if (_failed)
            {
                return;
            }

            try
            {
                if (Campaign.Current == null || !LoaServices.IsReady || !LoaServices.Settings.BandsEnabled)
                {
                    return;
                }

                var map = MapScreen.Instance;
                if (map == null || !map.IsActive || map.IsInMenu || map.SceneLayer == null)
                {
                    return;
                }

                if (ScreenManager.FocusedLayer != map.SceneLayer || !map.SceneLayer.Input.IsKeyReleased(Key))
                {
                    return;
                }

                var reason = CampMenu.TryOpen();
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
