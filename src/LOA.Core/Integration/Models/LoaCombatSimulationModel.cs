using System;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Modifiers;
using LOA.Systems.Traits;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Batch 3: the same troop_damage and troop_damage_taken factors as LoaAgentDamageModel, for simulated (auto-resolved)
    /// battles, so the bonuses count whether the player fights or sends troops in. Wraps whichever model was registered
    /// before LOA and forwards everything else to it unchanged.
    /// Checked against refs/1.5.7: ComponentInterfaces/CombatSimulationModel.cs (SimulateHit for troops) and
    /// ExplainedNumber.AddFactor.
    /// </summary>
    internal sealed class LoaCombatSimulationModel : CombatSimulationModel
    {
        private bool _loggedFailure;

#if GAME_1_4
        public override ExplainedNumber SimulateHit(CharacterObject strikerTroop, CharacterObject struckTroop, PartyBase strikerParty, PartyBase struckParty, float strikerAdvantage, MapEvent battle, float strikerSideMorale, float struckSideMorale)
        {
            var result = BaseModel.SimulateHit(strikerTroop, struckTroop, strikerParty, struckParty, strikerAdvantage, battle, strikerSideMorale, struckSideMorale);
#else
        public override ExplainedNumber SimulateHit(CharacterObject strikerTroop, CharacterObject struckTroop, PartyBase strikerParty, PartyBase struckParty, float strikerAdvantage, MapEvent battle, BattleEnvironment battleEnvironment, float strikerSideMorale, float struckSideMorale)
        {
            var result = BaseModel.SimulateHit(strikerTroop, struckTroop, strikerParty, struckParty, strikerAdvantage, battle, battleEnvironment, strikerSideMorale, struckSideMorale);
#endif
            if (!LoaServices.IsReady)
            {
                return result;
            }

            try
            {
                var player = PartyBase.MainParty;
                if (player == null)
                {
                    return result;
                }

                if (strikerParty == player && strikerTroop != null && !strikerTroop.IsHero)
                {
                    var factor = TroopCombat.DealtFactor(LoaServices.Modifiers, strikerTroop.IsMounted, strikerTroop.IsRanged, strikerTroop.Tier, LoaServices.IsPlayerBanditTroop(strikerTroop.StringId, strikerTroop.Occupation == Occupation.Bandit));
                    factor *= CampaignTraitCombat.RegularDamageFactor(strikerTroop, battle);
                    if (factor != 1f)
                    {
                        result.AddFactor(factor - 1f, new TextObject("{=loa_stat_troop_damage}Troop damage"));
                    }
                }

                if (battle?.IsFieldBattle == true)
                {
                    var terrain = CampaignTraitCombat.Terrain;
                    var ground = 1f;
                    if (strikerParty == player)
                    {
                        ground *= TerrainCombat.DealtFactor(LoaServices.Modifiers, terrain);
                    }

                    if (struckParty == player)
                    {
                        ground *= TerrainCombat.TakenFactor(LoaServices.Modifiers, terrain);
                    }

                    if (ground != 1f)
                    {
                        result.AddFactor(ground - 1f, new TextObject("{=loa_stat_terrain_mastery}Terrain mastery"));
                    }
                }

                if (struckParty == player && struckTroop != null && !struckTroop.IsHero)
                {
                    var factor = TroopCombat.TakenFactor(LoaServices.Modifiers, struckTroop.IsMounted, struckTroop.IsRanged, struckTroop.Tier, LoaServices.IsPlayerBanditTroop(struckTroop.StringId, struckTroop.Occupation == Occupation.Bandit));
                    if (factor != 1f)
                    {
                        result.AddFactor(factor - 1f, new TextObject("{=loa_stat_troop_damage_taken}Damage troops take"));
                    }

                    // MapEventSide compares damage with vanilla MaxHitPoints. Apply the extra HP as damage scaling.
                    var baseHitPoints = (float)struckTroop.MaxHitPoints();
                    var extraHitPoints = PartyCombat.TroopHitPoints(LoaServices.Modifiers, struckTroop.IsMounted,
                        struckTroop.IsRanged, struckTroop.Tier, baseHitPoints, LoaServices.IsSwornBandTroop(struckTroop.StringId));
                    if (baseHitPoints > 0f && extraHitPoints > 0f)
                    {
                        result.AddFactor(factor * (baseHitPoints / (baseHitPoints + extraHitPoints) - 1f),
                            new TextObject("{=loa_stat_troop_hit_points}Troop hit points"));
                    }

                    if (struckTroop.Tier <= 2)
                    {
                        LoaExplained.AddTo(ref result, LoaServices.Modifiers.Calculate(StatKeys.RecruitDamageTaken));
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Camp", "Failed to add LOA bonuses to simulated troop damage", ex);
                }
            }

            return result;
        }

        public override ExplainedNumber SimulateHit(Ship strikerShip, Ship struckShip, PartyBase strikerParty, PartyBase struckParty, SiegeEngineType siegeEngine, float strikerAdvantage, MapEvent battle, out int troopCasualties) =>
            BaseModel.SimulateHit(strikerShip, struckShip, strikerParty, struckParty, siegeEngine, strikerAdvantage, battle, out troopCasualties);

        public override (int defenderRounds, int attackerRounds) GetSimulationTicksForBattleRound(MapEvent mapEvent) =>
            BaseModel.GetSimulationTicksForBattleRound(mapEvent);

        public override int GetNumberOfEquipmentsBuilt(Settlement settlement) =>
            BaseModel.GetNumberOfEquipmentsBuilt(settlement);

        public override float GetMaximumSiegeEquipmentProgress(Settlement settlement) =>
            BaseModel.GetMaximumSiegeEquipmentProgress(settlement);

        public override float GetSettlementAdvantage(Settlement settlement) =>
            BaseModel.GetSettlementAdvantage(settlement);

        public override void GetBattleAdvantage(MapEvent mapEvent, out ExplainedNumber defenderAdvantage, out ExplainedNumber attackerAdvantage) =>
            BaseModel.GetBattleAdvantage(mapEvent, out defenderAdvantage, out attackerAdvantage);

        public override float GetShipSiegeEngineHitChance(Ship ship, SiegeEngineType siegeEngineType, BattleSideEnum battleSide) =>
            BaseModel.GetShipSiegeEngineHitChance(ship, siegeEngineType, battleSide);

        public override int GetPursuitRoundCount(MapEvent mapEvent) =>
            BaseModel.GetPursuitRoundCount(mapEvent);

        public override float GetBluntDamageChance(CharacterObject strikerTroop, CharacterObject strikedTroop, PartyBase strikerParty, PartyBase strikedParty, MapEvent battle) =>
            BaseModel.GetBluntDamageChance(strikerTroop, strikedTroop, strikerParty, strikedParty, battle);

        public override CampaignTime GetSimulationTickInterval(MapEvent mapEvent) =>
            BaseModel.GetSimulationTickInterval(mapEvent);

        public override int GetParticipatingTroopCount(MapEventSide side) =>
            BaseModel.GetParticipatingTroopCount(side);

#if GAME_1_4
        public override MBList<(Ship, MapEventParty)> GetSimulationShips(MapEvent mapEvent, MBList<MapEventParty> battleParties) =>
            BaseModel.GetSimulationShips(mapEvent, battleParties);
#else
        public override float GetShipCombatImportance(Ship ship) =>
            BaseModel.GetShipCombatImportance(ship);

        public override float GetShipCombatScore(Ship ship) =>
            BaseModel.GetShipCombatScore(ship);
#endif
    }
}
