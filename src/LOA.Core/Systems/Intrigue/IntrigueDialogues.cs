using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Events;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace LOA.Systems.Intrigue
{
    /// <summary>
    /// The dialogue tree compiler (C22): turns the XML dialogues that open from a conversation into Bannerlord
    /// conversation lines when a session starts. Each dialogue gets one entry line on "hero_main_options"; all of them
    /// share one set of node lines that read the live <see cref="DialogueSession"/>, so a tree of any shape needs only
    /// a fixed number of lines. Checked in refs/1.5.7: CampaignGameStarter.AddPlayerLine and AddDialogLine,
    /// ConversationSentence's delegates (OnConditionDelegate, OnConsequenceDelegate, OnClickableConditionDelegate with
    /// out TextObject), ConversationManager.ProcessSentence (a player line's consequence runs before the partner's
    /// next line is picked), LordConversationsCampaignBehavior ("lord_pretalk" leads back to "hero_main_options"),
    /// Hero.OneToOneConversationHero and MBTextManager.SetTextVariable.
    /// </summary>
    internal static class IntrigueDialogues
    {
        private const string SystemName = IntrigueService.SystemName;
        private const string NpcToken = "loa_dlg_npc";
        private const string OptionsToken = "loa_dlg_options";
        private const string BackToken = "lord_pretalk";
        private const string EntryToken = "hero_main_options";
        private const string NpcVariable = "LOA_DLG_NPC";
        private const string OptionVariable = "LOA_DLG_O";

        private static DialogueSession? _live;
        private static List<DialogueOptionView> _views = new List<DialogueOptionView>();
        private static string? _lastText;

        /// <summary>The dialogue playing in the conversation now, or null.</summary>
        public static DialogueSession? Live => _live;

        /// <summary>Adds the conversation lines. Returns how many dialogues open from a conversation.</summary>
        public static int Register(CampaignGameStarter starter)
        {
            _live = null;
            _views = new List<DialogueOptionView>();
            var dialogues = LoaServices.Content?.Dialogues.Entries.Select(e => e.Value).Where(d => d.Entry != DialogueEntries.None).ToList()
                ?? new List<DialogueTemplate>();

            // Content reloaded later keeps these entry lines: a dialogue added by loa.reload needs a new session to open.
            foreach (var dialogue in dialogues)
            {
                var id = dialogue.Id;
                starter.AddPlayerLine("loa_dlg_entry_" + id.Replace(':', '_'), EntryToken, NpcToken, dialogue.EntryText ?? "{=!}...",
                    () => CanEnter(id), () => Enter(id), 110);
            }

            starter.AddDialogLine("loa_dlg_node", NpcToken, OptionsToken, "{=!}{" + NpcVariable + "}", NodeCondition, null, 200);
            starter.AddDialogLine("loa_dlg_end", NpcToken, BackToken, "{=!}{" + NpcVariable + "}", EndCondition, End, 190);
            for (var i = 0; i < EventDefinitions.MaxOptions; i++)
            {
                var slot = i;
                starter.AddPlayerLine("loa_dlg_option_" + slot, OptionsToken, NpcToken, "{=!}{" + OptionVariable + slot + "}",
                    () => OptionCondition(slot), () => Choose(slot), 200 - slot, (out TextObject explanation) => OptionClickable(slot, out explanation));
            }

            starter.AddPlayerLine("loa_dlg_leave", OptionsToken, BackToken, "{=loa_dlg_leave}Let us speak of something else.",
                () => _live != null, Leave, 1);
            return dialogues.Count;
        }

        private static bool CanEnter(string dialogueId)
        {
            try
            {
                var hero = Hero.OneToOneConversationHero;
                if (_live != null || hero == null || hero == Hero.MainHero || !hero.IsAlive || !LoaServices.IsReady || !LoaServices.Settings.IntrigueEnabled)
                {
                    return false;
                }

                var dialogue = LoaServices.Content?.Dialogues.Find(dialogueId);
                if (dialogue == null)
                {
                    return false;
                }

                var kindOk = dialogue.Entry switch
                {
                    DialogueEntries.Lord => hero.IsLord,
                    DialogueEntries.Notable => hero.IsNotable,
                    DialogueEntries.Any => hero.IsLord || hero.IsNotable,
                    DialogueEntries.Companion => hero.IsPlayerCompanion,
                    _ => false,
                };
                return kindOk && (dialogue.EntryIf == null || EffectRunner.Check(dialogue.EntryIf, NewContext(dialogue, hero.StringId), SystemName).Passed);
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not check whether {dialogueId} opens: {ex.Message}");
                return false;
            }
        }

        private static void Enter(string dialogueId)
        {
            try
            {
                var hero = Hero.OneToOneConversationHero;
                var dialogue = LoaServices.Content?.Dialogues.Find(dialogueId);
                if (hero == null || dialogue == null)
                {
                    return;
                }

                var intrigue = LoaServices.Intrigue;
                _live = new DialogueSession(dialogue, NewContext(dialogue, hero.StringId), LoaServices.Random, intrigue);
                _lastText = null;
                LoaLog.Info(SystemName, $"Opened {dialogue.Id} with {hero.StringId}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Could not open {dialogueId}", ex);
                _live = null;
            }
        }

        private static ScriptContext NewContext(DialogueTemplate dialogue, string heroId)
        {
            var context = LoaServices.NewScriptContext("loa:dialogue:" + dialogue.Id);
            context.Intrigue = LoaServices.Intrigue;
            context.SetScope(IntrigueService.TargetScope, heroId);
            return context;
        }

        /// <summary>The partner says the node's words, after what the last answer brought about.</summary>
        private static bool NodeCondition()
        {
            try
            {
                if (_live == null || _live.IsOver)
                {
                    return false;
                }

                _views = _live.Options();
                var page = DialoguePages.Page(_live);
                var words = EventScreenVM.RenderFor(page, _live.Node!.Text);
                SetVariable(NpcVariable, _lastText == null ? words : _lastText + "\n\n" + words);
                _lastText = null;
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A dialogue node failed to show; ending it", ex);
                _live = null;
                return false;
            }
        }

        private static bool EndCondition()
        {
            if (_live == null || !_live.IsOver)
            {
                return false;
            }

            SetVariable(NpcVariable, _lastText ?? new TextObject("{=loa_dlg_end_default}Very well.").ToString());
            return true;
        }

        private static void End()
        {
            LoaLog.Info(SystemName, $"{_live?.Dialogue.Id} ended");
            _live = null;
            _views = new List<DialogueOptionView>();
            _lastText = null;
        }

        private static void Leave()
        {
            LoaLog.Info(SystemName, $"Left {_live?.Dialogue.Id} at {_live?.NodeId}");
            _live?.Close();
            End();
        }

        private static bool OptionCondition(int slot)
        {
            if (_live == null || slot >= _views.Count)
            {
                return false;
            }

            try
            {
                SetVariable(OptionVariable + slot, Label(_live, _views[slot]));
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not show option {slot} of {_live.Dialogue.Id}: {ex.Message}");
                return false;
            }
        }

        /// <summary>"[Charm 140 — 65%] text" for a check, "[Favour] text" for a favour option, else the text.</summary>
        internal static string Label(DialogueSession session, DialogueOptionView view)
        {
            var page = DialoguePages.Page(session);
            var text = EventScreenVM.RenderFor(page, view.Template.Option.Text);
            if (view.View.IsFavour)
            {
                return new TextObject("{=loa_dlg_favour_label}[Favour]").ToString() + " " + text;
            }

            var odds = view.View.Odds;
            if (odds == null)
            {
                return text;
            }

            var label = ScriptLineText.Render(new ScriptLine("{=loa_dlg_check_label}[{SKILL} {VALUE} — {CHANCE}%]", true,
                ("SKILL", "@skill:" + odds.Skill), ("VALUE", odds.SkillValue.ToString()), ("CHANCE", odds.Chance.ToString())), session.Context);
            return label + " " + text;
        }

        private static bool OptionClickable(int slot, out TextObject explanation)
        {
            explanation = TextObject.GetEmpty();
            if (_live == null || slot >= _views.Count)
            {
                return false;
            }

            try
            {
                var view = _views[slot];
                var page = DialoguePages.Page(_live);
                explanation = new TextObject("{=!}" + EventOptionVM.Tooltip(view.View, _live.Context, t => EventScreenVM.RenderFor(page, t)));
                return view.View.Enabled;
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not explain option {slot}: {ex.Message}");
                return false;
            }
        }

        private static void Choose(int slot)
        {
            try
            {
                if (_live == null || slot >= _views.Count)
                {
                    return;
                }

                var session = _live;
                var page = DialoguePages.Page(session);
                var step = session.Choose(_views[slot].Id);
                if (step == null)
                {
                    return;
                }

                var parts = new List<string>();
                if (step.HadCheck)
                {
                    parts.Add(ScriptLineText.Colour(step.Success
                        ? new TextObject("{=loa_event_check_passed}Success").ToString()
                        : new TextObject("{=loa_event_check_failed}Failure").ToString(), step.Success));
                }

                if (step.Text != null)
                {
                    parts.Add(EventScreenVM.RenderFor(page, step.Text));
                }

                _lastText = parts.Count == 0 ? null : string.Join(" ", parts);
                foreach (var line in step.Lines)
                {
                    IntrigueBehavior.Notify(line);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Choosing option {slot} failed; ending the dialogue", ex);
                _live?.Close();
            }
        }

        private static void SetVariable(string name, string value) => MBTextManager.SetTextVariable(name, value, false);
    }
}
