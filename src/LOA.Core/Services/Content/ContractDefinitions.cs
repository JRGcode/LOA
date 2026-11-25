using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Contracts&gt; file: the work town notables offer on the contract board.
    /// <code>
    /// &lt;Contracts&gt;
    ///   &lt;Contract id="mypack:clear_the_road" type="clear_the_road" spawn="mypack:road_raiders"
    ///             title="{=mypack_contract_title}Clear the road to {VILLAGE}"
    ///             description="{=mypack_contract_description}..." [weight="10"] [days="12"]
    ///             [purposes="loa:mercenary loa:freebooter"] [setting="calradia"] [mode="replace|remove"]&gt;
    ///     &lt;Tier level="1" [renown="0"] gold="600" [prestige="50"] [relation="5"] [failRelation="-5"] parties="2-3"/&gt;
    ///   &lt;/Contract&gt;
    /// &lt;/Contracts&gt;
    /// </code>
    /// Contracts can't be merged: replace the whole contract. The spawn id is checked when the board offers it,
    /// as spawns may load after contracts.
    /// </summary>
    internal static class ContractDefinitions
    {
        public const string RootElement = "Contracts";
        public const string ContractElement = "Contract";
        public const string TierElement = "Tier";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "type", "spawn", "title", "description", "weight", "days", "purposes", "setting",
        };

        private static readonly HashSet<string> KnownTierAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "level", "renown", "gold", "prestige", "relation", "failRelation", "parties",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var name = element.Name.LocalName;
                if (name != ContractElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{ContractElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var template = Read(element, file, line, issues, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.Contracts.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        /// <summary>Reads a type name as content writes it.</summary>
        public static bool TryType(string text, out ContractType type)
        {
            switch (text)
            {
                case "clear_the_road": type = ContractType.ClearTheRoad; return true;
                default: type = ContractType.ClearTheRoad; return false;
            }
        }

        private static ContractTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;

            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, "<Contract> needs an id, e.g. id=\"mypack:clear_the_road\""));
                return null;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"mypack:clear_the_road\""));
                id = string.Empty;
                return null;
            }

            var where = $"<Contract id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var modeText = Attr(element, "mode");
            switch (modeText)
            {
                case null:
                case "replace":
                    break;
                case "remove":
                    mode = ContentMode.Remove;
                    return null;
                default:
                    issues.Add(new ContentIssue(file, line, $"mode=\"{modeText}\" must be replace or remove"));
                    return null;
            }

            var type = ContractType.ClearTheRoad;
            var typeText = Attr(element, "type");
            if (typeText == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs a type. This version knows clear_the_road"));
            }
            else if (!TryType(typeText, out type))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: type=\"{typeText}\" is not a contract type this version knows. It knows clear_the_road"));
            }

            var spawn = Attr(element, "spawn");
            if (spawn == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs spawn=\"...\", the spawn template its parties come from"));
            }
            else if (!ContentIds.IsValid(spawn))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: spawn=\"{spawn}\" must be a spawn id, e.g. \"loa:road_raiders\""));
            }

            var title = Text(element, "title", where, file, line, issues);
            var description = Text(element, "description", where, file, line, issues);

            var weight = ReadInt(element, "weight", ContractTemplate.DefaultWeight, 1, 1000, where, file, line, issues);
            var days = ReadFloat(element, "days", ContractTemplate.DefaultDays, 1f, 120f, where, file, line, issues);

            var purposes = new List<string>();
            foreach (var purpose in (Attr(element, "purposes") ?? string.Empty).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (ContentIds.IsValid(purpose))
                {
                    purposes.Add(purpose);
                }
                else
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: purposes holds \"{purpose}\", which is not a purpose id, e.g. \"loa:mercenary\""));
                }
            }

            var tiers = new List<ContractTier>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName != TierElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"<{child.Name.LocalName}> can't go in <{ContractElement}>. Use <{TierElement}>"));
                    continue;
                }

                var tier = ReadTier(child, where, file, childLine, issues);
                if (tier == null)
                {
                    continue;
                }

                if (tiers.Any(t => t.Level == tier.Level))
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where} has tier {tier.Level} twice"));
                    continue;
                }

                tiers.Add(tier);
            }

            if (tiers.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <Tier level=\"1\" gold=\"...\" parties=\"...\"/>"));
            }

            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            return new ContractTemplate(id, type, title!, description!, spawn!, weight, days, purposes, tiers, Attr(element, "setting"), file, line);
        }

        private static ContractTier? ReadTier(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            var count = issues.Count;
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownTierAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: <Tier> has an unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var tierWhere = $"{where} <Tier>";
            if (Attr(element, "level") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere} needs level=\"1\" to \"{ContractTemplate.MaxTierLevel}\""));
            }

            if (Attr(element, "gold") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere} needs gold=\"...\""));
            }

            var level = ReadInt(element, "level", 1, 1, ContractTemplate.MaxTierLevel, tierWhere, file, line, issues);
            var renown = ReadInt(element, "renown", 0, 0, 100000, tierWhere, file, line, issues);
            var gold = ReadInt(element, "gold", 0, 0, 1000000, tierWhere, file, line, issues);
            var prestige = ReadInt(element, "prestige", 0, 0, 10000, tierWhere, file, line, issues);
            var relation = ReadInt(element, "relation", 0, 0, 100, tierWhere, file, line, issues);
            var failRelation = ReadInt(element, "failRelation", 0, -100, 0, tierWhere, file, line, issues);

            var minParties = 0;
            var maxParties = 0;
            var partiesText = Attr(element, "parties");
            if (partiesText == null)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere} needs parties=\"2\" or parties=\"2-3\""));
            }
            else if (!TryRange(partiesText, out minParties, out maxParties) || minParties < 1 || maxParties > ContractTemplate.MaxParties || minParties > maxParties)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere}: parties=\"{partiesText}\" must be a number or a range like 2-3, from 1 to {ContractTemplate.MaxParties}"));
            }

            return issues.Count > count && issues.Skip(count).Any(i => !i.IsWarning)
                ? null
                : new ContractTier(level, renown, gold, prestige, relation, failRelation, minParties, maxParties);
        }

        private static bool TryRange(string text, out int min, out int max)
        {
            var dash = text.IndexOf('-');
            if (dash < 0)
            {
                var ok = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out min);
                max = min;
                return ok;
            }

            max = 0;
            return int.TryParse(text.Substring(0, dash), NumberStyles.Integer, CultureInfo.InvariantCulture, out min)
                && int.TryParse(text.Substring(dash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out max);
        }

        private static string? Text(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs {name}=\"...\""));
                return null;
            }

            if (!text.StartsWith("{=", StringComparison.Ordinal))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name} should have a text id so it can be translated, e.g. {name}=\"{{=mypack_contract_{name}}}{text}\"", isWarning: true));
            }

            return text;
        }

        private static int ReadInt(XElement element, string name, int fallback, int min, int max, string where, string file, int line, List<ContentIssue> issues)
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

        private static float ReadFloat(XElement element, string name, float fallback, float min, float max, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                return fallback;
            }

            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || value < min || value > max)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name}=\"{text}\" must be a number from {min.ToString(CultureInfo.InvariantCulture)} to {max.ToString(CultureInfo.InvariantCulture)}"));
                return fallback;
            }

            return value;
        }

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
