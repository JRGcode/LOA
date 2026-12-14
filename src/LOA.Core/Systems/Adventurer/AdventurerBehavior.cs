using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.State;
using TaleWorlds.CampaignSystem;

namespace LOA.Systems.Adventurer
{
    /// <summary>
    /// Saves which clans are adventurers and flags the player clan the first time a campaign runs with LOA: a new
    /// game only if it was begun from LOA's main menu button. That start is still queued here, because a new game
    /// raises OnNewGameCreated and then launches its session before character creation (Campaign.cs, refs/1.5.7).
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
        private bool _newGame;

        public override void RegisterEvents()
        {
            CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, _ => _newGame = true);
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
                    var adventurer = AdventurerState.StartsAsAdventurer(_newGame, LoaServices.PendingStart != null,
                        LoaServices.Settings.StartsEnabled);
                    state.Set(Clan.PlayerClan.StringId, adventurer);
                    _initialized = true;
                    LoaLog.Info("Adventurer", adventurer
                        ? $"Flagged the player clan ({Clan.PlayerClan.StringId}) as an adventurer"
                        : "A new game from outside LOA's menu: the player clan is not an adventurer");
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
