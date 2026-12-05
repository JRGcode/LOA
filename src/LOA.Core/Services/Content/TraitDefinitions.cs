using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// A &lt;Trait&gt; (C23): the bonuses one of Bannerlord's personality traits gives the player at each level. Each
    /// level lists its whole effect, as a camp upgrade's tier does, so level 2 doesn't add level 1's bonuses on top.
    /// </summary>
    public sealed class TraitBonusTemplate
    {
        public TraitBonusTemplate(string id, string trait, IReadOnlyDictionary<int, IReadOnlyList<CampModifier>> levels)
        {
            Id = id;
            Trait = trait;
            Levels = levels;
        }

        public string Id { get; }

        /// <summary>The trait, one of <see cref="TraitNames.All"/>.</summary>
        public string Trait { get; }

        /// <summary>The bonuses at each level the content names: -2, -1, 1 or 2.</summary>
        public IReadOnlyDictionary<int, IReadOnlyList<CampModifier>> Levels { get; }

        /// <summary>The bonuses at a level, or none.</summary>
        public IReadOnlyList<CampModifier> At(int level) =>
            Levels.TryGetValue(level, out var modifiers) ? modifiers : Array.Empty<CampModifier>();
    }

    /// <summary>
    /// Reads a &lt;Traits&gt; file (C23).
    /// <code>
    /// &lt;Traits&gt;
    ///   &lt;Trait id="mypack:valor" trait="valor" [mode="replace|remove"]&gt;
    ///     &lt;Level value="2"&gt;
    ///       &lt;Modifier stat="party_morale" value="6" kind="flat"/&gt;
    ///     &lt;/Level&gt;
    ///   &lt;/Trait&gt;
    /// &lt;/Traits&gt;
    /// </code>
    /// </summary>
    internal static class TraitDefinitions
    {
        public const string RootElement = "Traits";
        public const string TraitElement = "Trait";
        public const string LevelElement = "Level";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal) { "id", "mode", "trait" };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                if (element.Name.LocalName == LeveledTraitDefinitions.ElementName)
                {
                    LeveledTraitDefinitions.Load(element, file, pack, set);
                    continue;
                }

                var line = ScriptParser.LineOf(element);
                if (element.Name.LocalName != TraitElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{TraitElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var template = Read(element, file, line, issues, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.TraitBonuses.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private static TraitBonusTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Trait>", "mypack:valor", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Trait id=\"{id}\">";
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

            var trait = EventDefinitions.Attr(element, "trait");
            if (trait == null || !TraitNames.IsKnown(trait))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs trait=\"...\", one of {string.Join(", ", TraitNames.All)}"));
                return null;
            }

            var levels = new Dictionary<int, IReadOnlyList<CampModifier>>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName != LevelElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <{child.Name.LocalName}> can't go here. Use <{LevelElement} value=\"1\">"));
                    continue;
                }

                foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    if (attribute.Name.LocalName != "value")
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} <{LevelElement}>: unknown attribute {attribute.Name.LocalName}"));
                    }
                }

                var level = EventDefinitions.Int(child, "value", 0, -2, 2, $"{where} <{LevelElement}>", file, childLine, issues);
                if (level == 0)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where} <{LevelElement}> needs value=\"-2\", \"-1\", \"1\" or \"2\". Level 0 has no bonuses"));
                    continue;
                }

                if (levels.ContainsKey(level))
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: level {level} is named twice"));
                    continue;
                }

                levels[level] = CampDefinitions.ReadModifiers(child, $"{where} level {level}", file, issues, allowOthers: false);
            }

            return new TraitBonusTemplate(id, trait, levels);
        }
    }
}
