using System;
using System.Collections.Generic;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Keeps NPC adventurer companies out of kingdom politics. They are not minor factions, so vanilla's
    /// DiplomaticBartersBehavior.DailyTickClan offers them vassalage (ConsiderClanJoin, scored by
    /// GetScoreOfClanToJoinKingdom and GetScoreOfKingdomToGetClan) and lets them declare war on clans and kingdoms
    /// (ConsiderWar, scored through DeclareWarBarterable by GetScoreOfDeclaringWar). A kingdom then treats a company
    /// whose party LOA steers, with no fiefs, as a vassal, which is the likely cause of the crash after companies
    /// joined kingdoms. A hugely negative score makes every such barter fail; everything else passes through to
    /// whichever model was registered before LOA. Checked against refs/1.5.7: ComponentInterfaces/DiplomacyModel.cs,
    /// CampaignBehaviors.BarterBehaviors/DiplomaticBartersBehavior.cs and
    /// BarterSystem.Barterables/DeclareWarBarterable.cs, JoinKingdomAsClanBarterable.cs, MercenaryJoinKingdomBarterable.cs.
    /// <para>
    /// The one war a company can have is with the player, when content makes it hostile (NpcCompany.HostileToPlayer).
    /// GetShallowDiplomaticStance reports it as War between the company and the player's clan or faction, as vanilla
    /// does for bandits: FactionManager.IsAtWarAgainstFaction asks it before any stance, and DeclareWar, SetNeutral and
    /// MakePeaceAction leave such a pair alone, so neither side can make peace while it lasts. The player's faction is
    /// their kingdom if they have one, so the whole kingdom is at war with the company. Peace is never suitable or
    /// scored for that pair either, so no kingdom decision proposes it. Checked against refs/1.5.7: FactionManager.cs,
    /// DefaultDiplomacyModel.GetShallowDiplomaticStance and IsAtConstantWar, KingdomDecisionProposalBehavior.ConsiderPeace,
    /// MakePeaceKingdomDecision.
    /// </para>
    /// </summary>
    internal sealed class LoaDiplomacyModel : DiplomacyModel
    {
        private const float Never = -1000000f;

        private static bool IsCompany(Clan? clan) => GameClans.IsNpcCompany(clan);

        private static bool RejectsKingdomMembership(Clan clan) => IsCompany(clan)
            || (Campaign.Current != null && clan == Clan.PlayerClan && LoaServices.PlayerIsOutlaw);

        /// <summary>True when one side is the player's clan or faction and the other a company at war with the player.</summary>
        private static bool AtWarWithPlayer(IFaction? faction1, IFaction? faction2)
        {
            try
            {
                if (faction1 == null || faction2 == null || Campaign.Current == null)
                {
                    return false;
                }

                var player = Clan.PlayerClan;
                if (player == null)
                {
                    return false;
                }

                if (LoaServices.PlayerIsOutlaw && player.Kingdom == null && faction1 != faction2
                    && (faction1 == player || faction2 == player))
                {
                    return true;
                }

                var company = IsPlayerSide(faction1, player) ? faction2 as Clan : IsPlayerSide(faction2, player) ? faction1 as Clan : null;
                return company != null && IsCompany(company) && (LoaServices.NpcAdventurersOrNull?.IsHostileToPlayer(company.StringId) ?? false);
            }
            catch (Exception ex)
            {
                LoaLog.Error("NpcAdventurers", "Failed to check a company's war with the player", ex);
                return false;
            }
        }

        private static bool IsPlayerSide(IFaction faction, Clan player) => faction == player || faction == player.MapFaction;

        public override int MaxRelationLimit => BaseModel.MaxRelationLimit;
        public override int MinRelationLimit => BaseModel.MinRelationLimit;
        public override int MaxNeutralRelationLimit => BaseModel.MaxNeutralRelationLimit;
        public override int MinNeutralRelationLimit => BaseModel.MinNeutralRelationLimit;
        public override int MinimumRelationWithConversationCharacterToJoinKingdom => BaseModel.MinimumRelationWithConversationCharacterToJoinKingdom;
        public override int GiftingTownRelationshipBonus => BaseModel.GiftingTownRelationshipBonus;
        public override int GiftingCastleRelationshipBonus => BaseModel.GiftingCastleRelationshipBonus;
        public override float WarDeclarationScorePenaltyAgainstTradePartners => BaseModel.WarDeclarationScorePenaltyAgainstTradePartners;
        public override float GetStrengthThresholdForNonMutualWarsToBeIgnoredToJoinKingdom(Kingdom kingdomToJoin) => BaseModel.GetStrengthThresholdForNonMutualWarsToBeIgnoredToJoinKingdom(kingdomToJoin);
#if GAME_1_4
        public override float GetRelationIncreaseFactor(Hero hero1, Hero hero2, float relationValue) => BaseModel.GetRelationIncreaseFactor(hero1, hero2, relationValue);
#else
        public override int GetEffectiveRelationChange(Hero originalHero, Hero originalGainedRelationWith, int relationChange) => BaseModel.GetEffectiveRelationChange(originalHero, originalGainedRelationWith, relationChange);
#endif
        public override int GetInfluenceAwardForSettlementCapturer(Settlement settlement) => BaseModel.GetInfluenceAwardForSettlementCapturer(settlement);
        public override float GetHourlyInfluenceAwardForRaidingEnemyVillage(MobileParty mobileParty) => BaseModel.GetHourlyInfluenceAwardForRaidingEnemyVillage(mobileParty);
        public override float GetHourlyInfluenceAwardForBesiegingEnemyFortification(MobileParty mobileParty) => BaseModel.GetHourlyInfluenceAwardForBesiegingEnemyFortification(mobileParty);
        public override float GetHourlyInfluenceAwardForBeingArmyMember(MobileParty mobileParty) => BaseModel.GetHourlyInfluenceAwardForBeingArmyMember(mobileParty);
        public override float GetScoreOfClanToJoinKingdom(Clan clan, Kingdom kingdom) => RejectsKingdomMembership(clan) ? Never : BaseModel.GetScoreOfClanToJoinKingdom(clan, kingdom);
        public override float GetScoreOfClanToLeaveKingdom(Clan clan, Kingdom kingdom) => BaseModel.GetScoreOfClanToLeaveKingdom(clan, kingdom);
        public override float GetScoreOfKingdomToGetClan(Kingdom kingdom, Clan clan) => RejectsKingdomMembership(clan) ? Never : BaseModel.GetScoreOfKingdomToGetClan(kingdom, clan);
        public override float GetScoreOfKingdomToSackClan(Kingdom kingdom, Clan clan) => BaseModel.GetScoreOfKingdomToSackClan(kingdom, clan);
        public override float GetScoreOfMercenaryToJoinKingdom(Clan clan, Kingdom kingdom) => RejectsKingdomMembership(clan) ? Never : BaseModel.GetScoreOfMercenaryToJoinKingdom(clan, kingdom);
        public override float GetScoreOfMercenaryToLeaveKingdom(Clan clan, Kingdom kingdom) => BaseModel.GetScoreOfMercenaryToLeaveKingdom(clan, kingdom);
        public override float GetScoreOfKingdomToHireMercenary(Kingdom kingdom, Clan mercenaryClan) => RejectsKingdomMembership(mercenaryClan) ? Never : BaseModel.GetScoreOfKingdomToHireMercenary(kingdom, mercenaryClan);
        public override float GetScoreOfKingdomToSackMercenary(Kingdom kingdom, Clan mercenaryClan) => BaseModel.GetScoreOfKingdomToSackMercenary(kingdom, mercenaryClan);
        public override float GetScoreOfDeclaringPeaceForClan(IFaction factionDeclaresPeace, IFaction factionDeclaredPeace, Clan evaluatingClan, out TextObject reason, bool includeReason = false)
        {
            var score = BaseModel.GetScoreOfDeclaringPeaceForClan(factionDeclaresPeace, factionDeclaredPeace, evaluatingClan, out reason, includeReason);
            return AtWarWithPlayer(factionDeclaresPeace, factionDeclaredPeace) ? Never : score;
        }
        public override float GetScoreOfDeclaringPeace(IFaction factionDeclaresPeace, IFaction factionDeclaredPeace) =>
            AtWarWithPlayer(factionDeclaresPeace, factionDeclaredPeace) ? Never : BaseModel.GetScoreOfDeclaringPeace(factionDeclaresPeace, factionDeclaredPeace);
        public override bool IsPeaceSuitable(IFaction factionDeclaresPeace, IFaction factionDeclaredPeace) =>
            !AtWarWithPlayer(factionDeclaresPeace, factionDeclaredPeace) && BaseModel.IsPeaceSuitable(factionDeclaresPeace, factionDeclaredPeace);
        public override float GetScoreOfDeclaringWar(IFaction factionDeclaresWar, IFaction factionDeclaredWar, Clan evaluatingClan, out TextObject reason, bool includeReason = false)
        {
            var score = BaseModel.GetScoreOfDeclaringWar(factionDeclaresWar, factionDeclaredWar, evaluatingClan, out reason, includeReason);
            return IsCompany(evaluatingClan) || IsCompany(factionDeclaresWar as Clan) ? Never : score;
        }
        public override ExplainedNumber GetWarProgressScore(IFaction factionDeclaresWar, IFaction factionDeclaredWar, bool includeDescriptions = false) => BaseModel.GetWarProgressScore(factionDeclaresWar, factionDeclaredWar, includeDescriptions);
        public override float GetScoreOfLettingPartyGo(MobileParty party, MobileParty partyToLetGo) => BaseModel.GetScoreOfLettingPartyGo(party, partyToLetGo);
        public override float GetValueOfHeroForFaction(Hero examinedHero, IFaction targetFaction, bool forMarriage = false) => BaseModel.GetValueOfHeroForFaction(examinedHero, targetFaction, forMarriage);
        public override int GetRelationCostOfExpellingClanFromKingdom() => BaseModel.GetRelationCostOfExpellingClanFromKingdom();
        public override int GetInfluenceCostOfSupportingClan() => BaseModel.GetInfluenceCostOfSupportingClan();
        public override int GetInfluenceCostOfExpellingClan(Clan proposingClan) => BaseModel.GetInfluenceCostOfExpellingClan(proposingClan);
        public override int GetInfluenceCostOfProposingPeace(Clan proposingClan) => BaseModel.GetInfluenceCostOfProposingPeace(proposingClan);
        public override int GetInfluenceCostOfProposingWar(Clan proposingClan) => BaseModel.GetInfluenceCostOfProposingWar(proposingClan);
        public override int GetInfluenceValueOfSupportingClan() => BaseModel.GetInfluenceValueOfSupportingClan();
        public override int GetRelationValueOfSupportingClan() => BaseModel.GetRelationValueOfSupportingClan();
        public override int GetInfluenceCostOfAnnexation(Clan proposingClan) => BaseModel.GetInfluenceCostOfAnnexation(proposingClan);
        public override int GetInfluenceCostOfChangingLeaderOfArmy() => BaseModel.GetInfluenceCostOfChangingLeaderOfArmy();
        public override int GetInfluenceCostOfDisbandingArmy() => BaseModel.GetInfluenceCostOfDisbandingArmy();
        public override int GetRelationCostOfDisbandingArmy(bool isLeaderParty) => BaseModel.GetRelationCostOfDisbandingArmy(isLeaderParty);
        public override int GetInfluenceCostOfPolicyProposalAndDisavowal(Clan proposingClan) => BaseModel.GetInfluenceCostOfPolicyProposalAndDisavowal(proposingClan);
        public override int GetInfluenceCostOfAbandoningArmy() => BaseModel.GetInfluenceCostOfAbandoningArmy();
        public override int GetEffectiveRelation(Hero hero, Hero hero1) => BaseModel.GetEffectiveRelation(hero, hero1);
        public override int GetBaseRelation(Hero hero, Hero hero1) => BaseModel.GetBaseRelation(hero, hero1);
        public override void GetHeroesForEffectiveRelation(Hero hero1, Hero hero2, out Hero effectiveHero1, out Hero effectiveHero2) => BaseModel.GetHeroesForEffectiveRelation(hero1, hero2, out effectiveHero1, out effectiveHero2);
        public override int GetRelationChangeAfterClanLeaderIsDead(Hero deadLeader, Hero relationHero) => BaseModel.GetRelationChangeAfterClanLeaderIsDead(deadLeader, relationHero);
        public override int GetRelationChangeAfterVotingInSettlementOwnerPreliminaryDecision(Hero supporter, bool hasHeroVotedAgainstOwner) => BaseModel.GetRelationChangeAfterVotingInSettlementOwnerPreliminaryDecision(supporter, hasHeroVotedAgainstOwner);
        public override float GetClanStrength(Clan clan) => BaseModel.GetClanStrength(clan);
        public override float GetHeroCommandingStrengthForClan(Hero hero) => BaseModel.GetHeroCommandingStrengthForClan(hero);
        public override float GetHeroGoverningStrengthForClan(Hero hero) => BaseModel.GetHeroGoverningStrengthForClan(hero);
        public override uint GetNotificationColor(ChatNotificationType notificationType) => BaseModel.GetNotificationColor(notificationType);
        public override int GetDailyTributeToPay(Clan factionToPay, Clan factionToReceive, out int tributeDurationInDays) => BaseModel.GetDailyTributeToPay(factionToPay, factionToReceive, out tributeDurationInDays);
        public override float GetDecisionMakingThreshold(IFaction consideringFaction) => BaseModel.GetDecisionMakingThreshold(consideringFaction);
        public override float GetValueOfSettlementsForFaction(IFaction faction) => BaseModel.GetValueOfSettlementsForFaction(faction);
        public override bool CanSettlementBeGifted(Settlement settlement) => BaseModel.CanSettlementBeGifted(settlement);
        public override bool IsClanEligibleToBecomeRuler(Clan clan) => !IsCompany(clan) && BaseModel.IsClanEligibleToBecomeRuler(clan);
        public override IEnumerable<BarterGroup> GetBarterGroups() => BaseModel.GetBarterGroups();
        public override int GetCharmExperienceFromRelationGain(Hero hero, float relationChange, ChangeRelationAction.ChangeRelationDetail detail) => BaseModel.GetCharmExperienceFromRelationGain(hero, relationChange, detail);
        public override float DenarsToInfluence() => BaseModel.DenarsToInfluence();
        public override DiplomacyStance? GetShallowDiplomaticStance(IFaction faction1, IFaction faction2) =>
            AtWarWithPlayer(faction1, faction2) ? DiplomacyStance.War : BaseModel.GetShallowDiplomaticStance(faction1, faction2);
        public override DiplomacyStance GetDefaultDiplomaticStance(IFaction faction1, IFaction faction2) => BaseModel.GetDefaultDiplomaticStance(faction1, faction2);
        public override bool IsAtConstantWar(IFaction faction1, IFaction faction2) => BaseModel.IsAtConstantWar(faction1, faction2);
    }
}
