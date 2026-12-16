using System;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Integration
{
    /// <summary>
    /// Whether provisions, the no-wages rule and the bands' party rules apply to a party: only the player's own party, only while the
    /// player's clan is an adventurer clan, and only with the switch on. Every check fails closed (vanilla
    /// food and wages win) on any error. Checked against refs/1.5.7: MobileParty.IsMainParty, Clan.PlayerClan.
    /// </summary>
    internal static class Upkeep
    {
        private static bool _loggedFailure;

        /// <summary>Native caravans and LOA quest caravans travel without starvation.</summary>
        public static bool CaravanFoodExempt(MobileParty party) => party.IsCaravan
            || (LoaServices.TryGetSpawnRegistry(out var registry)
                && registry.Find(party.StringId) is { } record && record.OwnerId.StartsWith(ContractService.SpawnOwnerPrefix, StringComparison.Ordinal)
                && LoaServices.Content?.Contracts.Entries.Any(entry => entry.Value.Type == ContractType.Escort
                    && entry.Value.SpawnId == record.TemplateId) == true);

        /// <summary>True while provisions replace food for this party.</summary>
        public static bool ProvisionsApply(MobileParty? party) =>
            Safe(() => party != null && party.IsMainParty && LoaServices.Settings.ProvisionsEnabled && IsAdventurerPlayer());

        /// <summary>True while provisions replace food for the player's party.</summary>
        public static bool ProvisionsApplyToPlayer() => ProvisionsApply(Campaign.Current == null ? null : MobileParty.MainParty);

        /// <summary>
        /// True only when it is certain provisions no longer apply to this party: the player's party, LOA ready, and
        /// either the switch off or the clan landed. Unlike the other checks this fails to false, so an error never
        /// empties the stockpile.
        /// </summary>
        public static bool ProvisionsEnded(MobileParty? party) =>
            Safe(() => party != null && party.IsMainParty && LoaServices.IsReady && Clan.PlayerClan != null
                && (!LoaServices.Settings.ProvisionsEnabled || !GameClans.IsAdventurer(Clan.PlayerClan)));

        /// <summary>True while this party pays no troop wages.</summary>
        public static bool WagesOff(MobileParty? party) =>
            Safe(() => party != null && party.IsMainParty && LoaServices.Settings.AdventurerWagesOff && IsAdventurerPlayer());

        /// <summary>
        /// True while bands, not vanilla, shape this party: the player's party, an adventurer, Bands switched on.
        /// Vanilla's party size limit and troop upgrades step aside for it.
        /// </summary>
        public static bool BandsShape(MobileParty? party) =>
            Safe(() => party != null && party.IsMainParty && LoaServices.Settings.BandsEnabled && IsAdventurerPlayer());

        /// <summary>True while bands shape the player's party.</summary>
        public static bool BandsShapePlayer() => BandsShape(Campaign.Current == null ? null : MobileParty.MainParty);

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
