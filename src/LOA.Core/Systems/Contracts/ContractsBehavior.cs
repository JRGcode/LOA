using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Integration;
using LOA.Services;
using LOA.Services.Spawning;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.MountAndBlade;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Contracts
{
    /// <summary>
    /// The Contracts system in game (C07): saves contracts and boards, adds the town board and camp options,
    /// counts beaten parties through SpawnRegistry.Ended, fails overdue contracts every day and cancels them all
    /// when Contracts or the spawner is switched off. Added after SpawnBehavior, so the spawn records are loaded
    /// before Reconcile runs in OnAfterSessionLaunched. Follows refs/1.5.7 CampaignEvents (OnSessionLaunchedEvent,
    /// OnAfterSessionLaunchedEvent, DailyTickEvent). The key is in State/SaveIds.md. Nothing here throws into the game.
    /// The notes batch after C25 adds the clear_hideout, war, transport and escort_person contracts, through
    /// MapEventEnded (IsPlayerMapEvent, IsHideoutBattle, IsFieldBattle, HasWinner, WinningSide, PlayerSide,
    /// GetMapEventSide and MapEventSide.OtherSide.MapFaction), HeroPrisonerTaken, RaidCompletedEvent (as
    /// RaidEventComponent fires it), SettlementEntered and CanHeroDieEvent (as FamilyFeudIssueBehavior keeps its
    /// escorted person alive).
    /// </summary>
    internal sealed partial class ContractsBehavior : CampaignBehaviorBase
    {
        private const string StateKey = "loa_contracts";

        private List<string> _savedLines = new List<string>();
        private string? _prisonBreakEscape;
        private string? _villaLaunchContract;
        private CharacterObject? _villaCaptive;
        private bool _wasRunning = true;

        public override void RegisterEvents()
        {
            CampaignEvents.TickEvent.AddNonSerializedListener(this, OnCampaignTick);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnAfterSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.QuarterHourlyTickEvent.AddNonSerializedListener(this, OnPursuitTick);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);
            CampaignEvents.OnMissionEndedEvent.AddNonSerializedListener(this, OnMissionEnded);
            CampaignEvents.TournamentFinished.AddNonSerializedListener(this, OnTournamentFinished);
            CampaignEvents.OnPlayerBoardGameOverEvent.AddNonSerializedListener(this, OnBoardGameOver);
            CampaignEvents.AlleyOccupiedByPlayer.AddNonSerializedListener(this, OnAlleyTaken);
            CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, OnPrisonerReleased);
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(this, OnNativePartyDestroyed);
            CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, OnHeroPrisonerTaken);
            CampaignEvents.RaidCompletedEvent.AddNonSerializedListener(this, OnRaidCompleted);
            CampaignEvents.CanHeroDieEvent.AddNonSerializedListener(this, CanHeroDie);
            RegisterQuietEvents();
        }

        /// <summary>A hideout won counts for clear_hideout, a field battle won against a kingdom for war; escorted people heal.</summary>
        private void OnMapEventEnded(MapEvent mapEvent)
        {
            try
            {
                if (mapEvent == null || !mapEvent.IsPlayerMapEvent || !Running)
                {
                    return;
                }

                var service = LoaServices.Contracts;
                foreach (var vip in service.VipIds())
                {
                    CampaignContracts.HealHero(vip);
                }

                CountFoughtLords(mapEvent);
                if (mapEvent.HasWinner)
                {
                    var opponents = mapEvent.GetMapEventSide(mapEvent.PlayerSide)?.OtherSide;
                    if (opponents != null)
                    {
                        var enemyIds = mapEvent.PartiesOnSide(opponents.MissionSide)
                            .Select(p => p.Party.MobileParty?.StringId).OfType<string>().ToList();
                        var won = mapEvent.WinningSide == mapEvent.PlayerSide;
                        service.OnBattleResult(enemyIds, won);
                        if (won)
                        {
                            foreach (var id in enemyIds)
                            {
                                service.OnPirateDefeated(id);
                            }
                        }
                    }
                }

                if (!mapEvent.HasWinner || mapEvent.WinningSide != mapEvent.PlayerSide)
                {
                    _quietHideout = null;
                    return;
                }

                if (mapEvent.IsHideoutBattle && mapEvent.MapEventSettlement != null)
                {
                    service.OnHideoutWon(mapEvent.MapEventSettlement.StringId, TakeQuietHideout(mapEvent.MapEventSettlement.StringId));
                }
                else if (mapEvent.IsFieldBattle)
                {
                    var enemy = mapEvent.GetMapEventSide(mapEvent.PlayerSide)?.OtherSide?.MapFaction;
                    if (enemy != null)
                    {
                        service.OnWarDeed(Services.Content.WarGoal.WinBattles, enemy.StringId);
                    }
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to count a battle for contracts", ex);
            }
        }

        private void OnTournamentFinished(CharacterObject winner, TaleWorlds.Library.MBReadOnlyList<CharacterObject> participants, Town town, ItemObject prize)
        {
            try
            {
                if (Running && town?.Settlement != null)
                {
                    LoaServices.Contracts.OnTournamentFinished(town.Settlement.StringId, winner?.HeroObject == Hero.MainHero);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to settle a tournament contract", ex);
            }
        }

        private void OnBoardGameOver(Hero opponent, Helpers.BoardGameHelper.BoardGameState state)
        {
            try
            {
                if (Running && Settlement.CurrentSettlement is { } town
                    && (state == Helpers.BoardGameHelper.BoardGameState.Win || state == Helpers.BoardGameHelper.BoardGameState.Loss))
                {
                    LoaServices.Contracts.OnBoardGameOver(town.StringId, state == Helpers.BoardGameHelper.BoardGameState.Win);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to settle a board game contract", ex);
            }
        }

        private void OnAlleyTaken(Alley alley, TaleWorlds.CampaignSystem.Roster.TroopRoster troops)
        {
            try
            {
                if (Running && alley?.Settlement != null)
                {
                    LoaServices.Contracts.OnAlleyTaken(alley.Settlement.StringId);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to settle an alley contract", ex);
            }
        }

        internal void ConfigureVillaMission(Mission mission)
        {
            var id = _villaLaunchContract;
            var captive = _villaCaptive;
            if (id == null || captive == null)
            {
                return;
            }

            _villaLaunchContract = null;
            _villaCaptive = null;
            if (!HostageVillaMission.Attach(mission, captive, won =>
            {
                try
                {
                    if (Running)
                    {
                        LoaServices.Contracts.CompleteVilla(id, won);
                    }
                }
                catch (Exception ex)
                {
                    LoaLog.Error(ContractService.SystemName, "Failed to settle the villa rescue", ex);
                }
            }))
            {
                LoaLog.Warn(ContractService.SystemName, "The installed villa controller was not available");
                mission.EndMission();
            }
        }

        private bool VillaOption(MenuCallbackArgs args)
        {
            if (!Running || Settlement.CurrentSettlement is not { IsVillage: true } village
                || (LoaServices.ContractWorld as IContractFieldTargets)?.VillaTutorialAvailable != true
                || Hero.MainHero?.IsWounded != false || LoaServices.Contracts.VillageRescueAt(village.StringId) == null)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Mission;
            if (!CampaignTime.Now.IsNightTime)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_villa_night_only}You can only slip in after dark. Wait in the village until night.");
            }

            return true;
        }

        private void StartVilla()
        {
            try
            {
                var village = Settlement.CurrentSettlement;
                var contract = village == null ? null : LoaServices.Contracts.VillageRescueAt(village.StringId);
                var captive = village?.Culture?.Villager ?? village?.Culture?.BasicTroop;
                if (contract != null && captive != null && HostageVillaMission.Available && CampaignTime.Now.IsNightTime)
                {
                    _villaLaunchContract = contract.Id;
                    _villaCaptive = captive;
                    HostageVillaMission.Open();
                }
            }
            catch (Exception ex)
            {
                _villaLaunchContract = null;
                _villaCaptive = null;
                LoaLog.Error(ContractService.SystemName, "Could not launch the villa rescue", ex);
            }
        }

        private void OnMissionEnded(IMission mission)
        {
            _prisonBreakEscape = null;
            if (!Running)
            {
                return;
            }

            try
            {
                OnQuietMissionEnded(mission);
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to settle a quiet contract after a mission", ex);
            }

            try
            {
                var (prisoner, contacted) = CampaignContracts.PrisonBreak(mission);
                if (contacted && prisoner != null && LoaServices.Contracts.HasBreakoutContract(prisoner))
                {
                    _prisonBreakEscape = prisoner;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to check the native prison break", ex);
            }
        }

        private void OnPrisonerReleased(Hero prisoner, PartyBase captor, IFaction faction, EndCaptivityDetail detail, bool show)
        {
            try
            {
                if (Running && prisoner != null)
                {
                    var escape = _prisonBreakEscape == prisoner.StringId && detail == EndCaptivityDetail.ReleasedAfterEscape
                        && Hero.OneToOneConversationHero == prisoner;
                    LoaServices.Contracts.OnBreakoutReleased(prisoner.StringId, escape);
                    if (_prisonBreakEscape == prisoner.StringId)
                    {
                        _prisonBreakEscape = null;
                    }
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to resolve the prisoner contract", ex);
            }
        }

        private void OnNativePartyDestroyed(MobileParty party, PartyBase destroyer)
        {
            try
            {
                if (Running && party != null && destroyer == PartyBase.MainParty)
                {
                    LoaServices.Contracts.OnPirateDefeated(party.StringId);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to resolve the pirate bounty", ex);
            }
        }

        /// <summary>A lord the player's party takes prisoner counts for war contracts against the lord's kingdom.</summary>
        private void OnHeroPrisonerTaken(PartyBase capturer, Hero prisoner)
        {
            try
            {
                if (capturer == null || capturer != PartyBase.MainParty || prisoner == null || !prisoner.IsLord || prisoner.MapFaction == null || !Running)
                {
                    return;
                }

                LoaServices.Contracts.OnWarDeed(Services.Content.WarGoal.CaptureLords, prisoner.MapFaction.StringId);
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to count a prisoner for contracts", ex);
            }
        }

        /// <summary>A village the player raids to the ground counts for war contracts against its kingdom.</summary>
        private void OnRaidCompleted(BattleSideEnum winnerSide, RaidEventComponent raidEvent)
        {
            try
            {
                var mapEvent = raidEvent?.MapEvent;
                var village = raidEvent?.MapEventSettlement;
                if (mapEvent == null || village == null || !village.IsVillage || village.SettlementHitPoints > 0.00001f || !Running)
                {
                    return;
                }

                var service = LoaServices.Contracts;
                service.OnContractVillageLooted(village.StringId, raidEvent?.AttackerSide.LeaderParty?.MobileParty?.StringId);
                if (!mapEvent.IsPlayerMapEvent || mapEvent.PlayerSide != winnerSide || village.MapFaction == null)
                {
                    return;
                }

                service.OnWarDeed(Services.Content.WarGoal.RaidVillages, village.MapFaction.StringId);
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to count a raid for contracts", ex);
            }
        }

        /// <summary>The person an escort_person contract has in the player's care can't die.</summary>
        private void CanHeroDie(Hero hero, KillCharacterAction.KillCharacterActionDetail detail, ref bool result)
        {
            try
            {
                if (result && hero != null && Running && LoaServices.Contracts.VipIds().Contains(hero.StringId))
                {
                    result = false;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to check an escorted person", ex);
            }
        }

        /// <summary>Entering a town not visited for a while posts new work in it and the towns around it.</summary>
        private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            try
            {
                if (party == null || party != MobileParty.MainParty || settlement == null || !settlement.IsTown || !Running)
                {
                    return;
                }

                var service = LoaServices.Contracts;
                service.OnArrived(settlement.StringId);
                if (Clan.PlayerClan == null || !GameClans.IsAdventurer(Clan.PlayerClan))
                {
                    return;
                }

                var posted = service.OnTownEntered(settlement.StringId);
                if (posted > 0)
                {
                    LoaLog.Info(ContractService.SystemName, $"Entering {settlement.StringId} posted {posted} offer(s) there and nearby; {service.State.Offers.Count} on the map");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to post work on entering a town", ex);
            }
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    _savedLines = LoaServices.ContractState.Save();
                }

                // A save from before C07 has no key, so the list stays empty: no contracts.
                dataStore.SyncData(StateKey, ref _savedLines);
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to save or load contracts", ex);
            }
        }

        /// <summary>True when contracts can run: both Contracts and the spawner are switched on.</summary>
        internal static bool Running => LoaServices.Settings.ContractsEnabled && LoaServices.Settings.SpawnerEnabled;

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var state = LoaServices.ContractState;
                var skipped = state.Load(_savedLines);
                if (skipped > 0)
                {
                    LoaLog.Warn(ContractService.SystemName, $"Skipped {skipped} damaged contract line(s) in the save");
                }

                state.Ended += OnContractEnded;
                LoaServices.SpawnRegistry.Ended += OnSpawnEnded;
                ContractBoardMenu.Add(starter);
                AddMissiveDialogue(starter);
                HostageVillaMission.AddDialogue(starter);
                starter.AddGameMenuOption("village", "loa_rescue_hostage_villa", "{=loa_enter_villa}Sneak into the villa",
                    VillaOption, _ => StartVilla(), false, 4);
                AddQuietMenus(starter);
                AddHouseDialogue(starter);
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to start contracts", ex);
            }
        }

        private string? _missiveId;

        /// <summary>
        /// The missive hand-over (C10): a player line for a lord the player carries a missive for, off
        /// hero_main_options and back to lord_pretalk, as vanilla quest lines do (HeadmanNeedsToDeliverAHerdIssueBehavior).
        /// </summary>
        private void AddMissiveDialogue(CampaignGameStarter starter)
        {
            starter.AddPlayerLine("loa_contract_missive_give", "hero_main_options", "loa_contract_missive_reply",
                ContractTexts.MissiveGiveLine, MissiveCondition, null, 125);
            starter.AddDialogLine("loa_contract_missive_reply", "loa_contract_missive_reply", "lord_pretalk",
                ContractTexts.MissiveReplyLine, null, MissiveConsequence);
        }

        private bool MissiveCondition()
        {
            try
            {
                _missiveId = null;
                var hero = Hero.OneToOneConversationHero;
                if (!Running || hero == null)
                {
                    return false;
                }

                var contract = LoaServices.Contracts.MissivesFor(hero.StringId).FirstOrDefault();
                if (contract == null)
                {
                    return false;
                }

                _missiveId = contract.Id;
                MBTextManager.SetTextVariable("LOA_MISSIVE_GIVER", ContractTexts.HeroName(contract.GiverId));
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to check for a missive", ex);
                return false;
            }
        }

        private void MissiveConsequence()
        {
            try
            {
                if (_missiveId == null)
                {
                    return;
                }

                var error = LoaServices.Contracts.HandOverMissive(_missiveId);
                if (error != null)
                {
                    LoaLog.Warn(ContractService.SystemName, $"Could not hand over the missive: {error}");
                }

                _missiveId = null;
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to hand over a missive", ex);
            }
        }

        private void OnAfterSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var service = LoaServices.Contracts;
                _wasRunning = Running;
                if (!_wasRunning)
                {
                    var cancelled = service.CancelAll("Contracts or the spawner is switched off");
                    LoaLog.Info(ContractService.SystemName, $"Contracts are off: cancelled {cancelled} contract(s)");
                }

                var (cancelledAfterLoad, reopened, closed) = service.Reconcile();
                LoaLog.Info(ContractService.SystemName,
                    $"Loaded {service.State.Active.Count} contract(s) and {service.State.Offers.Count} offer(s); {cancelledAfterLoad} cancelled, {reopened} quest(s) reopened, {closed} orphan quest(s) closed");
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to check contracts after loading", ex);
            }
        }

        private void OnCampaignTick(float dt)
        {
            if (!LoaServices.IsReady)
            {
                return;
            }

            try
            {
                ScholarReceiptWindow.Offer();
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to show the scholar reward", ex);
            }
        }

        private void OnPursuitTick()
        {
            try
            {
                var party = MobileParty.MainParty;
                if (Running && LoaServices.IsReady && LoaServices.ContractState.Active.Any(c => c.Pursuit != PursuitStage.None)
                    && party != null && party.CurrentSettlement == null && party.MapEvent == null && Hero.MainHero?.IsPrisoner == false)
                {
                    LoaServices.Contracts.TickPursuits();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to update a pursuit", ex);
            }
        }

        private void OnDailyTick()
        {
            try
            {
                var service = LoaServices.Contracts;
                var running = Running;
                if (!running)
                {
                    if (_wasRunning || service.State.Active.Count > 0)
                    {
                        var cancelled = service.CancelAll("Contracts or the spawner is switched off");
                        LoaLog.Info(ContractService.SystemName, $"Contracts are off: cancelled {cancelled} contract(s)");
                    }
                }
                else
                {
                    service.DailyTick();
                    if (Clan.PlayerClan != null && GameClans.IsAdventurer(Clan.PlayerClan))
                    {
                        var posted = service.PostDaily();
                        if (posted > 0)
                        {
                            LoaLog.Info(ContractService.SystemName, $"Posted {posted} offer(s); {service.State.Offers.Count} of {service.MapCap} on the map");
                        }

                        // Batch 2 note 12: a clan leader at war who trusts the player may post score work on their town's
                        // board. Batch 5: a short notice says so, where it used to be a letter in a pop-up.
                        var patron = service.PatronDaily();
                        if (patron != null)
                        {
                            PatronNotice(patron);
                        }
                    }
                }

                _wasRunning = running;
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "The daily contracts tick failed", ex);
            }
        }

        /// <summary>
        /// Batch 5: tells the player a clan leader has posted score work for them, in the log line at the bottom left, as
        /// other contract news is told. The offer is on the town's board and its map icon; it is taken there.
        /// </summary>
        internal static void PatronNotice(ContractOffer offer)
        {
            var template = LoaServices.Contracts.Template(offer.TemplateId);
            InformationManager.DisplayMessage(new InformationMessage(
                new TextObject("{=loa_contract_patron_posted}{GIVER} has posted work for your company on the contract board in {TOWN}: the war with {TARGET}.")
                    .SetTextVariable("GIVER", ContractTexts.HeroName(offer.GiverId))
                    .SetTextVariable("TOWN", ContractTexts.SettlementName(offer.TownId))
                    .SetTextVariable("TARGET", ContractTexts.TargetName(template, offer.TargetId))
                    .ToString(),
                Colors.Yellow));
        }

        private static void OnSpawnEnded(SpawnRecord record, SpawnEndReason reason)
        {
            try
            {
                LoaServices.Contracts.OnSpawnEnded(record, reason);
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, $"Failed to count {record?.PartyId} leaving the map", ex);
            }
        }

        private static void OnContractEnded(ContractEnd end)
        {
            try
            {
                LoaServices.EventState.RemoveOwnedBy(end.Contract.SpawnOwner);
                LoaLog.Info(ContractService.SystemName,
                    $"{end.Contract.Id} ({end.Contract.TemplateId} tier {end.Contract.Tier}) {end.Outcome}: {end.Reason}; gold {end.Gold}, Prestige {end.Prestige:0.#}, renown {end.Renown}, relation {end.Relation}");
                var color = end.Outcome == ContractOutcome.Succeeded ? Colors.Green : end.Outcome == ContractOutcome.Failed ? Colors.Red : Colors.White;
                var template = LoaServices.Contracts.Template(end.Contract.TemplateId);
                InformationManager.DisplayMessage(new InformationMessage(ContractTexts.Ended(end, template).ToString(), color));
                ScholarReceiptWindow.Offer();
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to report a contract ending", ex);
            }
        }
    }
}
