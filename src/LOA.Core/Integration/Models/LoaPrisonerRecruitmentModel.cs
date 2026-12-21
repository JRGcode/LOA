using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Stops adventurer clans recruiting prisoners. The party screen fills its recruitable counts from
    /// CalculateRecruitableNumber (PartyScreenData, PartyScreenLogic), and the AI asks ShouldPartyRecruitPrisoners
    /// and IsPrisonerRecruitable (RecruitPrisonersCampaignBehavior). Conformity still builds, so prisoners
    /// become recruitable as normal if the lockdown is switched off.
    /// Checked against refs/1.5.7 ComponentInterfaces/PrisonerRecruitmentCalculationModel.cs. Wraps the prior model.
    /// </summary>
    internal sealed class LoaPrisonerRecruitmentModel : PrisonerRecruitmentCalculationModel
    {
        public override int GetConformityNeededToRecruitPrisoner(CharacterObject character)
            => BaseModel.GetConformityNeededToRecruitPrisoner(character);

        public override ExplainedNumber GetConformityChangePerHour(PartyBase party, CharacterObject character)
            => BaseModel.GetConformityChangePerHour(party, character);

#if GAME_1_4
        public override int GetPrisonerRecruitmentMoraleEffect(PartyBase party, CharacterObject character, int num)
#else
        public override float GetPrisonerRecruitmentMoraleEffect(PartyBase party, CharacterObject character, int num)
#endif
            => BaseModel.GetPrisonerRecruitmentMoraleEffect(party, character, num);

        public override bool IsPrisonerRecruitable(PartyBase party, CharacterObject character, out int conformityNeeded)
        {
            var result = BaseModel.IsPrisonerRecruitable(party, character, out conformityNeeded);
            return result && !GameClans.ClosesPrisoners(party);
        }

        public override bool ShouldPartyRecruitPrisoners(PartyBase party)
            => BaseModel.ShouldPartyRecruitPrisoners(party) && !GameClans.ClosesPrisoners(party);

        public override int CalculateRecruitableNumber(PartyBase party, CharacterObject character)
        {
            var result = BaseModel.CalculateRecruitableNumber(party, character);
            return GameClans.ClosesPrisoners(party) ? 0 : result;
        }
    }
}
