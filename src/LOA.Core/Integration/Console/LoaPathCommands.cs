using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Paths;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for paths (C13). Plain English, as console output is developer tooling.
    /// Pattern as in LoaSpawnCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaPathCommands
    {
        private const string SystemName = PathService.SystemName;

        /// <summary>loa.paths lists each path's level, XP, points and perks.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("paths", "loa")]
        public static string Paths(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Paths;
            var state = service.State;
            var text = new StringBuilder($"Paths switch {LoaServices.Settings.PathsEnabled}. Focus {state.FocusId ?? "none"} "
                + $"(can change in {service.FocusCooldownLeft:0} days). Free points {state.FreePoints}. Settlements visited {state.Visited.Count}.");
            foreach (var path in service.Paths)
            {
                service.LevelProgress(path.Id, out var into, out var needed);
                text.Append($"\n  {path.Id}: level {service.LevelOf(path.Id)}, {service.XpOf(path.Id):0} XP ({into:0}/{needed} to next), {service.PointsOf(path.Id)} point(s)");
                foreach (var tree in path.Trees)
                {
                    text.Append($"\n    {tree.Id}: ").Append(string.Join(", ", tree.Perks.Select(p => (service.HasPerk(p.Id) ? "+" : "-") + p.Id)));
                    if (tree.Trait != null)
                    {
                        text.Append($"; trait {tree.Trait.Id}{(service.HasTrait(tree) ? " (gained)" : string.Empty)}");
                    }
                }
            }

            return text.ToString();
        });

        /// <summary>loa.add_path_xp &lt;path&gt; &lt;xp&gt; adds XP, raised by the focus and path_xp like any other.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("add_path_xp", "loa")]
        public static string AddPathXp(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Paths;
            if (args == null || args.Count < 2 || !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var xp) || xp <= 0f)
            {
                return "Usage: loa.add_path_xp <path id> <xp>. Paths: " + string.Join(", ", service.Paths.Select(p => p.Id));
            }

            if (service.FindPath(args[0]) == null)
            {
                return $"No path {args[0]}.";
            }

            var added = service.AddXp(args[0], xp);
            PathsBehavior.TellLevelUps();
            return $"Added {added:0} XP to {args[0]}: now level {service.LevelOf(args[0])}, {service.PointsOf(args[0])} point(s).";
        });

        /// <summary>loa.take_perk &lt;perk&gt; takes a perk with a path or free point.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("take_perk", "loa")]
        public static string TakePerk(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.take_perk <perk id>. See loa.paths.";
            }

            var failure = LoaServices.Paths.TakePerk(args[0]);
            return failure == PathFailure.None ? $"Took {args[0]}." : $"Not taken: {failure}.";
        });

        /// <summary>loa.path_focus &lt;path&gt; [force] sets the focus; force skips the cooldown.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("path_focus", "loa")]
        public static string PathFocus(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.path_focus <path id> [force].";
            }

            var failure = LoaServices.Paths.SetFocus(args[0], args.Count > 1 && args[1] == "force");
            return failure == PathFailure.None ? $"Focus is now {args[0]}." : $"Not changed: {failure}.";
        });

        /// <summary>loa.perk_point [count] adds free perk points.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("perk_point", "loa")]
        public static string PerkPoint(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var count = 1;
            if (args != null && args.Count > 0 && (!int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count <= 0))
            {
                return "Usage: loa.perk_point [count].";
            }

            var added = LoaServices.Paths.AddFreePoints(count);
            return added > 0 ? $"Added {added} free point(s); {LoaServices.PathState.FreePoints} now." : "No points added: paths are switched off.";
        });

        /// <summary>loa.path_activity &lt;activity&gt; [count] records an activity, to test a path's gains.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("path_activity", "loa")]
        public static string PathActivity(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1 || !LOA.Services.Content.PathActivities.All.Contains(args[0]))
            {
                return "Usage: loa.path_activity <activity> [count]. Activities: " + string.Join(", ", LOA.Services.Content.PathActivities.All);
            }

            var count = 1;
            if (args.Count > 1 && (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count <= 0))
            {
                return "The count must be a whole number above 0.";
            }

            LoaServices.Paths.Record(args[0], count);
            PathsBehavior.TellLevelUps();
            return $"Recorded {args[0]} x{count}. See loa.paths.";
        });
    }
}
