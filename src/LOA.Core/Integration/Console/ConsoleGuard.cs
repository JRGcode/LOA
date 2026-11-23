using System;
using LOA.Services;
using TaleWorlds.CampaignSystem;

namespace LOA.Integration.Console
{
    /// <summary>Shared checks for LOA console commands: a campaign is running, LOA started, and no exception escapes.</summary>
    internal static class ConsoleGuard
    {
        public static string Run(string system, Func<string> command)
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
                LoaLog.Error(system, "Console command failed", ex);
                return $"Failed: {ex.Message}";
            }
        }
    }
}
