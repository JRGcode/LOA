using System;
using System.Collections.Generic;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.UI.Activities;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;
using TaleWorlds.Library;

namespace LOA.Systems.Activities
{
    /// <summary>
    /// Activities in game: saves the run under way and the cooldowns, holds the site the party rides into, and runs the
    /// hourly tick that lapses runs. The activity window (ActivityScreenView) puts the events up while the party is at
    /// the site. Checked in refs/1.5.7: CampaignEvents.cs (OnSessionLaunchedEvent, HourlyTickEvent, OnBeforeSaveEvent,
    /// OnSaveOverEvent; SaveHandler raises OnBeforeSave just before writing and OnSaveOver once written),
    /// IDataStore.SyncData, MobileParty (DefaultBehavior, TargetPosition, Ai) and MobilePartyAi.AiBehaviorInteractable.
    /// An activity with arrive="settlement" has no site: the town and castle menus offer to begin it, and leaving by the
    /// gate follows PlayerTownVisitCampaignBehavior.game_menu_settlement_leave_on_consequence (GatePosition,
    /// PlayerEncounter.LeaveSettlement and Finish, SetMoveModeHold). CampaignGameStarter.AddGameMenuOption takes an index.
    /// Saves its state as lines under one key (State/SaveIds.md). Nothing here throws into the game.
    /// </summary>
    internal sealed class ActivitiesBehavior : CampaignBehaviorBase
    {
        private const string SystemName = ActivityService.SystemName;
        private const string SaveKey = "loa_activities";

        private static WeakReference<ActivitiesBehavior>? _current;

        private List<string> _savedLines = new List<string>();
        private bool _loaded;
        private ActivitySitePoint? _sitePoint;
        private bool _detachedForSave;

        public ActivitiesBehavior()
        {
            _current = new WeakReference<ActivitiesBehavior>(this);
        }

        public static ActivitiesBehavior? Current => _current != null && _current.TryGetTarget(out var b) && Campaign.Current != null ? b : null;

        /// <summary>The site of the run under way as a point on the map, or null with no run or the activity switched off.</summary>
        public ActivitySitePoint? SitePoint
        {
            get
            {
                var run = _loaded && LoaServices.IsReady ? LoaServices.ActivityState.Run : null;
                var service = run == null ? null : LoaServices.ActivitiesOrNull;
                // An outing that begins in a settlement is held there: no site to ride into or show.
                if (run == null || service == null || !service.IsOn(run.ActivityId) || service.RunTemplate?.Arrive == ActivityArrival.Settlement)
                {
                    _sitePoint = null;
                    return null;
                }

                if (_sitePoint == null || !_sitePoint.Matches(run))
                {
                    _sitePoint = new ActivitySitePoint(run.ActivityId, run.Site);
                }

                return _sitePoint;
            }
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(this, OnBeforeSave);
            CampaignEvents.OnSaveOverEvent.AddNonSerializedListener(this, OnSaveOver);
        }

        /// <summary>The party rode into the site: the outing begins, or carries on, in the activity window.</summary>
        public void OnSiteReached()
        {
            var service = LoaServices.ActivitiesOrNull;
            var run = service?.Run;
            if (service == null || run == null)
            {
                return;
            }

            if (run.Stage == ActivityStage.Travelling && !service.ArriveAtSite())
            {
                return;
            }

            ActivityScreenView.RequestOpen();
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving && _loaded)
                {
                    // Saved with the switch off too, so turning it back on picks up where it was.
                    _savedLines = LoaServices.ActivityState.Save();
                }

