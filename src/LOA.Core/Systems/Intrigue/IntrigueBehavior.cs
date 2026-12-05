using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Events;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Library;

namespace LOA.Systems.Intrigue
{
    /// <summary>
    /// Intrigue in game (C21, C22). A quest done for a lord or notable earns their favour; the spymaster's daily search
    /// turns up secrets; the dialogues that open from a conversation are compiled (<see cref="IntrigueDialogues"/>); a
    /// dialogue queued by loa.play_dialogue plays in the event window once the map is free; what LOA knows about a hero
    /// who dies is dropped; and the state is saved. Checked in refs/1.5.7: CampaignEvents.cs (DailyTickEvent,
    /// HeroKilledEvent as IMbEvent&lt;Hero, Hero, KillCharacterActionDetail, bool&gt;, OnQuestCompletedEvent as
    /// IMbEvent&lt;QuestBase, QuestBase.QuestCompleteDetails&gt;) and QuestBase.cs (QuestGiver). The save key is in
    /// State/SaveIds.md. Nothing here throws into the game.
    /// </summary>
    internal sealed class IntrigueBehavior : CampaignBehaviorBase
    {
        private const string SystemName = IntrigueService.SystemName;
        private const string IntrigueKey = "loa_intrigue";

        /// <summary>Seconds the map must be free before a queued dialogue shows, as for events.</summary>
        private const float DelaySeconds = 1.5f;

        private static WeakReference<IntrigueBehavior>? _current;
        private static bool _tickFailed;
        private bool _sessionLaunched;

        private List<string>? _saved = new List<string>();
        private bool _showing;
        private float _freeSeconds;
        private bool _loggedFailure;
        private DialogueTemplate? _queuedDialogue;
        private string? _queuedTarget;

        public IntrigueBehavior()
        {
            _current = new WeakReference<IntrigueBehavior>(this);
        }

        public static IntrigueBehavior? Current => _current != null && _current.TryGetTarget(out var b) && Campaign.Current != null ? b : null;

