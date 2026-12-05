using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;

namespace LOA.Adapters
{
    /// <summary>
    /// Hides vanilla conversation lines while a check holds, by wrapping each line's condition. Not a Harmony patch: the
    /// game keeps its lines in ConversationManager's private <c>_sentences</c> list with no public lookup by id, so the
    /// list is read once through AccessTools and each line's public <c>OnCondition</c> field is replaced with one that
    /// asks LOA first. If the field is missing (another game version), it is logged and the lines stay as vanilla has them.
    /// Checked against refs/1.5.7: Conversation/ConversationManager.cs (<c>List&lt;ConversationSentence&gt; _sentences</c>,
    /// filled by CampaignGameStarter.AddDialogLine) and Conversation/ConversationSentence.cs (public <c>Id</c> and
    /// <c>OnCondition</c>, delegate <c>OnConditionDelegate</c>). Call it after every behaviour has added its lines, from
    /// CampaignEvents.OnAfterSessionLaunchedEvent.
    /// </summary>
    internal static class ConversationLines
    {
        private const string SystemName = "Conversations";

        // A line is wrapped once, even if a second load in the same session hands back the same sentence.
        private static readonly ConditionalWeakTable<ConversationSentence, object> Guarded = new ConditionalWeakTable<ConversationSentence, object>();

        /// <summary>Wraps every line with one of these ids so it is hidden while <paramref name="hide"/> is true. Returns how many lines it wrapped.</summary>
        public static int HideWhile(ICollection<string> ids, Func<bool> hide)
        {
            if (ids == null || hide == null)
            {
                return 0;
            }

            var manager = Campaign.Current?.ConversationManager;
            if (manager == null)
            {
                return 0;
            }

            var field = AccessTools.Field(typeof(ConversationManager), "_sentences");
            if (field == null || !(field.GetValue(manager) is List<ConversationSentence> sentences))
            {
                LoaLog.Warn(SystemName, "ConversationManager has no _sentences list in this game version; vanilla lines stay as they are");
                return 0;
            }

            var wrapped = 0;
            foreach (var sentence in sentences)
            {
                if (sentence == null || sentence.Id == null || !ids.Contains(sentence.Id) || Guarded.TryGetValue(sentence, out _))
                {
                    continue;
                }

                var original = sentence.OnCondition;
                sentence.OnCondition = () => !Safe(hide) && (original == null || original());
                Guarded.Add(sentence, new object());
                wrapped++;
            }

            return wrapped;
        }

        private static bool Safe(Func<bool> hide)
        {
            try
            {
                return hide();
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"A line check failed, so the vanilla line shows: {ex.Message}");
                return false;
            }
        }
    }
}
