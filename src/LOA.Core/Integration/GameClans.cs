using System;
using LOA.Services;
using LOA.Systems.Recruitment;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Integration
{
    /// <summary>
    /// Maps game clans, heroes and parties onto LOA's adventurer state and lockdown rules.
    /// Checked against refs/1.5.7: Clan.PlayerClan, Hero.Clan, PartyBase.MobileParty and Owner,
    /// MobileParty.ActualClan, and MBObjectBase.StringId (TaleWorlds.ObjectSystem).
    /// Every check fails open: on any error it answers "not closed" so vanilla behaviour wins.
    /// </summary>
    internal static class GameClans
    {
        private static bool _loggedFailure;

        public static bool IsAdventurer(Clan? clan)
            => clan != null && LoaServices.IsReady && LoaServices.Adventurers.IsAdventurer(clan.StringId);

        /// <summary>The id stem CampaignNpcAdventurers gives every company clan (Clan.CreateClan makes it unique by adding a number).</summary>
        public const string NpcCompanyIdStem = "loa_npc_company";

        /// <summary>True for an NPC adventurer company's clan; never the player's clan.</summary>
        public static bool IsNpcCompany(Clan? clan)
            => clan != null && clan != Clan.PlayerClan && clan.StringId != null
               && clan.StringId.StartsWith(NpcCompanyIdStem, StringComparison.Ordinal);

        public static Clan? ClanOf(PartyBase? party) => party?.MobileParty?.ActualClan ?? party?.Owner?.Clan;

        public static bool ClosesVolunteers(Hero? buyer)
            => Safe(() => RecruitmentLockdown.ClosesVolunteers(LoaServices.Settings, IsAdventurer(buyer?.Clan) || UsesNpcBands(buyer?.Clan)));

        public static bool ClosesPrisoners(PartyBase? party)
            => Safe(() => RecruitmentLockdown.ClosesPrisoners(LoaServices.Settings, IsAdventurer(ClanOf(party)) || UsesNpcBands(ClanOf(party))));

        public static bool ClosesTavernMercenaries(Hero? buyer)
            => Safe(() => RecruitmentLockdown.ClosesTavernMercenaries(LoaServices.Settings, IsAdventurer(buyer?.Clan)));

        public static bool UsesNpcBands(Clan? clan) => LoaServices.IsReady && IsNpcCompany(clan)
            && LoaServices.Settings.NpcAdventurersEnabled && LoaServices.Settings.BandsEnabled;

        public static bool ClosesNpcSettlementRecruitment(PartyBase? party) =>
            Safe(() => UsesNpcBands(ClanOf(party)) && LoaServices.Settings.RecruitmentLockdown);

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
                    LoaLog.Error("Recruitment", "Lockdown check failed; leaving vanilla recruitment open", ex);
                }

                return false;
            }
        }
    }
}
