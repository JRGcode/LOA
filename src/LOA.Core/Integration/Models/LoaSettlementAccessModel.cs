using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Hides the "Recruit troops" option in towns and villages while the player is a locked-down adventurer.
    /// PlayerTownVisitCampaignBehavior asks CanMainHeroDoSettlementAction(..., RecruitTroops, ...), and
    /// MenuHelper.SetOptionProperties hides the option when this returns false with disableOption false.
    /// Checked against refs/1.5.7 ComponentInterfaces/SettlementAccessModel.cs. Wraps the prior model.
    /// </summary>
    internal sealed class LoaSettlementAccessModel : SettlementAccessModel
    {
        private const string ClosedText = "{=loa_recruit_closed}Adventurers can't recruit volunteers.";

        public override void CanMainHeroEnterSettlement(Settlement settlement, out AccessDetails accessDetails)
            => BaseModel.CanMainHeroEnterSettlement(settlement, out accessDetails);

        public override void CanMainHeroEnterLordsHall(Settlement settlement, out AccessDetails accessDetails)
            => BaseModel.CanMainHeroEnterLordsHall(settlement, out accessDetails);

        public override void CanMainHeroEnterDungeon(Settlement settlement, out AccessDetails accessDetails)
            => BaseModel.CanMainHeroEnterDungeon(settlement, out accessDetails);

        public override bool CanMainHeroAccessLocation(Settlement settlement, string locationId, out bool disableOption, out TextObject disabledText)
            => BaseModel.CanMainHeroAccessLocation(settlement, locationId, out disableOption, out disabledText);

        public override bool CanMainHeroDoSettlementAction(Settlement settlement, SettlementAction settlementAction, out bool disableOption, out TextObject disabledText)
        {
            var result = BaseModel.CanMainHeroDoSettlementAction(settlement, settlementAction, out disableOption, out disabledText);
            if (settlementAction == SettlementAction.RecruitTroops && GameClans.ClosesVolunteers(Hero.MainHero))
            {
                disableOption = false;
                disabledText = new TextObject(ClosedText);
                return false;
            }

            return result;
        }

        public override bool IsRequestMeetingOptionAvailable(Settlement settlement, out bool disableOption, out TextObject disabledText)
            => BaseModel.IsRequestMeetingOptionAvailable(settlement, out disableOption, out disabledText);
    }
}
