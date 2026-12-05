using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    public sealed class CompanionArchetype
    {
        public CompanionArchetype(string id, string name, IReadOnlyList<(string Skill, int Min, int Max)> skills)
        {
            Id = id;
            Name = name;
            Skills = skills;
        }

        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<(string Skill, int Min, int Max)> Skills { get; }
    }

    internal static class CompanionDefinitions
    {
        public const string RootElement = "CompanionArchetypes";

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var issues = new List<ContentIssue>();
                var id = EventDefinitions.Attr(element, "id") ?? string.Empty;
                var mode = ContentMode.Replace;
                const string elementName = "Archetype";
                if (element.Name.LocalName != elementName)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> cannot go in <{RootElement}>"));
                    continue;
                }

                if (!EventDefinitions.CheckId(id, "<Archetype>", "mypack:field_surgeon", file, line, issues)
                    || !EventDefinitions.ReadMode(element, file, line, issues, ref mode))
                {
                    set.AddIssues(issues);
                    continue;
                }

                var where = $"<Archetype id=\"{id}\">";
                CompanionArchetype? archetype = null;
                if (mode != ContentMode.Remove)
                {
                    var name = EventDefinitions.Text(element, "name", where, file, line, issues);
                    var skills = new List<(string Skill, int Min, int Max)>();
                    foreach (var child in element.Elements())
                    {
                        var childLine = ScriptParser.LineOf(child);
                        var skill = EventDefinitions.Attr(child, "id");
                        if (child.Name.LocalName != "Skill" || skill == null || skills.Any(s => string.Equals(s.Skill, skill, StringComparison.OrdinalIgnoreCase)))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where}: expected a distinct <Skill id=\"...\">"));
                            continue;
                        }

                        var min = EventDefinitions.Int(child, "min", 0, 0, 300, where, file, childLine, issues);
                        var max = EventDefinitions.Int(child, "max", min, min, 300, where, file, childLine, issues);
                        skills.Add((skill, min, max));
                    }

                    if (skills.Count < 2)
                    {
                        issues.Add(new ContentIssue(file, line, $"{where}: needs at least two skill ranges"));
                    }

                    archetype = new CompanionArchetype(id, name ?? string.Empty, skills);
                }

                set.AddIssues(issues);
                if (issues.All(issue => issue.IsWarning) && set.CompanionArchetypes.Apply(set, pack, id, mode, archetype, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }
    }
}
