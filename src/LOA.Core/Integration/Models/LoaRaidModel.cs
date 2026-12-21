using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LOA.Integration.Models
{
    /// <summary>RaidModel and RaidEventComponent (refs/1.5.7) expose village raid progress and loot.</summary>
    internal sealed class LoaRaidModel : RaidModel
    {
        public override int GoldRewardForEachLostHearth => BaseModel.GoldRewardForEachLostHearth;

        public override MBReadOnlyList<(ItemObject, float)> GetCommonLootItemScores() => BaseModel.GetCommonLootItemScores();

        public override ExplainedNumber CalculateHitDamage(MapEventSide attackerSide, float settlementHitPoints)
        {
            var result = BaseModel.CalculateHitDamage(attackerSide, settlementHitPoints);
            if (IsPlayerRaid(attackerSide))
            {
                LoaExplained.AddTo(ref result, LoaServices.Modifiers.Calculate(StatKeys.RaidProgress));
            }

            return result;
        }

#if GAME_1_4
        public override ExplainedNumber GetRaidLootMultiplier(PartyBase receivingParty)
        {
            var result = BaseModel.GetRaidLootMultiplier(receivingParty);
            if (receivingParty?.MobileParty?.IsMainParty == true && IsPlayerRaid(receivingParty.MobileParty.MapEvent?.AttackerSide))
            {
                LoaExplained.AddTo(ref result, LoaServices.Modifiers.Calculate(StatKeys.RaidLoot));
            }

            return result;
        }
#else
        public override float GetRaidLootMultiplier(PartyBase receivingParty)
        {
            var value = BaseModel.GetRaidLootMultiplier(receivingParty);
            return receivingParty?.MobileParty?.IsMainParty == true && IsPlayerRaid(receivingParty.MobileParty.MapEvent?.AttackerSide)
                ? LoaServices.Modifiers.Calculate(StatKeys.RaidLoot).ApplyTo(value) : value;
        }
#endif

        private static bool IsPlayerRaid(MapEventSide? attacker) => LoaServices.IsReady
            && attacker?.LeaderParty?.MobileParty?.IsMainParty == true && attacker.MapFaction != null
            && attacker.OtherSide?.MapFaction != null
            && FactionManager.IsAtWarAgainstFaction(attacker.MapFaction, attacker.OtherSide.MapFaction);
    }
}
