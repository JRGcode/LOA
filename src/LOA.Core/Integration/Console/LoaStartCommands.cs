using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Starts;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for starts (C19). Plain English, as console output is developer tooling.
    /// Pattern as in LoaSpawnCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaStartCommands
    {
        private const string SystemName = StartService.SystemName;

        /// <summary>loa.starts lists the loaded starts and the one this game began with.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("starts", "loa")]
        public static string Starts(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = new StartService(LoaServices.Content, LoaServices.TroopCulture, LoaServices.SkillExists);
            var text = new StringBuilder($"Starts {(LoaServices.Settings.StartsEnabled ? "on" : "off")}. This game began with: {StartsBehavior.Current?.StartId ?? "none"}.");
            var all = service.All();
            text.Append($"\nStarts: {all.Count}");
            foreach (var start in all)
            {
                text.Append($"\n  {start.Id} [{start.Type}] culture {start.Culture ?? "-"}, town {start.SuggestedTown ?? "-"}, "
                    + $"chains {(start.Chains.Count == 0 ? "-" : string.Join(", ", start.Chains))}, intro {start.IntroEvent ?? "-"}");
            }

            return text.ToString();
        });

        /// <summary>
        /// loa.apply_start &lt;id&gt; applies a start to the current hero now, as if the game had begun with it: gold,
        /// skills, traits, bands, artifacts, purpose, its chains and intro event, then the town question. A custom
        /// start asks for its picks first. Character creation is not run again.
        /// </summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("apply_start", "loa")]
        public static string ApplyStart(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = new StartService(LoaServices.Content, LoaServices.TroopCulture, LoaServices.SkillExists);
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.apply_start <start id>. Starts: " + string.Join(", ", service.All().Select(s => s.Id));
            }

            var template = service.Find(args[0]);
            if (template == null)
            {
                return $"No start '{args[0]}'. Starts: " + string.Join(", ", service.All().Select(s => s.Id));
            }

            var behavior = StartsBehavior.Current;
            if (behavior == null)
            {
                return "The starts behaviour is not running.";
            }

            if (StartsBehavior.Busy)
            {
                return "A start is already asking its questions; answer them first.";
            }

            var choice = template.IsFeatured ? service.Featured(template)
                : template.IsRandom ? service.Roll(template, LoaServices.Random)
                : null;
            behavior.Begin(new PendingStart(template, choice));
            return $"Applied {template.Id}. Close the console to answer its questions. Gold, skills and traits are set; bands and artifacts are added to what the party has; the culture and face stay as they are.";
        });
    }
}
