using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Provisions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for provisions. Plain English, as console output is developer tooling. Pattern as in
    /// LoaModifierCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaProvisionCommands
    {
        private const string SystemName = "Provisions";
        private const int MaxAmount = 100000;

        /// <summary>loa.provisions prints the stockpile, capacity, use, days left and whether provisions apply.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("provisions", "loa")]
        public static string Provisions(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Provisions;
            var text = new StringBuilder(
                $"Provisions: {service.Store.Amount:0.##} of {service.Capacity} (base {ProvisionRules.BaseCapacity} + {ProvisionRules.CapacityPerMan} x {service.Men} men)"
                + $", {service.Rations.ToString("0.##", CultureInfo.InvariantCulture)} rations (tier-weighted)"
                + $", about {service.DailyMarchCost.ToString("0.##", CultureInfo.InvariantCulture)} a day marching on open ground"
                + $", {service.DaysLeft} day(s) left, food pooled: {service.Store.Converted}");
            text.Append('\n').Append($"  Applies to the player's party: {Upkeep.ProvisionsApplyToPlayer()} (switch {LoaServices.Settings.ProvisionsEnabled})"
                + $", no wages: {Upkeep.WagesOff(MobileParty.MainParty)} (switch {LoaServices.Settings.AdventurerWagesOff})");
            if (LoaServices.Provisions.Store.TownSold.Count > 0)
            {
                text.Append('\n').Append("  Towns restocking: " + string.Join(", ", service.Store.TownSold.Select(t => $"{t.Key} -{t.Value:0.#}")));
            }

            foreach (var m in service.UseBreakdown.Modifiers.Concat(service.TerrainBreakdown.Modifiers).Concat(service.CapacityBreakdown.Modifiers))
            {
                text.Append('\n').Append($"  {m.Stat}: {m.SourceName} {m.Value:+0.##;-0.##;0} {m.Kind}");
            }

            return text.ToString();
        });

        /// <summary>loa.give_provisions &lt;n&gt; adds provisions, ignoring capacity.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("give_provisions", "loa")]
        public static string GiveProvisions(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!TryAmount(args, out var amount))
            {
                return "Usage: loa.give_provisions <amount>, 1 to " + MaxAmount + ".";
            }

            LoaServices.Provisions.AddOverCapacity(amount);
            return $"Added {amount} provisions. Now {LoaServices.ProvisionStore.Amount:0.##}.";
        });

        /// <summary>loa.set_provisions &lt;n&gt; sets the stockpile, 0 to test starvation.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("set_provisions", "loa")]
        public static string SetProvisions(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count == 0 || !int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount) || amount < 0 || amount > MaxAmount)
            {
                return "Usage: loa.set_provisions <amount>, 0 to " + MaxAmount + ".";
            }

            LoaServices.ProvisionStore.Amount = amount;
            return $"Provisions set to {amount}.";
        });

        private static bool TryAmount(List<string> args, out int amount)
        {
            amount = 0;
            return args != null && args.Count > 0
                && int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out amount)
                && amount > 0 && amount <= MaxAmount;
        }
    }
}
