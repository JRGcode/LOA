using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// A &lt;Decision&gt; (C16): a deliberate action from the camp screen's Decisions tab, as in CK3. It shows its
    /// requirements, cost and effects before the player commits.
    /// </summary>
    public sealed class DecisionTemplate : ISettingTagged
    {
        public DecisionTemplate(
            string id,
            string? category,
            string title,
            string text,
            string? icon,
            string? art,
            int cooldownDays,
            string? setting,
            int aiWeight,
            ICondition? showIf,
            ICondition? validIf,
            IReadOnlyList<IEffect> effects,
            IReadOnlyList<ScriptReference> references,
            bool once = false,
            bool major = false, string? cultureSection = null, string? section = null)
        {
            Id = id;
            Once = once;
            Major = major;
            CultureSection = cultureSection;
            Section = section;
            Category = category;
            Title = title;
            Text = text;
            Icon = icon;
            Art = art;
            CooldownDays = cooldownDays;
            Setting = setting;
            AiWeight = aiWeight;
            ShowIf = showIf;
            ValidIf = validIf;
            Effects = effects;
            References = references;
        }

        public string Id { get; }

        /// <summary>A group name for the panel, e.g. "{=..}Company". Null puts it under General.</summary>
        public string? Category { get; }

        public string Title { get; }

        public string Text { get; }

        public string? Icon { get; }

        public string? Art { get; }

        public int CooldownDays { get; }

        /// <summary>Taken at most once a campaign, then no longer listed (batch 2 note 5: permanent late-game rewards).</summary>
        public bool Once { get; }
        public bool Major { get; }
        public string? CultureSection { get; }

        /// <summary>
        /// "{=..}Activities": lists the decision under its own heading, above the culture sections and Major and Minor
        /// decisions. Wins over cultureSection and major.
        /// </summary>
        public string? Section { get; }

        public string? Setting { get; }

        /// <summary>How likely AI adventurers are to take it. Read now, used once NPC adventurers exist.</summary>
        public int AiWeight { get; }

        /// <summary>When false the decision isn't listed.</summary>
        public ICondition? ShowIf { get; }

        /// <summary>When false it is listed but can't be taken; the failing parts show in red.</summary>
        public ICondition? ValidIf { get; }

        /// <summary>The cost and the outcome together: costs are negative effects such as add_gold value="-500".</summary>
        public IReadOnlyList<IEffect> Effects { get; }

        public IReadOnlyList<ScriptReference> References { get; }
    }

    /// <summary>
    /// Reads a &lt;Decisions&gt; file.
    /// <code>
    /// &lt;Decisions&gt;
    ///   &lt;Decision id="mypack:hold_camp_feast" title="{=..}Hold a camp feast" text="{=..}..." [category="{=..}Company"]
    ///             [cooldownDays="60"] [icon="Module/path"] [art="Module/path"] [aiWeight="10"] [setting="calradia"] [once="true"] [mode="replace|remove"]&gt;
    ///     &lt;ShowIf&gt; conditions &lt;/ShowIf&gt;
    ///     &lt;ValidIf&gt; conditions &lt;/ValidIf&gt;
    ///     &lt;Effects&gt; effects &lt;/Effects&gt;
    ///   &lt;/Decision&gt;
    /// &lt;/Decisions&gt;
    /// </code>
    /// Decisions can't be merged: replace the whole decision.
    /// </summary>
    internal static class DecisionDefinitions
    {
        public const string RootElement = "Decisions";
        public const string DecisionElement = "Decision";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "title", "text", "category", "cooldownDays", "icon", "art", "aiWeight", "setting", "once", "major", "cultureSection", "section",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                if (element.Name.LocalName != DecisionElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{DecisionElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var firstReference = parser.References.Count;
                var template = Read(element, file, line, issues, parser, firstReference, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.Decisions.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private static DecisionTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, ScriptParser parser, int firstReference, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Decision>", "mypack:hold_camp_feast", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Decision id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode))
            {
                return null;
            }

            var title = EventDefinitions.Text(element, "title", where, file, line, issues) ?? string.Empty;
            var text = EventDefinitions.Text(element, "text", where, file, line, issues) ?? string.Empty;
            var category = EventDefinitions.OptionalText(element, "category", where, file, line, issues);
            var cultureSection = EventDefinitions.OptionalText(element, "cultureSection", where, file, line, issues);
            var section = EventDefinitions.OptionalText(element, "section", where, file, line, issues);
            var cooldown = EventDefinitions.Int(element, "cooldownDays", 0, 0, 3650, where, file, line, issues);
            var aiWeight = EventDefinitions.Int(element, "aiWeight", 0, 0, 1000, where, file, line, issues);
            var onceText = EventDefinitions.Attr(element, "once");
            var once = false;
            if (onceText != null && !bool.TryParse(onceText, out once))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: once must be true or false, not \"{onceText}\""));
            }
            var majorText = EventDefinitions.Attr(element, "major");
            var major = false;
            if (majorText != null && !bool.TryParse(majorText, out major))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: major must be true or false, not \"{majorText}\""));
            }

            ICondition? showIf = null;
            ICondition? validIf = null;
            IReadOnlyList<IEffect>? effects = null;
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var childName = child.Name.LocalName;
                switch (childName)
                {
                    case EventDefinitions.ShowIfElement when showIf == null:
                        showIf = parser.ParseConditionBlock(child, file, issues);
                        break;
                    case EventDefinitions.ValidIfElement when validIf == null:
                        validIf = parser.ParseConditionBlock(child, file, issues);
                        break;
                    case EventDefinitions.EffectsElement when effects == null:
                        effects = parser.ParseEffectBlock(child, file, issues);
                        break;
                    case EventDefinitions.ShowIfElement:
                    case EventDefinitions.ValidIfElement:
                    case EventDefinitions.EffectsElement:
                        issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <{childName}>"));
                        break;
                    default:
                        issues.Add(new ContentIssue(file, childLine, $"<{childName}> can't go in <{DecisionElement}>. Use <ShowIf>, <ValidIf> or <Effects>"));
                        break;
                }
            }

            if (effects == null || effects.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs <Effects> with at least one effect, or taking it would do nothing"));
            }

            var references = parser.References.Skip(firstReference).ToList();
            return new DecisionTemplate(id, category, title, text, EventDefinitions.Attr(element, "icon"), EventDefinitions.Attr(element, "art"),
                cooldown, EventDefinitions.Attr(element, "setting"), aiWeight, showIf, validIf, effects ?? Array.Empty<IEffect>(), references, once, major, cultureSection, section);
        }
    }
}
