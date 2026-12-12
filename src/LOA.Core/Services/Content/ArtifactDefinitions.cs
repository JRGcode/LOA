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
    /// Reads an &lt;Artifacts&gt; file (C12): artifact types, artifacts and the words generated names use.
    /// <code>
    /// &lt;Artifacts&gt;
    ///   &lt;ArtifactType id="mypack:war_banner" slot="banner" name="{=..}War banner" noun="{=..}Banner" [art=".."]&gt;
    ///     &lt;Roll stat="party_morale" min="3" max="6" kind="flat"/&gt;
    ///     &lt;Roll stat="party_speed" min="0.02" max="0.04"/&gt;
    ///   &lt;/ArtifactType&gt;
    ///   &lt;Artifact id="mypack:banner" type="mypack:war_banner" rarity="masterwork" [culture="battania"]
    ///             [name="{=..}The Oak Standard"] [description=".."] [story=".."] [item="item_id"] [art=".."] [setting="calradia"]&gt;
    ///     [&lt;Modifier stat="party_morale" value="8" kind="flat"/&gt;]
    ///   &lt;/Artifact&gt;
    ///   &lt;ArtifactNames id="mypack:battanian" culture="battania|any" [adjective="{=..}Battanian"] [mode="merge"]&gt;
    ///     &lt;Word text="{=..}Oak"/&gt;
    ///   &lt;/ArtifactNames&gt;
    /// &lt;/Artifacts&gt;
    /// </code>
    /// Types and artifacts can't be merged; name lists can, which adds words. An artifact whose type is missing
    /// once every pack has loaded is dropped (<see cref="DropBrokenArtifacts"/>).
    /// </summary>
    internal static class ArtifactDefinitions
    {
        public const string RootElement = "Artifacts";
        public const string TypeElement = "ArtifactType";
        public const string ArtifactElement = "Artifact";
        public const string NamesElement = "ArtifactNames";
        public const string EquipmentElement = "ArtifactEquipment";
        public const string RollElement = "Roll";
        public const string WordElement = "Word";

        /// <summary>Most rolls a type can have, and most fixed bonuses an artifact can have.</summary>
        public const int MaxRolls = 12;
        public const int MaxPoolRolls = 24;

        private static readonly HashSet<string> KnownStats = new HashSet<string>(StatCatalog.Defaults.Select(s => s.Key), StringComparer.Ordinal);

        private static readonly HashSet<string> TypeAttributes = new HashSet<string>(StringComparer.Ordinal) { "id", "mode", "slot", "name", "noun", "art", "setting", "value", "illustriousDescription", "forgeItems", "randomFinds", "weapon" };

        private static readonly HashSet<string> ArtifactAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "type", "rarity", "culture", "name", "description", "story", "item", "art", "fallbackArt", "setting", "forgeItems",
        };

        private static readonly HashSet<string> NamesAttributes = new HashSet<string>(StringComparer.Ordinal) { "id", "mode", "culture", "adjective" };
        private static readonly HashSet<string> EquipmentAttributes = new HashSet<string>(StringComparer.Ordinal) { "id", "name", "art" };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var issues = new List<ContentIssue>();
                switch (element.Name.LocalName)
                {
                    case TypeElement:
                    {
                        var type = ReadType(element, file, line, issues, out var id, out var mode);
                        Apply(set, set.ArtifactTypes, pack, id, mode, type, file, line, issues);
                        break;
                    }

                    case ArtifactElement:
                    {
                        var artifact = ReadArtifact(element, file, line, issues, out var id, out var mode);
                        Apply(set, set.Artifacts, pack, id, mode, artifact, file, line, issues);
                        break;
                    }

                    case NamesElement:
                    {
                        var names = ReadNames(element, file, line, issues, out var id, out var mode);
                        Apply(set, set.ArtifactNames, pack, id, mode, names, file, line, issues);
                        break;
                    }

                    case ArtifactCommissionDefinitions.ElementName:
                        ArtifactCommissionDefinitions.Load(element, file, line, pack, set);
                        break;

                    case EquipmentElement:
                        if (ReadHeader(element, EquipmentElement, EquipmentAttributes, file, line, issues, out _, out _, canMerge: false))
                        {
                            var silhouette = ContentArt.Read(element, "artifact equipment silhouette", file, line, issues);
                            if (silhouette == null && issues.Count == 0)
                            {
                                issues.Add(new ContentIssue(file, line, "artifact equipment silhouette needs an art path"));
                            }
                            else if (silhouette != null && !issues.Any(issue => !issue.IsWarning))
                            {
                                set.ArtifactSilhouetteArt = silhouette;
                                pack.DefinitionCount++;
                            }
                        }

                        set.AddIssues(issues);
                        break;

                    default:
                        set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>"));
                        break;
                }
            }
        }

        internal static void Apply<T>(ContentSet set, ContentRegistry<T> registry, LoadedPack pack, string id, ContentMode mode, T? value, string file, int line, List<ContentIssue> issues)
            where T : class
        {
            set.AddIssues(issues);
            if (id.Length == 0 || (value == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
            {
                return;
            }

            if (registry.Apply(set, pack, id, mode, value, file, line))
            {
                pack.DefinitionCount++;
            }
        }

        /// <summary>
        /// Gives every artifact type that rolls bonuses one generated artifact per rarity, "&lt;type id&gt;_&lt;rarity&gt;"
        /// (loa:helm gives loa:helm_common, loa:helm_masterwork, loa:helm_famed and loa:helm_illustrious), so content can
        /// hand out "a famed helm" without an &lt;Artifact&gt; for each. An &lt;Artifact&gt; with the same id wins. Runs once
        /// every pack has loaded and before the setting filter, so a switched-off type takes its artifacts with it.
        /// Returns how many it added.
        /// </summary>
        public static int AddRarityArtifacts(ContentSet set)
        {
            var added = 0;
            foreach (var entry in set.ArtifactTypes.Entries)
            {
                var type = entry.Value;
                if (type.Rolls.Count == 0)
                {
                    continue;
                }

                foreach (ArtifactRarity rarity in Enum.GetValues(typeof(ArtifactRarity)))
                {
                    var id = RarityArtifactId(type.Id, rarity);
                    var artifact = new ArtifactTemplate(id, type.Id, rarity, null, null, null, null, null, Array.Empty<CampModifier>(), type.Setting, entry.File, entry.Line)
                    {
                        IsGenerated = true,
                    };
                    if (set.Artifacts.AddGenerated(id, artifact, entry.PackId, entry.File, entry.Line))
                    {
                        added++;
                    }
                }
            }

            return added;
        }

        /// <summary>The id of a type's generated artifact of one rarity: "loa:helm" and famed give "loa:helm_famed".</summary>
        public static string RarityArtifactId(string typeId, ArtifactRarity rarity) =>
            typeId + "_" + rarity.ToString().ToLowerInvariant();

        /// <summary>
        /// Drops artifacts whose type no pack defines, or whose type's slot can't take fixed bonuses they'd roll
        /// nothing from. Run once every pack has loaded, since a later pack may define the type.
        /// </summary>
        public static void DropBrokenArtifacts(ContentSet set)
        {
            foreach (var entry in set.Artifacts.Entries.ToList())
            {
                var type = set.ArtifactTypes.Find(entry.Value.TypeId);
                if (type == null)
                {
                    set.Artifacts.Remove(entry.Id);
                    set.AddIssue(new ContentIssue(entry.File, entry.Line, $"artifact \"{entry.Id}\": there is no artifact type \"{entry.Value.TypeId}\", so the artifact was skipped"));
                }
                else if (entry.Value.Bonuses.Count == 0 && type.Rolls.Count == 0)
                {
                    set.Artifacts.Remove(entry.Id);
                    set.AddIssue(new ContentIssue(entry.File, entry.Line, $"artifact \"{entry.Id}\" has no <Modifier> and its type \"{type.Id}\" has no <{RollElement}>, so it would give nothing. It was skipped"));
                }
                else if (type.WeaponFamily is string family && entry.Value.Bonuses.Any(b => !ArtifactWeapons.Allows(family, b.Stat)))
                {
                    set.Artifacts.Remove(entry.Id);
                    set.AddIssue(new ContentIssue(entry.File, entry.Line, $"artifact \"{entry.Id}\" has a weapon bonus outside its {family} family, so it was skipped"));
                }
            }
            // A spawn's loot that names no artifact still spawns; it just drops nothing.
            foreach (var spawn in set.Spawns.Entries)
            {
                if (spawn.Value.Artifact != null && !set.Artifacts.Contains(spawn.Value.Artifact))
                {
                    set.AddIssue(new ContentIssue(spawn.File, spawn.Line, $"spawn \"{spawn.Id}\": there is no artifact \"{spawn.Value.Artifact}\", so it drops none", isWarning: true));
                }
            }
        }

        internal static bool ReadHeader(XElement element, string elementName, HashSet<string> known, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode, bool canMerge)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;
            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"<{elementName}> needs an id, e.g. id=\"mypack:war_banner\""));
                return false;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"mypack:war_banner\""));
                id = string.Empty;
                return false;
            }

            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!known.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"<{elementName} id=\"{id}\"> has an unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var modeText = Attr(element, "mode");
            switch (modeText)
            {
                case null:
                case "replace":
                    return true;
                case "merge" when canMerge:
                    mode = ContentMode.Merge;
                    return true;
                case "remove":
                    mode = ContentMode.Remove;
                    return false;
                default:
                    issues.Add(new ContentIssue(file, line, $"<{elementName} id=\"{id}\">: mode=\"{modeText}\" must be replace{(canMerge ? ", merge" : string.Empty)} or remove"));
                    return false;
            }
        }

        private static ArtifactTypeTemplate? ReadType(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            if (!ReadHeader(element, TypeElement, TypeAttributes, file, line, issues, out id, out mode, canMerge: false))
            {
                return null;
            }

            var where = $"artifact type {id}";
            var slot = Attr(element, "slot");
            if (!ArtifactSlots.IsValid(slot))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs slot=\"{string.Join("|", ArtifactSlots.All)}\"{(slot == null ? string.Empty : $", not \"{slot}\"")}"));
                return null;
            }

            var weapon = Attr(element, "weapon");
            if (weapon != null && (slot != ArtifactSlots.Weapon || !ArtifactWeapons.Families.Contains(weapon)))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: weapon=\"{weapon}\" must name a supported family and use the weapon slot"));
                return null;
            }

            var rolls = new List<ArtifactRoll>();
            var lore = new List<ArtifactLore>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName == "IllustriousLore")
                {
                    var adjective = Attr(child, "adjective");
                    var word = Attr(child, "word");
                    var description = Attr(child, "text");
                    if (adjective == null || word == null || description == null || lore.Any(l => l.Adjective == adjective && l.Word == word))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where}: <IllustriousLore> needs a unique adjective/word pair and description text"));
                    }
                    else
                    {
                        lore.Add(new ArtifactLore(adjective, word, description));
                    }

                    continue;
                }

                if (child.Name.LocalName != RollElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <{child.Name.LocalName}> can't go here. Use <{RollElement} stat=\"..\" min=\"..\" max=\"..\"/>"));
                    continue;
                }

                var roll = ReadRoll(child, where, file, childLine, issues);
                if (roll != null)
                {
                    if (weapon != null && !ArtifactWeapons.Allows(weapon, roll.Stat))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where}: {roll.Stat} does not match the {weapon} weapon family"));
                        continue;
                    }

                    if (rolls.Any(r => r.Stat == roll.Stat))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} rolls {roll.Stat} twice; the second was skipped", isWarning: true));
                        continue;
                    }

                    rolls.Add(roll);
                }
            }

            if (rolls.Count > MaxPoolRolls)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has {rolls.Count} rolls; the most is {MaxPoolRolls}"));
                return null;
            }

            var art = ContentArt.Read(element, where, file, line, issues);
            var value = 1f;
            var valueText = Attr(element, "value");
            if (valueText != null && (!TryFloat(valueText, out value) || value <= 0f || value > 100f))
            {
                issues.Add(new ContentIssue(file, line, $"{where} has value=\"{valueText}\"; it must be a number above 0 and at most 100. 1 was used", isWarning: true));
                value = 1f;
            }

            return new ArtifactTypeTemplate(id, slot!, Attr(element, "name"), Attr(element, "noun"), art, rolls, Attr(element, "setting"), file, line, value,
                Attr(element, "illustriousDescription"), lore)
            {
                ForgeItems = ReadForgeItems(element, where, file, line, issues),
                RandomFinds = Attr(element, "randomFinds") != "false",
                WeaponFamily = weapon,
            };
        }

        private static ArtifactRoll? ReadRoll(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                var name = attribute.Name.LocalName;
                if (name != "stat" && name != "min" && name != "max" && name != "kind")
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{RollElement}>: unknown attribute {name}"));
                }
            }

            var stat = Attr(element, "stat");
            if (stat == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{RollElement}> needs a stat, e.g. stat=\"party_speed\""));
                return null;
            }

            if (!KnownStats.Contains(stat))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: stat \"{stat}\" is not one this version of LOA reads, so it does nothing yet", isWarning: true));
            }

            var kind = ModifierKind.Percent;
            var kindText = Attr(element, "kind");
            if (kindText == "flat")
            {
                kind = ModifierKind.Flat;
            }
            else if (kindText != null && kindText != "percent")
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{RollElement} stat=\"{stat}\">: kind=\"{kindText}\" must be percent or flat"));
                return null;
            }

            if (!TryFloat(Attr(element, "min"), out var min) || !TryFloat(Attr(element, "max") ?? Attr(element, "min"), out var max) || min == 0f && max == 0f)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{RollElement} stat=\"{stat}\"> needs min and max numbers, e.g. min=\"0.02\" max=\"0.04\" for +2% to +4%"));
                return null;
            }

            if (Math.Abs(max) < Math.Abs(min) || Math.Sign(min) != Math.Sign(max) && min != 0f)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{RollElement} stat=\"{stat}\">: min and max must have the same sign, with max the larger"));
                return null;
            }

            return new ArtifactRoll(stat, min, max, kind);
        }

        private static ArtifactTemplate? ReadArtifact(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            if (!ReadHeader(element, ArtifactElement, ArtifactAttributes, file, line, issues, out id, out mode, canMerge: false))
            {
                return null;
            }

            var where = $"artifact {id}";
            var type = Attr(element, "type");
            if (type == null || !ContentIds.IsValid(type))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs type=\"..\", an artifact type id such as \"loa:war_banner\""));
                return null;
            }

            var rarityText = Attr(element, "rarity");
            if (!ArtifactRarities.TryParse(rarityText ?? "common", out var rarity))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: rarity=\"{rarityText}\" must be {string.Join(", ", ArtifactRarities.All.Select(ArtifactRarities.Name))}"));
                return null;
            }

            var culture = Attr(element, "culture");
            if (culture != null && !culture.All(c => char.IsLetterOrDigit(c) || c == '_'))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: culture=\"{culture}\" must be the game's culture id, such as \"battania\""));
                culture = null;
            }

            var item = Attr(element, "item");
            if (item != null && !item.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-'))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: item=\"{item}\" must be the game's item id, such as \"battania_helmet_a\"", isWarning: true));
                item = null;
            }

            var bonuses = CampDefinitions.ReadModifiers(element, where, file, issues, allowOthers: false);
            if (bonuses.Count > MaxRolls)
            {
                issues.Add(new ContentIssue(file, line, $"{where} has {bonuses.Count} bonuses; the most is {MaxRolls}"));
                return null;
            }

            var art = ContentArt.Read(element, where, file, line, issues);
            return new ArtifactTemplate(id, type, rarity, culture, Attr(element, "name"), Attr(element, "description"), item, art, bonuses, Attr(element, "setting"), file, line, Attr(element, "story"))
            {
                ForgeItems = ReadForgeItems(element, where, file, line, issues),
                FallbackArt = ContentArt.Read(element, where, file, line, issues, "fallbackArt"),
            };
        }

        private static IReadOnlyList<string> ReadForgeItems(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, "forgeItems");
            if (text == null)
            {
                return Array.Empty<string>();
            }

            var items = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (items.Length == 4 && items.All(id => id.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-')))
            {
                return items;
            }

            issues.Add(new ContentIssue(file, line, $"{where}: forgeItems needs four Bannerlord item ids, one per rarity"));
            return Array.Empty<string>();
        }

        private static ArtifactNameList? ReadNames(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            if (!ReadHeader(element, NamesElement, NamesAttributes, file, line, issues, out id, out mode, canMerge: true))
            {
                return null;
            }

            var where = $"artifact names {id}";
            var culture = Attr(element, "culture");
            if (culture == null || !culture.All(c => char.IsLetterOrDigit(c) || c == '_'))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs culture=\"..\", the game's culture id such as \"battania\", or \"{ArtifactNameList.AnyCulture}\""));
                return null;
            }

            var words = new List<string>();
            var qualities = new List<(ArtifactRarity, string)>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName == "Quality")
                {
                    if (!ArtifactRarities.TryParse(Attr(child, "rarity"), out var rarity) || Attr(child, "text") is not string quality)
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where}: <Quality> needs a valid rarity and text"));
                    }
                    else
                    {
                        qualities.Add((rarity, quality));
                    }

                    continue;
                }

                if (child.Name.LocalName != WordElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <{child.Name.LocalName}> can't go here. Use <{WordElement} text=\"..\"/>"));
                    continue;
                }

                var text = Attr(child, "text");
                if (text == null)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <{WordElement}> needs text=\"..\", e.g. text=\"{{=mypack_word_oak}}Oak\""));
                    continue;
                }

                words.Add(text);
            }

            if (words.Count == 0 && qualities.Count == 0 && mode != ContentMode.Merge)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <{WordElement}> or <Quality>"));
                return null;
            }

            return new ArtifactNameList(id, culture, Attr(element, "adjective"), words, file, line)
            {
                Qualities = qualities,
            };
        }

        private static bool TryFloat(string? text, out float value)
        {
            value = 0f;
            return text != null && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
