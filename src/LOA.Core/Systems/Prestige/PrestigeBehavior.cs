using System;
using LOA.Services;
using TaleWorlds.CampaignSystem;

namespace LOA.Systems.Prestige
{
    /// <summary>
    /// Saves the player's Prestige (C07). Prestige is earned from contracts for now and has no switch of its
    /// own: with Contracts off nothing pays it, and what is held stays. The key is in State/SaveIds.md.
    /// Nothing here throws into the game.
    /// </summary>
    internal sealed class PrestigeBehavior : CampaignBehaviorBase
    {
        private const string SystemName = "Prestige";
        private const string PrestigeKey = "loa_prestige";

        private float _savedPrestige;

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
                    _savedPrestige = LoaServices.Prestige.Amount;
                }

                // A save from before C07 has no key, so Prestige starts at 0.
                dataStore.SyncData(PrestigeKey, ref _savedPrestige);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load Prestige", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                LoaServices.Prestige.Load(_savedPrestige);
                LoaLog.Info(SystemName, $"Loaded {LoaServices.Prestige.Whole} Prestige");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to load Prestige", ex);
            }
        }
    }
}
