using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace LOA.UI.Events
{
    internal static class ChoiceDilemma
    {
        public static EventWindowPage Page(ScriptContext context, string title, string body, string? art,
            IReadOnlyList<(string Id, string Text, string? Hint, bool Enabled)> choices, Action<string> choose,
            IReadOnlyList<(Hero Hero, TextObject Hint)>? lineup = null, Func<string, bool>? submitText = null)
        {
            var options = choices.Select(c => new EventOptionTemplate(c.Id, c.Text, c.Hint, null, null,
                null, null, null, Array.Empty<TraitTag>(), 0, Array.Empty<IEffect>(), Array.Empty<IEffect>())).ToArray();
            var template = new EventTemplate(context.SourceId, null, EventTriggers.Followup, 0, 0, title, body, art,
                null, null, null, null, Array.Empty<EventScopeTemplate>(), options, Array.Empty<ScriptReference>());
            var pending = new PendingEvent(template, context, null, false) { Lineup = lineup, SubmitText = submitText };
            var views = options.Select((option, i) => new EventOptionView(option, choices[i].Enabled,
                Array.Empty<ScriptLine>(), Array.Empty<ScriptLine>(), null)).ToArray();
            return new EventWindowPage(pending, views, id =>
            {
                choose(id);
                return null;
            });
        }
    }
}
