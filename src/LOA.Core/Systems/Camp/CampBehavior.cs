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
        private const string AttachmentsKey = "loa_camp_attachments";
        private const string BuildAttachmentKey = "loa_camp_build_attachment";
        private const string OfficersKey = "loa_camp_officers";
        private const string GivenNameKey = "loa_camp_name_given";
        private const string LayoutKey = "loa_camp_layout";

        /// <summary>1 since the notes batch after C25: the central building starts at level 1. Missing (0) in older saves.</summary>
        private const int CurrentLayout = 1;

        private List<string> _savedUpgrades = new List<string>();
        private string _savedBuild = string.Empty;
        private int _savedBuildTier;
        private int _savedBuildDays;
        private int _savedBuildPaid;
        private string _savedPurpose = string.Empty;
        private double _savedPurposeDay = -1;
        private List<string> _savedAttachments = new List<string>();
        private string _savedBuildAttachment = string.Empty;
        private List<string> _savedOfficers = new List<string>();
        private string _savedGivenName = string.Empty;

        /// <summary>Not saved: the culture name is tried on the first hourly tick of each session.</summary>
        private bool _cultureNameTried;
        private int _savedLayout;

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
                    _savedAttachments = state.SaveAttachments();
                    _savedBuildAttachment = state.Build?.AttachmentId ?? string.Empty;
                    _savedOfficers = state.SaveOfficers();
                    _savedGivenName = state.GivenName ?? string.Empty;
                    _savedLayout = CurrentLayout;
                }

                // A save from before C05 has none of these keys, so the camp starts empty with no purpose.
                dataStore.SyncData(UpgradesKey, ref _savedUpgrades);
                dataStore.SyncData(BuildKey, ref _savedBuild);
                dataStore.SyncData(BuildTierKey, ref _savedBuildTier);
                dataStore.SyncData(BuildDaysKey, ref _savedBuildDays);
                dataStore.SyncData(BuildPaidKey, ref _savedBuildPaid);
                dataStore.SyncData(PurposeKey, ref _savedPurpose);
                dataStore.SyncData(PurposeDayKey, ref _savedPurposeDay);

                // U01. A save from before U01 has none of these: no attachments, no attachment build, no officers.
                dataStore.SyncData(AttachmentsKey, ref _savedAttachments);
                dataStore.SyncData(BuildAttachmentKey, ref _savedBuildAttachment);
                dataStore.SyncData(OfficersKey, ref _savedOfficers);

                // Testing fixes: the themed name LOA last gave. An older save has none, so a custom name there counts
                // as the player's own and is kept.
                dataStore.SyncData(GivenNameKey, ref _savedGivenName);

                // The notes batch after C25: the camp layout. An older save has none (0), so its command tent levels move
                // up one when it loads (CampService.SetUpCentral).
                dataStore.SyncData(LayoutKey, ref _savedLayout);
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
                    _savedPurpose, _savedPurposeDay, _savedAttachments, _savedBuildAttachment, _savedOfficers, _savedGivenName);
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged camp entries in the save");
                }

                if (LoaServices.Camp.SetUpCentral(oldLayout: _savedLayout < CurrentLayout))
                {
                    LoaLog.Info(SystemName, $"Set up the central building for camp layout {CurrentLayout} (saved layout {_savedLayout})");
                }

                _savedLayout = CurrentLayout;
                var state = LoaServices.CampState;
                LoaLog.Info(SystemName, $"Loaded the camp: {state.Tiers.Count} upgrade(s) and {state.Attachments.Count} attachment(s) built, building "
                    + $"{state.Build?.AttachmentId ?? state.Build?.UpgradeId ?? "nothing"}, purpose {state.PurposeId ?? "none"}, {state.Officers.Count} officer(s)");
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
                DropMissingOfficers();
                if (!_cultureNameTried)
                {
                    // Once a session: a company with no name yet takes one from its leader's culture.
                    _cultureNameTried = true;
                    CampUpgradeMenu.GiveCultureName();
                }
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        /// <summary>An officer who has left the party, been captured or died leaves their post, with a message.</summary>
        private static void DropMissingOfficers()
        {
            if (!CampUpgradeMenu.Applies() || LoaServices.CampState.Officers.Count == 0)
            {
                return;
            }

            var camp = LoaServices.Camp;
            foreach (var gone in camp.DropMissingOfficers())
            {
                var post = camp.FindOfficer(gone.Key);
                LoaLog.Info(SystemName, $"{gone.Value} left the post {gone.Key}: no longer in the party");
                CampMenu.Message(new TextObject("{=loa_camp_officer_left}{HERO} can no longer serve as {POST}, and the post is empty.")
                    .SetTextVariable("HERO", camp.Heroes?.NameOf(gone.Value) ?? gone.Value)
                    .SetTextVariable("POST", post == null ? gone.Key : CampTexts.NameOf(post)));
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
                    var what = build.AttachmentId ?? $"{build.UpgradeId} tier {build.Tier}";
                    if (result.Finished)
                    {
                        if (build.Tier >= 2 && build.AttachmentId == null)
                        {
                            LOA.Systems.Traits.TraitsBehavior.Record("camp_construction", what);
                        }

                        LoaLog.Info(SystemName, $"Finished building {what}");
                        CampMenu.Message(CampUpgradeMenu.Finished(camp, build));
                    }
                    else
                    {
                        LoaLog.Warn(SystemName, $"{what} is no longer in the content; refunded {result.Gold} gold");
                        CampMenu.Message(new TextObject("{=loa_camp_build_gone}{UPGRADE} can no longer be built. {GOLD} denars are returned to you.")
                            .SetTextVariable("UPGRADE", build.AttachmentId ?? build.UpgradeId)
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
