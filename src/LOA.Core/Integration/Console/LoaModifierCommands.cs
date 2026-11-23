using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for the bonus stack. Console output is developer tooling, so it is plain English
    /// rather than localized. The attribute pattern follows CampaignCheats.cs in refs/1.5.7, and
    /// CommandLineFunctionality.cs, which turns ("bonuses", "loa") into "loa.bonuses".
    /// </summary>
    internal static class LoaModifierCommands
    {
        private static int _nextConsoleSource = 1;

        [CommandLineFunctionality.CommandLineArgumentFunction("add_modifier", "loa")]
        public static string AddModifier(List<string> args) => Run(() =>
        {
            var service = LoaServices.Modifiers;
            if (!ModifierCommand.TryParseAdd(args ?? new List<string>(), service, LoaServices.Clock.Now, _nextConsoleSource, out var modifier, out var error))
            {
                return error;
            }

            _nextConsoleSource++;
            service.Add(modifier!);
            return $"Added {modifier}. Hover the party speed on the map to see it.";
        });

        [CommandLineFunctionality.CommandLineArgumentFunction("remove_modifiers", "loa")]
        public static string RemoveModifiers(List<string> args) => Run(() =>
        {
            var removed = LoaServices.Modifiers.RemoveSourcesStartingWith(ModifierCommand.ConsoleSourcePrefix);
            return $"Removed {removed} console modifier(s).";
        });

        [CommandLineFunctionality.CommandLineArgumentFunction("bonuses", "loa")]
        public static string Bonuses(List<string> args) => Run(() =>
        {
            var service = LoaServices.Modifiers;
            service.RemoveExpired();
            var active = service.GetActive();
            if (active.Count == 0)
            {
                return "No active LOA bonuses.";
            }

            var text = new StringBuilder();
            foreach (var group in active.GroupBy(m => m.Stat))
            {
                var breakdown = service.Calculate(group.Key);
                text.AppendLine($"{group.Key}: flat {breakdown.FlatTotal:+0.##;-0.##;0}, percent {breakdown.PercentTotal * 100f:+0.##;-0.##;0}%"
                    + (breakdown.CapReduction > 0f ? $" (cap removed {breakdown.CapReduction * 100f:0.##}%)" : string.Empty));
                foreach (var modifier in group)
                {
                    text.AppendLine($"  {modifier}");
                }
            }

            return text.ToString().TrimEnd();
        });

        private static string Run(Func<string> command)
        {
            if (Campaign.Current == null)
            {
                return "Start or load a campaign first.";
            }

            if (!LoaServices.IsReady)
            {
                return "LOA did not start for this campaign. Check the LOA log.";
            }

            try
            {
                return command();
            }
            catch (Exception ex)
            {
                LoaLog.Error("Modifiers", "Console command failed", ex);
                return $"Failed: {ex.Message}";
            }
        }
    }
}
