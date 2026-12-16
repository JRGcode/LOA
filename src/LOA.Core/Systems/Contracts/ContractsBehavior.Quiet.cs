using System;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using SandBox.Missions.MissionLogics.Hideout;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Locations;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace LOA.Systems.Contracts
{
    /// <summary>
    /// The game side of the quiet contracts: trade profit runs, army scouting, silent hideouts, disguised contacts and
    /// house jobs. Checked against refs/1.5.7: CampaignEvents (OnPlayerTradeProfitEvent, HourlyTickEvent,
    /// OnMissionStartedEvent, BeforeMissionOpenedEvent), HideoutCampaignBehavior (the night approach opens
    /// HideoutAmbushMissionController), EncounterGameMenuBehavior.launch_disguise_mission (copied for the town option),
    /// PlayerTownVisitCampaignBehavior.OnSettlementLeft (which clears the disguise flag), and
    /// ProdigalSonIssueBehavior.BeforeMissionOpened (how a house occupant is placed).
    /// </summary>
    internal sealed partial class ContractsBehavior
    {
        private string? _quietHideout;
        private (string Town, string House)? _houseVisit;
        private bool _disguiseLaunched;

        private void RegisterQuietEvents()
        {
            CampaignEvents.OnPlayerTradeProfitEvent.AddNonSerializedListener(this, OnTradeProfit);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnScoutHour);
            CampaignEvents.OnMissionStartedEvent.AddNonSerializedListener(this, OnQuietMissionStarted);
            CampaignEvents.BeforeMissionOpenedEvent.AddNonSerializedListener(this, PlaceHouseOccupants);
        }

        private void AddQuietMenus(CampaignGameStarter starter)
        {
            starter.AddGameMenuOption("town", "loa_town_contract_disguise", "{=loa_contract_disguise_option}Go about the town in disguise to find a contact",
                DisguiseOption, _ => StartDisguise(), false, 5);
        }

        private void OnTradeProfit(int profit)
        {
            try
            {
                if (Running && profit > 0)
                {
                    LoaServices.Contracts.OnTradeProfit(profit);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to count trade profit for contracts", ex);
            }
        }

        private void OnScoutHour()
        {
            try
            {
                if (Running)
                {
                    LoaServices.Contracts.OnScoutHour();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to count an hour of scouting", ex);
            }
        }

        /// <summary>Any lord the player meets in battle ends a scouting contract against him: the shadow was seen.</summary>
        private static void CountFoughtLords(MapEvent mapEvent)
        {
            var opponents = mapEvent.GetMapEventSide(mapEvent.PlayerSide)?.OtherSide;
            if (opponents == null)
            {
                return;
            }

            var heroIds = mapEvent.PartiesOnSide(opponents.MissionSide)
                .Select(p => p.Party.LeaderHero?.StringId).OfType<string>().ToList();
            if (heroIds.Count > 0)
            {
                LoaServices.Contracts.OnFoughtLords(heroIds);
            }
        }

        /// <summary>True when the hideout won is the one the player went into at night, by the ambush approach.</summary>
        private bool TakeQuietHideout(string hideoutId)
        {
            var quiet = _quietHideout == hideoutId;
            _quietHideout = null;
            return quiet;
        }

        private void OnQuietMissionStarted(IMission mission)
        {
            try
            {
                _houseVisit = null;
                if (!Running || mission is not Mission running)
                {
                    return;
                }

                var settlement = Settlement.CurrentSettlement;
                if (running.GetMissionBehavior<HideoutAmbushMissionController>() != null)
                {
                    _quietHideout = settlement?.StringId;
                    return;
                }

                var location = CampaignMission.Current?.Location;
                if (settlement == null || location == null || !CampaignContracts.HouseIds.Contains(location.StringId))
                {
                    return;
                }

                if (LoaServices.Contracts.HouseJobsIn(settlement.StringId).Any(j => j.House == location.StringId))
                {
                    _houseVisit = (settlement.StringId, location.StringId);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to check a mission for quiet contracts", ex);
            }
        }

        /// <summary>A house job's house gets a townsperson to deal with, as ProdigalSonIssueBehavior places its occupant.</summary>
        private void PlaceHouseOccupants()
        {
            try
            {
                var town = Settlement.CurrentSettlement;
                if (!Running || town == null || !town.IsTown || LocationComplex.Current == null)
                {
                    return;
                }

                foreach (var (_, houseId) in LoaServices.Contracts.HouseJobsIn(town.StringId))
                {
                    var house = CampaignContracts.House(town, houseId);
                    var character = town.Culture?.Townsman ?? town.Culture?.Townswoman;
                    if (house == null || character == null || house.GetCharacterList().Any())
                    {
                        continue;
                    }

                    var monster = TaleWorlds.Core.FaceGen.GetMonsterWithSuffix(character.Race, "_settlement");
                    house.AddCharacter(new LocationCharacter(new AgentData(new SimpleAgentOrigin(character)).Monster(monster),
                        SandBoxManager.Instance.AgentBehaviorManager.AddWandererBehaviors, "npc_common", true,
                        LocationCharacter.CharacterRelations.Neutral, null, true));
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to place a house job's occupant", ex);
            }
        }

        /// <summary>A quiet mission ended: a disguised walk may have set up a contact, and a house visit queues its scene.</summary>
        private void OnQuietMissionEnded()
        {
            if (_disguiseLaunched)
            {
                _disguiseLaunched = false;
                if (Campaign.Current != null)
                {
                    // The player walked into this town openly; vanilla only clears the flag when the party leaves the town.
                    Campaign.Current.IsMainHeroDisguised = false;
                }
            }

            var service = LoaServices.Contracts;
            service.OnDisguiseOver();
            if (_houseVisit is { } visit)
            {
                _houseVisit = null;
                service.OnHouseVisited(visit.Town, visit.House);
            }
        }

        private bool DisguiseOption(MenuCallbackArgs args)
        {
            var town = Settlement.CurrentSettlement;
            if (!Running || town is not { IsTown: true } || LoaServices.Contracts.DisguiseAt(town.StringId) == null
                || (LoaServices.ContractWorld as IContractQuietWork)?.ContactSet(town.StringId) != false)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Mission;
            if (Campaign.Current.IsNight)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_contract_disguise_day_only}The watch checks every face after dark. Wait until morning.");
            }
            else if (Hero.MainHero?.IsWounded != false)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_contract_disguise_wounded}You are too badly hurt to pass as a beggar on the streets.");
            }

            return true;
        }

        /// <summary>Opens the vanilla disguise mission as EncounterGameMenuBehavior.launch_disguise_mission does.</summary>
        private void StartDisguise()
        {
            try
            {
                var town = Settlement.CurrentSettlement?.Town;
                var center = LocationComplex.Current?.GetLocationWithId("center");
                if (town == null || center == null || Campaign.Current.IsNight)
                {
                    return;
                }

                var wallLevel = town.GetWallLevel();
                var scene = center.GetSceneName(wallLevel);
                var tag = Campaign.Current.Models.LocationModel.GetCivilianUpgradeLevelTag(wallLevel);
                _disguiseLaunched = !Campaign.Current.IsMainHeroDisguised;
                Campaign.Current.IsMainHeroDisguised = true;
                CampaignMission.OpenDisguiseMission(scene, true, tag, null);
                Campaign.Current.GameMenuManager.NextLocation = null;
                Campaign.Current.GameMenuManager.PreviousLocation = null;
            }
            catch (Exception ex)
            {
                if (_disguiseLaunched)
                {
                    _disguiseLaunched = false;
                    Campaign.Current.IsMainHeroDisguised = false;
                }

                LoaLog.Error(ContractService.SystemName, "Could not launch the disguised walk", ex);
            }
        }
    }
}
