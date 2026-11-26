using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Integration;
using LOA.Services;
using LOA.Services.Spawning;
using TaleWorlds.CampaignSystem;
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
    /// </summary>
    internal sealed class ContractsBehavior : CampaignBehaviorBase
    {
        private const string StateKey = "loa_contracts";

        private List<string> _savedLines = new List<string>();
        private bool _wasRunning = true;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnAfterSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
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
                    }
                }

                _wasRunning = running;
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "The daily contracts tick failed", ex);
            }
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
                LoaLog.Info(ContractService.SystemName,
                    $"{end.Contract.Id} ({end.Contract.TemplateId} tier {end.Contract.Tier}) {end.Outcome}: {end.Reason}; gold {end.Gold}, Prestige {end.Prestige:0.#}, relation {end.Relation}");
                var color = end.Outcome == ContractOutcome.Succeeded ? Colors.Green : end.Outcome == ContractOutcome.Failed ? Colors.Red : Colors.White;
                var template = LoaServices.Contracts.Template(end.Contract.TemplateId);
                InformationManager.DisplayMessage(new InformationMessage(ContractTexts.Ended(end, template).ToString(), color));
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Failed to report a contract ending", ex);
            }
        }
    }
}
