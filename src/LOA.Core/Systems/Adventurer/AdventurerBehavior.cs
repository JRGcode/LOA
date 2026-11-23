using System;
using System.Collections.Generic;
using LOA.Services;
using TaleWorlds.CampaignSystem;

namespace LOA.Systems.Adventurer
{
    /// <summary>
    /// Saves which clans are adventurers and flags the player clan the first time a campaign runs with LOA.
    /// Older saves have no LOA data: the keys are missing, SyncData leaves the fields alone, and the player
    /// clan is flagged on launch (CampaignBehaviorDataStore in refs/1.5.7). List&lt;string&gt; and bool are base
    /// game save types, so no LOA save ids are needed. Keys are recorded in State/SaveIds.md.
    /// </summary>
    internal sealed class AdventurerBehavior : CampaignBehaviorBase
    {
        private const string ClanIdsKey = "loa_adventurer_clans";
        private const string InitializedKey = "loa_adventurer_initialized";

        private List<string>? _clanIds;
        private bool _initialized;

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
                    _clanIds = LoaServices.Adventurers.ToList();
                }

                dataStore.SyncData(ClanIdsKey, ref _clanIds);
                dataStore.SyncData(InitializedKey, ref _initialized);
            }
            catch (Exception ex)
            {
                LoaLog.Error("Adventurer", "Failed to save or load adventurer state", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var state = LoaServices.Adventurers;
                if (_clanIds != null)
                {
                    state.Load(_clanIds);
                }

                if (!_initialized)
                {
                    state.Set(Clan.PlayerClan.StringId, true);
                    _initialized = true;
                    LoaLog.Info("Adventurer", $"Flagged the player clan ({Clan.PlayerClan.StringId}) as an adventurer");
                }

                LoaLog.Info("Adventurer", $"Adventurer clans: {string.Join(", ", state.ToList())}");
            }
            catch (Exception ex)
            {
                LoaLog.Error("Adventurer", "Failed to set up adventurer state", ex);
            }
        }
    }
}
