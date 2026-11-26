using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace LOA.Systems.Rewards
{
    /// <summary>
    /// Reward picks (C11): saves the picks waiting for the player and shows the oldest as a choose-one popup on
    /// the map. The popup is vanilla's multi-selection inquiry, as AlleyHelper and PrisonBreakCampaignBehavior
    /// use it (MBInformationManager.ShowMultiSelectionInquiry, MultiSelectionInquiryData and InquiryElement in
    /// refs/1.5.7 TaleWorlds.Core). The key is in State/SaveIds.md. Nothing here throws into the game.
    /// </summary>
    internal sealed class RewardsBehavior : CampaignBehaviorBase
    {
        private const string PicksKey = "loa_reward_picks";

        private List<string>? _saved = new List<string>();
        private string? _showing;

        /// <summary>The switch is on, so picks are offered and shown.</summary>
        public static bool Running => LoaServices.Settings.RewardPicksEnabled;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    _saved = LoaServices.RewardState.Save();
                }

                // A save from before C11 has no key, so no picks are waiting.
                dataStore.SyncData(PicksKey, ref _saved);
            }
            catch (Exception ex)
            {
                LoaLog.Error(RewardService.SystemName, "Failed to save or load reward picks", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                LoaServices.RewardState.Load(_saved);
                LoaLog.Info(RewardService.SystemName, $"Loaded {LoaServices.RewardState.Pending.Count} waiting reward pick(s); switch {Running}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(RewardService.SystemName, "Failed to load reward picks", ex);
            }
        }

        private void OnHourlyTick()
        {
            try
            {
                ShowNext();
            }
            catch (Exception ex)
            {
                LoaLog.Error(RewardService.SystemName, "Failed to show a reward pick", ex);
            }
        }

        /// <summary>Shows the oldest waiting pick, unless one is open, the switch is off or the player is busy.</summary>
        /// <param name="force">Show it even if a popup was already opened for it (the console, when a popup was lost).</param>
        internal void ShowNext(bool force = false)
        {
            if (!Running || Campaign.Current == null || Mission.Current != null || Campaign.Current.ConversationManager?.IsConversationInProgress == true)
            {
                return;
            }

            var state = LoaServices.RewardState;
            if (!force && _showing != null && state.Find(_showing) != null)
            {
                return;
            }

            var pick = state.Pending.FirstOrDefault();
            _showing = pick?.Id;
            if (pick == null)
            {
                return;
            }

            var elements = pick.Options
                .Select((option, index) => new InquiryElement(index, RewardTexts.Title(option).ToString(), null, true, RewardTexts.Hint(option, pick).ToString()))
                .ToList();
            var data = new MultiSelectionInquiryData(
                RewardTexts.PickTitle().ToString(),
                RewardTexts.PickDescription(pick).ToString(),
                elements,
                isExitShown: false,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: RewardTexts.TakeButton().ToString(),
                negativeText: string.Empty,
                affirmativeAction: chosen => OnChosen(pick.Id, chosen),
                negativeAction: null);
            MBInformationManager.ShowMultiSelectionInquiry(data, pauseGameActiveState: true);
        }

        private void OnChosen(string pickId, List<InquiryElement> chosen)
        {
            try
            {
                _showing = null;
                var index = chosen?.FirstOrDefault()?.Identifier is int i ? i : 0;
                var grant = LoaServices.Rewards.Choose(pickId, index);
                if (grant == null)
                {
                    return;
                }

                InformationManager.DisplayMessage(new InformationMessage(
                    (grant.Given ? RewardTexts.Taken(grant.Option) : RewardTexts.NotGiven(grant.Option)).ToString(),
                    grant.Given ? Colors.Green : Colors.Red));
            }
            catch (Exception ex)
            {
                LoaLog.Error(RewardService.SystemName, $"Failed to give the reward chosen for {pickId}", ex);
            }
        }
    }
}
