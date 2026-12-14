using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>One choice in a dialogue node: an event option plus where it leads.</summary>
    public sealed class DialogueOptionTemplate
    {
        public DialogueOptionTemplate(EventOptionTemplate option, string? next, string? failNext, string? favour)
        {
            Option = option;
            Next = next;
            FailNext = failNext;
            Favour = favour;
        }

        public EventOptionTemplate Option { get; }

        /// <summary>The node it leads to, or null to end the dialogue.</summary>
        public string? Next { get; }

        /// <summary>The node a failed check leads to; <see cref="Next"/> when null.</summary>
        public string? FailNext { get; }

        /// <summary>
        /// The scope of a hero whose favour this option calls in. It shows only while they owe the player a favour
        /// that can be used, always succeeds, and is marked [Favour].
        /// </summary>
        public string? Favour { get; }

        public bool HasCheck => Option.Check != null;
    }

    /// <summary>One line spoken in a dialogue and the player's answers to it.</summary>
    public sealed class DialogueNodeTemplate
    {
        public DialogueNodeTemplate(string id, string text, string? speaker, IReadOnlyList<DialogueOptionTemplate> options)
        {
            Id = id;
            Text = text;
            Speaker = speaker;
            Options = options;
        }

        public string Id { get; }

        public string Text { get; }

        /// <summary>The scope who speaks, or null for the dialogue's speaker.</summary>
        public string? Speaker { get; }

        public IReadOnlyList<DialogueOptionTemplate> Options { get; }
    }

    public static class DialogueEntries
    {
        /// <summary>Only started by loa.play_dialogue.</summary>
        public const string None = "none";

        public const string Lord = "lord";
        public const string Notable = "notable";
        public const string Any = "any";
        public const string Companion = "companion";

        public static readonly IReadOnlyList<string> All = new[] { None, Lord, Notable, Any, Companion };
    }

    /// <summary>
    /// A &lt;Dialogue&gt; (C22): a tree of nodes that plays live in a conversation or as pages of the event window.
    /// </summary>
    public sealed class DialogueTemplate : ISettingTagged
    {
        public DialogueTemplate(string id, string title, string? art, string? icon, string speaker, string start, string entry, string? entryText,
            string? setting, ICondition? entryIf, IReadOnlyDictionary<string, DialogueNodeTemplate> nodes, IReadOnlyList<ScriptReference> references)
        {
            Id = id;
            Title = title;
            Art = art;
            Icon = icon;
            Speaker = speaker;
            Start = start;
            Entry = entry;
            EntryText = entryText;
            Setting = setting;
            EntryIf = entryIf;
            Nodes = nodes;
            References = references;
        }

        public string Id { get; }

        public string Title { get; }

        public string? Art { get; }

        public string? Icon { get; }

        /// <summary>The scope who speaks by default: "target", the other hero (the conversation hero live).</summary>
        public string Speaker { get; }

        public string Start { get; }

        /// <summary>Who the player can open it with in a conversation; "none" for pages started by an effect only.</summary>
        public string Entry { get; }

        /// <summary>The player's line that opens it in a conversation.</summary>
        public string? EntryText { get; }

        public string? Setting { get; }

        /// <summary>When the entry line shows, with the conversation hero in scope "target".</summary>
        public ICondition? EntryIf { get; }

        public IReadOnlyDictionary<string, DialogueNodeTemplate> Nodes { get; }

        public IReadOnlyList<ScriptReference> References { get; }

        public DialogueNodeTemplate? Node(string? id) => id != null && Nodes.TryGetValue(id, out var node) ? node : null;
    }

    /// <summary>
    /// Reads a &lt;Dialogues&gt; file (C22).
    /// <code>
    /// &lt;Dialogues&gt;
    ///   &lt;Dialogue id="mypack:call_in_a_favour" title="{=..}A favour owed" start="ask" [speaker="target"] [entry="none|lord|notable|any"]
    ///             [entryText="{=..}About that favour..."] [art=".."] [icon=".."] [setting="calradia"] [mode="replace|remove"]&gt;
    ///     &lt;EntryIf&gt; with the conversation hero in scope "target" &lt;/EntryIf&gt;
    ///     &lt;Node id="ask" text="{=..}What do you want?" [speaker="target"]&gt;
    ///       &lt;Option id="press" text="{=..}..." [next="node"] [failNext="node"] [favour="target"] ...event option attributes...&gt;
    ///         &lt;Check skill="Charm" difficulty="120"/&gt;
    ///         &lt;ShowIf/&gt; &lt;ValidIf/&gt; &lt;Effects/&gt; &lt;OnFailure/&gt;
    ///       &lt;/Option&gt;
    ///     &lt;/Node&gt;
    ///   &lt;/Dialogue&gt;
    /// &lt;/Dialogues&gt;
    /// </code>
    /// An option with no next ends the dialogue.
    /// </summary>
    internal static class DialogueDefinitions
    {
        public const string RootElement = "Dialogues";
        public const string DialogueElement = "Dialogue";
        public const string NodeElement = "Node";
        public const string EntryIfElement = "EntryIf";
        public const int MaxNodes = 40;

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "title", "art", "icon", "speaker", "start", "entry", "entryText", "setting",
        };

        private static readonly HashSet<string> OptionAttributes = new HashSet<string>(StringComparer.Ordinal) { "next", "failNext", "favour" };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                if (element.Name.LocalName != DialogueElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{DialogueElement}>"));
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

                if (set.Dialogues.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private static DialogueTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, ScriptParser parser, int firstReference, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Dialogue>", "mypack:call_in_a_favour", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Dialogue id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode) || mode == ContentMode.Remove)
            {
                return null;
            }

            var title = EventDefinitions.Text(element, "title", where, file, line, issues) ?? string.Empty;
            var speaker = EventDefinitions.Attr(element, "speaker") ?? "target";
            CheckScope(speaker, "speaker", where, file, line, issues);
            var entry = EventDefinitions.Attr(element, "entry") ?? DialogueEntries.None;
            if (!DialogueEntries.All.Contains(entry))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: entry=\"{entry}\" must be one of {string.Join(", ", DialogueEntries.All)}"));
            }

            var entryText = EventDefinitions.OptionalText(element, "entryText", where, file, line, issues);
            if (entry != DialogueEntries.None && entryText == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: entry=\"{entry}\" needs entryText, the player's line that opens it"));
            }

            ICondition? entryIf = null;
            var nodes = new Dictionary<string, DialogueNodeTemplate>(StringComparer.Ordinal);
            var order = new List<DialogueNodeTemplate>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var childName = child.Name.LocalName;
                if (childName == EntryIfElement)
                {
                    if (entryIf != null)
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <{EntryIfElement}>"));
                        continue;
                    }

                    entryIf = parser.ParseConditionBlock(child, file, issues);
                }
                else if (childName == NodeElement)
                {
                    var node = ReadNode(child, where, file, childLine, issues, parser);
                    if (node == null)
                    {
                        continue;
                    }

                    if (nodes.ContainsKey(node.Id))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where}: node \"{node.Id}\" is defined twice"));
                        continue;
                    }

                    nodes[node.Id] = node;
                    order.Add(node);
                }
                else
                {
                    issues.Add(new ContentIssue(file, childLine, $"<{childName}> can't go in <{DialogueElement}>. Use <{EntryIfElement}> or <{NodeElement}>"));
                }
            }

            if (nodes.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <{NodeElement}>"));
                return null;
            }

            if (nodes.Count > MaxNodes)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has {nodes.Count} nodes; a dialogue holds at most {MaxNodes}"));
            }

            var start = EventDefinitions.Attr(element, "start") ?? order[0].Id;
            if (!nodes.ContainsKey(start))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: start=\"{start}\" is not one of its nodes"));
            }

            foreach (var node in order)
            {
                foreach (var option in node.Options)
                {
                    CheckNext(option.Next, "next", node, option, nodes, where, file, line, issues);
                    CheckNext(option.FailNext, "failNext", node, option, nodes, where, file, line, issues);
                }
            }

            var references = parser.References.Skip(firstReference).ToList();
            return new DialogueTemplate(id, title, EventDefinitions.Attr(element, "art"), EventDefinitions.Attr(element, "icon"), speaker, start, entry,
                entryText, EventDefinitions.Attr(element, "setting"), entryIf, nodes, references);
        }

        private static DialogueNodeTemplate? ReadNode(XElement element, string dialogueWhere, string file, int line, List<ContentIssue> issues, ScriptParser parser)
        {
            var id = EventDefinitions.Attr(element, "id");
            if (id == null || !ScopeNames.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"{dialogueWhere} <{NodeElement}> needs an id in lower case with underscores, e.g. id=\"greeting\""));
                return null;
            }

            var where = $"{dialogueWhere} node \"{id}\"";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                var name = attribute.Name.LocalName;
                if (name != "id" && name != "text" && name != "speaker")
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {name}"));
                }
            }

            var text = EventDefinitions.Text(element, "text", where, file, line, issues) ?? string.Empty;
            var speaker = EventDefinitions.Attr(element, "speaker");
            if (speaker != null)
            {
                CheckScope(speaker, "speaker", where, file, line, issues);
            }

            var options = new List<DialogueOptionTemplate>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName != EventDefinitions.OptionElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"<{child.Name.LocalName}> can't go in <{NodeElement}>. Use <{EventDefinitions.OptionElement}>"));
                    continue;
                }

                var option = EventDefinitions.ReadOption(child, where, file, childLine, issues, parser, OptionAttributes);
                if (option == null)
                {
                    continue;
                }

                if (options.Any(o => o.Option.Id == option.Id))
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: option \"{option.Id}\" is defined twice"));
                    continue;
                }

                var favour = EventDefinitions.Attr(child, "favour");
                if (favour != null)
                {
                    CheckScope(favour, "favour", $"{where} option \"{option.Id}\"", file, childLine, issues);
                    if (option.Check != null)
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} option \"{option.Id}\": a favour option always succeeds, so it can't have a check"));
                    }
                }

                options.Add(new DialogueOptionTemplate(option, EventDefinitions.Attr(child, "next"), EventDefinitions.Attr(child, "failNext"), favour));
            }

            if (options.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <{EventDefinitions.OptionElement}>"));
            }
            else if (options.Count > EventDefinitions.MaxOptions)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has {options.Count} options; a node holds at most {EventDefinitions.MaxOptions}"));
            }

            return new DialogueNodeTemplate(id, text, speaker, options);
        }

        private static void CheckNext(string? next, string attribute, DialogueNodeTemplate node, DialogueOptionTemplate option,
            Dictionary<string, DialogueNodeTemplate> nodes, string where, string file, int line, List<ContentIssue> issues)
        {
            if (next != null && !nodes.ContainsKey(next))
            {
                issues.Add(new ContentIssue(file, line, $"{where} node \"{node.Id}\" option \"{option.Option.Id}\": {attribute}=\"{next}\" is not one of its nodes"));
            }

            if (attribute == "failNext" && next != null && !option.HasCheck)
            {
                issues.Add(new ContentIssue(file, line, $"{where} node \"{node.Id}\" option \"{option.Option.Id}\" has failNext but no check that could fail", isWarning: true));
            }
        }

        private static void CheckScope(string scope, string attribute, string where, string file, int line, List<ContentIssue> issues)
        {
            if (scope != "root" && !ScopeNames.IsValid(scope))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {attribute}=\"{scope}\" must be a scope name"));
            }
        }
    }
}
