using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Restoration;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for culture restorations (batch 6). Plain English, as console output is developer tooling. The
    /// decisions themselves are reached with loa.take_decision. Pattern as in LoaLandingCommands (CommandLineFunctionality
    /// in refs/1.5.7).
    /// </summary>
    internal static class LoaRestorationCommands
    {
        private const string SystemName = RestorationService.SystemName;

        private static readonly string[] MainCultures = { "empire", "vlandia", "sturgia", "battania", "khuzait", "aserai", "nord" };

        /// <summary>loa.restoration [culture] shows, per culture, its kingdoms left, its lands held, and who would take the crown.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("restoration", "loa")]
        public static string Report(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var restoration = LoaServices.RestorationOrNull;
            if (restoration == null || !restoration.World.HasGame)
            {
                return "Restorations are not set up. Load a campaign first.";
            }

            // With no culture named, list Calradia's that this world has: an overhaul with its own cultures has none of them.
            var cultures = args != null && args.Count > 0
                ? new[] { RestorationService.Normalize(args[0]) }
                : MainCultures.Where(restoration.World.CultureExists).ToArray();
            if (cultures.Length == 0)
            {
                return "None of Calradia's cultures are in this world. Name one: loa.restoration <culture>.";
            }

            var text = new StringBuilder($"Culture restorations {(restoration.Enabled ? "on" : "off")}.");
            foreach (var culture in cultures)
            {
                if (!restoration.World.CultureExists(culture))
                {
                    text.Append($"\n  {culture}: no such culture.");
                    continue;
                }

                var holders = restoration.World.Holders(culture);
                var restorer = restoration.World.Restorer(culture);
                text.Append($"\n  {culture}: {restoration.KingdomsLeft(culture)} kingdom(s) left, you hold {restoration.FiefsHeld(culture)} of its towns and castles, "
                    + $"others hold {holders.Sum(h => h.Fiefs)}; would restore: {(restorer == null ? "nobody" : $"{restorer.Name} ({restorer.Id})")}; "
                    + $"can restore: {RestorationService.Explain(restoration.CanRestore(culture))}.");
                foreach (var holder in holders)
                {
                    text.Append($"\n    {holder.Id}: {holder.Name}, {holder.Fiefs} fief(s){(holder.AtWarWithPlayer ? ", at war with you" : string.Empty)}");
                }
            }

            return text.ToString();
        });

        /// <summary>loa.restore_war &lt;culture&gt; declares war on every holder of the culture's lands, skipping the decision's requirements.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("restore_war", "loa")]
        public static string War(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var restoration = LoaServices.RestorationOrNull;
            if (restoration == null)
            {
                return "Restorations are not set up. Load a campaign first.";
            }

            if (args == null || args.Count == 0)
            {
                return "Usage: loa.restore_war <culture id>, e.g. loa.restore_war battania";
            }

            var result = restoration.DeclareWarOnHolders(args[0]);
            return result.Applied ? result.Message + "." : $"Not done: {result.Message}.";
        });

        /// <summary>loa.restore_kingdom &lt;culture&gt; restores the culture's realm with the player's fiefs of that culture, skipping the decision's requirements.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("restore_kingdom", "loa")]
        public static string Restore(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var restoration = LoaServices.RestorationOrNull;
            if (restoration == null)
            {
                return "Restorations are not set up. Load a campaign first.";
            }

            if (args == null || args.Count == 0)
            {
                return "Usage: loa.restore_kingdom <culture id>, e.g. loa.restore_kingdom battania";
            }

            var culture = RestorationService.Normalize(args[0]);
            var result = restoration.Restore(culture, "{=loa_restore_console_realm}Restored Realm");
            return result.Applied ? result.Message + "." : $"Not done: {result.Message}.";
        });
    }
}
