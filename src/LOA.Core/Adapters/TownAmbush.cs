using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Systems.Events;
using SandBox;
using SandBox.Missions.MissionLogics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Source.Missions;
using TaleWorlds.MountAndBlade.Source.Missions.Handlers.Logic;

namespace LOA.Adapters
{
    /// <summary>
    /// A Warband-style street ambush in the town the player is in. Asked for by an event and opened by EventsBehavior once
    /// the window has closed, with the gold settled when the fight ends. Nothing is saved.
    /// </summary>
    internal static class TownAmbush
    {
        private const string SystemName = "Events";
        private static (string Success, string Failure)? _requested;

        public static bool IsAvailable() => Hero.MainHero?.IsWounded == false && PlayerEncounter.LocationEncounter != null
            && Settlement.CurrentSettlement is { IsTown: true, IsUnderSiege: false } town
            && town.LocationComplex?.GetLocationWithId("center") != null;

        public static bool Request(string successEvent, string failureEvent)
        {
            if (!IsAvailable())
            {
                return false;
            }

            _requested = (successEvent, failureEvent);
            return true;
        }

        /// <summary>Opens the fight if one was asked for. True while it did.</summary>
        public static bool TryLaunch()
        {
            if (_requested is not { } request)
            {
                return false;
            }

            _requested = null;
            try
            {
                Open(request.Success, request.Failure);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not open the ambush", ex);
            }

            return true;
        }

        private static void Open(string successEvent, string failureEvent)
        {
            var town = Settlement.CurrentSettlement;
            var location = town?.LocationComplex?.GetLocationWithId("center");
            var level = Hero.MainHero?.Level ?? 0;
            var bandits = Pick(level);
            if (town?.Town == null || location == null || bandits.Count == 0)
            {
                return;
            }

            var wall = town.Town.GetWallLevel();
            var record = SandBoxMissions.CreateSandBoxMissionInitializerRecord(town.LocationComplex.GetScene("center", wall),
                Campaign.Current.Models.LocationModel.GetCivilianUpgradeLevelTag(wall), false, DecalAtlasGroup.Town);
            var stakes = bandits.Select(b => new Ambusher(b.Tier, b.FirstBattleEquipment is { } kit ? Value(kit) : 0)).ToList();
            Action<bool> finish = won => Finish(won, level, stakes, won ? successEvent : failureEvent);
            // The same behaviours as SandBoxMissions.OpenAlleyFightMission, whose name also picks the views.
            MissionState.OpenNew("AlleyFight", record, _ => new MissionBehavior[]
            {
                new MissionOptionsComponent(), new BattleEndLogic(), new AgentHumanAILogic(), new BattlePowerCalculationLogic(),
                new CampaignMissionComponent(), new AmbushFightLogic(bandits, finish), new BattleObserverMissionLogic(),
                new AgentVictoryLogic(), new MissionHardBorderPlacer(), new MissionAgentHandler(), new MissionLocationLogic(location),
                new MissionFightHandler(), new MissionBoundaryPlacer(), new MissionBoundaryCrossingHandler(),
                new BattleMissionAgentInteractionLogic(), new HighlightsController(), new BattleHighlightsController(),
                new EquipmentControllerLeaveLogic(),
            });
        }

        // The best troops at or under the tier the player's level meets: bandits, and from tier 3 the town culture's
        // soldiers as deserters, who bring the armour and weapons bandit troops lack.
        private static List<CharacterObject> Pick(int level)
        {
            var tier = AmbushStakes.Tier(level);
            var culture = Settlement.CurrentSettlement?.Culture;
            var pool = CharacterObject.All.Where(c => !c.IsHero && c.Tier <= tier
                && (c.Occupation == Occupation.Bandit
                    || (tier >= AmbushStakes.DeserterTier && c.Occupation == Occupation.Soldier && c.Culture == culture))).ToList();
            if (pool.Count == 0)
            {
                return pool;
            }

            var best = pool.Max(c => c.Tier);
            var strongest = pool.Where(c => c.Tier >= best - 1).ToList();
            return Enumerable.Range(0, AmbushStakes.Count(level))
                .Select(_ => strongest[LoaServices.Random.Next(strongest.Count)]).ToList();
        }

        private static int Value(Equipment kit)
        {
            var total = 0;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumEquipmentSetSlots; slot++)
            {
                total += kit[slot].Item?.Value ?? 0;
            }

            return total;
        }

        private static void Finish(bool won, int level, IReadOnlyCollection<Ambusher> bandits, string eventId)
        {
            try
            {
                var hero = Hero.MainHero;
                if (hero == null)
                {
                    return;
                }

                var gold = won ? AmbushStakes.Reward(bandits) : AmbushStakes.Loss(level, bandits, hero.Gold);
                if (won)
                {
                    GiveGoldAction.ApplyBetweenCharacters(null, hero, gold);
                }
                else
                {
                    GiveGoldAction.ApplyBetweenCharacters(hero, null, gold);
                    // Knocked out: they come to badly hurt.
                    hero.HitPoints = Math.Min(hero.HitPoints, Math.Max(1, hero.MaxHitPoints / 10));
                }

                var message = won ? new TextObject("{=loa_ambush_won_gold}You take {GOLD} denars from the bandits.")
                    : new TextObject("{=loa_ambush_lost_gold}The bandits strip you of {GOLD} denars.");
                message.SetTextVariable("GOLD", gold);
                InformationManager.DisplayMessage(new InformationMessage(message.ToString()));
                if (!LoaServices.Events.Schedule(eventId, 0, null, null, null, out var reason))
                {
                    LoaLog.Warn(SystemName, $"Could not queue {eventId}: {reason}");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to settle the ambush", ex);
            }
        }
    }
}
