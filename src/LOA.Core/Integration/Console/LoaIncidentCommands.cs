using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Incidents;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug command for vanilla's map incidents, so a tester can check that their troop effects are held while bands
    /// shape the party (IncidentTroopEffectsPatch) without waiting for one to come up. Queues the incident the way
    /// vanilla does: IncidentManager.InvokeIncident sets MapState.NextIncident, and Campaign's tick opens it if
    /// Incident.CanIncidentBeInvoked still holds. Checked against refs/1.5.7 TaleWorlds.CampaignSystem
    /// (Incidents/IncidentManager.cs, GameState/MapState.cs, Campaign.cs, CampaignBehaviors/IncidentsCampaignBehaviour.cs).
    /// </summary>
    internal static class LoaIncidentCommands
    {
        private const string SystemName = "Bands";

        /// <summary>loa.fire_incident &lt;id&gt; opens a vanilla incident on the map; with no id it lists those that can open now.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("fire_incident", "loa")]
        public static string FireIncident(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var incidents = MBObjectManager.Instance?.GetObjectTypeList<Incident>();
            if (incidents == null)
            {
                return "No campaign is running.";
            }

            if (args == null || args.Count == 0)
            {
                var ready = incidents.Where(i => i.CanIncidentBeInvoked()).Select(i => i.StringId).OrderBy(id => id).ToList();
                return "Usage: loa.fire_incident <incident id>. Incidents whose conditions hold here and now:\n  "
                    + (ready.Count == 0 ? "(none)" : string.Join("\n  ", ready));
            }

            var incident = incidents.FirstOrDefault(i => i.StringId == args[0]);
            if (incident == null)
            {
                return $"No incident {args[0]}. Run loa.fire_incident with no id for the ones that can open here.";
            }

            if (!incident.CanIncidentBeInvoked())
            {
                return $"{incident.StringId}'s conditions don't hold here and now (party size, place or season), so it won't open.";
            }

            var mapState = GameStateManager.Current?.LastOrDefault<MapState>();
            if (mapState == null)
            {
                return "Go back to the campaign map first.";
            }

            mapState.NextIncident = incident;
            return $"{incident.StringId} opens on the next map tick. Close the console and unpause the map.";
        });
    }
}
