using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Rewards;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for reward picks (C11). Plain English, as console output is developer tooling.
    /// Pattern as in LoaSpawnCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaRewardCommands
    {
        private const string SystemName = RewardService.SystemName;

        /// <summary>loa.rewards lists the reward tables and the picks waiting.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("rewards", "loa")]
        public static string Rewards(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Rewards;
            var text = new StringBuilder($"Reward picks switch {LoaServices.Settings.RewardPicksEnabled}, bands switch {LoaServices.Settings.BandsEnabled}.");
            text.Append($"\nWaiting picks: {service.State.Pending.Count}");
            foreach (var pick in service.State.Pending)
            {
                text.Append($"\n  {pick.Id} from {pick.SourceId} ({pick.TableId}): ").Append(string.Join("; ", pick.Options.Select(o => o.ToString())));
            }

            text.Append("\nTables: ");
            text.Append(string.Join(", ", service.Tables.Select(t => $"{t.Id} ({t.Entries.Count} rewards)")));
            return text.ToString();
        });

        /// <summary>loa.reward_pick &lt;table&gt; draws a pick from a table and shows it.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("reward_pick", "loa")]
        public static string RewardPick(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Rewards;
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.reward_pick <table id>. Tables: " + string.Join(", ", service.Tables.Select(t => t.Id));
            }

            if (!RewardsBehavior.Running)
            {
                return "Reward picks are switched off in Mod Options.";
            }

            var pick = service.Offer(args[0], "console", "{=loa_reward_console_source}A test from the console");
            if (pick == null)
            {
                return $"No pick: table {args[0]} is missing or has nothing the game can give now. See the LOA log.";
            }

            Show();
            return $"Offered {pick.Id}: {string.Join("; ", pick.Options.Select(o => o.ToString()))}. Close the console to choose.";
        });

        /// <summary>loa.reward_show shows the oldest waiting pick again, e.g. after its popup was lost.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("reward_show", "loa")]
        public static string RewardShow(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!RewardsBehavior.Running)
            {
                return "Reward picks are switched off in Mod Options.";
            }

            var count = LoaServices.RewardState.Pending.Count;
            if (count == 0)
            {
                return "No reward picks are waiting.";
            }

            Show();
            return $"Showing the oldest of {count} waiting pick(s). Close the console to choose.";
        });

        /// <summary>loa.reward_discard &lt;pick id&gt; drops a waiting pick without giving anything.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("reward_discard", "loa")]
        public static string RewardDiscard(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.reward_discard <pick id>. See loa.rewards for the ids.";
            }

            return LoaServices.Rewards.Discard(args[0]) ? $"Discarded {args[0]}." : $"No waiting pick {args[0]}.";
        });

        private static void Show() => Campaign.Current.GetCampaignBehavior<RewardsBehavior>()?.ShowNext(force: true);
    }
}
