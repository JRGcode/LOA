using System.Collections.Generic;
using LOA.Services;
using LOA.Systems.Recruitment;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>Debug commands for adventurer state and the recruitment lockdown. Plain English: developer tooling.</summary>
    internal static class LoaRecruitmentCommands
    {
        [CommandLineFunctionality.CommandLineArgumentFunction("lockdown", "loa")]
        public static string Lockdown(List<string> args) => ConsoleGuard.Run("Recruitment", () =>
        {
            var settings = LoaServices.Settings;
            var player = GameClans.IsAdventurer(Clan.PlayerClan);
            return $"Lockdown setting: {RecruitmentLockdown.Describe(settings)}\n"
                + $"Player clan {Clan.PlayerClan.StringId} is an adventurer: {(player ? "yes" : "no")}\n"
                + $"Volunteers closed for the player: {(RecruitmentLockdown.ClosesVolunteers(settings, player) ? "yes" : "no")}\n"
                + $"Prisoners closed for the player: {(RecruitmentLockdown.ClosesPrisoners(settings, player) ? "yes" : "no")}\n"
                + $"Adventurer clans: {string.Join(", ", LoaServices.Adventurers.ToList())}";
        });

        [CommandLineFunctionality.CommandLineArgumentFunction("set_adventurer", "loa")]
        public static string SetAdventurer(List<string> args) => ConsoleGuard.Run("Recruitment", () =>
        {
            if (args == null || args.Count != 1 || !bool.TryParse(args[0], out var value))
            {
                return "Format is \"loa.set_adventurer <true|false>\". It flags or unflags the player clan.";
            }

            LoaServices.Adventurers.Set(Clan.PlayerClan.StringId, value);
            return value
                ? "The player clan is an adventurer. Recruitment follows the lockdown setting."
                : "The player clan is no longer an adventurer. Vanilla recruitment is open. Leave the settlement menu and come back to refresh it.";
        });
    }
}
