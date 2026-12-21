using System;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Adds LOA's map_sight modifiers to how far the player party sees on the map, one tooltip line per
    /// source, then keeps vanilla's upper limit. Wraps whichever MapVisibilityModel was registered before LOA.
    /// Checked against refs/1.5.7: ComponentInterfaces/MapVisibilityModel.cs and
    /// GameComponents/DefaultMapVisibilityModel.cs (12 by day, 6 by night, LimitMax at MaximumSeeingRange).
    /// </summary>
    internal sealed class LoaMapVisibilityModel : MapVisibilityModel
    {
        private bool _loggedFailure;

        public override float MaximumSeeingRange() => BaseModel.MaximumSeeingRange();

        public override float GetPartySeeingRangeBase(MobileParty party) => BaseModel.GetPartySeeingRangeBase(party);

        public override float GetPartySpottingRatioForMainPartySeeingRange(MobileParty party) => BaseModel.GetPartySpottingRatioForMainPartySeeingRange(party);

        public override float GetHideoutSpottingDistance() => BaseModel.GetHideoutSpottingDistance();

#if !GAME_1_4
        public override void GetMobilePartyVisibilityAndInspectedState(MobileParty mobileParty, Vec2[] points, float seeingRange, out bool isVisible, out bool isInspected)
            => BaseModel.GetMobilePartyVisibilityAndInspectedState(mobileParty, points, seeingRange, out isVisible, out isInspected);

        public override void GetSettlementInspectedState(Settlement settlement, Vec2[] points, float seeingRange, out bool isInspected, out bool isDistanceDependent)
            => BaseModel.GetSettlementInspectedState(settlement, points, seeingRange, out isInspected, out isDistanceDependent);

        public override bool IsVisibilityPersistent(MobileParty mobileParty) => BaseModel.IsVisibilityPersistent(mobileParty);
#endif

        public override ExplainedNumber GetPartySpottingRange(MobileParty party, bool includeDescriptions = false)
        {
            var result = BaseModel.GetPartySpottingRange(party, includeDescriptions);
            if (party == null || !party.IsMainParty || !LoaServices.IsReady)
            {
                return result;
            }

            try
            {
                var breakdown = LoaServices.Modifiers.Calculate(StatKeys.MapSight);
                if (!breakdown.IsEmpty)
                {
                    LoaExplained.AddTo(ref result, breakdown);
                    result.LimitMax(MaximumSeeingRange(), new TextObject("{=loa_map_sight_limit}Limit"));
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Camp", "Failed to add LOA bonuses to map sight", ex);
                }
            }

            return result;
        }
    }
}
