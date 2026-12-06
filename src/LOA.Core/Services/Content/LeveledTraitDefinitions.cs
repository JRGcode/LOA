using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    public sealed class LeveledTraitLevel
    {
        public LeveledTraitLevel(int xp, IReadOnlyList<CampModifier> modifiers)
        {
            Xp = xp;
            Modifiers = modifiers;
        }

        public int Xp { get; }
        public IReadOnlyList<CampModifier> Modifiers { get; }
    }

    public sealed class LeveledTraitTemplate
    {
        public LeveledTraitTemplate(string id, string name, string text, string? art, string? fallbackArt,
            IReadOnlyCollection<ContractType> contractTypes, int contractsPerAward, int contractXp, IReadOnlyList<LeveledTraitLevel> levels,
            bool criminalContracts = false, bool mystery = false, bool commander = false,
            IReadOnlyDictionary<string, int>? proofs = null, string? blockedBy = null, string? masteryDeed = null, int masteryCount = 0,
            string? masteryHint = null)
        {
            Id = id;
            Name = name;
            Text = text;
            Art = art;
            FallbackArt = fallbackArt;
            ContractTypes = contractTypes;
            ContractsPerAward = contractsPerAward;
            ContractXp = contractXp;
            Levels = levels;
            CriminalContracts = criminalContracts;
            Mystery = mystery;
            Commander = commander;
            Proofs = proofs ?? new Dictionary<string, int>();
            BlockedBy = blockedBy;
            MasteryDeed = masteryDeed;
            MasteryCount = masteryCount;
            MasteryHint = masteryHint;
        }

        public string Id { get; }
        public string Name { get; }
        public string Text { get; }
        public string? Art { get; }
        public string? FallbackArt { get; }
        public IReadOnlyCollection<ContractType> ContractTypes { get; }
        public int ContractsPerAward { get; }
        public int ContractXp { get; }
        public IReadOnlyList<LeveledTraitLevel> Levels { get; }
        public bool CriminalContracts { get; }
        public bool Mystery { get; }
        public bool Commander { get; }
        public IReadOnlyDictionary<string, int> Proofs { get; }
        public string? BlockedBy { get; }
        public string? MasteryDeed { get; }
        public int MasteryCount { get; }
        public string? MasteryHint { get; }
    }

    internal static class LeveledTraitDefinitions
    {
        public const string ElementName = "LeveledTrait";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "text", "art", "fallbackArt", "contractTypes", "contractsPerAward", "contractXp",
            "criminalContracts", "mystery", "commander", "proofs", "blockedBy", "masteryDeed", "masteryCount", "masteryHint",
        };

        public static void Load(XElement element, string file, LoadedPack pack, ContentSet set)
        {
            var line = ScriptParser.LineOf(element);
            var issues = new List<ContentIssue>();
            var id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            var mode = ContentMode.Replace;
            if (!EventDefinitions.CheckId(id, "<LeveledTrait>", "mypack:roadwise", file, line, issues)
                || !EventDefinitions.ReadMode(element, file, line, issues, ref mode))
            {
                set.AddIssues(issues);
                return;
            }

            var where = $"<LeveledTrait id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration && !KnownAttributes.Contains(a.Name.LocalName)))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
            }

            var template = mode == ContentMode.Remove ? null : Read(element, id, where, file, line, issues);
            set.AddIssues(issues);
            if (issues.All(i => i.IsWarning) && set.LeveledTraits.Apply(set, pack, id, mode, template, file, line))
            {
                pack.DefinitionCount++;
            }
        }

        private static LeveledTraitTemplate Read(XElement element, string id, string where, string file, int line, List<ContentIssue> issues)
        {
            var name = EventDefinitions.Text(element, "name", where, file, line, issues) ?? string.Empty;
            var text = EventDefinitions.Text(element, "text", where, file, line, issues) ?? string.Empty;
            var types = new HashSet<ContractType>();
            var knownTypes = Enum.GetNames(typeof(ContractType));
            foreach (var token in (EventDefinitions.Attr(element, "contractTypes") ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!knownTypes.Contains(token, StringComparer.OrdinalIgnoreCase) || !Enum.TryParse(token, true, out ContractType type))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown contract type \"{token}\""));
                    continue;
                }

                types.Add(type);
            }

            var perAward = EventDefinitions.Int(element, "contractsPerAward", 4, 1, 1000, where, file, line, issues);
            var contractXp = EventDefinitions.Int(element, "contractXp", 30, 1, 100000, where, file, line, issues);
            var criminal = ReadBool(element, "criminalContracts", where, file, line, issues);
            var mystery = ReadBool(element, "mystery", where, file, line, issues);
            var commander = ReadBool(element, "commander", where, file, line, issues);
            var blockedBy = EventDefinitions.Attr(element, "blockedBy");
            if (blockedBy != null && (!ContentIds.IsValid(blockedBy) || blockedBy == id))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: blockedBy must name a different trait id"));
            }
            var proofs = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var token in (EventDefinitions.Attr(element, "proofs") ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split(':');
                if (parts.Length != 2 || !ScopeNames.IsValid(parts[0]) || !int.TryParse(parts[1], out var count)
                    || count < 0 || count > 20 || proofs.ContainsKey(parts[0]))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: invalid or repeated proof \"{token}\". Use name:count (0–20)"));
                    continue;
                }

                proofs.Add(parts[0], count);
            }

            var masteryDeed = EventDefinitions.Attr(element, "masteryDeed");
            var masteryCount = EventDefinitions.Int(element, "masteryCount", 0, 0, 20, where, file, line, issues);
            var masteryHint = EventDefinitions.Attr(element, "masteryHint");
            if ((masteryDeed != null && (!proofs.ContainsKey(masteryDeed) || masteryCount < 1))
                || (masteryDeed == null && masteryCount != 0))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: mastery requires a deed from proofs and a positive masteryCount"));
            }
            var levels = new List<LeveledTraitLevel>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName != "Level")
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: expected <Level>, got <{child.Name.LocalName}>"));
                    continue;
                }

                var xp = EventDefinitions.Int(child, "xp", 0, 1, 1000000, where, file, childLine, issues);
                if (xp <= 0 || (levels.Count > 0 && xp <= levels[levels.Count - 1].Xp))
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: each level needs an increasing positive XP threshold"));
                    continue;
                }

                levels.Add(new LeveledTraitLevel(xp, CampDefinitions.ReadModifiers(child, $"{where} at {xp} XP", file, issues, allowOthers: false)));
            }

            if (levels.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: needs at least one level"));
            }

            return new LeveledTraitTemplate(id, name, text, EventDefinitions.Attr(element, "art"), EventDefinitions.Attr(element, "fallbackArt"),
                types, perAward, contractXp, levels, criminal, mystery, commander, proofs, blockedBy, masteryDeed, masteryCount, masteryHint);
        }

        private static bool ReadBool(XElement element, string attribute, string where, string file, int line, List<ContentIssue> issues)
        {
            var value = EventDefinitions.Attr(element, attribute);
            if (value == null || value == "0")
            {
                return false;
            }

            if (value == "1" || value == "true")
            {
                return true;
            }

            if (value != "false")
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {attribute} must be a boolean"));
            }

            return false;
        }
    }
}
