using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Spawning;
using LOA.Systems.Activities;
using LOA.UI.Activities;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for activities such as the hunt. Plain English, as console output is developer tooling.
    /// Pattern as in LoaSpawnCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaActivityCommands
    {
        private const string SystemName = ActivityService.SystemName;

        /// <summary>loa.activities lists the activities, their cooldowns and the outing under way.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("activities", "loa")]
        public static string Activities(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = Service(out var why);
            if (service == null)
            {
                return why;
            }

            var text = new StringBuilder();
            foreach (var template in service.All)
            {
                service.CanPlan(template.Id, out var reason);
                text.AppendLine($"{template.Id}: {(service.IsOn(template.Id) ? "on" : "off")}, cooldown left {service.CooldownLeft(template.Id):0.#} day(s), "
                    + $"cost {template.Cost}. {reason.Plain()}");
            }

            text.Append(Describe(service));
            return text.ToString();
        });

        /// <summary>loa.plan_activity &lt;id&gt; opens the planning map, as the camp decision does. The cost is paid on confirming.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("plan_activity", "loa")]
        public static string PlanActivity(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = Service(out var why);
            if (service == null)
            {
                return why;
            }

            var id = args != null && args.Count > 0 ? args[0] : LoaServices.HuntActivityId;
            if (service.Find(id) == null)
            {
                return $"There is no activity \"{id}\". Activities: {string.Join(", ", service.All.Select(a => a.Id))}";
            }

            if (!service.CanPlan(id, out var reason))
            {
                return $"Can't plan {id}: {reason.Plain()}";
            }

            return ActivityMapView.RequestPlanning(id)
                ? $"Planning {id}: close the console to see the map. {service.Grounds(id).Count} grounds within reach."
                : "The map is not showing, so the planning map can't open.";
        });

        /// <summary>
        /// loa.spawn_hunt_site [culture] places the hunt's site where the party stands, free and without a cooldown, and arrives
        /// there at once, so the activity window opens when the console closes. The culture (such as vlandia) picks the pursuit; by default the nearest village's.
        /// </summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("spawn_hunt_site", "loa")]
        public static string SpawnHuntSite(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = Service(out var why);
            if (service == null)
            {
                return why;
            }

            var id = LoaServices.HuntActivityId;
            if (service.Find(id) == null || !service.IsOn(id))
            {
                return "The hunt is missing or switched off.";
            }

            if (service.Run != null)
            {
                return $"An outing is already under way ({service.Run.ActivityId}). End it first with loa.end_activity.";
            }

            var world = LoaServices.ActivityWorldOrNull;
            if (world?.PlayerPosition is not MapPoint here)
            {
                return "The player has no party on the map.";
            }

            var nearest = world.FindGrounds(30f, LOA.Services.Content.ActivityVenues.All).OrderBy(g => g.Days).FirstOrDefault();
            var culture = args != null && args.Count > 0 ? args[0] : nearest?.CultureId ?? string.Empty;
            var ground = new ActivityGround(nearest?.SettlementId ?? string.Empty, nearest?.Name ?? "here", culture, here,
                CampaignActivities.TerrainAt(here), 0f);
            var run = service.PlaceSite(id, ground);
            ActivitiesBehavior.Current?.OnSiteReached();
            return $"Placed the hunt's site where you stand (culture \"{run.Culture}\", terrain \"{run.Terrain}\", near {ground.Name}). "
                + "Close the console: the activity window opens and offers the pursuit.";
        });

        /// <summary>loa.start_hunt &lt;pursuit&gt; skips the pursuit choice of the outing under way and starts its dilemmas.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("start_hunt", "loa")]
        public static string StartHunt(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = Service(out var why);
            if (service == null)
            {
                return why;
            }

            var pursuits = LoaServices.Content?.Pursuits.Entries.Select(e => e.Value).Where(q => q.Activity == LoaServices.HuntActivityId).ToList()
                ?? new List<LOA.Services.Content.PursuitTemplate>();
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.start_hunt <pursuit id>. Pursuit: " + string.Join(", ", pursuits.Select(q => $"{q.Id} ({q.Risk})"));
            }

            var pursuit = service.FindPursuit(args[0]);
            if (pursuit == null)
            {
                return $"There is no pursuit \"{args[0]}\".";
            }

            if (service.Run == null)
            {
                return "No outing is under way. Use loa.spawn_hunt_site first.";
            }

            return service.StartWith(pursuit)
                ? $"Hunting {pursuit.Id}: the first dilemma comes up in the activity window within a few hours. Chance now {service.Chance().Total}%."
                : $"Could not start with {pursuit.Id}: it must belong to {service.Run.ActivityId}, and the outing must not be at its outcome.";
        });

        /// <summary>loa.hunt_chance [risk] prints the chance of the outing under way, line by line.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("hunt_chance", "loa")]
        public static string HuntChance(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = Service(out var why);
            if (service == null)
            {
                return why;
            }

            var template = service.RunTemplate ?? service.Find(LoaServices.HuntActivityId);
            if (template == null)
            {
                return "The hunt is missing.";
            }

            var run = service.Run;
            var risk = args != null && args.Count > 0 ? args[0] : run?.Risk is string r && r.Length > 0 ? r : template.Risks.FirstOrDefault()?.Id ?? string.Empty;
            var terrain = run?.Terrain ?? (LoaServices.ActivityWorldOrNull?.PlayerPosition is MapPoint here ? CampaignActivities.TerrainAt(here) : string.Empty);
            var chance = service.ChanceFor(template, risk, terrain, run?.Progress ?? 0);
            var text = new StringBuilder($"{template.Id}, {risk} risk, terrain \"{terrain}\": {chance.Total}%\n");
            foreach (var line in chance.Lines)
            {
                text.AppendLine($"  {line.Value.ToString("+0;-0", CultureInfo.InvariantCulture)}  {new TextObject(line.Text)}");
            }

            return text.ToString();
        });

        /// <summary>loa.end_activity ends the outing under way, without rewards.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("end_activity", "loa")]
        public static string EndActivity(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = Service(out var why);
            if (service == null)
            {
                return why;
            }

            return service.End("ended from the console") ? "The outing is over." : "No outing is under way.";
        });

        /// <summary>loa.reset_activity_cooldown [id] lets an activity be planned again at once.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("reset_activity_cooldown", "loa")]
        public static string ResetCooldown(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var id = args != null && args.Count > 0 ? args[0] : LoaServices.HuntActivityId;
            return LoaServices.ActivityState.ForgetCooldown(id) ? $"{id} can be planned again." : $"{id} had no cooldown.";
        });

        private static ActivityService? Service(out string why)
        {
            var service = LoaServices.IsReady ? LoaServices.ActivitiesOrNull : null;
            why = service == null ? "Activities are not running: no campaign, or LOA failed to start." : string.Empty;
            return service;
        }

        private static string Describe(ActivityService service)
        {
            var run = service.Run;
            if (run == null)
            {
                return "No outing under way.";
            }

            return $"Under way: {run.ActivityId} near {run.GroundId} ({run.Culture}, {run.Terrain}), stage {run.Stage}, "
                + $"pursuit {(run.Pursuit.Length == 0 ? "none yet" : $"{run.Pursuit} ({run.Risk})")}, phase {run.Phase} done {run.PhaseDone} of "
                + $"[{string.Join("/", run.PhaseCounts)}], progress {run.Progress}, next due day {run.NextDue:0.00}, "
                + $"waiting on \"{run.AwaitingEvent}\", chance {service.Chance().Total}%.";
        }
    }
}
