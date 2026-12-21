using System;
using System.Collections.Generic;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// An adventurer's company is sized by its bands, not by vanilla's party size limit. Once the bands carry
    /// more men than vanilla allows, one line raises the limit to the men in the party, so the party screen
    /// shows no over-limit warning and vanilla's over-limit morale penalty (DefaultPartyMoraleModel) and
    /// desertion (DefaultPartyDesertionModel) never start. Below vanilla's limit nothing changes. Wraps BaseModel.
    /// Checked against refs/1.5.7: ComponentInterfaces/PartySizeLimitModel.cs, PartyBase.PartySizeLimit (cached
    /// per roster version, so it follows the roster), PartyBase.NumberOfAllMembers.
    /// </summary>
    internal sealed class LoaPartySizeLimitModel : PartySizeLimitModel
    {
        private const string BandsText = "{=loa_party_size_bands}Adventurer: your bands set the company's size";
        private bool _loggedFailure;

        public override int MinimumNumberOfVillagersAtVillagerParty => BaseModel.MinimumNumberOfVillagersAtVillagerParty;

#if GAME_1_4
        public override ExplainedNumber GetPartyMemberSizeLimit(PartyBase party, bool includeDescriptions = false)
        {
            var result = BaseModel.GetPartyMemberSizeLimit(party, includeDescriptions);
#else
        public override ExplainedNumber GetPartyMemberSizeLimit(PartyBase party, bool isCurrentlyAtSea, bool includeDescriptions = false)
        {
            var result = BaseModel.GetPartyMemberSizeLimit(party, isCurrentlyAtSea, includeDescriptions);
#endif
            try
            {
                if (party != null && Upkeep.BandsShape(party.MobileParty))
                {
                    var over = party.NumberOfAllMembers - result.ResultNumber;
                    if (over > 0f)
                    {
                        result.Add(over, new TextObject(BandsText));
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Bands", "Failed to set the company's size limit; vanilla's limit applies", ex);
                }
            }

            return result;
        }

        public override ExplainedNumber GetPartyPrisonerSizeLimit(PartyBase party, bool includeDescriptions = false)
            => BaseModel.GetPartyPrisonerSizeLimit(party, includeDescriptions);

        public override ExplainedNumber CalculateGarrisonPartySizeLimit(Settlement settlement, bool includeDescriptions = false)
            => BaseModel.CalculateGarrisonPartySizeLimit(settlement, includeDescriptions);

        public override int GetClanTierPartySizeEffectForHero(Hero hero) => BaseModel.GetClanTierPartySizeEffectForHero(hero);

        public override int GetNextClanTierPartySizeEffectChangeForHero(Hero hero) => BaseModel.GetNextClanTierPartySizeEffectChangeForHero(hero);

        public override int GetAssumedPartySizeForLordParty(Hero leaderHero, IFaction partyMapFaction, Clan actualClan)
            => BaseModel.GetAssumedPartySizeForLordParty(leaderHero, partyMapFaction, actualClan);

        public override int GetIdealVillagerPartySize(Village village) => BaseModel.GetIdealVillagerPartySize(village);

        public override TroopRoster FindAppropriateInitialRosterForMobileParty(MobileParty party, PartyTemplateObject partyTemplate)
            => BaseModel.FindAppropriateInitialRosterForMobileParty(party, partyTemplate);

        public override List<Ship> FindAppropriateInitialShipsForMobileParty(MobileParty party, PartyTemplateObject partyTemplate)
            => BaseModel.FindAppropriateInitialShipsForMobileParty(party, partyTemplate);
    }
}
