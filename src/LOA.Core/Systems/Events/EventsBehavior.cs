using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Integration;
using LOA.Systems.NpcAdventurers;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.Services.Content;
using LOA.Systems.Contracts;
using LOA.UI.Camp;
using LOA.UI.Events;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace LOA.Systems.Events
{
    /// <summary>
    /// Events in game (C15). Rolls random events on the triggers the design names, holds the one waiting to be shown,
    /// shows it in the event window once the map is free, and saves the event and flag state. Checked in refs/1.5.7:
    /// CampaignEvents.cs (DailyTickEvent, HourlyTickEvent, SettlementEntered as IMbEvent&lt;MobileParty, Settlement, Hero&gt;,
    /// OnPlayerBattleEndEvent fired from PlayerEncounter.DoApplyMapEventResults before the results are committed, so
    /// MapEvent.HasWinner, WinningSide and PlayerSide still hold). Campaign.Tick only runs the campaign tick while time
    /// moves (Campaign.cs: "_dt > 0f || CurrentTickCount &lt; 3"), so the window is shown from SubModule.OnApplicationTick
    /// instead, which runs paused too. The keys are in State/SaveIds.md. Nothing here throws into the game.
    /// </summary>
    internal sealed class EventsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = EventService.SystemName;
        private const string EventsKey = "loa_events";
        private const string FlagsKey = "loa_flags";

        /// <summary>Seconds the map must be free before an event shows, so it doesn't land on a closing screen.</summary>
        private const float DelaySeconds = 0.75f;

        /// <summary>Provisions at or under this many days count as low.</summary>
        private const int LowProvisionDays = 3;

        // The behaviour of the running campaign, for the frame tick and the console. Weak, so a left game can go.
        private static WeakReference<EventsBehavior>? _current;
        private static bool _tickFailed;
        private bool _sessionLaunched;

        private List<string>? _savedEvents = new List<string>();
        private List<string>? _savedFlags = new List<string>();
        private PendingEvent? _pending;
        private bool _showing;
        private float _freeSeconds;
        private bool _provisionsWereLow = true;
        private bool _loggedTickFailure;

        public EventsBehavior()
        {
            _current = new WeakReference<EventsBehavior>(this);
        }

        /// <summary>Random events roll while LOA runs and the switch is on. Chains and queued events don't need it.</summary>
        public static bool RandomOn => LoaServices.IsReady && LoaServices.Settings.EventsEnabled;

        /// <summary>The behaviour of the running campaign, or null.</summary>
        public static EventsBehavior? Current => _current != null && _current.TryGetTarget(out var b) && Campaign.Current != null ? b : null;

        /// <summary>The event waiting to show, if any.</summary>
        public PendingEvent? Pending => _pending;

        public bool IsShowing => _showing;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnNightHour);
            CampaignEvents.GameMenuOpened.AddNonSerializedListener(this, OnGameMenu);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
            CampaignEvents.OnPlayerBattleEndEvent.AddNonSerializedListener(this, OnPlayerBattleEnd);
            CampaignEvents.BeforeHeroKilledEvent.AddNonSerializedListener(this, OnBeforeHeroKilled);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Saved even with the switch off: chains and their queued events go on regardless.
                    _savedEvents = LoaServices.EventState.Save();
                    _savedFlags = LoaServices.Flags.Save();
                }

                // A save from before C15 has neither key: nothing queued, no flags.
                dataStore.SyncData(EventsKey, ref _savedEvents);
                dataStore.SyncData(FlagsKey, ref _savedFlags);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load events", ex);
            }
        }

        /// <summary>Called each frame from SubModule.OnApplicationTick, paused or not. Shows the waiting event when it can.</summary>
        public static void Tick(float dt)
        {
            if (_tickFailed)
            {
                return;
            }

            try
            {
                Current?.FrameTick(dt);
            }
            catch (Exception ex)
            {
                // Logged once, then it stays off for the session rather than failing every frame.
                _tickFailed = true;
                LoaLog.Error(SystemName, "The event window tick failed; events won't show until a campaign is next started or loaded", ex);
            }
        }

        /// <summary>
        /// Puts an event up to show next, replacing nothing: false if one is already waiting or showing.
        /// loa.fire_event uses it, and so can anything that prepares an event itself.
        /// </summary>
        public bool Offer(PendingEvent pending, out string reason)
        {
            if (_showing)
            {
                reason = "an event window is already open";
                return false;
            }

            if (_pending != null)
            {
                reason = $"{_pending.Template.Id} is already waiting to show";
                return false;
            }

            _pending = pending;
            _freeSeconds = 0f;
            reason = string.Empty;
            LoaLog.Info(SystemName, $"{pending.Template.Id} is waiting to show{(pending.Owner == null ? string.Empty : $" (for {pending.Owner})")}");
            return true;
        }

        /// <summary>Drops the waiting event without showing it. For loa.events_clear.</summary>
        public bool DropPending()
        {
            if (_pending == null || _showing)
            {
                return false;
            }

            _pending = null;
            return true;
        }

        /// <summary>The open map, or a settlement's menu, with nothing else over it and the player free.</summary>
        public static bool CanShow(out string reason)
        {
            reason = Blocker() ?? string.Empty;
            return reason.Length == 0;
        }

        private static string? Blocker()
        {
            if (Campaign.Current == null || !LoaServices.IsReady)
            {
                return "no campaign";
            }

            var hero = Hero.MainHero;
            var party = MobileParty.MainParty;
            if (hero == null || !hero.IsAlive || hero.IsPrisoner || party == null)
            {
                return "the player is not free";
            }

            if (party.MapEvent != null || party.SiegeEvent != null || Mission.Current != null)
            {
                return "a battle or siege is on";
            }

            if (Campaign.Current.ConversationManager?.IsConversationInProgress == true)
            {
                return "a conversation is on";
            }

            var map = MapScreen.Instance;
            if (map == null || !map.IsActive || ScreenManager.TopScreen != map || map.SceneLayer == null)
            {
                return "the map is not showing";
            }

            if (CampScreenView.IsOpen || EventScreenView.IsOpen || LOA.UI.Activities.ActivityScreenView.IsOpen || InformationManager.IsAnyInquiryActive())
            {
                return "another window is open";
            }

            // In a menu only inside a settlement (its town or village menu), never an encounter or a wait over open ground.
            if (map.IsInMenu)
            {
                // The hideout's approach menu is an encounter, not a visit, and it has its own dilemma.
                if (LOA.Adapters.HideoutBribe.AtHideout)
                {
                    return null;
                }

                return party.CurrentSettlement != null && PlayerEncounterFree() ? null : "a menu is open";
            }

            return ScreenManager.FocusedLayer == map.SceneLayer ? null : "the map does not have focus";
        }

        private static bool PlayerEncounterFree()
        {
            var encounter = TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.Current;
            return encounter == null || encounter.EncounterState == TaleWorlds.CampaignSystem.Encounters.PlayerEncounterState.Begin
                || encounter.EncounterState == TaleWorlds.CampaignSystem.Encounters.PlayerEncounterState.End;
        }

        private void FrameTick(float dt)
        {
            // Nothing shows before OnSessionLaunched: while a new game is being set up the map, party and screens are
            // half made, which is what threw at 17:59:22 in the batch 2 log.
            if (!_sessionLaunched)
            {
                return;
            }

            if (_showing)
            {
                return;
            }

            if (!CanShow(out _))
            {
                _freeSeconds = 0f;
                return;
            }

            if (LOA.Adapters.HideoutBribe.TryLeave() || LOA.Adapters.StealthEscape.TryLaunch() || LOA.Adapters.DuelChallenge.TryLaunch()
                || LOA.Adapters.TownAmbush.TryLaunch())
            {
                return;
            }

            if (_pending == null)
            {
                // Queued events (follow-ups and chain steps) are due on the campaign clock.
                var next = LoaServices.Events.NextDue(CurrentSettlementId());
                if (next == null)
                {
                    return;
                }

                _pending = next;
                var owner = next.Owner;
                if (EventTriggers.IsDeathMemory(next.Template.Trigger))
                {
                    next.StillAvailable = () => RandomOn;
                }

                const string contractPrefix = LOA.Systems.Contracts.ContractService.SpawnOwnerPrefix;
                if (owner?.StartsWith(contractPrefix, StringComparison.Ordinal) == true)
                {
                    var contractId = owner.Substring(contractPrefix.Length);
                    var contract = LoaServices.ContractState.Find(contractId);
                    var task = contract != null
                        && LoaServices.Content?.Contracts.Find(contract.TemplateId)?.Type == Services.Content.ContractType.Task;
                    next.KeepQueuedUntilResolved = task;
                    next.StillAvailable = () => ContractsBehavior.Running
                        && LoaServices.ContractState.Find(contractId) is ActiveContract current
                        && LoaServices.Contracts.CanShowScene(current, next.Template.Id, CurrentSettlementId())
                        && (!task || (LoaServices.Settings.EventsEnabled && CurrentSettlementId() == contract!.TargetId
                            && LoaServices.Clock.Now < contract.DueDay));
                }
            }

            _freeSeconds += dt;
            if (_freeSeconds < DelaySeconds)
            {
                return;
            }

            if (_pending.StillAvailable?.Invoke() == false || !LoaServices.Events.BeginDisplay(_pending, CurrentSettlementId()))
            {
                // Said once per event and owner, so a queued dilemma that keeps being held back shows in the log.
                if (_heldBackLogged.Add(_pending.Template.Id + "|" + _pending.Owner))
                {
                    LoaLog.Info(SystemName, $"{_pending.Template.Id} ({_pending.Owner}) is held back in {CurrentSettlementId() ?? "the field"}: it can't show here yet");
                }

                DropPending();
                return;
            }

            Show(_pending);
        }

        private void Show(PendingEvent pending)
        {
            _pending = null;
            _freeSeconds = 0f;
            var service = LoaServices.Events;
            var options = service.Options(pending);
            _showing = true;
            var request = new EventWindowRequest(pending, options, id => service.Resolve(pending, id), () => _showing = false);
            if (EventScreenView.TryOpen(request))
            {
                return;
            }

            LoaLog.Warn(SystemName, $"The event window did not open for {pending.Template.Id}; showing it as a popup");
            _showing = false;
            ShowPopup(pending, options, service);
        }

        /// <summary>The plain popup, if the window can't build: the same options, then the outcome as a message box.</summary>
        private void ShowPopup(PendingEvent pending, IReadOnlyList<EventOptionView> options, EventService service)
        {
            var elements = new List<InquiryElement>();
            foreach (var view in options)
            {
                var label = EventScreenVM.RenderFor(pending, view.Option.Text);
                if (view.Odds != null)
                {
                    label += $" ({view.Odds.Chance}%)";
                }

                var hint = EventOptionVM.Tooltip(view, pending.Context, t => EventScreenVM.RenderFor(pending, t));
                elements.Add(new InquiryElement(view.Option.Id, label, null, view.Enabled, hint));
            }

            _showing = true;
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                EventScreenVM.RenderFor(pending, pending.Template.Title),
                EventScreenVM.RenderFor(pending, pending.Template.Text),
                elements,
                isExitShown: false,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_event_choose}Choose").ToString(),
                negativeText: string.Empty,
                affirmativeAction: selected => ChosenInPopup(pending, service, selected),
                negativeAction: _ => _showing = false), pauseGameActiveState: true);
        }

        private void ChosenInPopup(PendingEvent pending, EventService service, List<InquiryElement> selected)
        {
            try
            {
                _showing = false;
                if (!(selected.FirstOrDefault()?.Identifier is string optionId))
                {
                    return;
                }

                var outcome = service.Resolve(pending, optionId);
                if (outcome == null)
                {
                    return;
                }

                var text = EventScreenVM.RenderFor(pending, outcome.Text);
                var lines = ScriptLineText.RenderAll(outcome.Lines, pending.Context, coloured: false);
                if (text.Length == 0 && lines.Length == 0)
                {
                    return;
                }

                InformationManager.ShowInquiry(new InquiryData(
                    EventScreenVM.RenderFor(pending, pending.Template.Title),
                    lines.Length == 0 ? text : text + "\n\n" + lines,
                    true,
                    false,
                    new TextObject("{=loa_event_continue}Continue").ToString(),
                    string.Empty,
                    null,
                    null), pauseGameActiveState: true);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Choosing in the {pending.Template.Id} popup failed", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            _sessionLaunched = true;
            // A loaded game must not inherit an escape asked for, or a village borrowed, before the load.
            LOA.Adapters.StealthEscape.Reset();
            LOA.Adapters.HideoutBribe.Reset();
            try
            {
                _tickFailed = false;
                var skipped = LoaServices.EventState.Load(_savedEvents);
                var skippedFlags = LoaServices.Flags.Load(_savedFlags);
                if (LoaServices.PlayerIsOutlaw)
                {
                    CampaignRealm.RefreshFactionHostility();
                }
                if (skipped + skippedFlags > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged event line(s) and {skippedFlags} damaged flag line(s) in the save");
                }

                LoaServices.ContractState.Ended += OnContractEnded;
                _provisionsWereLow = ProvisionsLow();
                var service = LoaServices.Events;
                LoaLog.Info(SystemName, $"Loaded {service.All.Count()} event(s), {LoaServices.EventState.Queue.Count} queued; random events {LoaServices.Settings.EventsEnabled}, frequency {LoaServices.Settings.EventFrequency:0.0}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start events", ex);
            }
        }

        private void OnDailyTick()
        {
            try
            {
                if (!LoaServices.IsReady)
                {
                    return;
                }

                var pruned = LoaServices.Flags.Prune(LoaServices.Clock.Now);
                if (pruned > 0)
                {
                    LoaLog.Info(SystemName, $"{pruned} flag(s) ran out");
                }

                if (LoaServices.PlayerParty is ISeaPartyWorld { IsWarSailsActive: true, IsAtSea: true }
                    && Roll(EventTriggers.SeaTravel, null, () => RandomOn
                        && LoaServices.PlayerParty is ISeaPartyWorld { IsWarSailsActive: true, IsAtSea: true }))
                {
                    return;
                }

                if (Roll(EventTriggers.PetDaily, CurrentSettlementId()) || TryContractRival())
                {
                    return;
                }

                // Provisions running low fires once as they cross the line, not every day they stay low.
                var low = ProvisionsLow();
                var crossed = low && !_provisionsWereLow;
                _provisionsWereLow = low;
                if (crossed && Roll(EventTriggers.ProvisionsLow, CurrentSettlementId()))
                {
                    return;
                }

                if (Roll(EventTriggers.Daily, CurrentSettlementId()))
                {
                    return;
                }

                var townId = CampaignSettlements.WaitingTownId();
                if (townId != null)
                {
                    Roll(EventTriggers.TownWait, townId, () => RandomOn && CampaignSettlements.WaitingTownId() == townId);
                }
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        private int _lastNightDay = -1;

        private void OnNightHour()
        {
            try
            {
                var now = CampaignTime.Now;
                var town = MobileParty.MainParty?.CurrentSettlement;
                var onRoad = town == null && MobileParty.MainParty?.IsCurrentlyAtSea == false && MobileParty.MainParty.Army == null;
                if (!RandomOn || !now.IsNightTime || !(onRoad || (town?.IsTown == true && !town.IsUnderSiege)) || !CanShow(out _))
                {
                    return;
                }

                // Group the hours before and after midnight under the same night.
                var night = (int)Math.Floor(now.ToDays - 0.5);
                if (night == _lastNightDay)
                {
                    return;
                }

                _lastNightDay = night;
                if (town == null)
                {
                    Roll(EventTriggers.RoadNight, null, () => RandomOn && CampaignTime.Now.IsNightTime
                        && MobileParty.MainParty?.CurrentSettlement == null);
                    return;
                }

                Roll(EventTriggers.TownNight, town.StringId, () => RandomOn && CampaignTime.Now.IsNightTime
                    && MobileParty.MainParty?.CurrentSettlement == town && !town.IsUnderSiege);
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        private bool TryContractRival()
        {
            if (!RandomOn || _pending != null || _showing || CurrentSettlementId() != null
                || !LoaServices.Settings.ContractsEnabled || !GameClans.IsAdventurer(Clan.PlayerClan) || !CanShow(out _))
            {
                return false;
            }

            var events = LoaServices.Events;
            var template = events.Find(NpcAdventurerService.ContractRivalEventId);
            var companies = LoaServices.NpcAdventurersOrNull;
            if (companies?.Enabled != true || template == null || template.Weight <= 0
                || !events.IsOffCooldown(template, LoaServices.Clock.Now))
            {
                return false;
            }

            var rival = companies.NearbyContractRival();
            if (rival == null || LoaServices.Random.Next(100) >= template.Weight)
            {
                return false;
            }

            var heroes = new Dictionary<string, string> { ["rival"] = rival.HeroId };
            var pending = events.PrepareById(template.Id, null, null, heroes, null, force: false, out _);
            if (pending == null)
            {
                return false;
            }

            pending.StillAvailable = () => RandomOn && CurrentSettlementId() == null && companies.CanConfrontPlayer(rival);
            return Offer(pending, out _);
        }

        private string? _lastHideoutRoll;

        // One roll per hideout per day, however often its menu is reopened.
        private void OnGameMenu(MenuCallbackArgs args)
        {
            try
            {
                if (!LOA.Adapters.HideoutBribe.AtHideout || Settlement.CurrentSettlement is not { } hideout)
                {
                    return;
                }

                var key = hideout.StringId + "@" + (int)CampaignTime.Now.ToDays;
                if (key == _lastHideoutRoll)
                {
                    return;
                }

                _lastHideoutRoll = key;
                var here = hideout.Position.ToVec2();
                var town = Settlement.All.Where(s => s.IsTown).OrderBy(s => s.Position.ToVec2().DistanceSquared(here)).FirstOrDefault();
                Roll(EventTriggers.HideoutApproach, town?.StringId, () => RandomOn && LOA.Adapters.HideoutBribe.AtHideout
                    && Settlement.CurrentSettlement == hideout);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to roll a hideout event", ex);
            }
        }

        /// <summary>Shows the acknowledgement for a place this hero hasn't seen. A missed one waits for the next visit.</summary>
        private bool TryVisit(MobileParty party, Settlement settlement)
        {
            var hero = Hero.MainHero?.StringId;
            var content = LoaServices.Content;
            if (!RandomOn || _pending != null || _showing || hero == null || content == null)
            {
                return false;
            }

            var location = LocationVisits.Next(content.Locations.Entries.Select(e => e.Value), settlement.StringId, hero,
                LoaServices.Flags, LoaServices.Clock.Now, LoaServices.Settings.TraitBonusesEnabled);
            if (location == null)
            {
                return false;
            }

            var pending = LoaServices.Events.PrepareById(location.EventId, settlement.StringId, null, null, null, force: true, out var reason);
            if (pending == null)
            {
                LoaLog.Warn(SystemName, $"Could not show {location.Id}: {reason}");
                return false;
            }

            pending.Context.Location = location;
            pending.TextVariables = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["LOCATION"] = new TextObject(location.Name).ToString(),
                ["LOCATION_TEXT"] = new TextObject(location.Text).ToString(),
            };
            pending.StillAvailable = () => RandomOn && party.CurrentSettlement == settlement;
            return Offer(pending, out _);
        }

        private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            try
            {
                if (party != null && party == MobileParty.MainParty && settlement != null && !settlement.IsUnderSiege)
                {
                    if (TryVisit(party, settlement))
                    {
                        return;
                    }

                    Roll(EventTriggers.SettlementEntered, settlement.StringId,
                        () => RandomOn && party.CurrentSettlement == settlement && !settlement.IsUnderSiege);
                }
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
                if (mapEvent == null || !mapEvent.HasWinner)
                {
                    return;
                }

                var won = mapEvent.WinningSide == mapEvent.PlayerSide;
                Roll(won ? EventTriggers.BattleWon : EventTriggers.BattleLost, CurrentSettlementId());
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
                Roll(EventTriggers.ContractFinished, CurrentSettlementId());
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        private void OnBeforeHeroKilled(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            try
            {
                if (!_sessionLaunched || !RandomOn || Hero.MainHero is not Hero player || victim == player
                    || detail == KillCharacterAction.KillCharacterActionDetail.Lost)
                {
                    return;
                }

                var execution = detail == KillCharacterAction.KillCharacterActionDetail.Executed
                    || detail == KillCharacterAction.KillCharacterActionDetail.ExecutionAfterMapEvent;
                LoaServices.Events.QueueDeathMemory(player.StringId, victim.StringId, execution);
            }
            catch (Exception ex)
            {
                LogTickFailure(ex);
            }
        }

        /// <summary>Rolls a random event for a trigger. True if one is now waiting to show.</summary>
        private bool Roll(string trigger, string? settlementId, Func<bool>? stillAvailable = null)
        {
            if (!RandomOn || _pending != null || _showing)
            {
                return false;
            }

            var pending = LoaServices.Events.TryTrigger(trigger, settlementId);
            if (pending == null)
            {
                return false;
            }

            pending.StillAvailable = stillAvailable;
            return Offer(pending, out _);
        }

        private static bool ProvisionsLow()
        {
            if (!LoaServices.Settings.ProvisionsEnabled)
            {
                return false;
            }

            var days = LoaServices.Provisions.DaysLeft;
            return days >= 0 && days <= LowProvisionDays;
        }

        private readonly HashSet<string> _heldBackLogged = new HashSet<string>(StringComparer.Ordinal);

        private static string? CurrentSettlementId() => MobileParty.MainParty?.CurrentSettlement?.StringId;

        private void LogTickFailure(Exception ex)
        {
            if (_loggedTickFailure)
            {
                return;
            }

            _loggedTickFailure = true;
            LoaLog.Error(SystemName, "An event trigger failed (logged once per session)", ex);
        }
    }
}
