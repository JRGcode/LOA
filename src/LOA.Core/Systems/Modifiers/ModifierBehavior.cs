using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.State;
using TaleWorlds.CampaignSystem;

namespace LOA.Systems.Modifiers
{
    /// <summary>
    /// Saves the bonus stack and drops expired modifiers once a day. Follows the vanilla pattern in
    /// refs/1.5.7 CampaignBehaviors/AllianceCampaignBehavior.cs: a saved class from the definer, a List
    /// container and SyncData. Saves without the key (F03 and older) leave the list null, so the stack
    /// starts empty. Records that can't be used are logged and skipped. Key recorded in State/SaveIds.md.
    /// </summary>
    internal sealed class ModifierBehavior : CampaignBehaviorBase
    {
        private const string ModifiersKey = "loa_modifiers";
        private const string SystemName = "Modifiers";

        private List<SavedModifier>? _saved;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    _saved = LoaServices.Modifiers.GetActive().Select(SavedModifier.From).ToList();
                }

                dataStore.SyncData(ModifiersKey, ref _saved);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load modifiers", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var restored = SavedModifier.RestoreAll(_saved, out var skipped);
                LoaServices.Modifiers.Restore(restored);
                foreach (var reason in skipped)
                {
                    LoaLog.Warn(SystemName, $"Skipped a saved modifier: {reason}");
                }

                LoaLog.Info(SystemName, $"Loaded {restored.Count} saved modifier(s)");
                _saved = null;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to restore saved modifiers", ex);
            }
        }

        private void OnDailyTick()
        {
            try
            {
                LoaServices.Modifiers.RemoveExpired();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to drop expired modifiers", ex);
            }
        }
    }
}