                // A save from before activities has no key: no run and no cooldowns.
                dataStore.SyncData(SaveKey, ref _savedLines);
                _savedLines ??= new List<string>();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load activities", ex);
            }
        }

        /// <summary>The message shown for activity news, coloured as vanilla's good and bad notices.</summary>
        public static void Notify(ScriptLine line)
        {
            try
            {
                var colour = line.IsGood ? Color.FromUint(0xFF8CDBB5) : Color.FromUint(0xFFE07A6A);
                InformationManager.DisplayMessage(new InformationMessage(ScriptLineText.Render(line, null), colour));
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not show {line.Template}: {ex.Message}");
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var skipped = LoaServices.ActivityState.Load(_savedLines);
                _loaded = true;
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged activity line(s) in the save");
                }

                var run = LoaServices.ActivityState.Run;
                LoaLog.Info(SystemName, $"Activities {(LoaServices.Settings.ActivitiesEnabled ? "on" : "off")}"
                    + (run == null ? ", no outing under way" : $", {run.ActivityId} under way ({run.Stage})"));
                ReattachSite();
                AddEntryOptions(starter);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start activities", ex);
            }
        }

        /// <summary>
        /// "Go to the University": first in the town and castle menus while an outing that begins there (arrive="settlement")
        /// is on its way. It leaves by the gate, as Leave does, and the outing begins in the activity window.
        /// </summary>
        private static void AddEntryOptions(CampaignGameStarter starter)
        {
            foreach (var menu in new[] { "town", "castle" })
            {
                starter.AddGameMenuOption(menu, "loa_activity_enter_" + menu, "{=loa_activity_enter}{LOA_ACTIVITY_ENTER}",
                    args =>
                    {
                        try
                        {
                            var settlement = Settlement.CurrentSettlement;
                            var service = LoaServices.ActivitiesOrNull;
                            if (settlement == null || service == null || !service.AwaitsEntryTo(settlement.StringId))
                            {
                                return false;
                            }

                            var title = new TextObject(service.RunTemplate!.Title);
                            MBTextManager.SetTextVariable("LOA_ACTIVITY_ENTER",
                                new TextObject("{=loa_activity_enter_text}Go to {ACTIVITY}").SetTextVariable("ACTIVITY", title));
                            args.optionLeaveType = GameMenuOption.LeaveType.Mission;
                            return true;
                        }
                        catch (Exception ex)
                        {
                            LoaLog.Warn(SystemName, $"Could not offer the activity in the {menu} menu: {ex.Message}");
                            return false;
                        }
                    },
                    args => EnterFromMenu(),
                    index: 0);
            }
        }

        private static void EnterFromMenu()
        {
            try
            {
                var party = MobileParty.MainParty;
                var settlement = Settlement.CurrentSettlement;
                var service = LoaServices.ActivitiesOrNull;
                if (party == null || settlement == null || service == null || !service.AwaitsEntryTo(settlement.StringId))
                {
                    return;
                }

                // As the menu's Leave: out by the gate, the encounter closed, the party held.
                party.Position = party.IsCurrentlyAtSea ? settlement.PortPosition : settlement.GatePosition;
                PlayerEncounter.LeaveSettlement();
                PlayerEncounter.Finish();
                party.SetMoveModeHold();
                if (service.ArriveAtSettlement(settlement.StringId))
                {
                    ActivityScreenView.RequestOpen();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to begin the activity from the settlement menu", ex);
            }
        }

        /// <summary>Takes the site off the party before a save, so the save holds no LOA type in the party's AI.</summary>
        private void OnBeforeSave()
        {
            try
            {
                var party = MobileParty.MainParty;
                if (party?.Ai != null && party.Ai.AiBehaviorInteractable is ActivitySitePoint)
                {
                    // The party keeps its course: only the point it interacts with at the end is taken off.
                    party.Ai.AiBehaviorInteractable = null;
                    _detachedForSave = true;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not take the site off the party before saving", ex);
            }
        }

        private void OnSaveOver(bool isSuccessful, string saveName)
        {
            if (_detachedForSave)
            {
                _detachedForSave = false;
                ReattachSite();
            }
        }

        /// <summary>
        /// Gives the site back to a party still riding for it: after a save, and on load (the save keeps the course but
        /// not the site). Riding elsewhere, the player clicks the site on the map to head there again.
        /// </summary>
        private void ReattachSite()
        {
            try
            {
                var party = MobileParty.MainParty;
                var point = SitePoint;
                if (point == null || party?.Ai == null || !party.IsActive || party.Ai.AiBehaviorInteractable != null
                    || party.DefaultBehavior != AiBehavior.GoToPoint || LoaServices.ActivityState.Run?.Stage != ActivityStage.Travelling)
                {
                    return;
                }

                var target = party.TargetPosition.ToVec2();
                if (point.IsAt(new LOA.Services.Spawning.MapPoint(target.x, target.y)))
                {
                    party.Ai.AiBehaviorInteractable = point;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not give the site back to the party: {ex.Message}");
            }
        }

        private void OnHourlyTick()
        {
            if (!_loaded)
            {
                return;
            }

            try
            {
                LoaServices.ActivitiesOrNull?.Tick();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to run the hourly activity tick", ex);
            }
        }
    }
}
