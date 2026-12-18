using System;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using SandBox.Missions.MissionLogics;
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
    /// ProdigalSonIssueBehavior.BeforeMissionOpened (how a house occupant is placed) and OnEndHouseMissionDialog.
    /// </summary>
    internal sealed partial class ContractsBehavior
    {
        private string? _quietHideout;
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
                if (Running && mission is Mission running && running.GetMissionBehavior<HideoutAmbushMissionController>() != null)
                {
                    _quietHideout = Settlement.CurrentSettlement?.StringId;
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

        // The occupant of a house job's house greets the player ahead of the vanilla townsfolk lines (100), as the
        // tavern mercenary line does. Checked against refs/1.5.7: CommonVillagersCampaignBehavior (the townsfolk
        // "start" lines) and ProdigalSonIssueBehavior.OnEndHouseMissionDialog (ending the house mission after a talk).
        private void AddHouseDialogue(CampaignGameStarter starter)
        {
            starter.AddDialogLine("loa_house_job_greet", "start", "loa_house_job_answer",
                "{=loa_house_job_greet}This is a private house. Whatever brought you through that door, say it quickly.",
                () => HouseJobHere() != null, null, 110);
            starter.AddPlayerLine("loa_house_job_business", "loa_house_job_answer", "close_window",
                "{=loa_house_job_business}I'm here on {GIVER}'s business. We need to talk.",
                HouseBusinessCondition, () => Campaign.Current.ConversationManager.ConversationEndOneShot += LeaveHouseForJob);
            starter.AddPlayerLine("loa_house_job_later", "loa_house_job_answer", "close_window",
                "{=loa_house_job_later}Wrong door. I'll see myself out.", null, null);
        }

        /// <summary>The unsettled house job whose occupant the player is talking to, or null.</summary>
        private ActiveContract? HouseJobHere()
        {
            try
            {
                // Any common person in the house will do: LOA only places its occupant in an empty house.
                if (!Running || Mission.Current == null || Hero.OneToOneConversationHero != null
                    || CharacterObject.OneToOneConversationCharacter == null)
                {
                    return null;
                }

                var town = Settlement.CurrentSettlement;
                var location = CampaignMission.Current?.Location;
                return town == null || location == null ? null : LoaServices.Contracts.HouseJobIn(town.StringId, location.StringId);
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to check a house job's occupant", ex);
                return null;
            }
        }

        private bool HouseBusinessCondition()
        {
            var job = HouseJobHere();
            if (job == null)
            {
                return false;
            }

            MBTextManager.SetTextVariable("GIVER", ContractTexts.HeroName(job.GiverId));
            return true;
        }

        /// <summary>
        /// Ends the house visit back to the town menu, where the job's scene opens: LOA events wait until no mission runs.
        /// Unlike ProdigalSonIssueBehavior, no next location is set, so the player isn't dropped in the street first.
        /// </summary>
        private void LeaveHouseForJob()
        {
            try
            {
                var town = Settlement.CurrentSettlement;
                var location = CampaignMission.Current?.Location;
                if (town != null && location != null)
                {
                    SettleHouseVisit(town.StringId, location.StringId);
                }

                Campaign.Current.GameMenuManager.NextLocation = null;
                Campaign.Current.GameMenuManager.PreviousLocation = null;
                Mission.Current?.EndMission();
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Could not leave the house for a house job", ex);
            }
        }

        /// <summary>A quiet mission ended: a disguised walk may have set up a contact, and a house visit queues its scene.</summary>
        private void OnQuietMissionEnded(IMission mission)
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
            // The house comes from the mission that ended, not from a note taken when it started: walking back out to
            // the street can open the next mission before this one's end is reported (CampaignMissionComponent.OnEndMission).
            var town = Settlement.CurrentSettlement;
            var location = (mission as Mission)?.GetMissionBehavior<CampaignMissionComponent>()?.Location;
            if (town != null && location != null && CampaignContracts.HouseIds.Contains(location.StringId))
            {
                SettleHouseVisit(town.StringId, location.StringId);
            }
        }

        /// <summary>Queues a house job's scene for this house (again, if a counted visit lost it), and says so in the log.</summary>
        private static void SettleHouseVisit(string townId, string houseId)
        {
            var job = LoaServices.Contracts.HouseJobIn(townId, houseId);
            if (job == null)
            {
                LoaLog.Info(ContractService.SystemName, $"Left {houseId} in {townId}: no house job there");
                return;
            }

            var visitedBefore = job.Defeated > 0;
            if (LoaServices.Contracts.OnHouseVisited(townId, houseId))
            {
                LoaLog.Info(ContractService.SystemName, $"{job.Id}: visited {houseId} in {townId}, its scene is queued{(visitedBefore ? " again" : string.Empty)}");
            }
            else if (visitedBefore)
            {
                LoaLog.Info(ContractService.SystemName, $"{job.Id}: visited {houseId} in {townId}; its scene is already queued");
            }
            else
            {
                LoaLog.Warn(ContractService.SystemName, $"{job.Id}: visited {houseId} in {townId}, but its scene could not be queued (events off or the event is missing)");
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
