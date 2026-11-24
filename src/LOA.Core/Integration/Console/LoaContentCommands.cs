using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Integration.Content;
using LOA.Services;
using LOA.Services.Content;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>Debug commands for content packs. Output is developer tooling, so plain English rather than localized.</summary>
    internal static class LoaContentCommands
    {
        private const string SystemName = "Content";

        /// <summary>The most issues loa.reload prints; the log has them all.</summary>
        private const int MaxIssuesShown = 25;

        /// <summary>loa.reload reloads every content pack and prints what went wrong.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("reload", "loa")]
        public static string Reload(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var set = ContentStartup.Reload();
            var text = new StringBuilder(ContentStartup.Summary(set));
            foreach (var issue in set.Issues.Take(MaxIssuesShown))
            {
                text.Append('\n').Append("  ").Append(issue);
            }

            if (set.Issues.Count > MaxIssuesShown)
            {
                text.Append('\n').Append($"  ...and {set.Issues.Count - MaxIssuesShown} more in the LOA log.");
            }

            return text.ToString();
        });

        /// <summary>loa.packs lists the loaded packs in load order, every definition with its winning pack, and the overrides.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("packs", "loa")]
        public static string Packs(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var set = LoaServices.Content;
            if (set == null)
            {
                return "No content is loaded. Run loa.reload.";
            }

            var text = new StringBuilder("Packs, in load order:");
            foreach (var pack in set.Packs)
            {
                text.Append('\n').Append($"  {pack.Id}  module {pack.Source.ModuleId}, API {pack.ApiVersion}, {pack.FileCount} file(s), {pack.DefinitionCount} definition(s)");
            }

            AppendEntries(text, set.ScriptedConditions);
            AppendEntries(text, set.ScriptedEffects);
            AppendEntries(text, set.Bands);

            text.Append('\n').Append($"Overrides ({set.Overrides.Count}):");
            foreach (var line in set.Overrides)
            {
                text.Append('\n').Append("  ").Append(line);
            }

            text.Append('\n').Append($"{set.ErrorCount} error(s), {set.WarningCount} warning(s). loa.reload lists them.");
            return text.ToString();
        });

        private static void AppendEntries<T>(StringBuilder text, ContentRegistry<T> registry)
            where T : class
        {
            text.Append('\n').Append($"{registry.TypeName}s ({registry.Count}):");
            foreach (var entry in registry.Entries)
            {
                text.Append('\n').Append($"  {entry.Id}  from {entry.PackId}");
            }
        }
    }
}
