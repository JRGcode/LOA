using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Bands&gt; file: the band templates the market sells and rewards hand out.
    /// <code>
    /// &lt;Bands&gt;
    ///   &lt;Band id="mypack:legionaries" troop="troop:imperial_legionary" size="8"
    ///         [market="true|false"] [weight="10"] [cultures="empire vlandia|any"]
    ///         [name="{=mypack_band_legionaries}Legionaries"] [setting="calradia"] [mode="replace|remove"]/&gt;
    /// &lt;/Bands&gt;
    /// </code>
    /// Bands can't be merged: replace the whole band instead. Troop ids are checked once every pack has loaded.
    /// </summary>
    internal static class BandDefinitions
    {
        public const string RootElement = "Bands";
        public const string BandElement = "Band";

        private const string TroopPrefix = "troop:";
        private const string CulturePrefix = "culture:";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "troop", "size", "market", "weight", "cultures", "name", "setting",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var name = element.Name.LocalName;
                if (name != BandElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{BandElement}>"));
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

            var market = true;
            var marketText = Attr(element, "market");
            if (marketText != null && !bool.TryParse(marketText, out market))
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: market=\"{marketText}\" must be true or false"));
            }

            var weight = BandTemplate.DefaultWeight;
            var weightText = Attr(element, "weight");
            if (weightText != null && (!int.TryParse(weightText, NumberStyles.Integer, CultureInfo.InvariantCulture, out weight) || weight < 0))
            {
                issues.Add(new ContentIssue(file, line, $"<Band id=\"{id}\">: weight=\"{weightText}\" must be a whole number, 0 or more"));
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

            return new BandTemplate(id, troop!, size, market, weight, cultures, displayName, Attr(element, "setting"), file, line);
        }

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
