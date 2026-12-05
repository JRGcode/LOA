using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Succession;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for heirs (batch 6). Plain English, as console output is developer tooling. Pattern as in
    /// LoaLandingCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaSuccessionCommands
    {
        private const string SystemName = SuccessionService.SystemName;

        /// <summary>loa.heir lists who could inherit, with their hero ids, and the named heir.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("heir", "loa")]
        public static string Heir(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var succession = LoaServices.SuccessionOrNull;
            if (succession == null)
            {
                return "Heirs are not set up. Load a campaign first.";
            }

            var named = succession.NamedHeir;
            var text = new StringBuilder($"Heirs {(succession.Enabled ? "on" : "off")}. Named heir: {(named == null ? "none" : $"{named.Name} ({named.Id})")}"
                + (named == null && succession.State.NamedHeirId != null ? $", {succession.State.NamedHeirId} can no longer inherit" : string.Empty) + ".");
            var candidates = succession.Candidates();
            text.Append(candidates.Count == 0 ? "\n  No grown family member or companion." : $"\n  {candidates.Count} could inherit:");
            foreach (var c in candidates)
            {
                var notes = new List<string> { c.Relation.ToString().ToLowerInvariant(), $"age {c.Age}" };
                if (c.InMainParty) notes.Add("in the party");
                if (c.IsPrisoner) notes.Add("prisoner");
                if (c.LeadsParty) notes.Add("leads a party");
                text.Append($"\n  {c.Id}: {c.Name} ({string.Join(", ", notes)})");
            }

            return text.ToString();
        });

        /// <summary>loa.name_heir [hero id] names that hero heir, or opens the picker with no id. A companion swears into the family.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("name_heir", "loa")]
        public static string NameHeir(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var succession = LoaServices.SuccessionOrNull;
            if (succession == null)
            {
                return "Heirs are not set up. Load a campaign first.";
            }

            if (args == null || args.Count == 0)
            {
                var asked = succession.AskToName();
                return asked.Applied ? "Close the console to choose the heir." : $"Not asked: {asked.Message}.";
            }

            var result = succession.Name(args[0]);
            return result.Applied ? result.Message + "." : $"Not named: {result.Message}. See loa.heir for the ids.";
        });

        /// <summary>loa.clear_heir forgets the named heir.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("clear_heir", "loa")]
        public static string ClearHeir(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var succession = LoaServices.SuccessionOrNull;
            if (succession == null)
            {
                return "Heirs are not set up. Load a campaign first.";
            }

            return succession.Clear() ? "No heir is named now." : "No heir was named.";
        });
    }
}
