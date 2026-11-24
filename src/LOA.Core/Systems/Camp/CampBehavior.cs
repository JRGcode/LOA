using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Systems.Bands;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace LOA.Systems.Camp
{
    /// <summary>
    /// The Camp system in game (C05): saves the camp's upgrades, the build under way and the purpose; counts
    /// a day of building every day, wherever the party is; and keeps the camp's bonuses in the modifier
    /// service while the Camp switch is on and the player is an adventurer. The menu lines and options are in
    /// CampUpgradeMenu. Follows refs/1.5.7 CampaignBehaviorBase use as in the other LOA systems (daily tick,
    /// SyncData with base types). Keys are in State/SaveIds.md. Nothing here throws into the game.
    /// </summary>
    internal sealed class CampBehavior : CampaignBehaviorBase
    {
        private const string SystemName = "Camp";
        private const string UpgradesKey = "loa_camp_upgrades";
        private const string BuildKey = "loa_camp_build";
        private const string BuildTierKey = "loa_camp_build_tier";
        private const string BuildDaysKey = "loa_camp_build_days_left";
        private const string BuildPaidKey = "loa_camp_build_paid";
        private const string PurposeKey = "loa_camp_purpose";
        private const string PurposeDayKey = "loa_camp_purpose_day";

        private List<string> _savedUpgrades = new List<string>();
        private string _savedBuild = string.Empty;
        private int _savedBuildTier;
        private int _savedBuildDays;
        private int _savedBuildPaid;
        private string _savedPurpose = string.Empty;
        private double _savedPurposeDay = -1;

        private bool? _applied;
        private bool _loggedTickFailure;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Always saved, even with the switch off, so switching the camp back on finds what was built.
                    var state = LoaServices.CampState;
                    _savedUpgrades = state.SaveTiers();
                    _savedBuild = state.Build?.UpgradeId ?? string.Empty;
                    _savedBuildTier = state.Build?.Tier ?? 0;
                    _savedBuildDays = state.Build?.DaysLeft ?? 0;
                    _savedBuildPaid = state.Build?.GoldPaid ?? 0;
                    _savedPurpose = state.PurposeId ?? string.Empty;
                    _savedPurposeDay = state.PurposeDay ?? -1;
                }

                // A save from before C05 has none of these keys, so the camp starts empty with no purpose.
                dataStore.SyncData(UpgradesKey, ref _savedUpgrades);
                dataStore.SyncData(BuildKey, ref _savedBuild);
                dataStore.SyncData(BuildTierKey, ref _savedBuildTier);
                dataStore.SyncData(BuildDaysKey, ref _savedBuildDays);
                dataStore.SyncData(BuildPaidKey, ref _savedBuildPaid);
                dataStore.SyncData(PurposeKey, ref _savedPurpose);
                dataStore.SyncData(PurposeDayKey, ref _savedPurposeDay);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load the camp", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                LoaServices.UseDaysInYear(CampaignTime.DaysInYear);
                var skipped = LoaServices.CampState.Load(_savedUpgrades, _savedBuild, _savedBuildTier, _savedBuildDays, _savedBuildPaid,
                    _savedPurpose, _savedPurposeDay);
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged camp entries in the save");
                }

                var state = LoaServices.CampState;
                LoaLog.Info(SystemName, $"Loaded the camp: {state.Tiers.Count} upgrade(s) built, building {state.Build?.UpgradeId ?? "nothing"}, purpose {state.PurposeId ?? "none"}");
                Sync(force: true);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start the camp", ex);
            }
        }

        /// <summary>Switching the camp on or off in Mod Options takes effect within the hour.</summary>
        private void OnHourlyTick()
        {
            try
            {
                Sync(force: false);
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
                if (!CampUpgradeMenu.Applies())
                {
                    Sync(force: false);
                    return;
                }

                var camp = LoaServices.Camp;
                var build = camp.State.Build;
                var result = camp.AdvanceDay();
                if (result != null && build != null)
                {
                    if (result.Finished)
                    {
                        LoaLog.Info(SystemName, $"Finished building {build.UpgradeId} tier {build.Tier}");
                        CampMenu.Message(CampUpgradeMenu.Finished(camp, build.UpgradeId, build.Tier));
                    }
                    else
                    {
                        LoaLog.Warn(SystemName, $"{build.UpgradeId} tier {build.Tier} is no longer in the content; refunded {result.Gold} gold");
                        CampMenu.Message(new TextObject("{=loa_camp_build_gone}{UPGRADE} can no longer be built. {GOLD} denars are returned to you.")
                            .SetTextVariable("UPGRADE", build.UpgradeId)
                            .SetTextVariable("GOLD", result.Gold));
                    }
                }

                // Also picks up names and tiers after loa.reload.
                camp.ApplyModifiers();
                _applied = true;
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        /// <summary>Puts the camp's bonuses in, or takes them out, when whether the camp applies has changed.</summary>
        private void Sync(bool force)
        {
            var applies = CampUpgradeMenu.Applies();
            if (!force && _applied == applies)
            {
                return;
            }

            _applied = applies;
            var camp = LoaServices.Camp;
            if (applies)
            {
                camp.ApplyModifiers();
            }
            else
            {
                camp.ClearModifiers();
            }
        }

        private void LogTickFailure(Exception ex)
        {
            if (!_loggedTickFailure)
            {
                _loggedTickFailure = true;
                LoaLog.Error(SystemName, "The camp tick failed", ex);
            }
        }
    }
}
