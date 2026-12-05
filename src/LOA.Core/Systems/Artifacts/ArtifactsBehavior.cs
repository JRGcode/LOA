using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Systems.Bands;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;

namespace LOA.Systems.Artifacts
{
    /// <summary>
    /// Artifacts in game (C12): saves the artifacts the player owns, keeps the equipped ones' bonuses in the
    /// modifier service while the switch is on, wears them down each day and after each battle the player
    /// fights, pays the daily Prestige of famed and illustrious ones and tells the player about new and broken
    /// artifacts. Checked in refs/1.5.7: CampaignEvents.cs (OnPlayerBattleEndEvent, IMbEvent&lt;MapEvent&gt;, as
    /// PartyHealCampaignBehavior uses it; DailyTickEvent; HourlyTickEvent). The key is in State/SaveIds.md.
    /// Nothing here throws into the game.
    /// </summary>
    internal sealed class ArtifactsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = ArtifactService.SystemName;
        private const string ArtifactsKey = "loa_artifacts";
        private const string CommissionsKey = "loa_artifact_commissions";
        private const string RequestsKey = "loa_artifact_commission_requests";
        private const string ForgeKey = "loa_artifact_forge";

        private List<string>? _saved = new List<string>();
        private List<string>? _savedCommissions = new List<string>();
        private List<string>? _savedRequests = new List<string>();
        private List<string>? _savedForge = new List<string>();
        private bool? _applied;
        private bool _loggedTickFailure;

        public static bool Running => LoaServices.Settings.ArtifactsEnabled && LoaServices.IsReady;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.OnPlayerBattleEndEvent.AddNonSerializedListener(this, OnPlayerBattleEnd);
            CampaignEvents.ConversationEnded.AddNonSerializedListener(this, OnConversationEnded);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Saved even with the switch off, so switching it back on finds them.
                    _saved = LoaServices.ArtifactState.Save();
                    _savedCommissions = LoaServices.ArtifactCommissions.Save();
                    _savedRequests = LoaServices.ArtifactCommissions.SaveRequests();
                    _savedForge = LoaServices.ArtifactForge.Save();
                }

                // A save from before C12 has no key, so the player owns no artifacts.
                dataStore.SyncData(ArtifactsKey, ref _saved);
                dataStore.SyncData(CommissionsKey, ref _savedCommissions);
                dataStore.SyncData(RequestsKey, ref _savedRequests);
                dataStore.SyncData(ForgeKey, ref _savedForge);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load artifacts", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var skipped = LoaServices.ArtifactState.Load(_saved);
                if (!LoaServices.ArtifactCommissions.Load(_savedCommissions))
                {
                    LoaLog.Warn(SystemName, "Skipped damaged artifact commission data in the save");
                }
                LoaServices.ArtifactCommissions.LoadRequests(_savedRequests);
                var skippedForge = LoaServices.ArtifactForge.Load(_savedForge);
                if (skippedForge > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skippedForge} damaged forge line(s) in the save");
                }
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged artifact line(s) in the save");
                }

                var state = LoaServices.ArtifactState;
                LoaLog.Info(SystemName, $"Loaded {state.Artifacts.Count} artifact(s), {state.Equipped.Count()} equipped; switch {LoaServices.Settings.ArtifactsEnabled}");
                Sync(force: true);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start artifacts", ex);
            }
        }

        private static void OnConversationEnded(IEnumerable<CharacterObject> characters)
        {
            try
            {
                if (ArtifactCommissions.Enabled)
                {
                    foreach (var (heroId, townId) in Adapters.CampaignCommissionHeroes.TavernWanderers(characters))
                    {
                        ArtifactCommissions.OfferFromTavern(heroId, townId);
                    }
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not record a tavern commission request", ex);
            }
        }

        private void OnHourlyTick()
        {
            try
            {
                Sync(force: false);
                TellFound();
                ArtifactCommissions.Tick();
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
                    Sync(force: false);
                    return;
                }

                var artifacts = LoaServices.Artifacts;
                TellBroken(artifacts.DailyTick(), artifacts);
                artifacts.PayDailyPrestige();

                // Also picks up names and rolls after loa.reload.
                artifacts.Refresh();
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
                if (!Running || mapEvent == null)
                {
                    return;
                }

                var artifacts = LoaServices.Artifacts;
                TellBroken(artifacts.BattleWear(), artifacts);
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        /// <summary>Tells the player about artifacts gained since the last hour: rewards, loot and scripts.</summary>
        internal static void TellFound()
        {
            var state = LoaServices.ArtifactState;
            if (state.NewlyFound.Count == 0)
            {
                return;
            }

            var artifacts = LoaServices.Artifacts;
            foreach (var artifact in state.NewlyFound.ToList())
            {
                if (state.Find(artifact.Id) != null)
                {
                    LoaLog.Info(SystemName, $"Gained {artifact.Id} ({artifact.TemplateId}, {artifact.Rarity})");
                    CampMenu.Message(ArtifactTexts.Found(artifact, artifacts));
                }
            }

            state.NewlyFound.Clear();
        }

        private static void TellBroken(IReadOnlyList<ArtifactInstance> broken, ArtifactService artifacts)
        {
            foreach (var artifact in broken)
            {
                LoaLog.Info(SystemName, $"{artifact.Id} broke");
                CampMenu.Message(ArtifactTexts.BrokeMessage(artifact, artifacts));
            }
        }

        /// <summary>Puts the bonuses in, or takes them out, when the switch has changed.</summary>
        private void Sync(bool force)
        {
            var running = Running;
            if (!force && _applied == running)
            {
                return;
            }

            _applied = running;
            var artifacts = LoaServices.Artifacts;
            if (running)
            {
                artifacts.Refresh();
            }
            else
            {
                artifacts.ClearModifiers();
            }
        }

        private void LogTickFailure(Exception ex)
        {
            if (!_loggedTickFailure)
            {
                _loggedTickFailure = true;
                LoaLog.Error(SystemName, "The artifact tick failed", ex);
            }
        }
    }
}
