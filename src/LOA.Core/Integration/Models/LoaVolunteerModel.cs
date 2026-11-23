using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Closes notables' volunteer slots to adventurer clans. Returning -1 locks every slot, because
    /// HeroHelper.HeroCanRecruitFromHero allows a slot only when index &lt;= this value; the recruit screen and
    /// the AI (RecruitmentCampaignBehavior) both go through it. This is the recruit screen backstop the
    /// design asks for, done with a model instead of a Harmony patch.
    /// Checked against refs/1.5.7 ComponentInterfaces/VolunteerModel.cs. Wraps the model registered before LOA.
    /// </summary>
    internal sealed class LoaVolunteerModel : VolunteerModel
    {
        public override int MaxVolunteerTier => BaseModel.MaxVolunteerTier;

        public override int MaximumIndexHeroCanRecruitFromHero(Hero buyerHero, Hero sellerHero, int useValueAsRelation = -101)
        {
            var result = BaseModel.MaximumIndexHeroCanRecruitFromHero(buyerHero, sellerHero, useValueAsRelation);
            return GameClans.ClosesVolunteers(buyerHero) ? -1 : result;
        }

        public override int MaximumIndexGarrisonCanRecruitFromHero(Settlement settlement, Hero sellerHero)
            => BaseModel.MaximumIndexGarrisonCanRecruitFromHero(settlement, sellerHero);

        public override float GetDailyVolunteerProductionProbability(Hero hero, int index, Settlement settlement)
            => BaseModel.GetDailyVolunteerProductionProbability(hero, index, settlement);

        public override CharacterObject GetBasicVolunteer(Hero hero) => BaseModel.GetBasicVolunteer(hero);

        public override bool CanHaveRecruits(Hero hero) => BaseModel.CanHaveRecruits(hero);
    }
}
