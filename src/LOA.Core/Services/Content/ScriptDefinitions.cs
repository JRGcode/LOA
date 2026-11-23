using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Scripts&gt; file: named blocks of conditions or effects that any content can reuse.
    /// <code>
    /// &lt;Scripts&gt;
    ///   &lt;ScriptedCondition id="mypack:can_hire"&gt; ...conditions, all must hold... &lt;/ScriptedCondition&gt;
    ///   &lt;ScriptedEffect id="mypack:pay_off" [mode="replace|merge|remove"]&gt; ...effects, in order... &lt;/ScriptedEffect&gt;
    /// &lt;/Scripts&gt;
    /// </code>
    /// </summary>
    internal static class ScriptDefinitions
    {
        public const string RootElement = "Scripts";
        public const string ConditionElement = "ScriptedCondition";
        public const string EffectElement = "ScriptedEffect";

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            var issues = new List<ContentIssue>();
            foreach (var element in root.Elements())
            {
                var name = element.Name.LocalName;
                var line = ScriptParser.LineOf(element);
                if (name != ConditionElement && name != EffectElement)
                {
                    issues.Add(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{ConditionElement}> or <{EffectElement}>"));
                    continue;
                }

                if (!ReadHeader(element, file, issues, out var id, out var mode))
                {
                    continue;
                }

                if (mode == ContentMode.Remove && element.HasElements)
                {
                    issues.Add(new ContentIssue(file, line, $"mode=\"remove\" ignores what is inside <{name} id=\"{id}\">", isWarning: true));
                }

                var firstReference = parser.References.Count;
                bool changed;
                if (name == ConditionElement)
                {
                    ScriptedBlock<ICondition>? block = null;
                    if (mode != ContentMode.Remove)
                    {
                        if (!(parser.ParseConditionBlock(element, file, issues) is AllCondition all))
                        {
                            continue;
                        }

                        WarnIfEmpty(all.Children.Count, element, id, mode, file, issues, "has no conditions, so it always holds");
                        block = new ScriptedBlock<ICondition>(all.Children, TakeReferences(parser, firstReference));
                    }

                    set.AddIssues(issues);
                    issues.Clear();
                    changed = set.ScriptedConditions.Apply(set, pack, id, mode, block, file, line);
                }
                else
                {
                    ScriptedBlock<IEffect>? block = null;
                    if (mode != ContentMode.Remove)
                    {
                        var effects = parser.ParseEffectBlock(element, file, issues);
                        if (effects == null)
                        {
                            continue;
                        }

                        WarnIfEmpty(effects.Count, element, id, mode, file, issues, "has no effects, so it does nothing");
                        block = new ScriptedBlock<IEffect>(effects, TakeReferences(parser, firstReference));
                    }

                    set.AddIssues(issues);
                    issues.Clear();
                    changed = set.ScriptedEffects.Apply(set, pack, id, mode, block, file, line);
                }

                if (changed)
                {
                    pack.DefinitionCount++;
                }
            }

            set.AddIssues(issues);
        }

        private static bool ReadHeader(XElement element, string file, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            var line = ScriptParser.LineOf(element);
            var name = element.Name.LocalName;
            id = ((string?)element.Attribute("id"))?.Trim() ?? string.Empty;
            mode = ContentMode.Replace;
            var ok = true;

            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"<{name}> needs an id, e.g. id=\"mypack:{(name == ConditionElement ? "can_hire" : "pay_off")}\""));
                ok = false;
            }
            else if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"mypack:can_hire\""));
                ok = false;
            }

            var modeText = ((string?)element.Attribute("mode"))?.Trim();
            switch (modeText)
            {
                case null:
                case "":
                case "replace":
                    break;
                case "merge":
                    mode = ContentMode.Merge;
                    break;
                case "remove":
                    mode = ContentMode.Remove;
                    break;
                default:
                    issues.Add(new ContentIssue(file, line, $"mode=\"{modeText}\" must be replace, merge or remove"));
                    ok = false;
                    break;
            }

            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                var attributeName = attribute.Name.LocalName;
                if (attributeName != "id" && attributeName != "mode")
                {
                    issues.Add(new ContentIssue(file, line, $"<{name}>: unknown attribute {attributeName}"));
                    ok = false;
                }
            }

            return ok;
        }

        private static void WarnIfEmpty(int count, XElement element, string id, ContentMode mode, string file, List<ContentIssue> issues, string consequence)
        {
            if (count == 0)
            {
                var message = mode == ContentMode.Merge
                    ? $"merging nothing into \"{id}\" changes nothing"
                    : $"\"{id}\" {consequence}";
                issues.Add(new ContentIssue(file, ScriptParser.LineOf(element), message, isWarning: true));
            }
        }

        private static List<ScriptReference> TakeReferences(ScriptParser parser, int first) =>
            parser.References.Skip(first).ToList();
    }
}
