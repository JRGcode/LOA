using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Rewards&gt; file: the weighted tables reward picks draw from (C11).
    /// <code>
    /// &lt;Rewards&gt;
    ///   &lt;RewardTable id="mypack:small_job" [setting="calradia"] [mode="replace|merge|remove"]&gt;
    ///     &lt;Reward kind="gold" min="500" max="1000" [weight="10"]/&gt;
    ///     &lt;Reward kind="prestige" min="50" max="100"/&gt;
    ///     &lt;Reward kind="band" band="loa:sturgian_warrior"/&gt;
    ///     &lt;Reward kind="bonus" stat="party_speed" value="10%" days="30"/&gt;
    ///     &lt;Reward kind="skill" skill="Throwing|any" min="15" [max="15"]/&gt;
    ///     &lt;Reward kind="attribute|focus" min="1" [max="1"]/&gt;
    ///   &lt;/RewardTable&gt;
    /// &lt;/Rewards&gt;
    /// </code>
    /// Merge adds the new entries to an earlier table. Band ids, skills and stats are checked when a pick is
    /// drawn, as the game has them then; an entry that can't be given is left out of that pick.
    /// </summary>
    internal static class RewardDefinitions
    {
        public const string RootElement = "Rewards";
        public const string TableElement = "RewardTable";
        public const string RewardElement = "Reward";

        /// <summary>Most entries in one table.</summary>
        public const int MaxEntries = 50;

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal) { "id", "mode", "setting" };

        private static readonly HashSet<string> KnownRewardAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "kind", "weight", "min", "max", "band", "skill", "stat", "value", "days", "artifact", "gear", "item",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var name = element.Name.LocalName;
                if (name != TableElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{TableElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var table = Read(element, file, line, issues, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (table == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.RewardTables.Apply(set, pack, id, mode, table, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        /// <summary>Merge appends the added table's entries after the existing ones.</summary>
        internal static RewardTable Merge(RewardTable existing, RewardTable added) =>
            new RewardTable(existing.Id, existing.Entries.Concat(added.Entries).Take(MaxEntries).ToList(), existing.Setting, existing.File, existing.Line);

        private static RewardTable? Read(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;
            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"<{TableElement}> needs an id, e.g. id=\"mypack:small_job\""));
                return null;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"mypack:small_job\""));
                id = string.Empty;
                return null;
            }

            var where = $"reward table {id}";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where} has an unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var modeText = Attr(element, "mode");
            switch (modeText)
            {
                case null:
                case "replace":
                    break;
                case "merge":
                    mode = ContentMode.Merge;
                    break;
                case "remove":
                    mode = ContentMode.Remove;
                    return null;
                default:
                    issues.Add(new ContentIssue(file, line, $"{where}: mode=\"{modeText}\" must be replace, merge or remove"));
                    return null;
            }

            var entries = new List<RewardEntry>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName != RewardElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"<{child.Name.LocalName}> can't go in <{TableElement}>. Use <{RewardElement}>"));
                    continue;
                }

                var entry = ReadEntry(child, where, file, childLine, issues);
                if (entry != null)
                {
                    entries.Add(entry);
                }
            }

            if (entries.Count > MaxEntries)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has {entries.Count} rewards; the most is {MaxEntries}"));
                return null;
            }

            if (entries.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <{RewardElement} kind=\"gold\" min=\"500\" max=\"1000\"/>"));
                return null;
            }

            return new RewardTable(id, entries, Attr(element, "setting"), file, line);
        }

        private static RewardEntry? ReadEntry(XElement element, string tableWhere, string file, int line, List<ContentIssue> issues)
        {
            var count = issues.Count;
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownRewardAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{tableWhere}: <{RewardElement}> has an unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var kindText = Attr(element, "kind");
            if (!TryKind(kindText, out var kind))
            {
                issues.Add(new ContentIssue(file, line, $"{tableWhere}: <{RewardElement}> needs kind=\"gold|prestige|band|bonus|skill|attribute|focus\"{(kindText == null ? string.Empty : $", not \"{kindText}\"")}"));
                return null;
            }

            var where = $"{tableWhere} <{RewardElement} kind=\"{kindText}\">";
            var weight = ReadInt(element, "weight", 1, 1, 1000, where, file, line, issues);
            string? id = null;
            var min = 0;
            var max = 0;
            var value = 0f;
            var percent = false;
            var days = 0f;

            switch (kind)
            {
                case RewardKind.Gold:
                    ReadAmount(element, 1, 100000, where, file, line, issues, out min, out max);
                    break;
                case RewardKind.Prestige:
                    ReadAmount(element, 1, 10000, where, file, line, issues, out min, out max);
                    break;
                case RewardKind.Skill:
                    id = Require(element, "skill", where, file, line, issues);
                    ReadAmount(element, 1, 100, where, file, line, issues, out min, out max);
                    break;
                case RewardKind.Attribute:
                case RewardKind.Focus:
                    ReadAmount(element, 1, 5, where, file, line, issues, out min, out max);
                    break;
                case RewardKind.Artifact:
                    id = Require(element, "artifact", where, file, line, issues);
                    if (id != null && !ContentIds.IsValid(id))
                    {
                        issues.Add(new ContentIssue(file, line, $"{where}: artifact=\"{id}\" must be an artifact id, e.g. \"loa:wolf_helm\""));
                    }

                    break;
                case RewardKind.Band:
                    id = Require(element, "band", where, file, line, issues);
                    if (id != null && !ContentIds.IsValid(id))
                    {
                        issues.Add(new ContentIssue(file, line, $"{where}: band=\"{id}\" must be a band id, e.g. \"loa:sturgian_warrior\""));
                    }

                    break;
                case RewardKind.Gear:
                    id = Require(element, "gear", where, file, line, issues);
                    if (id != null && !LOA.Systems.Rewards.GearSlots.All.Contains(id))
                    {
                        issues.Add(new ContentIssue(file, line, $"{where}: gear=\"{id}\" must be one of {string.Join(", ", LOA.Systems.Rewards.GearSlots.All)}"));
                    }

                    ReadAmount(element, 1, LOA.Systems.Rewards.GearSlots.MaxTier, where, file, line, issues, out min, out max);
                    break;
                case RewardKind.Item:
                    id = Require(element, "item", where, file, line, issues);
                    if (id != null && !id.StartsWith("item:", StringComparison.Ordinal))
                    {
                        issues.Add(new ContentIssue(file, line, $"{where}: item=\"{id}\" must be a game item, e.g. \"item:grain\""));
                    }

                    id = id?.Substring(Math.Min(id.Length, "item:".Length));
                    ReadAmount(element, 1, 1000, where, file, line, issues, out min, out max);
                    break;
                case RewardKind.Bonus:
                    id = Require(element, "stat", where, file, line, issues);
                    ReadBonusValue(element, where, file, line, issues, out value, out percent);
                    if (Attr(element, "days") == null)
                    {
                        issues.Add(new ContentIssue(file, line, $"{where} needs days=\"30\": reward bonuses don't last forever"));
                    }

                    days = ReadFloat(element, "days", 0f, 1f, 365f, where, file, line, issues);
                    break;
            }

            if (kind != RewardKind.Skill && Attr(element, "skill") != null
                || kind != RewardKind.Band && Attr(element, "band") != null
                || kind != RewardKind.Artifact && Attr(element, "artifact") != null
                || kind != RewardKind.Gear && Attr(element, "gear") != null
                || kind != RewardKind.Item && Attr(element, "item") != null
                || kind != RewardKind.Bonus && (Attr(element, "stat") != null || Attr(element, "value") != null || Attr(element, "days") != null)
                || (kind == RewardKind.Band || kind == RewardKind.Bonus || kind == RewardKind.Artifact) && (Attr(element, "min") != null || Attr(element, "max") != null))
            {
                issues.Add(new ContentIssue(file, line, $"{where} has an attribute that kind doesn't take", isWarning: true));
            }

            return issues.Count > count && issues.Skip(count).Any(i => !i.IsWarning)
                ? null
                : new RewardEntry(kind, weight, min, max, id, value, percent, days, line);
        }

        internal static bool TryKind(string? text, out RewardKind kind)
        {
            switch (text)
            {
                case "gold": kind = RewardKind.Gold; return true;
                case "prestige": kind = RewardKind.Prestige; return true;
                case "band": kind = RewardKind.Band; return true;
                case "bonus": kind = RewardKind.Bonus; return true;
                case "skill": kind = RewardKind.Skill; return true;
                case "attribute": kind = RewardKind.Attribute; return true;
                case "focus": kind = RewardKind.Focus; return true;
                case "artifact": kind = RewardKind.Artifact; return true;
                case "gear": kind = RewardKind.Gear; return true;
                case "item": kind = RewardKind.Item; return true;
                default: kind = RewardKind.Gold; return false;
            }
        }

        /// <summary>min is required; max defaults to min and may not be below it.</summary>
        private static void ReadAmount(XElement element, int low, int high, string where, string file, int line, List<ContentIssue> issues, out int min, out int max)
        {
            if (Attr(element, "min") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs min=\"...\" (and max=\"...\" for a range)"));
            }

            min = ReadInt(element, "min", low, low, high, where, file, line, issues);
            max = ReadInt(element, "max", min, low, high, where, file, line, issues);
            if (max < min)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: max=\"{max}\" is below min=\"{min}\""));
            }
        }

        private static void ReadBonusValue(XElement element, string where, string file, int line, List<ContentIssue> issues, out float value, out bool percent)
        {
            value = 0f;
            percent = false;
            var text = Require(element, "value", where, file, line, issues);
            if (text == null)
            {
                return;
            }

            if (text.EndsWith("%", StringComparison.Ordinal))
            {
                percent = true;
                text = text.Substring(0, text.Length - 1);
            }

            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || float.IsNaN(value) || float.IsInfinity(value) || value == 0f)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: value must be a number other than 0, or a number followed by %, e.g. value=\"10%\""));
                value = 0f;
                return;
            }

            if (percent)
            {
                value /= 100f;
            }
        }

        private static string? Require(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs {name}=\"...\""));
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
