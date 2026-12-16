using System;
using LOA.Services;
using LOA.Services.Modifiers;
using LOA.Systems.Landing;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Batch 4 note 5: holds back kingdoms' mercenary offers to an adventurer company until it has finished 50 contracts
    /// or holds more than 2,500 Prestige (<see cref="MercenaryOffers"/>). A game model, not a patch: the only thing that
    /// gates the offer is ClanTierModel.MercenaryEligibleTier. Checked against refs/1.5.7: it is read only for the player's
    /// clan, in VassalAndMercenaryOfferCampaignBehavior.CanPlayerClanReceiveMercenaryOffer (tier == eligible tier),
    /// FactionHelper.CanPlayerOfferMercenaryService (tier &gt;= eligible tier, the lord dialogue), the lord dialogue's
    /// clickable hint (LordConversationsCampaignBehavior) and DefaultClanTierModel's tier tooltip. Everything else passes
    /// through to whichever model was registered before LOA. Off with the Landing switch.
    /// </summary>
    internal sealed class LoaClanTierModel : ClanTierModel
    {
        private bool _loggedFailure;
        private bool _loggedCompanionFailure;
        private bool _loggedVassalFailure;

        public override int MinClanTier => BaseModel.MinClanTier;
        public override int MaxClanTier => BaseModel.MaxClanTier;
        /// <summary>
        /// Batch 7 note 3: held back for an adventurer company, which is offered vassalage in LOA's own dilemma
        /// (<see cref="VassalOffers"/>) rather than the courier's notice. Checked against refs/1.5.7: read for the
        /// player's clan in VassalAndMercenaryOfferCampaignBehavior.CanPlayerClanReceiveVassalOffer (the notice),
        /// FactionHelper.CanPlayerOfferVassalage and the lord dialogue (whose vassalage lines LandingBehavior hides from
        /// an adventurer anyway), and DefaultClanTierModel's tier tooltip.
        /// </summary>
        public override int VassalEligibleTier
        {
            get
            {
                var baseTier = BaseModel.VassalEligibleTier;
                try
                {
                    var clan = Clan.PlayerClan;
                    return clan != null && LoaServices.IsReady && LoaServices.Settings.LandingEnabled && GameClans.IsAdventurer(clan)
                        ? MercenaryOffers.NeverTier
                        : baseTier;
                }
                catch (Exception ex)
                {
                    if (!_loggedVassalFailure)
                    {
                        _loggedVassalFailure = true;
                        LoaLog.Error(LandingService.SystemName, "Vassal offer gate failed; vanilla's vassal tier applies", ex);
                    }

                    return baseTier;
                }
            }
        }
        public override int BannerEligibleTier => BaseModel.BannerEligibleTier;
        public override int RebelClanStartingTier => BaseModel.RebelClanStartingTier;
        public override int CompanionToLordClanStartingTier => BaseModel.CompanionToLordClanStartingTier;

        public override int MercenaryEligibleTier
        {
            get
            {
                var baseTier = BaseModel.MercenaryEligibleTier;
                try
                {
                    var clan = Clan.PlayerClan;
                    if (clan == null || !LoaServices.IsReady || !LoaServices.Settings.LandingEnabled)
                    {
                        return baseTier;
                    }

                    var adventurer = GameClans.IsAdventurer(clan);
                    var qualified = adventurer && MercenaryOffers.Qualified(LoaServices.ContractState.Succeeded, LoaServices.Prestige.Amount);
                    return MercenaryOffers.EligibleTier(adventurer, qualified, baseTier, clan.Tier);
                }
                catch (Exception ex)
                {
                    if (!_loggedFailure)
                    {
                        _loggedFailure = true;
                        LoaLog.Error(LandingService.SystemName, "Mercenary offer gate failed; vanilla's mercenary tier applies", ex);
                    }

                    return baseTier;
                }
            }
        }

        public override int CalculateInitialRenown(Clan clan) => BaseModel.CalculateInitialRenown(clan);
        public override int CalculateInitialInfluence(Clan clan) => BaseModel.CalculateInitialInfluence(clan);
        public override int CalculateTier(Clan clan) => BaseModel.CalculateTier(clan);

        public override (ExplainedNumber, bool) HasUpcomingTier(Clan clan, out TextObject extraExplanation, bool includeDescriptions = false)
            => BaseModel.HasUpcomingTier(clan, out extraExplanation, includeDescriptions);

        public override int GetRequiredRenownForTier(int tier) => BaseModel.GetRequiredRenownForTier(tier);
        public override int GetPartyLimitForTier(Clan clan, int clanTierToCheck) => BaseModel.GetPartyLimitForTier(clan, clanTierToCheck);
        public override int GetCompanionLimit(Clan clan)
        {
            var limit = BaseModel.GetCompanionLimit(clan);
            if (clan != Clan.PlayerClan || !LoaServices.IsReady)
            {
                return limit;
            }

            try
            {
                var modified = LoaServices.Modifiers.Calculate(StatKeys.CompanionLimit).ApplyTo(limit);
                return (int)Math.Max(0d, Math.Min(int.MaxValue, Math.Round(modified, MidpointRounding.AwayFromZero)));
            }
            catch (Exception ex)
            {
                if (!_loggedCompanionFailure)
                {
                    _loggedCompanionFailure = true;
                    LoaLog.Error("Camp", "Failed to add LOA bonuses to the companion limit", ex);
                }

                return limit;
            }
        }
    }
}
