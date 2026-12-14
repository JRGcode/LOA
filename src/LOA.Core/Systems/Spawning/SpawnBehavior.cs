using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Services.Spawning;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Systems.Spawning
{
    /// <summary>
    /// The PartySpawner in game (C06): saves which parties it put on the map and who owns them, drives their
    /// behaviour every hour, and takes them off when they run out of time, are beaten, arrive or are released.
    /// After a load it removes LOA parties no record owns, so nothing is left orphaned. Switching the spawner
    /// off removes every spawned party within the hour. Follows refs/1.5.7 Issues/CaravanAmbushIssueBehavior.cs
    /// for the events it listens to (MobilePartyDestroyed, SettlementEntered, HourlyTick). The key is in
    /// State/SaveIds.md. Nothing here throws into the game.
    /// </summary>
    internal sealed class SpawnBehavior : CampaignBehaviorBase
    {
        private const string SystemName = PartySpawner.SystemName;
        private const string RecordsKey = "loa_spawn_records";

        private List<string> _savedRecords = new List<string>();
        private bool _loggedTickFailure;
        private bool _wasEnabled = true;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(this, OnMobilePartyDestroyed);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    _savedRecords = LoaServices.SpawnRegistry.Save();
                }

                // A save from before C06 has no key, so the spawner starts with no parties.
                dataStore.SyncData(RecordsKey, ref _savedRecords);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load the spawned parties", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var registry = LoaServices.SpawnRegistry;
                registry.Ended -= OnEnded;
                registry.Ended += OnEnded;
                registry.Added -= OnSpawned;
                registry.Added += OnSpawned;
                var skipped = registry.Load(_savedRecords);
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged spawn records in the save");
                }

                var spawner = LoaServices.Spawner;
                var (missing, orphans) = spawner.Reconcile();
                LoaLog.Info(SystemName, $"Loaded {registry.Count} spawned part(ies); {missing} record(s) had lost their party, {orphans} orphan(s) removed");

                _wasEnabled = LoaServices.Settings.SpawnerEnabled;
                if (!_wasEnabled && registry.Count > 0)
                {
                    LoaLog.Info(SystemName, $"The spawner is switched off: removed {spawner.ReleaseEverything()} spawned part(ies)");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start the spawner", ex);
            }
        }

        private void OnHourlyTick()
        {
            try
            {
                var spawner = LoaServices.Spawner;
                var enabled = LoaServices.Settings.SpawnerEnabled;
                if (!enabled)
                {
                    if (spawner.Registry.Count > 0)
                    {
                        LoaLog.Info(SystemName, $"The spawner is switched off: removing {spawner.ReleaseEverything()} spawned part(ies)");
                    }

                    // Releasing parties in a battle leave once it ends.
                    spawner.Tick();
                }
                else
                {
                    if (!_wasEnabled)
                    {
                        LoaLog.Info(SystemName, "The spawner is switched on");
                    }

                    spawner.Tick();
                }

                _wasEnabled = enabled;
            }
            catch (Exception ex)
            {
                if (!_loggedTickFailure)
                {
                    _loggedTickFailure = true;
                    LoaLog.Error(SystemName, "The spawner tick failed", ex);
                }
            }
        }

        private void OnMobilePartyDestroyed(MobileParty party, PartyBase destroyer)
        {
            try
            {
                // Faction parties (caravans, patrols) carry a game id, not the LOA prefix, so the registry decides.
                if (party?.StringId != null && LoaServices.SpawnRegistry.Find(party.StringId) != null)
                {
                    LoaLog.Info(SystemName, $"{party.StringId} was destroyed by {destroyer?.Name?.ToString() ?? "nobody"}");
                    if (destroyer != null && destroyer == PartyBase.MainParty)
                    {
                        DropArtifact(party.StringId);
                    }

                    var creditPlayer = destroyer == PartyBase.MainParty && LOA.Systems.Contracts.ContractsBehavior.Running
                        && LoaServices.Contracts.TracksPlayerKill(party.StringId);
                    LoaServices.Spawner.OnPartyDestroyed(party.StringId, creditPlayer);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to handle a destroyed party", ex);
            }
        }

        /// <summary>C12: a spawn whose template names an artifact may drop it when the player destroys it.</summary>
        private static void DropArtifact(string partyId)
        {
            var record = LoaServices.SpawnRegistry.Find(partyId);
            var template = record == null ? null : LoaServices.Content?.Spawns.Find(record.TemplateId);
            if (template?.Artifact == null || !LoaServices.Settings.ArtifactsEnabled)
            {
                return;
            }

            if (template.ArtifactChance < 1f && LoaServices.Random.NextFloat() >= template.ArtifactChance)
            {
                LoaLog.Info(SystemName, $"{partyId} dropped no artifact (chance {template.ArtifactChance})");
                return;
            }

            var source = template.Name != null ? new TaleWorlds.Localization.TextObject(template.Name).ToString() : template.Id;
            var result = LoaServices.Artifacts.Grant(template.Artifact, source);
            LoaLog.Info(SystemName, result.Ok ? $"{partyId} dropped {result.Artifact!.Id} ({template.Artifact})" : $"{partyId} could not drop {template.Artifact}: {result.Failure}");
            LOA.Systems.Artifacts.ArtifactsBehavior.TellFound();
        }

        private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            try
            {
                if (party?.StringId != null && settlement != null && LoaServices.SpawnRegistry.Find(party.StringId) != null)
                {
                    LoaServices.Spawner.OnSettlementEntered(party.StringId, settlement.StringId);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to handle a party entering a settlement", ex);
            }
        }

        private static void OnSpawned(SpawnRecord record) =>
            LoaLog.Info(SystemName, $"{record.PartyId} ({record.TemplateId}, owner {record.OwnerId}) spawned at {record.Anchor}"
                + (record.TargetSettlementId == null ? string.Empty : $", travelling to {record.TargetSettlementId}"));

        private static void OnEnded(SpawnRecord record, SpawnEndReason reason) =>
            LoaLog.Info(SystemName, $"{record.PartyId} ({record.TemplateId}, owner {record.OwnerId}) left the map: {reason}");
    }
}
