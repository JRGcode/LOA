using System;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Integration
{
    /// <summary>
    /// Whether provisions and the no-wages rule apply to a party: only the player's own party, only while the
    /// player's clan is an adventurer clan, and only with the switch on. Every check fails closed (vanilla
    /// food and wages win) on any error. Checked against refs/1.5.7: MobileParty.IsMainParty, Clan.PlayerClan.
    /// </summary>
    internal static class Upkeep
    {
        private static bool _loggedFailure;

        /// <summary>True while provisions replace food for this party.</summary>
        public static bool ProvisionsApply(MobileParty? party) =>
            Safe(() => party != null && party.IsMainParty && LoaServices.Settings.ProvisionsEnabled && IsAdventurerPlayer());

        /// <summary>True while provisions replace food for the player's party.</summary>
        public static bool ProvisionsApplyToPlayer() => ProvisionsApply(Campaign.Current == null ? null : MobileParty.MainParty);

        /// <summary>True while this party pays no troop wages.</summary>
        public static bool WagesOff(MobileParty? party) =>
            Safe(() => party != null && party.IsMainParty && LoaServices.Settings.AdventurerWagesOff && IsAdventurerPlayer());

        private static bool IsAdventurerPlayer() => LoaServices.IsReady && GameClans.IsAdventurer(Clan.PlayerClan);

        private static bool Safe(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Provisions", "Upkeep check failed; using vanilla food and wages", ex);
                }

                return false;
            }
        }
    }
}
