using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Stops caravans eating their supplies on the road and lets provisions replace the adventurer's food. Other parties eat
    /// as the model registered before LOA says. Wraps BaseModel.
    /// Checked against refs/1.5.7: ComponentInterfaces/MobilePartyFoodConsumptionModel.cs, and
    /// FoodConsumptionBehavior.DailyTickParty, which only eats food when DoesPartyConsumeFood is true.
    /// </summary>
    internal sealed class LoaFoodConsumptionModel : MobilePartyFoodConsumptionModel
    {
        public override int NumberOfMenOnMapToEatOneFood => BaseModel.NumberOfMenOnMapToEatOneFood;

        public override ExplainedNumber CalculateDailyBaseFoodConsumptionf(MobileParty party, bool includeDescription = false)
            => BaseModel.CalculateDailyBaseFoodConsumptionf(party, includeDescription);

        public override ExplainedNumber CalculateDailyFoodConsumptionf(MobileParty party, ExplainedNumber baseConsumption)
            => BaseModel.CalculateDailyFoodConsumptionf(party, baseConsumption);

        public override bool DoesPartyConsumeFood(MobileParty mobileParty)
            => !Upkeep.CaravanFoodExempt(mobileParty) && !Upkeep.ProvisionsApply(mobileParty) && BaseModel.DoesPartyConsumeFood(mobileParty);
    }
}
