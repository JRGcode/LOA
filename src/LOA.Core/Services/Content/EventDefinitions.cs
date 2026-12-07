using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads an &lt;Events&gt; file (C15): CK3-style pop-ups and the categories they share cooldowns in.
    /// <code>
    /// &lt;Events&gt;
    ///   &lt;Category id="mypack:travel" [name="{=..}Travel"] [cooldownDays="3"] [mode="replace|remove"]/&gt;
    ///   &lt;Event id="mypack:washed_out_ford" trigger="daily|settlement_entered|battle_won|battle_lost|contract_finished|provisions_low|followup"
    ///          [category="mypack:travel"] [weight="10"] [cooldownDays="60"] [setting="calradia"]
    ///          title="{=..}A washed-out ford" text="{=..}..." [art="MyPack/Art/ford"] [icon="MyPack/Art/ford_icon"]
    ///          [actor="scope name"] [figures="auto|player|none"] [mode="replace|remove"]&gt;
    ///     &lt;ShowIf&gt; conditions &lt;/ShowIf&gt;
    ///     &lt;Scope name="deserter" pick="companion|notable_here|lord_here|random_lord|random_notable" [optional="true"]&gt; conditions &lt;/Scope&gt;
    ///     &lt;Option id="wade" text="{=..}..." [tooltip="{=..}"] [resultText="{=..}"] [failText="{=..}"] [trait="mercy -generosity"] [traitXp="20"]&gt;
    ///       &lt;ShowIf/&gt; &lt;ValidIf/&gt;
    ///       &lt;Check skill="Athletics" difficulty="60" [target="scope"] [traitStep="10"]/&gt;
    ///       &lt;Effects/&gt; &lt;OnFailure/&gt;
    ///       &lt;Pose who="player|actor" [pose="confident"] [face="convo_delighted"] [reaction="positive"] [action="act_cheer_1"] [when="always|success|failure"]/&gt;
    ///     &lt;/Option&gt;
    ///     &lt;Pose who="player|actor" [pose="aggressive"] [face="convo_annoyed"] [reaction="negative"]/&gt;
    ///   &lt;/Event&gt;
    /// &lt;/Events&gt;
    /// </code>
    /// Random events (any trigger but followup) need a weight and a cooldown so they can't repeat often. Events and
    /// categories can't be merged: replace the whole thing.
    /// </summary>
    internal static class EventDefinitions
    {
        public const string RootElement = "Events";
        public const string CategoryElement = "Category";
        public const string EventElement = "Event";
        public const string OptionElement = "Option";
        public const string ScopeElement = "Scope";
        public const string ShowIfElement = "ShowIf";
        public const string ValidIfElement = "ValidIf";
        public const string CheckElement = "Check";
        public const string EffectsElement = "Effects";
        public const string FailureElement = "OnFailure";
        public const int MaxOptions = 4;
        public const int MaxDifficulty = 400;
        public const int MaxTraitXp = 500;
        public const int DefaultTraitStep = 10;

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "category", "trigger", "weight", "cooldownDays", "title", "text", "art", "fallbackArt", "icon", "actor", "setting", "figures",
            "waitForSettlement",
        };

        private static readonly HashSet<string> KnownOptionAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "text", "tooltip", "resultText", "failText", "trait", "traitXp",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var name = element.Name.LocalName;
                var issues = new List<ContentIssue>();
                if (name == CategoryElement)
                {
                    var category = ReadCategory(element, file, line, issues, out var categoryId, out var categoryMode);
                    set.AddIssues(issues);
                    if (categoryId.Length > 0 && (category != null || categoryMode == ContentMode.Remove) && !issues.Any(i => !i.IsWarning)
                        && set.EventCategories.Apply(set, pack, categoryId, categoryMode, category, file, line))
                    {
                        pack.DefinitionCount++;
                    }

                    continue;
                }

                if (name != EventElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{EventElement}> or <{CategoryElement}>"));
                    continue;
                }

                var firstReference = parser.References.Count;
                var template = Read(element, file, line, issues, parser, firstReference, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.Events.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        /// <summary>Reads "mercy -generosity" into trait tags. Unknown traits are errors.</summary>
        internal static List<TraitTag> ReadTraits(string? text, string where, string file, int line, List<ContentIssue> issues)
        {
            var tags = new List<TraitTag>();
            foreach (var word in (text ?? string.Empty).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var sign = word.StartsWith("-", StringComparison.Ordinal) ? -1 : 1;
                var trait = word.TrimStart('-', '+');
                if (!TraitNames.IsKnown(trait))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: trait \"{word}\" must be one of {string.Join(", ", TraitNames.All)}, with a - in front for against it"));
                    continue;
                }

                if (tags.Any(t => t.Trait == trait))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: trait {trait} is named twice"));
                    continue;
                }

                tags.Add(new TraitTag(trait, sign));
            }

            return tags;
        }

        private static EventCategoryTemplate? ReadCategory(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = Attr(element, "id") ?? string.Empty;
            if (!CheckId(id, "<Category>", "mypack:travel", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Category id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                var attributeName = attribute.Name.LocalName;
                if (attributeName != "id" && attributeName != "mode" && attributeName != "name" && attributeName != "cooldownDays")
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attributeName}"));
                }
            }

            if (!ReadMode(element, file, line, issues, ref mode))
            {
                return null;
            }

            var cooldown = Int(element, "cooldownDays", 0, 0, 3650, where, file, line, issues);
            var name = Attr(element, "name");
            if (name != null && !name.StartsWith("{=", StringComparison.Ordinal))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: name should have a text id so it can be translated", isWarning: true));
            }

            return element.Elements().Any()
                ? Fail(issues, file, line, $"{where} takes no child elements")
                : new EventCategoryTemplate(id, name, cooldown);
        }

        private static EventTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, ScriptParser parser, int firstReference, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = Attr(element, "id") ?? string.Empty;
            if (!CheckId(id, "<Event>", "mypack:washed_out_ford", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Event id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            if (!ReadMode(element, file, line, issues, ref mode))
            {
                return null;
            }

            var trigger = Attr(element, "trigger");
            if (trigger == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs a trigger: {string.Join(", ", EventTriggers.All)}"));
                trigger = EventTriggers.Followup;
            }
            else if (!EventTriggers.IsKnown(trigger))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: trigger=\"{trigger}\" must be one of {string.Join(", ", EventTriggers.All)}"));
            }

            var category = Attr(element, "category");
            if (category != null && !ContentIds.IsValid(category))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: category=\"{category}\" must be a category id, e.g. \"mypack:travel\""));
            }

            var isRandom = !EventTriggers.IsNeverRolled(trigger);
            if ((isRandom || trigger == EventTriggers.Activity) && Attr(element, "weight") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} is a random event, so it needs a weight"));
            }

            if (isRandom && Attr(element, "cooldownDays") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} is a random event, so it needs cooldownDays, so it can't repeat often"));
            }

            var weight = Int(element, "weight", 10, 0, 1000, where, file, line, issues);
            var cooldown = Int(element, "cooldownDays", 0, 0, 3650, where, file, line, issues);
            var title = Text(element, "title", where, file, line, issues) ?? string.Empty;
            var text = Text(element, "text", where, file, line, issues) ?? string.Empty;
            var actor = Attr(element, "actor");

            ICondition? showIf = null;
            var scopes = new List<EventScopeTemplate>();
            var options = new List<EventOptionTemplate>();
            var poses = new List<EventPose>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                switch (child.Name.LocalName)
                {
                    case ShowIfElement:
                        if (showIf != null)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <{ShowIfElement}>"));
                        }

                        showIf = parser.ParseConditionBlock(child, file, issues);
                        break;
                    case ScopeElement:
                        var scope = ReadScope(child, where, file, childLine, issues, parser);
                        if (scope != null)
                        {
                            if (scopes.Any(s => s.Name == scope.Name))
                            {
                                issues.Add(new ContentIssue(file, childLine, $"{where}: scope \"{scope.Name}\" is picked twice"));
                            }

                            scopes.Add(scope);
                        }

                        break;
                    case OptionElement:
                        var option = ReadOption(child, where, file, childLine, issues, parser);
                        if (option != null)
                        {
                            if (options.Any(o => o.Id == option.Id))
                            {
                                issues.Add(new ContentIssue(file, childLine, $"{where}: option id \"{option.Id}\" is used twice"));
                            }

                            options.Add(option);
                        }

                        break;
                    case EventPoses.PoseElement:
                        if (EventPoses.Read(child, where, file, childLine, issues, onOption: false) is { } pose)
                        {
                            poses.Add(pose);
                        }

                        break;
                    default:
                        issues.Add(new ContentIssue(file, childLine,
                            $"<{child.Name.LocalName}> can't go in <{EventElement}>. Use <{ShowIfElement}>, <{ScopeElement}>, <{OptionElement}> or <{EventPoses.PoseElement}>"));
                        break;
                }
            }

            if (options.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <{OptionElement}>"));
            }
            else if (options.Count > MaxOptions)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has {options.Count} options; an event window holds at most {MaxOptions}"));
            }
            else if (options.All(o => LOA.Systems.Events.TraitGate.Find(o.ShowIf) != null
                || LOA.Systems.Traits.LeveledTraitAtLeastCondition.FindGate(o.ShowIf) != null))
            {
                // C23: traits add options, they never lock the player out.
                issues.Add(new ContentIssue(file, line,
                    $"{where}: every option needs a trait level, so a character without one sees no options. Trait options should be extras: leave at least one option open to everyone",
                    isWarning: true));
            }
            else if (options.All(o => o.ShowIf != null || o.ValidIf != null))
            {
                issues.Add(new ContentIssue(file, line,
                    $"{where}: every option has a ShowIf or ValidIf, so some characters may find no way through. Leave at least one option open to everyone",
                    isWarning: true));
            }

            if (actor != null && !string.Equals(actor, "root", StringComparison.Ordinal) && scopes.All(s => s.Name != actor))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: actor=\"{actor}\" names no <{ScopeElement}> of this event"));
            }

            foreach (var option in options.Where(o => o.Check?.Target != null))
            {
                var target = option.Check!.Target!;
                if (target != "root" && scopes.All(s => s.Name != target))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: option \"{option.Id}\" checks against target=\"{target}\", which names no <{ScopeElement}> of this event"));
                }
            }

            if (poses.Any(p => p.Who == PoseTarget.Actor) && actor == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: a <{EventPoses.PoseElement} who=\"actor\"> needs actor=\"...\" on the event", isWarning: true));
            }

            var figuresText = Attr(element, "figures");
            if (!EventFigureRule.TryParse(figuresText, out var figures))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: figures=\"{figuresText}\" must be one of {string.Join(", ", EventFigureRule.Names)}"));
            }

            var waitForSettlement = Attr(element, "waitForSettlement");
            if (waitForSettlement != null && (trigger != EventTriggers.Followup || !ScopeNames.IsValid(waitForSettlement)))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: waitForSettlement needs a settlement scope name on a followup event"));
            }

            var references = parser.References.Skip(firstReference).ToList();
            return new EventTemplate(id, category, trigger, weight, cooldown, title, text, Attr(element, "art"), Attr(element, "icon"),
                actor, Attr(element, "setting"), showIf, scopes, options, references)
            {
                Poses = poses,
                Figures = figures,
                FallbackArt = Attr(element, "fallbackArt"),
                WaitForSettlement = waitForSettlement,
            };
        }

        private static EventScopeTemplate? ReadScope(XElement element, string where, string file, int line, List<ContentIssue> issues, ScriptParser parser)
        {
            var name = Attr(element, "name");
            var pick = Attr(element, "pick");
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                var attributeName = attribute.Name.LocalName;
                if (attributeName != "name" && attributeName != "pick" && attributeName != "optional")
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{ScopeElement}>: unknown attribute {attributeName}"));
                }
            }

            if (name == null || !ScopeNames.IsValid(name))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{ScopeElement}> needs a name in lower case with underscores, e.g. name=\"deserter\" (not root)"));
                return null;
            }

            if (pick == null || HeroPicks.All.All(p => p != pick))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{ScopeElement} name=\"{name}\"> needs pick= one of {string.Join(", ", HeroPicks.All)}"));
                return null;
            }

            var optional = Attr(element, "optional");
            if (optional != null && optional != "true" && optional != "false")
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{ScopeElement} name=\"{name}\">: optional must be true or false"));
            }

            var filter = element.Elements().Any() ? parser.ParseConditionBlock(element, file, issues) : null;
            return new EventScopeTemplate(name, pick, optional == "true", filter);
        }

        /// <summary>
        /// Reads an &lt;Option&gt;. Dialogue options (C22) reuse it: <paramref name="extraAttributes"/> are attributes the
        /// caller reads itself, and <paramref name="readExtraChild"/> takes children this method doesn't know, returning
        /// true when it handled one. <paramref name="extraCheckElement"/> names a child that counts as a check.
        /// </summary>
        internal static EventOptionTemplate? ReadOption(XElement element, string eventWhere, string file, int line, List<ContentIssue> issues, ScriptParser parser,
            ISet<string>? extraAttributes = null, Func<XElement, bool>? readExtraChild = null, string? extraCheckElement = null)
        {
            var id = Attr(element, "id");
            if (id == null || !ScopeNames.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"{eventWhere} <{OptionElement}> needs an id in lower case with underscores, e.g. id=\"spare_him\""));
                return null;
            }

            var where = $"{eventWhere} option \"{id}\"";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownOptionAttributes.Contains(attribute.Name.LocalName) && extraAttributes?.Contains(attribute.Name.LocalName) != true)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var text = Text(element, "text", where, file, line, issues) ?? string.Empty;
            var tooltip = OptionalText(element, "tooltip", where, file, line, issues);
            var resultText = OptionalText(element, "resultText", where, file, line, issues);
            var failText = OptionalText(element, "failText", where, file, line, issues);
            var traits = ReadTraits(Attr(element, "trait"), where, file, line, issues);
            var traitXp = Int(element, "traitXp", 0, 0, MaxTraitXp, where, file, line, issues);
            if (traitXp > 0 && traits.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: traitXp needs a trait=\"...\" to give it to"));
            }

            ICondition? showIf = null;
            ICondition? validIf = null;
            EventCheckTemplate? check = null;
            IReadOnlyList<IEffect>? effects = null;
            IReadOnlyList<IEffect>? onFailure = null;
            var poses = new List<EventPose>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var childName = child.Name.LocalName;
                switch (childName)
                {
                    case ShowIfElement:
                        showIf = Once(showIf, childName, where, file, childLine, issues) ?? parser.ParseConditionBlock(child, file, issues);
                        break;
                    case ValidIfElement:
                        validIf = Once(validIf, childName, where, file, childLine, issues) ?? parser.ParseConditionBlock(child, file, issues);
                        break;
                    case CheckElement:
                        check = Once(check, childName, where, file, childLine, issues) ?? ReadCheck(child, where, file, childLine, issues);
                        break;
                    case EffectsElement:
                        effects = Once(effects, childName, where, file, childLine, issues) ?? parser.ParseEffectBlock(child, file, issues);
                        break;
                    case FailureElement:
                        onFailure = Once(onFailure, childName, where, file, childLine, issues) ?? parser.ParseEffectBlock(child, file, issues);
                        break;
                    case EventPoses.PoseElement:
                        if (EventPoses.Read(child, where, file, childLine, issues, onOption: true) is { } pose)
                        {
                            poses.Add(pose);
                        }

                        break;
                    default:
                        if (readExtraChild?.Invoke(child) == true)
                        {
                            break;
                        }

                        issues.Add(new ContentIssue(file, childLine,
                            $"<{childName}> can't go in <{OptionElement}>. Use <{ShowIfElement}>, <{ValidIfElement}>, <{CheckElement}>, <{EffectsElement}>, <{FailureElement}> or <{EventPoses.PoseElement}>"
                            + (extraCheckElement == null ? string.Empty : $", or <{extraCheckElement}>")));
                        break;
                }
            }

            var hasExtraCheck = extraCheckElement != null && element.Elements().Any(e => e.Name.LocalName == extraCheckElement);
            if (check != null && hasExtraCheck)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has both <{CheckElement}> and <{extraCheckElement}>. Use one"));
            }

            if (check == null && !hasExtraCheck && (onFailure != null || failText != null))
            {
                issues.Add(new ContentIssue(file, line, $"{where} has OnFailure or failText but no <{CheckElement}> that could fail", isWarning: true));
            }

            return new EventOptionTemplate(id, text, tooltip, resultText, failText, showIf, validIf, check, traits, traitXp,
                effects ?? Array.Empty<IEffect>(), onFailure ?? Array.Empty<IEffect>())
            {
                Poses = poses,
            };
        }

        internal static EventCheckTemplate? ReadCheck(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                var attributeName = attribute.Name.LocalName;
                if (attributeName != "skill" && attributeName != "difficulty" && attributeName != "target" && attributeName != "traitStep"
                    && attributeName != "subject" && attributeName != "opponent" && attributeName != "bonusStat")
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{CheckElement}>: unknown attribute {attributeName}"));
                }
            }

            var skill = Attr(element, "skill");
            if (skill == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{CheckElement}> needs a skill, e.g. skill=\"Charm\""));
                return null;
            }

            if (Attr(element, "difficulty") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{CheckElement}> needs a difficulty, the skill level that gives even odds"));
                return null;
            }

            var difficulty = Int(element, "difficulty", 0, 0, MaxDifficulty, where, file, line, issues);
            var step = Int(element, "traitStep", DefaultTraitStep, 0, 25, where, file, line, issues);
            var target = Attr(element, "target");
            if (target != null && target != "root" && !ScopeNames.IsValid(target))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{CheckElement}>: target=\"{target}\" must be a scope name"));
            }

            var subject = Attr(element, "subject");
            if (subject != null && subject != "root" && !ScopeNames.IsValid(subject))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{CheckElement}>: subject=\"{subject}\" must be a scope name"));
            }

            var opponent = Attr(element, "opponent");
            var skills = skill.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (opponent == null && skills.Length > 1)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{CheckElement}> needs an opponent when listing multiple skills"));
            }
            else if (opponent != null && !ScopeNames.IsValid(opponent))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{CheckElement}>: opponent=\"{opponent}\" must be a scope name"));
            }

            var bonusStat = Attr(element, "bonusStat");
            if (bonusStat != null && !LOA.Services.Modifiers.StatCatalog.Defaults.Any(stat => stat.Key == bonusStat))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{CheckElement}>: unknown bonusStat \"{bonusStat}\""));
            }

            return new EventCheckTemplate(skills[0], difficulty, target, step, subject) { Skills = skills, Opponent = opponent, BonusStat = bonusStat };
        }

        private static T? Once<T>(T? existing, string name, string where, string file, int line, List<ContentIssue> issues)
            where T : class
        {
            if (existing != null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has more than one <{name}>"));
            }

            return existing;
        }

        internal static bool CheckId(string id, string element, string example, string file, int line, List<ContentIssue> issues)
        {
            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{element} needs an id, e.g. id=\"{example}\""));
                return false;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"{example}\""));
                return false;
            }

            return true;
        }

        internal static bool ReadMode(XElement element, string file, int line, List<ContentIssue> issues, ref ContentMode mode)
        {
            var modeText = Attr(element, "mode");
            switch (modeText)
            {
                case null:
                case "replace":
                    return true;
                case "remove":
                    mode = ContentMode.Remove;
                    return false;
                default:
                    issues.Add(new ContentIssue(file, line, $"mode=\"{modeText}\" must be replace or remove"));
                    return false;
            }
        }

        internal static int Int(XElement element, string name, int fallback, int min, int max, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                return fallback;
            }

            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value < min || value > max)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name}=\"{text}\" must be a whole number from {min} to {max}"));
                return fallback;
            }

            return value;
        }

        internal static string? Text(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs {name}=\"...\""));
                return null;
            }

            WarnIfNoId(text, name, where, file, line, issues);
            return text;
        }

        internal static string? OptionalText(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text != null)
            {
                WarnIfNoId(text, name, where, file, line, issues);
            }

            return text;
        }

        internal static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static void WarnIfNoId(string text, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            if (!text.StartsWith("{=", StringComparison.Ordinal))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name} should have a text id so it can be translated, e.g. {name}=\"{{=mypack_{name}}}{text}\"", isWarning: true));
            }
        }

        private static T? Fail<T>(List<ContentIssue> issues, string file, int line, string message)
            where T : class
        {
            issues.Add(new ContentIssue(file, line, message));
            return null;
        }

        private static EventCategoryTemplate? Fail(List<ContentIssue> issues, string file, int line, string message) =>
            Fail<EventCategoryTemplate>(issues, file, line, message);
    }

    /// <summary>Scope and option names: lower case with underscores, and not "root" (the player).</summary>
    public static class ScopeNames
    {
        private static readonly System.Text.RegularExpressions.Regex Pattern =
            new System.Text.RegularExpressions.Regex("^[a-z][a-z0-9_]{0,39}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        public static bool IsValid(string? name) => name != null && name != "root" && Pattern.IsMatch(name);
    }
}
