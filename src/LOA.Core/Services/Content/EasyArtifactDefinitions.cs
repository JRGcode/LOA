using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Batch 4 note 4: a short way to add unique artifacts. Each entry becomes the same unique artifact a full
    /// &lt;Artifacts&gt; file makes, so everything else (granting, the camp screen, saving) treats them alike.
    /// <code>
    /// &lt;EasyArtifacts&gt;
    ///   &lt;Artifact name="The Silver Horn" slot="trinket" [rarity="famed"] [culture="vlandia"] [id="mypack:silver_horn"]
    ///             [description="..."] [story="..."] [art="MyMod/GUI/Art/horn"] [item="item_id"] [setting="calradia"]&gt;
    ///     &lt;Bonus stat="party_morale" value="+8"/&gt;    a plain number is added to the stat
    ///     &lt;Bonus stat="party_speed" value="+4%"/&gt;    a number with % raises it by that percentage
    ///   &lt;/Artifact&gt;
    /// &lt;/EasyArtifacts&gt;
    /// </code>
    /// The id is the pack's id and the name in lower case ("mypack:silver_horn", dropping a leading "The").
    /// Plain text gets a text id made from the artifact's id, so it can still be translated:
    /// <c>{=mypack_artifact_silver_horn_name}The Silver Horn</c>. Text that already starts with <c>{=</c> is kept.
    /// The slot word picks LOA's artifact type for that slot; <c>type=</c> names any other type instead.
    /// </summary>
    internal static class EasyArtifactDefinitions
    {
        public const string RootElement = "EasyArtifacts";
        public const string ArtifactElement = "Artifact";
        public const string BonusElement = "Bonus";

        /// <summary>The rarity when none is given: unique pieces are famed unless said otherwise.</summary>
        public const ArtifactRarity DefaultRarity = ArtifactRarity.Famed;

        /// <summary>Slot words, with their everyday spellings, and LOA's type for each slot.</summary>
        internal static readonly IReadOnlyDictionary<string, string> SlotTypes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["helmet"] = "loa:helm",
            ["helm"] = "loa:helm",
            ["head"] = "loa:helm",
            ["armour"] = "loa:armour",
            ["armor"] = "loa:armour",
            ["torso"] = "loa:armour",
            ["shoulders"] = "loa:shoulder_mantle",
            ["arms"] = "loa:arm_guards",
            ["legs"] = "loa:leg_guards",
            ["weapon"] = "loa:blade",
            ["regalia"] = "loa:circlet",
            ["trinket"] = "loa:charm",
            ["banner"] = "loa:standard",
            ["war_table"] = "loa:war_table",
            ["reliquary"] = "loa:reliquary",
            ["trophy_rack"] = "loa:trophy_rack",
            ["figurehead"] = "loa:figurehead",
        };

        private static readonly HashSet<string> KnownStats = new HashSet<string>(StatCatalog.Defaults.Select(s => s.Key), StringComparer.Ordinal);

        private static readonly HashSet<string> ArtifactAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "name", "slot", "type", "rarity", "culture", "description", "story", "item", "art", "setting",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var issues = new List<ContentIssue>();
                if (element.Name.LocalName != ArtifactElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{ArtifactElement}>"));
                    continue;
                }

                var artifact = Read(element, pack.Id, file, line, issues, out var id);
                ArtifactDefinitions.Apply(set, set.Artifacts, pack, id, ContentMode.Replace, artifact, file, line, issues);
            }
        }

        internal static ArtifactTemplate? Read(XElement element, string packId, string file, int line, List<ContentIssue> issues, out string id)
        {
            id = string.Empty;
            var name = Attr(element, "name");
            if (name == null)
            {
                issues.Add(new ContentIssue(file, line, $"<{ArtifactElement}> needs a name, e.g. name=\"The Silver Horn\""));
                return null;
            }

            id = Attr(element, "id") ?? (Slug(name) is var slug && slug.Length > 0 ? packId + ":" + slug : string.Empty);
            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, id.Length == 0
                    ? $"artifact \"{name}\": no id can be made from its name. Give it one, e.g. id=\"{packId}:silver_horn\""
                    : $"artifact \"{name}\": id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"{packId}:silver_horn\""));
                id = string.Empty;
                return null;
            }

            var where = $"artifact {id}";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!ArtifactAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where} has an unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var type = Attr(element, "type");
            var slot = Attr(element, "slot");
            if (type != null)
            {
                if (!ContentIds.IsValid(type))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: type=\"{type}\" must be an artifact type's id, such as \"loa:charm\""));
                    return null;
                }
            }
            else if (slot == null || !SlotTypes.TryGetValue(slot.ToLowerInvariant(), out type))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: slot=\"{slot}\" must be one of {string.Join(", ", ArtifactSlots.All)}"));
                return null;
            }

            var rarity = DefaultRarity;
            var rarityText = Attr(element, "rarity");
            if (rarityText != null && !ArtifactRarities.TryParse(rarityText.ToLowerInvariant(), out rarity))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: rarity=\"{rarityText}\" must be {string.Join(", ", ArtifactRarities.All.Select(ArtifactRarities.Name))}"));
                return null;
            }

            var culture = Attr(element, "culture")?.ToLowerInvariant();
            if (culture != null && !culture.All(c => char.IsLetterOrDigit(c) || c == '_'))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: culture=\"{culture}\" must be the game's culture id, such as \"battania\"", isWarning: true));
                culture = null;
            }

            var item = Attr(element, "item");
            if (item != null && !item.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-'))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: item=\"{item}\" must be the game's item id, such as \"battania_helmet_a\"", isWarning: true));
                item = null;
            }

            var bonuses = ReadBonuses(element, where, file, issues);
            if (bonuses.Count > ArtifactDefinitions.MaxRolls)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has {bonuses.Count} bonuses; the most is {ArtifactDefinitions.MaxRolls}"));
                return null;
            }

            var art = ContentArt.Read(element, where, file, line, issues);
            var colon = id.IndexOf(':');
            var textId = id.Substring(0, colon) + "_artifact_" + id.Substring(colon + 1) + "_";
            return new ArtifactTemplate(id, type!, rarity, culture, Text(name, textId + "name"), Text(Attr(element, "description"), textId + "description"),
                item, art, bonuses, Attr(element, "setting"), file, line, Text(Attr(element, "story"), textId + "story"));
        }

        /// <summary>
        /// "+8" or "8" is a flat amount added to the stat; "+4%" or "-6%" is a percentage. Returns false when the
        /// text is neither.
        /// </summary>
        internal static bool TryParseValue(string? text, out float value, out ModifierKind kind)
        {
            value = 0f;
            kind = ModifierKind.Flat;
            if (text == null)
            {
                return false;
            }

            var number = text.Trim();
            if (number.EndsWith("%", StringComparison.Ordinal))
            {
                kind = ModifierKind.Percent;
                number = number.Substring(0, number.Length - 1).TrimEnd();
            }

            if (!float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || float.IsNaN(value) || float.IsInfinity(value))
            {
                return false;
            }

            if (kind == ModifierKind.Percent)
            {
                value /= 100f;
            }

            return true;
        }

        /// <summary>The id part made from a name: "The Silver Horn" is "silver_horn".</summary>
        internal static string Slug(string name)
        {
            var text = StripTextId(name).ToLowerInvariant();
            var slug = new StringBuilder();
            foreach (var c in text)
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    slug.Append(c);
                }
                else if (slug.Length > 0 && slug[slug.Length - 1] != '_')
                {
                    slug.Append('_');
                }
            }

            var result = slug.ToString().TrimEnd('_');
            return result.StartsWith("the_", StringComparison.Ordinal) ? result.Substring(4) : result;
        }

        /// <summary>Gives plain text a text id; text that already has one is kept as it is.</summary>
        internal static string? Text(string? text, string textId) =>
            text == null ? null : text.StartsWith("{=", StringComparison.Ordinal) ? text : "{=" + textId + "}" + text;

        private static string StripTextId(string text)
        {
            if (!text.StartsWith("{=", StringComparison.Ordinal))
            {
                return text;
            }

            var close = text.IndexOf('}');
            return close < 0 ? text : text.Substring(close + 1);
        }

        private static List<CampModifier> ReadBonuses(XElement parent, string where, string file, List<ContentIssue> issues)
        {
            var bonuses = new List<CampModifier>();
            foreach (var child in parent.Elements())
            {
                var line = ScriptParser.LineOf(child);
                if (child.Name.LocalName != BonusElement)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: <{child.Name.LocalName}> can't go here. Use <{BonusElement} stat=\"party_speed\" value=\"+4%\"/>"));
                    continue;
                }

                foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    if (attribute.Name.LocalName != "stat" && attribute.Name.LocalName != "value")
                    {
                        issues.Add(new ContentIssue(file, line, $"{where} <{BonusElement}>: unknown attribute {attribute.Name.LocalName}"));
                    }
                }

                var stat = Attr(child, "stat");
                if (stat == null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{BonusElement}> needs a stat, e.g. stat=\"party_speed\""));
                    continue;
                }

                if (!KnownStats.Contains(stat))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: stat \"{stat}\" is not one this version of LOA reads, so it does nothing yet", isWarning: true));
                }

                var valueText = Attr(child, "value");
                if (!TryParseValue(valueText, out var value, out var kind))
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{BonusElement} stat=\"{stat}\">: value=\"{valueText}\" must be a number like \"+8\", or a percentage like \"+4%\""));
                    continue;
                }

                bonuses.Add(new CampModifier(stat, value, kind));
            }

            return bonuses;
        }

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
