using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services;
using LOA.Systems.Landing;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// The player's clan and kingdom for landing (C24). Kingdom creation has changed between Bannerlord versions, so
    /// every call for it is here. Checked against refs/1.5.7:
    /// <list type="bullet">
    /// <item>KingdomManager.CreateKingdom(name, informalName, culture, founderClan, initialPolicies, ...), which leaves
    /// mercenary service, carries the founder's wars over and fires KingdomCreatedEvent; called as GovernorCampaignBehavior
    /// does, with the culture's DefaultPolicyList.</item>
    /// <item>KingdomCreationModel.GetAvailablePlayerKingdomCultures, Kingdom.ChangeKingdomName(name, informalName),
    /// InformationManager.ShowTextInquiry(TextInquiryData) and FactionHelper.IsKingdomNameApplicable, as the governor's
    /// "found a kingdom" dialogue names the realm.</item>
    /// <item>KingdomManager.AbdicateTheThrone, which hands the throne to the most influential eligible clan or, with
    /// none, takes the ruling clan out and destroys the kingdom; ChangeKingdomAction.ApplyByLeaveKingdom, which gives
    /// every settlement of the leaving clan to the kingdom's leader, and ApplyByLeaveKingdomAsMercenary.</item>
    /// <item>ChangeOwnerOfSettlementAction.ApplyByGift (and ApplyByDefault, for loa.give_fief, as campaign.give_settlement_to_player).</item>
    /// <item>Clan.Fiefs, Tier, Kingdom, IsUnderMercenaryService and Culture; Kingdom.RulingClan, Leader, Culture, Fiefs,
    /// IsEliminated and UnresolvedDecisions; MobileParty.MapEvent and SiegeEvent, and Hero.IsPrisoner, as
    /// DefaultKingdomCreationModel.IsPlayerKingdomAbdicationPossible checks them.</item>
    /// </list>
    /// Nothing here throws into the game.
    /// </summary>
    internal sealed class CampaignRealm : IRealmWorld
    {
        private const string SystemName = LandingService.SystemName;

        private Kingdom? _founded;

        // The player and other factions cache their wars (Clan/Kingdom.UpdateFactionsAtWarWith in refs/1.5.7).
        internal static void RefreshFactionHostility()
        {
            if (Campaign.Current == null || Clan.PlayerClan == null)
            {
                return;
            }

            foreach (var faction in Kingdom.All.Cast<IFaction>().Concat(Clan.All))
            {
                faction.UpdateFactionsAtWarWith();
            }
        }

        public string? PlayerClanId => Campaign.Current == null ? null : Clan.PlayerClan?.StringId;

        public int FiefCount => Campaign.Current == null ? 0 : Clan.PlayerClan?.Fiefs?.Count ?? 0;

        public int ClanTier => Campaign.Current == null ? 0 : Clan.PlayerClan?.Tier ?? 0;

        public RealmStanding Standing
        {
            get
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                var kingdom = clan?.Kingdom;
                if (clan == null || kingdom == null)
                {
                    return RealmStanding.Independent;
                }

                if (clan.IsUnderMercenaryService)
                {
                    return RealmStanding.Mercenary;
                }

                return kingdom.RulingClan == clan ? RealmStanding.Ruler : RealmStanding.Vassal;
            }
        }

        public string? RealmName => Campaign.Current == null ? null : Clan.PlayerClan?.Kingdom?.Name?.ToString();

        public bool InEncounter => Campaign.Current != null && MobileParty.MainParty is MobileParty party && (party.MapEvent != null || party.SiegeEvent != null);

        public bool IsPrisoner => Campaign.Current != null && Hero.MainHero?.IsPrisoner == true;

        public bool HasPendingRealmDecisions
        {
            get
            {
                var kingdom = Campaign.Current == null ? null : Clan.PlayerClan?.Kingdom;
                return kingdom != null && kingdom.RulingClan == Clan.PlayerClan && kingdom.UnresolvedDecisions.Count > 0;
            }
        }

        public bool FoundRealm(out string realmName, out string reason)
        {
            realmName = string.Empty;
            try
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                if (clan == null || Campaign.Current?.KingdomManager == null)
                {
                    reason = "there is no campaign";
                    return false;
                }

                var culture = RealmCulture(clan);
                if (culture == null)
                {
                    reason = "no culture can found a kingdom";
                    return false;
                }

                var name = new TextObject(new TextObject("{=loa_realm_default_name}Realm of {CLAN}").SetTextVariable("CLAN", clan.Name).ToString());
                _founded = Campaign.Current.KingdomManager.CreateKingdom(name, name, culture, clan, culture.DefaultPolicyList);
                realmName = _founded?.Name?.ToString() ?? name.ToString();
                reason = string.Empty;
                LoaLog.Info(SystemName, $"Created the kingdom {_founded?.StringId ?? "?"} ({realmName}) with culture {culture.StringId}");
                return _founded != null;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not create the player's kingdom", ex);
                reason = ex.Message;
                return false;
            }
        }

        public void AskRealmName()
        {
            var kingdom = _founded;
            if (kingdom == null || Campaign.Current == null)
            {
                return;
            }

            try
            {
                var title = new TextObject("{=loa_realm_name_title}Name your realm").ToString();
                var text = new TextObject("{=loa_realm_name_text}Your banner flies over your own lands now. What will your realm be called?").ToString();
                InformationManager.ShowTextInquiry(new TextInquiryData(title, text, true, true,
                    GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                    name => Rename(kingdom, name), null, false, FactionHelper.IsKingdomNameApplicable, string.Empty, kingdom.Name.ToString()));
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not ask for the realm's name; it stays {kingdom.Name}: {ex.Message}");
            }
        }

        public string? KingdomId => Campaign.Current == null ? null : Clan.PlayerClan?.Kingdom?.StringId;

        public IReadOnlyList<KingdomOption> Kingdoms
        {
            get
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                if (clan == null || Kingdom.All == null)
                {
                    return Array.Empty<KingdomOption>();
                }

                return Kingdom.All
                    .Where(k => k != null && !k.IsEliminated && k.RulingClan != clan && k.Leader != null && k.Leader.IsAlive && k.Leader != Hero.MainHero)
                    .Select(k => new KingdomOption(k.StringId, k.Leader.StringId, FactionManager.IsAtWarAgainstFaction(clan, k), k.Leader.GetRelationWithPlayer()))
                    .ToList();
            }
        }

        // Checked against refs/1.5.7: LordConversationsCampaignBehavior's oath consequence (EndMercenaryServiceAction.
        // EndByBecomingVassal for the employer's own kingdom, else EndByLeavingKingdom and ChangeKingdomAction.
        // ApplyByJoinToKingdom), its ReceiveVassalRewards (VassalRewardsModel troops, equipment and relation with the
        // leader, there through the receive screens, here straight into the party) and GainKingdomInfluenceAction.
        // ApplyForJoiningFaction with VassalRewardsModel.InfluenceReward.
        public bool SwearFealty(string rulerId, out string realmName, out string reason)
        {
            realmName = string.Empty;
            try
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                var ruler = CampaignContracts.FindHero(rulerId);
                var kingdom = ruler?.Clan?.Kingdom;
                if (clan == null || kingdom == null || kingdom.Leader != ruler)
                {
                    reason = "that hero rules no kingdom";
                    return false;
                }

                realmName = kingdom.Name?.ToString() ?? kingdom.StringId;
                if (clan.Kingdom == kingdom && clan.IsUnderMercenaryService)
                {
                    EndMercenaryServiceAction.EndByBecomingVassal(clan);
                }
                else
                {
                    if (clan.IsUnderMercenaryService)
                    {
                        EndMercenaryServiceAction.EndByLeavingKingdom(clan);
                    }

                    ChangeKingdomAction.ApplyByJoinToKingdom(clan, kingdom);
                }

                var rewards = Campaign.Current!.Models.VassalRewardsModel;
                var party = MobileParty.MainParty;
                if (party != null)
                {
                    party.MemberRoster.Add(rewards.GetTroopRewardsForJoiningKingdom(kingdom));
                    party.ItemRoster.Add(rewards.GetEquipmentRewardsForJoiningKingdom(kingdom));
                }

                ChangeRelationAction.ApplyPlayerRelation(ruler, rewards.RelationRewardWithLeader);
                GainKingdomInfluenceAction.ApplyForJoiningFaction(Hero.MainHero, rewards.InfluenceReward);
                reason = string.Empty;
                LoaLog.Info(SystemName, $"Swore fealty to {kingdom.StringId} ({ruler!.StringId})");
                return clan.Kingdom == kingdom;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not swear the player's clan to a kingdom", ex);
                reason = ex.Message;
                return false;
            }
        }

        public bool LeaveRealm(out int fiefsGiven, out string reason)
        {
            fiefsGiven = 0;
            try
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                if (clan == null)
                {
                    reason = "there is no campaign";
                    return false;
                }

                var kingdom = clan.Kingdom;
                if (kingdom != null && kingdom.RulingClan == clan)
                {
                    LoaLog.Info(SystemName, $"Abdicating the throne of {kingdom.StringId}");
                    Campaign.Current!.KingdomManager.AbdicateTheThrone(kingdom);
                }

                // With an heir the player is a vassal now; with none, the kingdom is gone and the clan is out of it.
                if (clan.Kingdom != null)
                {
                    if (clan.IsUnderMercenaryService)
                    {
                        ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(clan);
                    }
                    else
                    {
                        ChangeKingdomAction.ApplyByLeaveKingdom(clan);
                    }
                }

                foreach (var town in clan.Fiefs.ToList())
                {
                    var settlement = town.Settlement;
                    var lord = NewLord(settlement);
                    if (lord == null)
                    {
                        LoaLog.Warn(SystemName, $"No ruler to give {settlement.StringId} to; the clan keeps it");
                        continue;
                    }

                    ChangeOwnerOfSettlementAction.ApplyByGift(settlement, lord);
                    fiefsGiven++;
                    LoaLog.Info(SystemName, $"Gave {settlement.StringId} to {lord.StringId}");
                }

                reason = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not give up the player's realm", ex);
                reason = ex.Message;
                return false;
            }
        }

        /// <summary>For loa.give_fief: hands a town or castle to the player, as campaign.give_settlement_to_player does.</summary>
        public bool GiveFief(string settlementId, out string reason)
        {
            try
            {
                var settlement = Campaign.Current == null ? null : Settlement.Find(settlementId);
                if (settlement == null || !settlement.IsFortification)
                {
                    reason = $"{settlementId} is not a town or castle";
                    return false;
                }

                ChangeOwnerOfSettlementAction.ApplyByDefault(Hero.MainHero, settlement);
                reason = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Could not give {settlementId} to the player", ex);
                reason = ex.Message;
                return false;
            }
        }

        /// <summary>The clan's culture when it can found a kingdom, else the player's, else the first the game allows.</summary>
        private static CultureObject? RealmCulture(Clan clan)
        {
            var allowed = Campaign.Current.Models?.KingdomCreationModel?.GetAvailablePlayerKingdomCultures()?.ToList() ?? new List<CultureObject>();
            if (allowed.Count == 0)
            {
                return clan.Culture;
            }

            if (clan.Culture != null && allowed.Contains(clan.Culture))
            {
                return clan.Culture;
            }

            var own = Hero.MainHero?.Culture;
            return own != null && allowed.Contains(own) ? own : allowed[0];
        }

        /// <summary>Who gets a fief the player gives up: the ruler of a standing kingdom of its culture, else the ruler with the most fiefs.</summary>
        private static Hero? NewLord(Settlement settlement)
        {
            var kingdoms = Kingdom.All
                .Where(k => !k.IsEliminated && k.RulingClan != null && k.RulingClan != Clan.PlayerClan && k.Leader != null && k.Leader != Hero.MainHero)
                .ToList();
            var kingdom = kingdoms.Where(k => k.Culture == settlement.Culture).OrderByDescending(k => k.Fiefs.Count).FirstOrDefault()
                ?? kingdoms.OrderByDescending(k => k.Fiefs.Count).FirstOrDefault();
            return kingdom?.Leader;
        }

        private static void Rename(Kingdom kingdom, string name)
        {
            try
            {
                var trimmed = (name ?? string.Empty).Trim();
                if (trimmed.Length == 0 || !FactionHelper.IsKingdomNameApplicable(trimmed).Item1)
                {
                    return;
                }

                var text = new TextObject(trimmed);
                kingdom.ChangeKingdomName(text, text);
                LoaLog.Info(SystemName, $"Named the realm {trimmed}");
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not rename the realm: {ex.Message}");
            }
        }
    }
}
