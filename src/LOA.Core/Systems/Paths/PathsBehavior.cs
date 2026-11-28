using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Bands;
using LOA.Systems.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace LOA.Systems.Paths
{
    /// <summary>
    /// Paths in game (C13): saves path XP, points, perks and the focus; keeps perk, trait and focus bonuses in
    /// the modifier service while the switch is on; and turns what the player does into path XP. Battles won
    /// (OnPlayerBattleEndEvent, MapEvent.HasWinner, WinningSide and PlayerSide), settlements entered for the
    /// first time (SettlementEntered with the main party), the main party's travel (MobileParty.GetPosition2D,
    /// Vec2.Distance) and successful contracts (ContractState.Ended). Camp builds and band hires are recorded
    /// where they happen (CampBehavior, CampMenu). Checked in refs/1.5.7: CampaignEvents.cs, MapEvent.cs,
    /// MobileParty.cs and TaleWorlds.Library/Vec2.cs. The key is in State/SaveIds.md. Nothing here throws.
    /// </summary>
    internal sealed class PathsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = PathService.SystemName;
        private const string PathsKey = "loa_paths";

        /// <summary>A jump bigger than this in an hour is a teleport (a loaded save, a console move), not travel.</summary>
        private const float MaxHourlyTravel = 30f;

        private List<string>? _saved = new List<string>();
        private bool? _applied;
        private bool _loggedTickFailure;
        private Vec2? _lastPosition;
        private ContractState? _contracts;

        public static bool Running => LoaServices.Settings.PathsEnabled && LoaServices.IsReady;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.OnPlayerBattleEndEvent.AddNonSerializedListener(this, OnPlayerBattleEnd);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Saved even with the switch off, so switching it back on finds the progress.
                    _saved = LoaServices.PathState.Save();
                }

                // A save from before C13 has no key, so every path starts at level 0.
                dataStore.SyncData(PathsKey, ref _saved);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load paths", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var state = LoaServices.PathState;
                var skipped = state.Load(_saved);
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged path line(s) in the save");
                }

                if (_contracts != null)
                {
                    _contracts.Ended -= OnContractEnded;
                }

                _contracts = LoaServices.ContractState;
                _contracts.Ended += OnContractEnded;
                _lastPosition = null;
                LoaLog.Info(SystemName, $"Loaded paths: {state.Paths.Count} with XP, {state.Perks.Count} perk(s), focus {state.FocusId ?? "none"}, "
                    + $"{state.FreePoints} free point(s); switch {LoaServices.Settings.PathsEnabled}");
                Sync(force: true);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start paths", ex);
            }
        }

        private void OnHourlyTick()
        {
            try
            {
                Sync(force: false);
                if (!Running)
                {
                    _lastPosition = null;
                    LoaServices.PathState.LevelUps.Clear();
                    return;
                }

                TrackTravel();
                TellLevelUps();
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        private void OnDailyTick()
        {
            try
            {
                if (!Running)
                {
                    return;
                }

                var paths = LoaServices.Paths;
                paths.DailyTick(LoaServices.PathWorld);

                // Also picks up perk bonuses after loa.reload.
                paths.Refresh();
                _applied = true;
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        private void OnPlayerBattleEnd(MapEvent mapEvent)
        {
            try
            {
                if (Running && mapEvent != null && mapEvent.HasWinner && mapEvent.WinningSide == mapEvent.PlayerSide)
                {
                    LoaServices.Paths.Record(PathActivities.BattleWon);
                }
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            try
            {
                if (Running && party != null && party == MobileParty.MainParty && settlement?.StringId != null)
                {
                    LoaServices.Paths.Visit(settlement.StringId);
                }
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        private void OnContractEnded(ContractEnd end)
        {
            try
            {
                if (Running && end.Outcome == ContractOutcome.Succeeded)
                {
                    LoaServices.Paths.Record(PathActivities.ContractDone);
                }
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        /// <summary>Records an activity from another system, if paths are running. Never throws.</summary>
        internal static void Record(string activity)
        {
            try
            {
                if (Running)
                {
                    LoaServices.Paths.Record(activity);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Failed to record {activity}", ex);
            }
        }

        private void TrackTravel()
        {
            var party = MobileParty.MainParty;
            if (party == null || !party.IsActive)
            {
                _lastPosition = null;
                return;
            }

            var now = party.GetPosition2D;
            if (_lastPosition is Vec2 last)
            {
                var distance = now.Distance(last);
                if (distance > 0f && distance <= MaxHourlyTravel)
                {
                    LoaServices.Paths.Travel(distance);
                }
            }

            _lastPosition = now;
        }

        /// <summary>Tells the player about levels gained since the last hour.</summary>
        internal static void TellLevelUps()
        {
            var state = LoaServices.PathState;
            if (state.LevelUps.Count == 0)
            {
                return;
            }

            var paths = LoaServices.Paths;
            foreach (var up in state.LevelUps)
            {
                var path = paths.FindPath(up.PathId);
                if (path != null)
                {
                    LoaLog.Info(SystemName, $"{up.PathId} reached level {up.Level}");
                    CampMenu.Message(PathTexts.LevelUp(path, up.Level));
                }
            }

            state.LevelUps.Clear();
        }

        private void Sync(bool force)
        {
            var running = Running;
            if (!force && _applied == running)
            {
                return;
            }

            _applied = running;
            var paths = LoaServices.Paths;
            if (running)
            {
                paths.Refresh();
            }
            else
            {
                paths.ClearModifiers();
            }
        }

        private void LogTickFailure(Exception ex)
        {
            if (!_loggedTickFailure)
            {
                _loggedTickFailure = true;
                LoaLog.Error(SystemName, "The path tick failed", ex);
            }
        }
    }
}
