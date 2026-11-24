using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Camp&gt; file: the camp's upgrades and the company purposes.
    /// <code>
    /// &lt;Camp&gt;
    ///   &lt;Upgrade id="mypack:wagons" name="{=..}Wagons" [description="{=..}.."] [order="10"] [setting="calradia"] [mode="replace|remove"]&gt;
    ///     &lt;Tier gold="1000" days="3"&gt;
    ///       &lt;Modifier stat="provisions_capacity" value="0.25" [kind="percent|flat"]/&gt;
    ///     &lt;/Tier&gt;
    ///   &lt;/Upgrade&gt;
    ///   &lt;Purpose id="mypack:mercenary" name="{=..}Mercenary" [description=".."] [contracts=".."] [upcoming="true"] [order="10"]&gt;
    ///     &lt;Modifier stat="band_recruit_cost" value="-0.15"/&gt;
    ///   &lt;/Purpose&gt;
    /// &lt;/Camp&gt;
    /// </code>
    /// Each tier lists the upgrade's whole effect at that tier. Upgrades and purposes can't be merged: replace
    /// the whole one instead. kind defaults to percent; unknown stats load with a warning, as a later version
    /// or another pack may read them.
    /// </summary>
    internal static class CampDefinitions
    {
        public const string RootElement = "Camp";
        public const string UpgradeElement = "Upgrade";
        public const string PurposeElement = "Purpose";
        public const string TierElement = "Tier";
        public const string ModifierElement = "Modifier";

        public const int DefaultOrder = 100;
        public const int MaxGold = 1000000;
        public const int MaxDays = 365;

        private static readonly HashSet<string> UpgradeAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "description", "order", "setting",
        };

        private static readonly HashSet<string> PurposeAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "description", "contracts", "upcoming", "order", "setting",
        };

        private static readonly HashSet<string> KnownStats = new HashSet<string>(StatCatalog.Defaults.Select(s => s.Key), StringComparer.Ordinal);

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var name = element.Name.LocalName;
                var issues = new List<ContentIssue>();
                bool applied;
                switch (name)
                {
                    case UpgradeElement:
                    {
                        var upgrade = ReadUpgrade(element, file, line, issues, out var id, out var mode);
                        set.AddIssues(issues);
                        applied = Usable(id, upgrade, mode, issues) && set.CampUpgrades.Apply(set, pack, id, mode, upgrade, file, line);
                        break;
                    }

                    case PurposeElement:
                    {
                        var purpose = ReadPurpose(element, file, line, issues, out var id, out var mode);
                        set.AddIssues(issues);
                        applied = Usable(id, purpose, mode, issues) && set.CampPurposes.Apply(set, pack, id, mode, purpose, file, line);
                        break;
                    }

                    default:
                        set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{UpgradeElement}> or <{PurposeElement}>"));
                        continue;
                }

                if (applied)
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private static bool Usable(string id, object? value, ContentMode mode, List<ContentIssue> issues) =>
            id.Length > 0 && (value != null || mode == ContentMode.Remove) && !issues.Any(i => !i.IsWarning);

        private static CampUpgradeTemplate? ReadUpgrade(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            if (!ReadHead(element, UpgradeElement, UpgradeAttributes, "mypack:wagons", file, line, issues, out id, out mode))
            {
                return null;
            }

            var label = $"<{UpgradeElement} id=\"{id}\">";
            var tiers = new List<CampTier>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName != TierElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{label}: <{child.Name.LocalName}> can't go here. Use <{TierElement}>"));
                    continue;
                }

                var tier = ReadTier(child, label, tiers.Count + 1, file, childLine, issues);
                if (tier != null)
                {
                    tiers.Add(tier);
                }
            }

            if (tiers.Count == 0 && !issues.Any(i => !i.IsWarning))
            {
                issues.Add(new ContentIssue(file, line, $"{label} needs at least one <{TierElement} gold=\"..\" days=\"..\">"));
            }
            else if (tiers.Count > CampUpgradeTemplate.MaxTiers)
            {
                issues.Add(new ContentIssue(file, line, $"{label} has {tiers.Count} tiers; the most is {CampUpgradeTemplate.MaxTiers}"));
            }

            var order = ReadOrder(element, label, file, line, issues);
            var name = ReadText(element, "name", label, "mypack_camp_wagons", file, line, issues);
            var description = ReadText(element, "description", label, "mypack_camp_wagons_text", file, line, issues);
            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            return new CampUpgradeTemplate(id, name, description, order, tiers, Attr(element, "setting"), file, line);
        }

        private static CampTier? ReadTier(XElement element, string label, int number, string file, int line, List<ContentIssue> issues)
        {
            var before = issues.Count(i => !i.IsWarning);
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                var attributeName = attribute.Name.LocalName;
                if (attributeName != "gold" && attributeName != "days")
                {
                    issues.Add(new ContentIssue(file, line, $"{label} tier {number}: unknown attribute {attributeName}"));
                }
            }

            var gold = ReadInt(element, "gold", 0, MaxGold, $"{label} tier {number}", file, line, issues);
            var days = ReadInt(element, "days", 0, MaxDays, $"{label} tier {number}", file, line, issues);
            var modifiers = ReadModifiers(element, $"{label} tier {number}", file, issues, allowOthers: false);
            if (modifiers.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{label} tier {number} grants nothing: add a <{ModifierElement}>", isWarning: true));
            }

            return issues.Count(i => !i.IsWarning) > before ? null : new CampTier(gold, days, modifiers);
        }

        private static CampPurposeTemplate? ReadPurpose(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            if (!ReadHead(element, PurposeElement, PurposeAttributes, "mypack:mercenary", file, line, issues, out id, out mode))
            {
                return null;
            }

            var label = $"<{PurposeElement} id=\"{id}\">";
            var upcoming = false;
            var upcomingText = Attr(element, "upcoming");
            if (upcomingText != null && !bool.TryParse(upcomingText, out upcoming))
            {
                issues.Add(new ContentIssue(file, line, $"{label}: upcoming=\"{upcomingText}\" must be true or false"));
            }

            var modifiers = ReadModifiers(element, label, file, issues, allowOthers: false);
            if (modifiers.Count == 0 && !upcoming)
            {
                issues.Add(new ContentIssue(file, line, $"{label} grants nothing: add a <{ModifierElement}>, or upcoming=\"true\" if its bonus comes later", isWarning: true));
            }

            var order = ReadOrder(element, label, file, line, issues);
            var name = ReadText(element, "name", label, "mypack_purpose_name", file, line, issues);
            var description = ReadText(element, "description", label, "mypack_purpose_text", file, line, issues);
            var contracts = ReadText(element, "contracts", label, "mypack_purpose_contracts", file, line, issues);
            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            return new CampPurposeTemplate(id, name, description, contracts, upcoming, order, modifiers, Attr(element, "setting"), file, line);
        }

        /// <summary>Reads id, mode and unknown attributes. False when there is nothing more to read.</summary>
        private static bool ReadHead(XElement element, string elementName, HashSet<string> known, string example, string file, int line,
            List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;
            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"<{elementName}> needs an id, e.g. id=\"{example}\""));
                return false;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"{example}\""));
                id = string.Empty;
                return false;
            }

            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!known.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"<{elementName} id=\"{id}\">: unknown attribute {attribute.Name.LocalName}"));
                }
            }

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

        private static List<CampModifier> ReadModifiers(XElement parent, string label, string file, List<ContentIssue> issues, bool allowOthers)
        {
            var modifiers = new List<CampModifier>();
            foreach (var child in parent.Elements())
            {
                var line = ScriptParser.LineOf(child);
                if (child.Name.LocalName != ModifierElement)
                {
                    if (!allowOthers)
                    {
                        issues.Add(new ContentIssue(file, line, $"{label}: <{child.Name.LocalName}> can't go here. Use <{ModifierElement}>"));
                    }

                    continue;
                }

                foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    var attributeName = attribute.Name.LocalName;
                    if (attributeName != "stat" && attributeName != "value" && attributeName != "kind")
                    {
                        issues.Add(new ContentIssue(file, line, $"{label} <{ModifierElement}>: unknown attribute {attributeName}"));
                    }
                }

                var stat = Attr(child, "stat");
                if (stat == null)
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{ModifierElement}> needs a stat, e.g. stat=\"party_speed\""));
                    continue;
                }

                if (!KnownStats.Contains(stat))
                {
                    issues.Add(new ContentIssue(file, line, $"{label}: stat \"{stat}\" is not one this version of LOA reads, so it does nothing yet", isWarning: true));
                }

                var valueText = Attr(child, "value");
                if (valueText == null || !float.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                    || float.IsNaN(value) || float.IsInfinity(value))
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{ModifierElement} stat=\"{stat}\">: value must be a number, e.g. value=\"0.10\" for +10%"));
                    continue;
                }

                var kind = ModifierKind.Percent;
                var kindText = Attr(child, "kind");
                if (kindText == "flat")
                {
                    kind = ModifierKind.Flat;
                }
                else if (kindText != null && kindText != "percent")
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{ModifierElement} stat=\"{stat}\">: kind=\"{kindText}\" must be percent or flat"));
                    continue;
                }

                modifiers.Add(new CampModifier(stat, value, kind));
            }

            return modifiers;
        }

        private static int ReadInt(XElement element, string attribute, int min, int max, string label, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, attribute);
            if (text == null)
            {
                issues.Add(new ContentIssue(file, line, $"{label} needs {attribute}, a whole number from {min} to {max}"));
                return 0;
            }

            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value < min || value > max)
            {
                issues.Add(new ContentIssue(file, line, $"{label}: {attribute}=\"{text}\" must be a whole number from {min} to {max}"));
                return 0;
            }

            return value;
        }

        private static int ReadOrder(XElement element, string label, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, "order");
            if (text == null)
            {
                return DefaultOrder;
            }

            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var order))
            {
                issues.Add(new ContentIssue(file, line, $"{label}: order=\"{text}\" must be a whole number", isWarning: true));
                return DefaultOrder;
            }

            return order;
        }

        private static string? ReadText(XElement element, string attribute, string label, string exampleId, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, attribute);
            if (text != null && !text.StartsWith("{=", StringComparison.Ordinal))
            {
                issues.Add(new ContentIssue(file, line, $"{label}: {attribute} should have a text id so it can be translated, e.g. {attribute}=\"{{={exampleId}}}{text}\"", isWarning: true));
            }

            return text;
        }

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
