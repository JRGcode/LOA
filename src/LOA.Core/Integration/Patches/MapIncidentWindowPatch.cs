using HarmonyLib;
using LOA.Adapters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Incidents;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// With the "Game incidents in LOA's window" setting on, the game's map incident popup is replaced by LOA's event
    /// window (CampaignIncidents). A prefix on MapState.StartIncident that skips the original only when LOA's window
    /// took the incident; when the setting is off, LOA isn't ready, or the window can't open, the original runs and the
    /// game's popup shows as normal.
    /// Why a patch: the incident is handed to the map view through MapState.StartIncident -> IMapStateHandler.
    /// OnIncidentStarted, which Campaign.Tick calls after it has checked the incident. No campaign event or model sits
    /// between, and the handler is the game's map screen, which LOA does not replace.
    /// Checked against refs/1.5.7 GameState/MapState.cs (StartIncident), Campaign.cs (the only caller) and
    /// SandBox.View MapScreen.cs (OnIncidentStarted adds the MapIncidentView).
    /// </summary>
    internal static class MapIncidentWindowPatch
    {
        private const string SystemName = "Events";

        public static void Apply(Harmony harmony)
        {
            var target = AccessTools.Method(typeof(MapState), nameof(MapState.StartIncident), new[] { typeof(Incident) });
            LoaPatches.TryPrefix(harmony, SystemName, target, "MapState.StartIncident", typeof(MapIncidentWindowPatch), nameof(Prefix));
        }

        public static bool Prefix(Incident incident) => !CampaignIncidents.TryShow(incident);
    }
}
