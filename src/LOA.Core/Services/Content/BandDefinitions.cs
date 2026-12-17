using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Bands&gt; file: the band templates heroes recruit from the camp and rewards hand out.
    /// <code>
    /// &lt;Bands&gt;
    ///   &lt;Band id="mypack:legionaries" troop="troop:imperial_legionary" size="8"
    ///         [recruitable="true|false"] [cultures="empire vlandia|any"]
    ///         [name="{=mypack_band_legionaries}Legionaries"] [optional="true|false"] [setting="calradia"] [mode="replace|remove"]/&gt;
    /// &lt;/Bands&gt;
    /// </code>
    /// Bands can't be merged: replace the whole band instead. Troop ids are checked once every pack has loaded;
    /// an optional band (a DLC's or another mod's troop) whose troop is missing is skipped quietly.
    /// </summary>
    internal static class BandDefinitions
    {
        public const string RootElement = "Bands";
        public const string BandElement = "Band";
        public const string AutoElement = "AutoBands";

        private const string TroopPrefix = "troop:";
        private const string CulturePrefix = "culture:";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "troop", "size", "recruitable", "cultures", "name", "setting", "optional", "bandit", "group",
        };

        private static readonly HashSet<string> AutoAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "recruitable", "minTier", "maxTier", "sizes", "occupations", "cultures", "exclude", "setting",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var name = element.Name.LocalName;
                if (name == AutoElement)
                {
                    var autoIssues = new List<ContentIssue>();
                    var rule = ReadAuto(element, file, line, autoIssues, out var ruleId, out var ruleMode);
                    set.AddIssues(autoIssues);
                    if (ruleId.Length > 0 && (rule != null || ruleMode == ContentMode.Remove) && !autoIssues.Any(i => !i.IsWarning)
                        && set.AutoBandRules.Apply(set, pack, ruleId, ruleMode, rule, file, line))
                    {
                        pack.DefinitionCount++;
                    }

                    continue;
                }

                if (name != BandElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{BandElement}> or <{AutoElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var template = Read(element, file, line, issues, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.Bands.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private static BandTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;

            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, "<Band> needs an id, e.g. id=\"mypack:legionaries\""));
                return null;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"mypack:legionaries\""));
                id = string.Empty;
                return null;
            }

            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: unknown attribute {attribute.Name.LocalName}"));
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
                    issues.Add(new ContentIssue(file, line, $"mode=\"{modeText}\" must be replace or remove"));
                    return null;
            }

            var troop = Attr(element, "troop");
            if (troop == null)
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\"> needs a troop, e.g. troop=\"troop:imperial_legionary\""));
            }
            else if (troop.StartsWith(TroopPrefix, StringComparison.Ordinal))
            {
                troop = troop.Substring(TroopPrefix.Length);
            }

            if (troop != null && troop.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: troop=\"troop:\" names no troop"));
            }

            var size = 0;
            var sizeText = Attr(element, "size");
            if (sizeText == null)
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\"> needs a size, from {BandTemplate.MinSize} to {BandTemplate.MaxSize}"));
            }
            else if (!int.TryParse(sizeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out size)
                || size < BandTemplate.MinSize || size > BandTemplate.MaxSize)
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: size=\"{sizeText}\" must be a whole number from {BandTemplate.MinSize} to {BandTemplate.MaxSize}"));
            }

            var recruitable = true;
            var recruitableText = Attr(element, "recruitable");
            if (recruitableText != null && !bool.TryParse(recruitableText, out recruitable))
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: recruitable=\"{recruitableText}\" must be true or false"));
            }

            var bandit = false;
            var banditText = Attr(element, "bandit");
            if (banditText != null && !bool.TryParse(banditText, out bandit))
            {
                issues.Add(new ContentIssue(file, line, $"<Band id={id}>: bandit must be true or false"));
            }

            var optional = false;
            var optionalText = Attr(element, "optional");
            if (optionalText != null && !bool.TryParse(optionalText, out optional))
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: optional=\"{optionalText}\" must be true or false"));
            }

            var cultures = new List<string>();
            var culturesText = Attr(element, "cultures");
            if (culturesText != null)
            {
                foreach (var part in culturesText.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var culture = part.StartsWith(CulturePrefix, StringComparison.Ordinal) ? part.Substring(CulturePrefix.Length) : part;
                    if (culture.Length > 0 && !cultures.Contains(culture))
                    {
                        cultures.Add(culture);
                    }
                }

                if (cultures.Count == 0)
                {
                    issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: cultures is empty. Leave it out to use the troop's own culture", isWarning: true));
                }
            }

            var displayName = Attr(element, "name");
            if (displayName != null && !displayName.StartsWith("{=", StringComparison.Ordinal))
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: name should have a text id so it can be translated, e.g. name=\"{{=mypack_band_name}}{displayName}\"", isWarning: true));
            }

            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            var group = Attr(element, "group");
            if (group != null && !IsGroupName(group))
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: group=\"{group}\" must be lower case letters, digits and underscores"));
                group = null;
            }

            return new BandTemplate(id, troop!, size, recruitable, cultures, displayName, Attr(element, "setting"), file, line, optional, bandit, group);
        }

        private static AutoBandRule? ReadAuto(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;
            if (id.Length == 0 || !ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"<{AutoElement}> needs an id, namespace:name in lower case with underscores, e.g. id=\"mypack:every_troop\""));
                id = string.Empty;
                return null;
            }

            var where = $"<{AutoElement} id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!AutoAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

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

            var recruitable = true;
            var recruitableText = Attr(element, "recruitable");
            if (recruitableText != null && !bool.TryParse(recruitableText, out recruitable))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: recruitable=\"{recruitableText}\" must be true or false"));
            }

            int Tier(string name, int fallback)
            {
                var text = Attr(element, name);
                if (text == null)
                {
                    return fallback;
                }

                if (!AutoBands.TryInt(text, out var value) || value < 0 || value > 10)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: {name}=\"{text}\" must be a whole number from 0 to 10"));
                }

                return value;
            }

            var minTier = Tier("minTier", 1);
            var maxTier = Tier("maxTier", 10);
            if (minTier > maxTier)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: minTier ({minTier}) is above maxTier ({maxTier})"));
            }

            var sizes = new List<int>();
            var sizesText = Attr(element, "sizes");
            if (sizesText != null)
            {
                foreach (var part in sizesText.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!AutoBands.TryInt(part, out var size) || size < BandTemplate.MinSize || size > BandTemplate.MaxSize)
                    {
                        issues.Add(new ContentIssue(file, line, $"{where}: sizes has \"{part}\"; each size must be a whole number from {BandTemplate.MinSize} to {BandTemplate.MaxSize}"));
                        break;
                    }

                    sizes.Add(size);
                }
            }

            return issues.Any(i => !i.IsWarning) ? null : new AutoBandRule(id, recruitable, minTier, maxTier, sizes,
                AutoBands.ReadList(Attr(element, "occupations"), string.Empty, lowerCase: true),
                AutoBands.ReadList(Attr(element, "cultures"), CulturePrefix),
                AutoBands.ReadList(Attr(element, "exclude"), TroopPrefix),
                Attr(element, "setting"), file, line);
        }

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        /// <summary>A band group name: lower case letters, digits and underscores, such as "caravan".</summary>
        public static bool IsGroupName(string? group) =>
            !string.IsNullOrEmpty(group) && group!.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_');
    }
}