        public bool IsShowing => _showing;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, OnHeroKilled);
            CampaignEvents.OnQuestCompletedEvent.AddNonSerializedListener(this, OnQuestCompleted);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Saved with the switch off too, so turning it back on picks up where it was.
                    _saved = LoaServices.IntrigueState.Save();
                }

                // A save from before C21 has no key: no secrets or favours.
                dataStore.SyncData(IntrigueKey, ref _saved);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load intrigue", ex);
            }
        }

        /// <summary>The message shown for intrigue news, coloured as vanilla's good and bad notices.</summary>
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

        /// <summary>Called each frame from SubModule.OnApplicationTick. Shows a queued dialogue when it can.</summary>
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
                _tickFailed = true;
                LoaLog.Error(SystemName, "The dialogue tick failed; queued dialogues won't show until a campaign is next started or loaded", ex);
            }
        }

        private void FrameTick(float dt)
        {
            // Nothing shows before OnSessionLaunched: while a new game is being set up the map, party and screens are
            // half made, which is what threw at 17:59:22 in the batch 2 log.
            if (!_sessionLaunched)
            {
                return;
            }

            if (_showing || !LoaServices.IsReady || !LoaServices.Settings.IntrigueEnabled)
            {
                return;
            }

            var events = EventsBehavior.Current;
            if (events?.Pending != null || events?.IsShowing == true || !EventsBehavior.CanShow(out _))
            {
                _freeSeconds = 0f;
                return;
            }

            if (_queuedDialogue != null && _queuedTarget != null)
            {
                _freeSeconds += dt;
                if (_freeSeconds >= DelaySeconds)
                {
                    var dialogue = _queuedDialogue;
                    var target = _queuedTarget;
                    _queuedDialogue = null;
                    _queuedTarget = null;
                    _freeSeconds = 0f;
                    if (!PlayDialogue(dialogue, target, out var why))
                    {
                        LoaLog.Warn(SystemName, $"{dialogue.Id} could not play: {why}");
                    }
                }
            }
            else
            {
                _freeSeconds = 0f;
            }
        }

        /// <summary>Plays the dialogue once the map is free. For loa.play_dialogue, which runs with the console open.</summary>
        public void Queue(DialogueTemplate dialogue, string targetId)
        {
            _queuedDialogue = dialogue;
            _queuedTarget = targetId;
            _freeSeconds = 0f;
        }

        /// <summary>Plays any dialogue in the event window, with the hero as its target.</summary>
        public bool PlayDialogue(DialogueTemplate dialogue, string targetId, out string reason)
        {
            var intrigue = LoaServices.Intrigue;
            var context = intrigue.TargetContext("loa:dialogue:" + dialogue.Id, targetId);
            if (_showing)
            {
                reason = "a dialogue is already open";
                return false;
            }

            var session = new DialogueSession(dialogue, context, LoaServices.Random, intrigue);
            var first = DialoguePages.Next(session);
            if (first == null)
            {
                reason = "the dialogue has no first node";
                return false;
            }

            _showing = true;
            var request = new EventWindowRequest(first.Pending, first.Options, first.Choose, () => DialogueClosed(session), () => DialoguePages.Next(session));
            if (!EventScreenView.TryOpen(request))
            {
                _showing = false;
                reason = "the event window did not open";
                return false;
            }

            LoaLog.Info(SystemName, $"Playing {dialogue.Id} with {targetId}");
            reason = string.Empty;
            return true;
        }

        private void DialogueClosed(DialogueSession session)
        {
            _showing = false;
            try
            {
                session.Close();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Closing {session.Dialogue.Id} failed", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            _sessionLaunched = true;
            try
            {
                _tickFailed = false;
                var skipped = LoaServices.IntrigueState.Load(_saved, LoaServices.Clock.Now);
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged intrigue line(s) in the save");
                }

                var compiled = IntrigueDialogues.Register(starter);
                var state = LoaServices.IntrigueState;
                LoaLog.Info(SystemName,
                    $"Loaded {state.Secrets.Count} secret(s), {state.Favours.Count} favour(s); {compiled} conversation dialogue(s); intrigue {LoaServices.Settings.IntrigueEnabled}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start intrigue", ex);
            }
        }

        private void OnDailyTick()
        {
            try
            {
                if (LoaServices.IsReady)
                {
                    LoaServices.Intrigue.DailyTick();
                }
            }
            catch (Exception ex)
            {
                LogFailure(ex);
            }
        }

        private void OnHeroKilled(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            try
            {
                if (victim != null && LoaServices.IsReady)
                {
                    LoaServices.Intrigue.ForgetHero(victim.StringId);
                }
            }
            catch (Exception ex)
            {
                LogFailure(ex);
            }
        }

        private void OnQuestCompleted(QuestBase quest, QuestBase.QuestCompleteDetails detail)
        {
            try
            {
                if (detail == QuestBase.QuestCompleteDetails.Success && quest?.QuestGiver != null && LoaServices.IsReady && LoaServices.Settings.IntrigueEnabled)
                {
                    LoaServices.Intrigue.QuestDone(quest.QuestGiver.StringId);
                }
            }
            catch (Exception ex)
            {
                LogFailure(ex);
            }
        }

        private void LogFailure(Exception ex)
        {
            if (_loggedFailure)
            {
                return;
            }

            _loggedFailure = true;
            LoaLog.Error(SystemName, "An intrigue tick failed (logged once per session)", ex);
        }
    }

    /// <summary>Turns a dialogue session into event window pages (C22).</summary>
    internal static class DialoguePages
    {
        public const string Trigger = "dialogue";

        /// <summary>The page for the session's current node, or null when it is over. A node with nothing to choose ends it.</summary>
        public static EventWindowPage? Next(DialogueSession session)
        {
            if (session.IsOver)
            {
                return null;
            }

            var pending = Page(session);
            var views = session.Options();
            if (views.Count == 0)
            {
                session.Close();
            }

            return new EventWindowPage(pending, views.Select(v => v.View).ToList(), id => Outcome(session, pending, id));
        }

        /// <summary>The node as an event the window can show: the dialogue's title and art, the node's words and speaker.</summary>
        public static PendingEvent Page(DialogueSession session)
        {
            var dialogue = session.Dialogue;
            var node = session.Node!;
            var template = new EventTemplate(dialogue.Id, null, Trigger, 0, 0, dialogue.Title, node.Text, dialogue.Art, dialogue.Icon,
                session.SpeakerScope, dialogue.Setting, null, Array.Empty<EventScopeTemplate>(), node.Options.Select(o => o.Option).ToList(),
                Array.Empty<ScriptReference>());
            return new PendingEvent(template, session.Context, "dialogue:" + dialogue.Id, false);
        }

        private static EventOutcome? Outcome(DialogueSession session, PendingEvent page, string optionId)
        {
            var step = session.Choose(optionId);
            if (step == null)
            {
                return null;
            }

            return new EventOutcome(session.Dialogue.Id, optionId, step.Success, step.HadCheck, step.Text, step.Lines, page.Owner,
                session.Context.HeroScopes, session.Context.SettlementScopes);
        }
    }
}
