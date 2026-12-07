using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using TaleWorlds.CampaignSystem;

namespace LOA.Systems.Decisions
{
    /// <summary>
    /// Decisions in game (C16). Saves when each decision was last taken, under loa_decisions (State/SaveIds.md).
    /// Decisions are taken from the camp screen's Decisions tab and the console, so this only loads and saves.
    /// Nothing here throws into the game.
    /// </summary>
    internal sealed class DecisionsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = DecisionService.SystemName;
        private const string SaveKey = "loa_decisions";
        private const string PetKey = "loa_camp_pet";
        private List<string>? _savedPet;

        private const string SearchKey = "loa_companion_search";

        private List<string>? _saved = new List<string>();
        private List<string>? _savedSearch = new List<string>();

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    _saved = LoaServices.DecisionState.Save();
                    _savedPet = LoaServices.Pet.Save();
                    _savedSearch = LoaServices.CompanionSearch.Save();
                }

                // A save from before C16 has no key: no decision has been taken.
                dataStore.SyncData(SaveKey, ref _saved);
                dataStore.SyncData(SearchKey, ref _savedSearch);
                dataStore.SyncData(PetKey, ref _savedPet);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load decisions", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                LoaServices.Pet.Load(_savedPet);
                var skipped = LoaServices.DecisionState.Load(_saved);
                if (!LoaServices.CompanionSearch.Load(_savedSearch))
                {
                    LoaLog.Warn(SystemName, "Skipped a damaged companion shortlist");
                }
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged decision line(s) in the save");
                }

                LoaLog.Info(SystemName, $"Loaded {LoaServices.Decisions.All.Count()} decision(s); decisions {LoaServices.Settings.DecisionsEnabled}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start decisions", ex);
            }
        }
    }
}
