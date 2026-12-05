using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Chains&gt; file (C17).
    /// <code>
    /// &lt;Chains&gt;
    ///   &lt;Chain id="mypack:oathbreaker" journalTitle="{=..}The Oathbreaker's Debt" [journalText="{=..}"] [repeatable="false"]
    ///          [setting="calradia"] [mode="replace|remove"]&gt;
    ///     &lt;Entry type="event_option|decision|start" event|decision|start=".." [option=".."]/&gt;
    ///     &lt;SaveScope name="oathbreaker" pick="random_lord" [optional="true"]&gt; conditions &lt;/SaveScope&gt;
    ///     &lt;SaveScope name="home" settlement="town:tyal"/&gt;
    ///     &lt;Stage id="find_witness" [days="30"] [text="{=..}journal text"]&gt;
    ///       &lt;OnStart&gt; effects &lt;/OnStart&gt;
    ///       &lt;Objective type="event|talk_to|travel_to|defeat_party|condition|wait" [text="{=..}"] [event=".."] [scope=".."]
    ///                  [settlement="town:.."] [spawn=".."] [tier="2"] [days="3"]&gt; conditions, for type="condition" &lt;/Objective&gt;
    ///       &lt;Branch option="listen" [result="success|failure"] next="stage"&gt; effects &lt;/Branch&gt;
    ///       &lt;OnSuccess [next="stage"]&gt; effects &lt;/OnSuccess&gt;
    ///       &lt;OnExpire [next="stage"]&gt; effects &lt;/OnExpire&gt;
    ///       &lt;OnFail [next="stage"]&gt; effects &lt;/OnFail&gt;
    ///     &lt;/Stage&gt;
    ///     &lt;Stage id="trail_gone_cold" text="{=..}the outcome"&gt; &lt;OnStart&gt; effects &lt;/OnStart&gt; &lt;/Stage&gt;
    ///   &lt;/Chain&gt;
    /// &lt;/Chains&gt;
    /// </code>
    /// The first stage is where the chain starts. A stage with no objectives is an ending. Chains can't be merged.
    /// </summary>
    internal static class ChainDefinitions
    {
        public const string RootElement = "Chains";
        public const string ChainElement = "Chain";
        public const string EntryElement = "Entry";
        public const string ScopeElement = "SaveScope";
        public const string StageElement = "Stage";
        public const string ObjectiveElement = "Objective";
        public const string BranchElement = "Branch";
        public const string StartElement = "OnStart";
        public const string SuccessElement = "OnSuccess";
        public const string ExpireElement = "OnExpire";
        public const string FailElement = "OnFail";
        public const int MaxStageDays = 3650;

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "journalTitle", "journalText", "setting", "repeatable",
        };

        private static readonly HashSet<string> KnownObjectiveAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "type", "text", "event", "scope", "settlement", "spawn", "tier", "days",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                if (element.Name.LocalName != ChainElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{ChainElement}>"));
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

                if (set.Chains.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        /// <summary>
        /// Checks what can only be checked once every pack has loaded: entry decisions exist, branch options are
        /// options of the stage's event, and event categories exist.
        /// </summary>
        public static void CheckAfterLoad(ContentSet set)
        {
            foreach (var entry in set.Events.Entries)
            {
                var category = entry.Value.Category;
                if (category != null && !set.EventCategories.Contains(category))
                {
                    set.AddIssue(new ContentIssue(entry.File, entry.Line, $"event \"{entry.Id}\": there is no event category \"{category}\"", isWarning: true));
                }
            }

            foreach (var entry in set.Chains.Entries)
            {
                var chain = entry.Value;
                foreach (var chainEntry in chain.Entries)
                {
                    if (chainEntry.Type == ChainEntryTypes.Decision && !set.Decisions.Contains(chainEntry.Id))
                    {
                        set.AddIssue(new ContentIssue(chain.File, chainEntry.Line, $"chain \"{chain.Id}\": there is no decision \"{chainEntry.Id}\""));
                    }

                    if (chainEntry.Type == ChainEntryTypes.EventOption)
                    {
                        CheckOption(set, chain, chainEntry.Id, chainEntry.Option!, chainEntry.Line);
                    }
                }

                foreach (var stage in chain.Stages)
                {
                    var events = stage.Objectives.Where(o => o.PicksOption && o.EventId != null).Select(o => o.EventId!).ToList();
                    foreach (var branch in stage.Branches)
                    {
                        if (events.Count > 0 && events.All(e => set.Events.Find(e)?.Options.All(o => o.Id != branch.Option) ?? false))
                        {
                            set.AddIssue(new ContentIssue(chain.File, stage.Line,
                                $"chain \"{chain.Id}\" stage \"{stage.Id}\": no event of this stage has an option \"{branch.Option}\", so the branch can never be taken",
                                isWarning: true));
                        }
                    }
                }
            }
        }

        private static void CheckOption(ContentSet set, ChainTemplate chain, string eventId, string option, int line)
        {
            var template = set.Events.Find(eventId);
            if (template != null && template.Options.All(o => o.Id != option))
            {
                set.AddIssue(new ContentIssue(chain.File, line, $"chain \"{chain.Id}\": event \"{eventId}\" has no option \"{option}\""));
            }
        }

        private static ChainTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, ScriptParser parser, int firstReference, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Chain>", "mypack:oathbreaker", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Chain id=\"{id}\">";
            UnknownAttributes(element, KnownAttributes, where, file, line, issues);
            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode))
            {
                return null;
            }

            var title = EventDefinitions.Text(element, "journalTitle", where, file, line, issues) ?? string.Empty;
            var journalText = EventDefinitions.OptionalText(element, "journalText", where, file, line, issues);
            var repeatable = Bool(element, "repeatable", where, file, line, issues);

            var entries = new List<ChainEntryTemplate>();
            var scopes = new List<ChainScopeTemplate>();
            var stages = new List<ChainStageTemplate>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                switch (child.Name.LocalName)
                {
                    case EntryElement:
                        var chainEntry = ReadEntry(child, where, file, childLine, issues, parser);
                        if (chainEntry != null)
                        {
                            entries.Add(chainEntry);
                        }

                        break;
                    case ScopeElement:
                        var scope = ReadScope(child, where, file, childLine, issues, parser);
                        if (scope != null)
                        {
                            if (scopes.Any(s => s.Name == scope.Name))
                            {
                                issues.Add(new ContentIssue(file, childLine, $"{where}: scope \"{scope.Name}\" is saved twice"));
                            }

                            scopes.Add(scope);
                        }

                        break;
                    case StageElement:
                        var stage = ReadStage(child, where, file, childLine, issues, parser);
                        if (stage != null)
                        {
                            if (stages.Any(s => s.Id == stage.Id))
                            {
                                issues.Add(new ContentIssue(file, childLine, $"{where}: stage id \"{stage.Id}\" is used twice"));
                            }

                            stages.Add(stage);
                        }

                        break;
                    default:
                        issues.Add(new ContentIssue(file, childLine,
                            $"<{child.Name.LocalName}> can't go in <{ChainElement}>. Use <{EntryElement}>, <{ScopeElement}> or <{StageElement}>"));
                        break;
                }
            }

            CheckStages(stages, scopes, where, file, line, issues);
            var references = parser.References.Skip(firstReference).ToList();
            return new ChainTemplate(id, title, journalText, EventDefinitions.Attr(element, "setting"), repeatable, entries, scopes, stages, references, file);
        }

        private static void CheckStages(List<ChainStageTemplate> stages, List<ChainScopeTemplate> scopes, string where, string file, int line, List<ContentIssue> issues)
        {
            if (stages.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <{StageElement}>"));
                return;
            }

            if (stages.All(s => !s.IsEnding))
            {
                issues.Add(new ContentIssue(file, line, $"{where} has no ending: add a <{StageElement}> with no objectives, whose text is the outcome"));
            }

            var ids = new HashSet<string>(stages.Select(s => s.Id), StringComparer.Ordinal);
            foreach (var stage in stages)
            {
                foreach (var next in stage.NextStages.Where(n => !ids.Contains(n)))
                {
                    issues.Add(new ContentIssue(file, stage.Line, $"{where} stage \"{stage.Id}\" leads to \"{next}\", which is not a stage of this chain"));
                }

                if (stage.IsEnding)
                {
                    if (stage.Text == null)
                    {
                        issues.Add(new ContentIssue(file, stage.Line, $"{where} stage \"{stage.Id}\" is an ending, so it needs text=\"...\": the outcome the player reads"));
                    }

                    if (stage.Branches.Count > 0 || stage.OnSuccess != null || stage.OnFail != null || stage.OnExpire != null || stage.Days > 0)
                    {
                        issues.Add(new ContentIssue(file, stage.Line,
                            $"{where} stage \"{stage.Id}\" has no objectives, so it is an ending; it can only have text and <{StartElement}>"));
                    }
                }
                else if (stage.OnSuccess?.Next == null && stage.Branches.Count == 0)
                {
                    issues.Add(new ContentIssue(file, stage.Line,
                        $"{where} stage \"{stage.Id}\" has no <{SuccessElement} next=\"...\"> or <{BranchElement}>, so finishing it ends the chain with no outcome",
                        isWarning: true));
                }

                if (stage.Days > 0 && stage.OnExpire == null)
                {
                    issues.Add(new ContentIssue(file, stage.Line,
                        $"{where} stage \"{stage.Id}\" can expire but has no <{ExpireElement}>, so running out of time ends the chain with no outcome",
                        isWarning: true));
                }

                if (stage.Branches.Count > 0 && !stage.Objectives.Any(o => o.PicksOption))
                {
                    issues.Add(new ContentIssue(file, stage.Line, $"{where} stage \"{stage.Id}\" has branches but no event objective to choose an option in"));
                }

                foreach (var objective in stage.Objectives)
                {
                    // settlement="name" where name is a settlement scope would wait for a settlement called "name"
                    // that never exists, so the stage could only time out.
                    if (objective.SettlementId != null && scopes.Any(s => s.IsSettlement && s.Name == objective.SettlementId))
                    {
                        issues.Add(new ContentIssue(file, stage.Line,
                            $"{where} stage \"{stage.Id}\": settlement=\"{objective.SettlementId}\" names a settlement scope. Use scope=\"{objective.SettlementId}\" instead"));
                    }

                    if (objective.Scope != null && scopes.All(s => s.Name != objective.Scope))
                    {
                        issues.Add(new ContentIssue(file, stage.Line, $"{where} stage \"{stage.Id}\": scope \"{objective.Scope}\" is not a <{ScopeElement}> of this chain"));
                        continue;
                    }

                    var scope = scopes.FirstOrDefault(s => s.Name == objective.Scope);
                    if (objective.Type == ChainObjectiveTypes.TalkTo && scope != null && scope.IsSettlement)
                    {
                        issues.Add(new ContentIssue(file, stage.Line, $"{where} stage \"{stage.Id}\": talk_to needs a hero scope, and \"{scope.Name}\" is a settlement"));
                    }

                    if (objective.Type != ChainObjectiveTypes.TalkTo && scope != null && !scope.IsSettlement)
                    {
                        issues.Add(new ContentIssue(file, stage.Line, $"{where} stage \"{stage.Id}\": {objective.Type} needs a settlement scope, and \"{scope.Name}\" is a hero"));
                    }
                }
            }

            // Every stage should be reachable from the first, or it is dead content.
            var reached = new HashSet<string>(StringComparer.Ordinal) { stages[0].Id };
            var queue = new Queue<ChainStageTemplate>();
            queue.Enqueue(stages[0]);
            while (queue.Count > 0)
            {
                foreach (var next in queue.Dequeue().NextStages)
                {
                    var stage = stages.FirstOrDefault(s => s.Id == next);
                    if (stage != null && reached.Add(next))
                    {
                        queue.Enqueue(stage);
                    }
                }
            }

            foreach (var stage in stages.Where(s => !reached.Contains(s.Id)))
            {
                issues.Add(new ContentIssue(file, stage.Line, $"{where} stage \"{stage.Id}\" can't be reached from the first stage", isWarning: true));
            }
        }

        private static ChainEntryTemplate? ReadEntry(XElement element, string where, string file, int line, List<ContentIssue> issues, ScriptParser parser)
        {
            UnknownAttributes(element, new HashSet<string> { "type", "event", "decision", "start", "option" }, where + " <Entry>", file, line, issues);
            var type = EventDefinitions.Attr(element, "type");
            if (type == null || ChainEntryTypes.All.All(t => t != type))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{EntryElement}> needs type= one of {string.Join(", ", ChainEntryTypes.All)}"));
                return null;
            }

            var attribute = type == ChainEntryTypes.EventOption ? "event" : type;
            var id = EventDefinitions.Attr(element, attribute);
            if (id == null || !ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{EntryElement} type=\"{type}\"> needs {attribute}=\"mypack:...\""));
                return null;
            }

            var option = EventDefinitions.Attr(element, "option");
            if (type == ChainEntryTypes.EventOption)
            {
                if (option == null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{EntryElement} type=\"event_option\"> needs option=\"...\", the option that starts the chain"));
                    return null;
                }

                parser.References.Add(new ScriptReference(ScriptReferenceKind.Event, id, file, line));
            }
            else if (option != null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{EntryElement}>: only type=\"event_option\" takes an option"));
            }

            return new ChainEntryTemplate(type, id, option, line);
        }

        private static ChainScopeTemplate? ReadScope(XElement element, string where, string file, int line, List<ContentIssue> issues, ScriptParser parser)
        {
            UnknownAttributes(element, new HashSet<string> { "name", "pick", "settlement", "optional" }, where + " <SaveScope>", file, line, issues);
            var name = EventDefinitions.Attr(element, "name");
            if (!ScopeNames.IsValid(name))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{ScopeElement}> needs a name in lower case with underscores, e.g. name=\"oathbreaker\" (not root)"));
                return null;
            }

            var pick = EventDefinitions.Attr(element, "pick");
            var settlement = EventDefinitions.Attr(element, "settlement");
            if ((pick == null) == (settlement == null))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{ScopeElement} name=\"{name}\"> needs either pick=\"...\" (a hero) or settlement=\"town:...\""));
                return null;
            }

            if (pick != null && HeroPicks.All.All(p => p != pick))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{ScopeElement} name=\"{name}\">: pick must be one of {string.Join(", ", HeroPicks.All)}"));
                return null;
            }

            if (settlement != null && element.Elements().Any())
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{ScopeElement} name=\"{name}\">: a fixed settlement takes no conditions"));
            }

            var optional = Bool(element, "optional", where, file, line, issues);
            var filter = element.Elements().Any() ? parser.ParseConditionBlock(element, file, issues) : null;
            return new ChainScopeTemplate(name!, pick, settlement, optional, filter);
        }

        private static ChainStageTemplate? ReadStage(XElement element, string chainWhere, string file, int line, List<ContentIssue> issues, ScriptParser parser)
        {
            UnknownAttributes(element, new HashSet<string> { "id", "days", "text" }, chainWhere + " <Stage>", file, line, issues);
            var id = EventDefinitions.Attr(element, "id");
            if (!ScopeNames.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"{chainWhere} <{StageElement}> needs an id in lower case with underscores, e.g. id=\"find_witness\""));
                return null;
            }

            var where = $"{chainWhere} stage \"{id}\"";
            var days = EventDefinitions.Int(element, "days", 0, 0, MaxStageDays, where, file, line, issues);
            var text = EventDefinitions.OptionalText(element, "text", where, file, line, issues);
            IReadOnlyList<IEffect>? onStart = null;
            ChainExitTemplate? onSuccess = null;
            ChainExitTemplate? onExpire = null;
            ChainExitTemplate? onFail = null;
            var objectives = new List<ChainObjectiveTemplate>();
            var branches = new List<ChainBranchTemplate>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var childName = child.Name.LocalName;
                switch (childName)
                {
                    case StartElement when onStart == null:
                        onStart = parser.ParseEffectBlock(child, file, issues) ?? Array.Empty<IEffect>();
                        break;
                    case SuccessElement when onSuccess == null:
                        onSuccess = ReadExit(child, where, file, childLine, issues, parser);
                        break;
                    case ExpireElement when onExpire == null:
                        onExpire = ReadExit(child, where, file, childLine, issues, parser);
                        break;
                    case FailElement when onFail == null:
                        onFail = ReadExit(child, where, file, childLine, issues, parser);
                        break;
                    case StartElement:
                    case SuccessElement:
                    case ExpireElement:
                    case FailElement:
                        issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <{childName}>"));
                        break;
                    case ObjectiveElement:
                        var objective = ReadObjective(child, where, file, childLine, issues, parser);
                        if (objective != null)
                        {
                            objectives.Add(objective);
                        }

                        break;
                    case BranchElement:
                        var branch = ReadBranch(child, where, file, childLine, issues, parser);
                        if (branch != null)
                        {
                            branches.Add(branch);
                        }

                        break;
                    default:
                        issues.Add(new ContentIssue(file, childLine,
                            $"<{childName}> can't go in <{StageElement}>. Use <{ObjectiveElement}>, <{BranchElement}>, <{StartElement}>, <{SuccessElement}>, <{ExpireElement}> or <{FailElement}>"));
                        break;
                }
            }

            if (objectives.Count(o => o.PicksOption) > 1)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has more than one objective that picks an event option; branches would not know which to read"));
            }

            return new ChainStageTemplate(id!, text, days, onStart ?? Array.Empty<IEffect>(), objectives, onSuccess, onExpire, onFail, branches, line);
        }

        private static ChainObjectiveTemplate? ReadObjective(XElement element, string where, string file, int line, List<ContentIssue> issues, ScriptParser parser)
        {
            UnknownAttributes(element, KnownObjectiveAttributes, where + " <Objective>", file, line, issues);
            var type = EventDefinitions.Attr(element, "type");
            if (type == null || ChainObjectiveTypes.All.All(t => t != type))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{ObjectiveElement}> needs type= one of {string.Join(", ", ChainObjectiveTypes.All)}"));
                return null;
            }

            var objectiveWhere = $"{where} <{ObjectiveElement} type=\"{type}\">";
            var text = EventDefinitions.OptionalText(element, "text", objectiveWhere, file, line, issues);
            var eventId = EventDefinitions.Attr(element, "event");
            var scope = EventDefinitions.Attr(element, "scope");
            var settlement = EventDefinitions.Attr(element, "settlement");
            var spawn = EventDefinitions.Attr(element, "spawn");
            var tier = EventDefinitions.Int(element, "tier", 1, 1, 6, objectiveWhere, file, line, issues);
            var days = EventDefinitions.Int(element, "days", 0, 0, MaxStageDays, objectiveWhere, file, line, issues);
            if (eventId != null)
            {
                if (!ContentIds.IsValid(eventId))
                {
                    issues.Add(new ContentIssue(file, line, $"{objectiveWhere}: event=\"{eventId}\" must be an event id"));
                }
                else
                {
                    parser.References.Add(new ScriptReference(ScriptReferenceKind.Event, eventId, file, line));
                }
            }

            ICondition? condition = null;
            void Need(bool ok, string message)
            {
                if (!ok)
                {
                    issues.Add(new ContentIssue(file, line, $"{objectiveWhere} {message}"));
                }
            }

            switch (type)
            {
                case ChainObjectiveTypes.Event:
                    Need(eventId != null, "needs event=\"...\"");
                    break;
                case ChainObjectiveTypes.TalkTo:
                    Need(eventId != null, "needs event=\"...\", the scene that plays when the player raises the matter");
                    Need(scope != null, "needs scope=\"...\", the hero to talk to");
                    break;
                case ChainObjectiveTypes.TravelTo:
                    Need((scope == null) != (settlement == null), "needs either scope=\"...\" (a settlement scope) or settlement=\"town:...\"");
                    break;
                case ChainObjectiveTypes.DefeatParty:
                    Need(spawn != null && ContentIds.IsValid(spawn), "needs spawn=\"mypack:...\", a spawn template");
                    break;
                case ChainObjectiveTypes.Condition:
                    Need(element.Elements().Any(), "needs conditions inside it");
                    condition = element.Elements().Any() ? parser.ParseConditionBlock(element, file, issues) : null;
                    break;
                case ChainObjectiveTypes.Wait:
                    Need(days > 0, "needs days=\"...\" above 0");
                    break;
            }

            if (type != ChainObjectiveTypes.Condition && element.Elements().Any())
            {
                issues.Add(new ContentIssue(file, line, $"{objectiveWhere} takes no child elements; only type=\"condition\" does"));
            }

            return new ChainObjectiveTemplate(type, text, eventId, scope, settlement, spawn, tier, days, condition);
        }

        private static ChainBranchTemplate? ReadBranch(XElement element, string where, string file, int line, List<ContentIssue> issues, ScriptParser parser)
        {
            UnknownAttributes(element, new HashSet<string> { "option", "result", "next" }, where + " <Branch>", file, line, issues);
            var option = EventDefinitions.Attr(element, "option");
            var next = EventDefinitions.Attr(element, "next");
            var result = EventDefinitions.Attr(element, "result");
            if (!ScopeNames.IsValid(option) || next == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{BranchElement}> needs option=\"...\" (an event option id) and next=\"...\" (a stage)"));
                return null;
            }

            bool? success = null;
            if (result == "success")
            {
                success = true;
            }
            else if (result == "failure")
            {
                success = false;
            }
            else if (result != null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{BranchElement}>: result must be success or failure"));
            }

            var effects = element.Elements().Any() ? parser.ParseEffectBlock(element, file, issues) : null;
            return new ChainBranchTemplate(option!, success, next, effects ?? Array.Empty<IEffect>());
        }

        private static ChainExitTemplate ReadExit(XElement element, string where, string file, int line, List<ContentIssue> issues, ScriptParser parser)
        {
            UnknownAttributes(element, new HashSet<string> { "next" }, $"{where} <{element.Name.LocalName}>", file, line, issues);
            var effects = element.Elements().Any() ? parser.ParseEffectBlock(element, file, issues) : null;
            return new ChainExitTemplate(EventDefinitions.Attr(element, "next"), effects ?? Array.Empty<IEffect>());
        }

        private static bool Bool(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = EventDefinitions.Attr(element, name);
            if (text == null || text == "false")
            {
                return false;
            }

            if (text == "true")
            {
                return true;
            }

            issues.Add(new ContentIssue(file, line, $"{where}: {name} must be true or false"));
            return false;
        }

        private static void UnknownAttributes(XElement element, HashSet<string> known, string where, string file, int line, List<ContentIssue> issues)
        {
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!known.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }
        }
    }
}
