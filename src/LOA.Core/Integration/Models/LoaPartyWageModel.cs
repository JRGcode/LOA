using System;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// The adventurer's party pays no daily wages: its total wage gets one line that cancels the rest, so the
    /// tooltip shows what vanilla would have charged and why it is zero. Per-troop wages (GetCharacterWage) are
    /// left alone, so the party screen still shows them. Wraps BaseModel.
    /// Checked against refs/1.5.7: ComponentInterfaces/PartyWageModel.cs, MobileParty.TotalWage and
    /// TotalWageExplained, which both read GetTotalWage.
    /// </summary>
    internal sealed class LoaPartyWageModel : PartyWageModel
    {
        private const string NoWagesText = "{=loa_wages_adventurer}Adventurer: no wages";
        private bool _loggedFailure;

        public override int MaxWagePaymentLimit => BaseModel.MaxWagePaymentLimit;

        public override int GetCharacterWage(CharacterObject character) => BaseModel.GetCharacterWage(character);

        public override ExplainedNumber GetTroopRecruitmentCost(CharacterObject troop, Hero buyerHero, bool withoutItemCost = false)
            => BaseModel.GetTroopRecruitmentCost(troop, buyerHero, withoutItemCost);

        public override ExplainedNumber GetTotalWage(MobileParty mobileParty, TroopRoster troopRoster, bool includeDescriptions = false)
        {
            var result = BaseModel.GetTotalWage(mobileParty, troopRoster, includeDescriptions);
            try
            {
                if (Upkeep.WagesOff(mobileParty) && result.ResultNumber > 0f)
                {
                    result.Add(-result.ResultNumber, new TextObject(NoWagesText));
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Provisions", "Failed to remove adventurer wages; vanilla wages apply", ex);
                }
            }

            return result;
        }
    }
}
