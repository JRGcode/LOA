using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Camp;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for the camp's upgrades and purpose (C05). Plain English, as console output is developer
    /// tooling. Pattern as in LoaProvisionCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaCampCommands
    {
        private const string SystemName = "Camp";

        /// <summary>loa.camp_state prints every upgrade's tier, the build under way, the purpose and the camp's bonuses.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("camp_state", "loa")]
        public static string CampState(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var camp = LoaServices.Camp;
            var text = new StringBuilder($"Camp applies: {CampUpgradeMenu.Applies()} (switch {LoaServices.Settings.CampEnabled})");
            foreach (var upgrade in camp.Upgrades)
            {
                text.Append('\n').Append($"  {upgrade.Id}: tier {camp.TierOf(upgrade.Id)} of {upgrade.Tiers.Count}");
            }

            var build = camp.State.Build;
            text.Append('\n').Append(build == null
                ? "Building: nothing"
                : $"Building: {build.UpgradeId} tier {build.Tier}, {build.DaysLeft} day(s) left, {build.GoldPaid} gold paid");
            text.Append('\n').Append($"Purpose: {camp.State.PurposeId ?? "none"}"
                + $", next change costs {camp.PurposeCost} gold"
                + $", cooldown {camp.PurposeCooldownLeft.ToString("0.#", CultureInfo.InvariantCulture)} of {camp.PurposeCooldownDays.ToString("0.#", CultureInfo.InvariantCulture)} day(s)");

            var bonuses = LoaServices.Modifiers.GetActive().Where(m => m.SourceId.StartsWith(CampService.SourcePrefix, System.StringComparison.Ordinal)).ToList();
            text.Append('\n').Append($"Camp bonuses: {bonuses.Count}");
            foreach (var m in bonuses)
            {
                text.Append('\n').Append($"  {m.Stat}: {m.SourceName} {m.Value:+0.##;-0.##;0} {m.Kind}");
            }

            return text.ToString();
        });

        /// <summary>loa.finish_build finishes the build under way now.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("finish_build", "loa")]
        public static string FinishBuild(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var result = LoaServices.Camp.FinishNow();
            return result == null ? "Nothing is being built." : $"Finished {result.Id} tier {result.Tier}.";
        });

        /// <summary>loa.set_upgrade &lt;id&gt; &lt;tier&gt; sets an upgrade's tier, 0 to take it down.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("set_upgrade", "loa")]
        public static string SetUpgrade(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 2 || !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var tier) || tier < 0)
            {
                return "Usage: loa.set_upgrade <upgrade id> <tier>, for example loa.set_upgrade loa:war_chest 2. Tier 0 takes it down.";
            }

            var result = LoaServices.Camp.SetTier(args[0], tier);
            return result.Ok
                ? $"{result.Id} is now tier {result.Tier}."
                : $"No camp upgrade {args[0]}. Known: {string.Join(", ", LoaServices.Camp.Upgrades.Select(u => u.Id))}.";
        });

        /// <summary>loa.reset_purpose_cooldown lets the purpose change at once.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("reset_purpose_cooldown", "loa")]
        public static string ResetPurposeCooldown(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            LoaServices.Camp.ResetPurposeCooldown();
            return "The purpose can change now.";
        });
    }
}
