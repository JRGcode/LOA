using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Paths&gt; file (C13): paths, their perk trees and each tree's trait.
    /// <code>
    /// &lt;Paths&gt;
    ///   &lt;Path id="mypack:seafaring" attribute="endurance" name="{=..}Seafaring" [description=".."] [order="70"] [art=".."] [setting=".."]&gt;
    ///     &lt;Gain activity="travelled" xp="5"/&gt;
    ///     &lt;Tree id="mypack:navigator" name="{=..}Navigator" [description=".."] [art=".."]&gt;
    ///       &lt;Perk id="mypack:navigator_1" name="{=..}Dead reckoning" [description=".."]&gt;
    ///         &lt;Modifier stat="party_speed" value="0.02"/&gt;
    ///       &lt;/Perk&gt;
    ///       &lt;Trait id="mypack:navigator_trait" name="{=..}Born navigator"&gt;&lt;Modifier .../&gt;&lt;/Trait&gt;
    ///     &lt;/Tree&gt;
    ///   &lt;/Path&gt;
    /// &lt;/Paths&gt;
    /// </code>
    /// Paths can't be merged: replace one whole, or remove it with mode="remove". Perk and trait ids must be
    /// unique across every path, since saves record them.
    /// </summary>
    internal static class PathDefinitions
    {
        public const string RootElement = "Paths";
        public const string PathElement = "Path";
        public const string TreeElement = "Tree";
        public const string PerkElement = "Perk";
        public const string TraitElement = "Trait";
        public const string GainElement = "Gain";

        public const int MaxTrees = 4;
        /// <summary>Six at most, as the camp screen's Paths tab shows six perks to a tree (C14).</summary>
        public const int MaxPerks = 6;

        private static readonly HashSet<string> PathAttributes = new HashSet<string>(StringComparer.Ordinal) { "id", "mode", "name", "description", "attribute", "order", "art", "setting" };
        private static readonly HashSet<string> TreeAttributes = new HashSet<string>(StringComparer.Ordinal) { "id", "name", "description", "art" };
        private static readonly HashSet<string> PerkAttributes = new HashSet<string>(StringComparer.Ordinal) { "id", "name", "description" };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                if (element.Name.LocalName != PathElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{PathElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var path = Read(element, file, line, issues, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (path == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.Paths.Apply(set, pack, id, mode, path, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        /// <summary>
        /// Drops a path that reuses a tree, perk or trait id another path has, once every pack has loaded. The
        /// one first by id keeps it.
        /// </summary>
        public static void DropClashingIds(ContentSet set)
        {
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in set.Paths.Entries.ToList())
            {
                var ids = entry.Value.Trees.Select(t => t.Id)
                    .Concat(entry.Value.Perks.Select(p => p.Id))
                    .Concat(entry.Value.Trees.Where(t => t.Trait != null).Select(t => t.Trait!.Id))
                    .ToList();
                var clash = ids.FirstOrDefault(seen.ContainsKey);
                if (clash != null)
                {
                    set.Paths.Remove(entry.Id);
                    set.AddIssue(new ContentIssue(entry.File, entry.Line, $"path \"{entry.Id}\" uses the id \"{clash}\", which path \"{seen[clash]}\" already uses, so the path was skipped"));
                    continue;
                }

                foreach (var id in ids)
                {
                    seen[id] = entry.Id;
                }
            }
        }

        private static PathTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;
            if (!ReadId(id, PathElement, file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"path {id}";
            Unknown(element, PathAttributes, where, file, line, issues);
            var modeText = Attr(element, "mode");
            if (modeText == "remove")
            {
                mode = ContentMode.Remove;
                return null;
            }

            if (modeText != null && modeText != "replace")
            {
                issues.Add(new ContentIssue(file, line, $"{where}: mode=\"{modeText}\" must be replace or remove"));
                return null;
            }

            var attribute = Attr(element, "attribute")?.ToLowerInvariant();
            if (attribute == null || !PathTemplate.Attributes.Contains(attribute))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs attribute=\"{string.Join("|", PathTemplate.Attributes)}\""));
                return null;
            }

            var order = 100;
            var orderText = Attr(element, "order");
            if (orderText != null && !int.TryParse(orderText, NumberStyles.Integer, CultureInfo.InvariantCulture, out order))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: order=\"{orderText}\" must be a whole number", isWarning: true));
                order = 100;
            }

            var trees = new List<PerkTreeTemplate>();
            var gains = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName == GainElement)
                {
                    ReadGain(child, where, file, childLine, issues, gains);
                    continue;
                }

                if (child.Name.LocalName != TreeElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <{child.Name.LocalName}> can't go here. Use <{TreeElement}> or <{GainElement}>"));
                    continue;
                }

                var tree = ReadTree(child, id, where, file, childLine, issues);
                if (tree != null)
                {
                    if (trees.Any(t => t.Id == tree.Id))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} has tree {tree.Id} twice"));
                        continue;
                    }

                    trees.Add(tree);
                }
            }

            if (trees.Count == 0 || trees.Count > MaxTrees)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs 1 to {MaxTrees} <{TreeElement}>s, not {trees.Count}"));
                return null;
            }

            var ids = trees.SelectMany(t => t.Perks).Select(p => p.Id).Concat(trees.Where(t => t.Trait != null).Select(t => t.Trait!.Id)).ToList();
            var twice = ids.GroupBy(p => p).FirstOrDefault(g => g.Count() > 1);
            if (twice != null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} uses the perk or trait id {twice.Key} more than once"));
                return null;
            }

            return new PathTemplate(id, Attr(element, "name"), Attr(element, "description"), attribute, order, ContentArt.Read(element, where, file, line, issues),
                trees, Attr(element, "setting"), file, line, gains);
        }

        private static void ReadGain(XElement element, string where, string file, int line, List<ContentIssue> issues, Dictionary<string, float> gains)
        {
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (attribute.Name.LocalName != "activity" && attribute.Name.LocalName != "xp")
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{GainElement}> has an unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var activity = Attr(element, "activity");
            if (activity == null || !PathActivities.All.Contains(activity))
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{GainElement}> needs activity=\"{string.Join("|", PathActivities.All)}\"", isWarning: true));
                return;
            }

            var xpText = Attr(element, "xp");
            if (xpText == null || !float.TryParse(xpText, NumberStyles.Float, CultureInfo.InvariantCulture, out var xp) || xp <= 0f)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{GainElement} activity=\"{activity}\"> needs xp above 0", isWarning: true));
                return;
            }

            if (gains.ContainsKey(activity))
            {
                issues.Add(new ContentIssue(file, line, $"{where} gains from {activity} twice; the last one counts", isWarning: true));
            }

            gains[activity] = xp;
        }

        private static PerkTreeTemplate? ReadTree(XElement element, string pathId, string pathWhere, string file, int line, List<ContentIssue> issues)
        {
            var id = Attr(element, "id") ?? string.Empty;
            if (!ReadId(id, TreeElement, file, line, issues))
            {
                return null;
            }

            var where = $"{pathWhere} tree {id}";
            Unknown(element, TreeAttributes, where, file, line, issues);
            var perks = new List<PerkTemplate>();
            PathTraitTemplate? trait = null;
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var name = child.Name.LocalName;
                if (name == PerkElement)
                {
                    var perkId = Attr(child, "id") ?? string.Empty;
                    if (!ReadId(perkId, PerkElement, file, childLine, issues))
                    {
                        continue;
                    }

                    Unknown(child, PerkAttributes, $"{where} perk {perkId}", file, childLine, issues);
                    var bonuses = CampDefinitions.ReadModifiers(child, $"{where} perk {perkId}", file, issues, allowOthers: false);
                    perks.Add(new PerkTemplate(perkId, id, pathId, perks.Count, Attr(child, "name"), Attr(child, "description"), bonuses, childLine));
                }
                else if (name == TraitElement)
                {
                    var traitId = Attr(child, "id") ?? string.Empty;
                    if (trait != null)
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <{TraitElement}>"));
                        continue;
                    }

                    if (!ReadId(traitId, TraitElement, file, childLine, issues))
                    {
                        continue;
                    }

                    Unknown(child, PerkAttributes, $"{where} trait {traitId}", file, childLine, issues);
                    trait = new PathTraitTemplate(traitId, Attr(child, "name"), Attr(child, "description"),
                        CampDefinitions.ReadModifiers(child, $"{where} trait {traitId}", file, issues, allowOthers: false));
                }
                else
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <{name}> can't go here. Use <{PerkElement}> or <{TraitElement}>"));
                }
            }

            if (perks.Count == 0 || perks.Count > MaxPerks)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs 1 to {MaxPerks} <{PerkElement}>s, not {perks.Count}"));
                return null;
            }

            return new PerkTreeTemplate(id, pathId, Attr(element, "name"), Attr(element, "description"), ContentArt.Read(element, where, file, line, issues), perks, trait);
        }

        private static bool ReadId(string id, string element, string file, int line, List<ContentIssue> issues)
        {
            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"<{element}> needs an id, e.g. id=\"mypack:navigator\""));
                return false;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"mypack:navigator\""));
                return false;
            }

            return true;
        }

        private static void Unknown(XElement element, HashSet<string> known, string where, string file, int line, List<ContentIssue> issues)
        {
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!known.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where} has an unknown attribute {attribute.Name.LocalName}"));
                }
            }
        }

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
