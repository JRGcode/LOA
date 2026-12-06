using System;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>The encounter menu uses the same retreat troop quote when previewing and removing troops in 1.5.7.</summary>
    internal sealed class LoaTroopSacrificeModel : TroopSacrificeModel
    {
        public override int BreakOutArmyLeaderRelationPenalty => BaseModel.BreakOutArmyLeaderRelationPenalty;
        public override int BreakOutArmyMemberRelationPenalty => BaseModel.BreakOutArmyMemberRelationPenalty;

        public override ExplainedNumber GetLostTroopCountForBreakingInBesiegedSettlement(MobileParty party, SiegeEvent siegeEvent) =>
            BaseModel.GetLostTroopCountForBreakingInBesiegedSettlement(party, siegeEvent);

        public override ExplainedNumber GetLostTroopCountForBreakingOutOfBesiegedSettlement(MobileParty party, SiegeEvent siegeEvent, bool isBreakingOutFromPort) =>
            BaseModel.GetLostTroopCountForBreakingOutOfBesiegedSettlement(party, siegeEvent, isBreakingOutFromPort);

        public override int GetNumberOfTroopsSacrificedForTryingToGetAway(BattleSideEnum playerBattleSide, MapEvent mapEvent)
        {
            var original = BaseModel.GetNumberOfTroopsSacrificedForTryingToGetAway(playerBattleSide, mapEvent);
            return LoaServices.IsReady && original > 0
                ? Math.Max(1, (int)Math.Round(LoaServices.Modifiers.Calculate(StatKeys.RetreatLosses).ApplyTo(original)))
                : original;
        }

        public override void GetShipsToSacrificeForTryingToGetAway(BattleSideEnum playerBattleSide, MapEvent mapEvent,
            out MBList<Ship> shipsToCapture, out Ship shipToTakeDamage, out float damageToApplyForLastShip) =>
            BaseModel.GetShipsToSacrificeForTryingToGetAway(playerBattleSide, mapEvent, out shipsToCapture, out shipToTakeDamage, out damageToApplyForLastShip);

        public override bool CanPlayerGetAwayFromEncounter(out TextObject explanation) => BaseModel.CanPlayerGetAwayFromEncounter(out explanation);
    }
}
