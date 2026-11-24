using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Services.Modifiers;
using LOA.Systems.Camp;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Scales the player party's battle rewards by LOA's modifiers: battle_gold raises its share of the gold
    /// plundered from beaten parties, and battle_loot raises the value of items looted from the fallen.
    /// Everything else goes to whichever BattleRewardModel was registered before LOA (BaseModel).
    /// These two numbers are plain floats with no ExplainedNumber, so the game has no tooltip to add a line
    /// to; the camp menu and loa.bonuses list the bonuses instead.
    /// Checked against refs/1.5.7: ComponentInterfaces/BattleRewardModel.cs; MapEvent.CalculatePlunderedAndLostGoldAmounts
    /// (plunder x each winner's share from GetLootGoldChances) and MapEvent.LootCasualtyCharacter
    /// (GetExpectedLootedItemValueFromCasualty with the winner's leader hero).
    /// </summary>
    internal sealed class LoaBattleRewardModel : BattleRewardModel
    {
        private bool _loggedFailure;

        public override float GetBannerLootChanceFromDefeatedHero(Hero defeatedHero) => BaseModel.GetBannerLootChanceFromDefeatedHero(defeatedHero);

        public override ItemObject GetBannerRewardForWinningMapEvent(MapEvent mapEvent) => BaseModel.GetBannerRewardForWinningMapEvent(mapEvent);

        public override int GetPlayerGainedRelationAmount(MapEvent mapEvent, Hero hero) => BaseModel.GetPlayerGainedRelationAmount(mapEvent, hero);

        public override ExplainedNumber CalculateRenownGain(PartyBase winnerParty, float renownValueOfBattleForWinnerSide, float contributionShareOfWinnerParty, float renownMultiplierForWinnerSide, bool includeDescriptions)
            => BaseModel.CalculateRenownGain(winnerParty, renownValueOfBattleForWinnerSide, contributionShareOfWinnerParty, renownMultiplierForWinnerSide, includeDescriptions);

        public override ExplainedNumber CalculateInfluenceGain(PartyBase winnerParty, float influenceValueOfBattleForWinnerSide, float contributionShareOfWinnerParty, float influenceMultiplierForWinnerSide, bool includeDescriptions)
            => BaseModel.CalculateInfluenceGain(winnerParty, influenceValueOfBattleForWinnerSide, contributionShareOfWinnerParty, influenceMultiplierForWinnerSide, includeDescriptions);

        public override ExplainedNumber CalculateMoraleGainVictory(PartyBase winnerParty, float renownValueOfBattleForWinnerSide, float contributionShareOfWinnerParty, bool includeDescriptions)
            => BaseModel.CalculateMoraleGainVictory(winnerParty, renownValueOfBattleForWinnerSide, contributionShareOfWinnerParty, includeDescriptions);

        public override float CalculateMoraleChangeOnRoundVictory(PartyBase party, MapEventSide partySide, BattleSideEnum roundWinner)
            => BaseModel.CalculateMoraleChangeOnRoundVictory(party, partySide, roundWinner);

        public override int CalculateGoldLossAfterDefeat(Hero partyLeaderHero) => BaseModel.CalculateGoldLossAfterDefeat(partyLeaderHero);

        public override EquipmentElement GetLootedItemFromTroop(CharacterObject character, float targetValue) => BaseModel.GetLootedItemFromTroop(character, targetValue);

        public override int CalculatePlunderedGoldAmountFromDefeatedParty(PartyBase defeatedParty) => BaseModel.CalculatePlunderedGoldAmountFromDefeatedParty(defeatedParty);

        public override float GetMainPartyMemberScatterChance() => BaseModel.GetMainPartyMemberScatterChance();

        public override float GetAITradePenalty() => BaseModel.GetAITradePenalty();

        public override void GetCaptureMemberChancesForWinnerParties(MapEvent endedMapEvent, MBReadOnlyList<MapEventParty> winnerParties, out MBList<KeyValuePair<MapEventParty, float>> woundedMemberChances, out MBList<KeyValuePair<MapEventParty, float>> healthyMemberChances)
            => BaseModel.GetCaptureMemberChancesForWinnerParties(endedMapEvent, winnerParties, out woundedMemberChances, out healthyMemberChances);

        public override MBReadOnlyList<KeyValuePair<MapEventParty, float>> GetLootPrisonerChances(MBReadOnlyList<MapEventParty> winnerParties, TroopRosterElement prisonerElement)
            => BaseModel.GetLootPrisonerChances(winnerParties, prisonerElement);

        public override MBList<KeyValuePair<MapEventParty, float>> GetLootItemChancesForWinnerParties(MBReadOnlyList<MapEventParty> winnerParties, PartyBase defeatedParty)
            => BaseModel.GetLootItemChancesForWinnerParties(winnerParties, defeatedParty);

        public override MBReadOnlyList<KeyValuePair<MapEventParty, float>> GetLootCasualtyChances(MBReadOnlyList<MapEventParty> winnerParties, PartyBase defeatedParty)
            => BaseModel.GetLootCasualtyChances(winnerParties, defeatedParty);

        public override float CalculateShipDamageAfterDefeat(Ship ship) => BaseModel.CalculateShipDamageAfterDefeat(ship);

        public override MBReadOnlyList<KeyValuePair<Ship, MapEventParty>> DistributeDefeatedPartyShipsAmongWinners(MapEvent mapEvent, MBReadOnlyList<Ship> shipsToLoot, MBReadOnlyList<MapEventParty> winnerParties)
            => BaseModel.DistributeDefeatedPartyShipsAmongWinners(mapEvent, shipsToLoot, winnerParties);

        public override float GetSunkenShipMoraleEffect(PartyBase shipOwner, Ship ship) => BaseModel.GetSunkenShipMoraleEffect(shipOwner, ship);

        public override float GetShipSiegeEngineHitMoraleEffect(Ship ship, SiegeEngineType siegeEngineType) => BaseModel.GetShipSiegeEngineHitMoraleEffect(ship, siegeEngineType);

        public override Figurehead GetFigureheadLoot(MBReadOnlyList<MapEventParty> defeatedParties, PartyBase defeatedSideLeaderParty)
            => BaseModel.GetFigureheadLoot(defeatedParties, defeatedSideLeaderParty);

        public override MBReadOnlyList<MapEventParty> GetWinnerPartiesThatCanPlunderGoldFromShips(MBReadOnlyList<MapEventParty> winnerParties)
            => BaseModel.GetWinnerPartiesThatCanPlunderGoldFromShips(winnerParties);

        public override bool CanTroopBeTakenPrisoner(CharacterObject troop) => BaseModel.CanTroopBeTakenPrisoner(troop);

        public override float GetExpectedLootedItemValueFromCasualty(Hero winnerPartyLeaderHero, CharacterObject casualtyCharacter)
        {
            var value = BaseModel.GetExpectedLootedItemValueFromCasualty(winnerPartyLeaderHero, casualtyCharacter);
            if (winnerPartyLeaderHero == null || winnerPartyLeaderHero != Hero.MainHero || !LoaServices.IsReady)
            {
                return value;
            }

            try
            {
                return CampMath.Scaled(value, LoaServices.Modifiers.Calculate(StatKeys.BattleLoot).PercentTotal);
            }
            catch (Exception ex)
            {
                LogOnce(ex);
                return value;
            }
        }

        public override MBReadOnlyList<KeyValuePair<MapEventParty, float>> GetLootGoldChances(MBReadOnlyList<MapEventParty> winnerParties)
        {
            var chances = BaseModel.GetLootGoldChances(winnerParties);
            if (chances == null || !LoaServices.IsReady)
            {
                return chances!;
            }

            try
            {
                var percent = LoaServices.Modifiers.Calculate(StatKeys.BattleGold).PercentTotal;
                if (percent == 0f)
                {
                    return chances;
                }

                // A new list, so a model that caches its own list isn't changed under it.
                var scaled = new MBList<KeyValuePair<MapEventParty, float>>();
                foreach (var pair in chances)
                {
                    var share = pair.Key?.Party == PartyBase.MainParty ? CampMath.Scaled(pair.Value, percent) : pair.Value;
                    scaled.Add(new KeyValuePair<MapEventParty, float>(pair.Key!, share));
                }

                return scaled;
            }
            catch (Exception ex)
            {
                LogOnce(ex);
                return chances;
            }
        }

        private void LogOnce(Exception ex)
        {
            if (!_loggedFailure)
            {
                _loggedFailure = true;
                LoaLog.Error("Camp", "Failed to add LOA bonuses to battle rewards", ex);
            }
        }
    }
}
