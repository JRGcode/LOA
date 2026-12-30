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
    ///   &lt;Upgrade id="mypack:wagons" name="{=..}Wagons" [description="{=..}.."] [order="10"] [setting="calradia"] [mode="replace|remove"]
    ///            [central="true"] [art="mypack/Art/wagons"]&gt;
    ///     &lt;Tier gold="1000" days="3"&gt;
    ///       &lt;Modifier stat="provisions_capacity" value="0.25" [kind="percent|flat"]/&gt;
    ///     &lt;/Tier&gt;
    ///     &lt;Attachment id="mypack:spare_axles" name="{=..}Spare axles" gold="600" days="2" [description=".."] [purpose="mypack:mercenary"]
    ///                 [officer="mypack:chief_forager"] [order="10"] [art="mypack/Art/axles"]&gt;
    ///       &lt;Modifier stat="party_speed" value="0.02"/&gt;
    ///     &lt;/Attachment&gt;
    ///   &lt;/Upgrade&gt;
    ///   &lt;Purpose id="mypack:mercenary" name="{=..}Mercenary" [description=".."] [contracts=".."] [upcoming="true"] [order="10"]
    ///            [art="mypack/Art/mercenary"]&gt;
    ///     &lt;Modifier stat="band_recruit_cost" value="-0.15"/&gt;
    ///   &lt;/Purpose&gt;
    ///   &lt;Officer id="mypack:paymaster" name="{=..}Paymaster" skill="Trade" [second_skill="Steward"] [traits="Calculating,-Generosity"]
    ///            [upgrade="mypack:war_chest" tier="2"] [purpose="mypack:mercenary mypack:freebooter"] [description=".."] [order="10"]
    ///            [art=".."] [setting=".."] [mode="replace|remove"]&gt;
    ///     &lt;Modifier stat="contract_gold" min="0.02" max="0.15" [kind="percent|flat"]/&gt;
    ///   &lt;/Officer&gt;
    /// &lt;/Camp&gt;
    /// </code>
    /// central marks the building in the middle of the camp screen: it takes no slot, and its camp_slots modifiers
    /// set how many other buildings the camp holds (at most one central building). art names a PNG, module id
    /// first, without ".png"; "_building" is added while it is being built. A purpose's art is its icon.
    /// Each tier lists the upgrade's whole effect at that tier. Upgrades and purposes can't be merged: replace
    /// the whole one instead. kind defaults to percent; unknown stats load with a warning, as a later version
    /// or another pack may read them.
    /// An attachment belongs to its building: the building's tier is how many it holds, and replacing the building
    /// replaces its attachments. An officer post is opened by an attachment that names it, by upgrade and tier, or
    /// is always open with neither. Skills and traits are the game's ids (DefaultSkills, DefaultTraits in
    /// refs/1.5.7); a "-" before a trait makes it count against the post.
    /// </summary>
    internal static class CampDefinitions
    {
        public const string RootElement = "Camp";
        public const string UpgradeElement = "Upgrade";
        public const string PurposeElement = "Purpose";
        public const string NameWordElement = "NameWord";
        public const string OpensBandsElement = "OpensBands";

        public const string CultureNamesElement = "CultureNames";
        public const string AttachmentElement = "Attachment";
        public const string OfficerElement = "Officer";
        public const string TierElement = "Tier";
        public const string ModifierElement = "Modifier";

        public const int DefaultOrder = 100;
        public const int MaxGold = 1000000;
        public const int MaxDays = 365;

        private static readonly HashSet<string> UpgradeAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "description", "order", "setting", "central", "art",
        };

        private static readonly HashSet<string> PurposeAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "description", "contracts", "upcoming", "order", "setting", "art",
        };

        private static readonly HashSet<string> CultureNamesAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "culture", "setting",
        };

        private static readonly HashSet<string> AttachmentAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "name", "description", "gold", "days", "purpose", "officer", "order", "art",
        };

        private static readonly HashSet<string> OfficerAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "description", "skill", "second_skill", "xp", "second_xp", "drill_skill", "drill_xp", "traits", "upgrade", "tier", "order", "art", "setting", "messenger", "purpose",
        };

        /// <summary>The game's skill ids in 1.5.7 (TaleWorlds.Core DefaultSkills).</summary>
        public static readonly IReadOnlyCollection<string> KnownSkills = new HashSet<string>(StringComparer.Ordinal)
        {
            "OneHanded", "TwoHanded", "Polearm", "Bow", "Crossbow", "Throwing", "Riding", "Athletics", "Crafting",
            "Tactics", "Scouting", "Roguery", "Charm", "Trade", "Leadership", "Steward", "Medicine", "Engineering",
            "Mariner", "Boatswain", "Shipmaster", // War Sails (NavalDLC NavalSkills); a game without it counts them as 0
        };

        /// <summary>The game's personality trait ids in 1.5.7 (DefaultTraits: Mercy, Valor, Honor, Generosity, Calculating).</summary>
        public static readonly IReadOnlyCollection<string> KnownTraits = new HashSet<string>(StringComparer.Ordinal)
        {
            "Mercy", "Valor", "Honor", "Generosity", "Calculating",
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

                    case OfficerElement:
                    {
                        var officer = ReadOfficer(element, file, line, issues, out var id, out var mode);
                        set.AddIssues(issues);
                        applied = Usable(id, officer, mode, issues) && set.CampOfficers.Apply(set, pack, id, mode, officer, file, line);
                        break;
                    }

                    case CultureNamesElement:
                    {
                        var names = ReadCultureNames(element, file, line, issues, out var id, out var mode);
                        set.AddIssues(issues);
                        applied = Usable(id, names, mode, issues) && set.CampCultureNames.Apply(set, pack, id, mode, names, file, line);
                        break;
                    }

                    default:
                        set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{UpgradeElement}>, <{PurposeElement}>, <{OfficerElement}> or <{CultureNamesElement}>"));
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
            var attachments = new List<CampAttachmentTemplate>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName == AttachmentElement)
                {
                    var attachment = ReadAttachment(child, id, label, file, childLine, issues);
                    if (attachment != null)
                    {
                        if (attachments.Any(a => a.Id == attachment.Id))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{label}: a second <{AttachmentElement} id=\"{attachment.Id}\">; attachment ids must be different"));
                        }
                        else
                        {
                            attachments.Add(attachment);
                        }
                    }

                    continue;
                }

                if (child.Name.LocalName != TierElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{label}: <{child.Name.LocalName}> can't go here. Use <{TierElement}> or <{AttachmentElement}>"));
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
            var central = false;
            var centralText = Attr(element, "central");
            if (centralText != null && !bool.TryParse(centralText, out central))
            {
                issues.Add(new ContentIssue(file, line, $"{label}: central=\"{centralText}\" must be true or false"));
            }

            var art = ReadArt(element, label, file, line, issues);
            if (central && attachments.Count > 0)
            {
                issues.Add(new ContentIssue(file, line, $"{label}: the central building holds no attachments, so they are left out", isWarning: true));
                attachments.Clear();
            }

            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            var ordered = attachments.Select((a, i) => (a, i)).OrderBy(p => p.a.Order).ThenBy(p => p.i).Select(p => p.a).ToList();
            return new CampUpgradeTemplate(id, name, description, order, tiers, Attr(element, "setting"), file, line, central, art, ordered);
        }

        private static CampAttachmentTemplate? ReadAttachment(XElement element, string upgradeId, string upgradeLabel, string file, int line, List<ContentIssue> issues)
        {
            var before = issues.Count(i => !i.IsWarning);
            var id = Attr(element, "id") ?? string.Empty;
            if (id.Length == 0 || !ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"{upgradeLabel}: <{AttachmentElement}> needs an id, namespace:name in lower case with underscores, e.g. id=\"mypack:spare_axles\""));
                return null;
            }

            var label = $"<{AttachmentElement} id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!AttachmentAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{label}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var gold = ReadInt(element, "gold", 0, MaxGold, label, file, line, issues);
            var days = ReadInt(element, "days", 0, MaxDays, label, file, line, issues);
            var modifiers = ReadModifiers(element, label, file, issues, allowOthers: false);
            if (modifiers.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{label} grants nothing: add a <{ModifierElement}>", isWarning: true));
            }

            var purpose = ReadIdRef(element, "purpose", label, "mypack:mercenary", file, line, issues);
            var officer = ReadIdRef(element, "officer", label, "mypack:chief_forager", file, line, issues);
            var order = ReadOrder(element, label, file, line, issues);
            var name = ReadText(element, "name", label, "mypack_camp_spare_axles", file, line, issues);
            var description = ReadText(element, "description", label, "mypack_camp_spare_axles_text", file, line, issues);
            var art = ReadArt(element, label, file, line, issues);
            return issues.Count(i => !i.IsWarning) > before
                ? null
                : new CampAttachmentTemplate(id, upgradeId, name, description, gold, days, purpose, officer, order, modifiers, art, file, line);
        }

        private static CampOfficerTemplate? ReadOfficer(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            if (!ReadHead(element, OfficerElement, OfficerAttributes, "mypack:paymaster", file, line, issues, out id, out mode))
            {
                return null;
            }

            var label = $"<{OfficerElement} id=\"{id}\">";
            var skill = ReadSkill(element, "skill", label, file, line, issues);
            if (skill == null)
            {
                issues.Add(new ContentIssue(file, line, $"{label} needs a skill, the game's skill id, e.g. skill=\"Leadership\""));
            }

            var second = ReadSkill(element, "second_skill", label, file, line, issues);
            var traits = new List<CampOfficerTrait>();
            foreach (var part in (Attr(element, "traits") ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var text = part.Trim();
                var reversed = text.StartsWith("-", StringComparison.Ordinal);
                var trait = reversed ? text.Substring(1).Trim() : text;
                if (trait.Length == 0)
                {
                    continue;
                }

                if (!KnownTraits.Contains(trait))
                {
                    issues.Add(new ContentIssue(file, line, $"{label}: trait \"{trait}\" is not one of {string.Join(", ", KnownTraits)}, so it counts for nothing", isWarning: true));
                }

                traits.Add(new CampOfficerTrait(trait, reversed));
            }

            var upgrade = ReadIdRef(element, "upgrade", label, "mypack:war_chest", file, line, issues);
            var tier = 0;
            if (Attr(element, "tier") != null)
            {
                tier = ReadInt(element, "tier", 1, CampUpgradeTemplate.MaxTiers, label, file, line, issues);
                if (upgrade == null)
                {
                    issues.Add(new ContentIssue(file, line, $"{label}: tier needs an upgrade, e.g. upgrade=\"mypack:command_tent\" tier=\"2\""));
                }
            }
            else if (upgrade != null)
            {
                tier = 1;
            }

            // Combat officers: a post only some purposes can fill, a space-separated list of purpose ids.
            var purposes = new List<string>();
            foreach (var part in (Attr(element, "purpose") ?? string.Empty).Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!ContentIds.IsValid(part))
                {
                    issues.Add(new ContentIssue(file, line, $"{label}: purpose \"{part}\" must be an id such as \"mypack:mercenary\""));
                }
                else if (!purposes.Contains(part))
                {
                    purposes.Add(part);
                }
            }

            var xp = Attr(element, "xp") == null ? 0 : ReadInt(element, "xp", 0, 1000, label, file, line, issues);
            var secondXp = Attr(element, "second_xp") == null ? 0 : ReadInt(element, "second_xp", 0, 1000, label, file, line, issues);
            var drill = ReadSkill(element, "drill_skill", label, file, line, issues);
            var drillXp = Attr(element, "drill_xp") == null ? 0 : ReadInt(element, "drill_xp", 0, 1000, label, file, line, issues);
            if (drill != null && (drill == skill || drill == second))
            {
                issues.Add(new ContentIssue(file, line, $"{label}: drill_skill=\"{drill}\" is already taught through skill or second_skill"));
            }

            var modifiers = ReadOfficerModifiers(element, label, file, issues);
            var messenger = Attr(element, "messenger");
            var sendsMessages = messenger == "true" || messenger == "1";
            if (messenger != null && !sendsMessages && messenger != "false" && messenger != "0")
            {
                issues.Add(new ContentIssue(file, line, $"{label}: messenger must be true or false"));
            }

            if (modifiers.Count == 0 && !sendsMessages)
            {
                issues.Add(new ContentIssue(file, line, $"{label} grants nothing: add a <{ModifierElement} stat=\"..\" min=\"..\" max=\"..\">", isWarning: true));
            }

            var order = ReadOrder(element, label, file, line, issues);
            var name = ReadText(element, "name", label, "mypack_officer_paymaster", file, line, issues);
            var description = ReadText(element, "description", label, "mypack_officer_paymaster_text", file, line, issues);
            var art = ReadArt(element, label, file, line, issues);
            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            return new CampOfficerTemplate(id, name, description, skill ?? string.Empty, second, traits, upgrade, tier, order, modifiers, art,
                Attr(element, "setting"), file, line, sendsMessages, purposes, xp, secondXp, drill, drillXp);
        }

        /// <summary>A skill id. An unknown one is kept with a warning, as it then counts as 0.</summary>
        private static string? ReadSkill(XElement element, string attribute, string label, string file, int line, List<ContentIssue> issues)
        {
            var skill = Attr(element, attribute);
            if (skill != null && !KnownSkills.Contains(skill))
            {
                issues.Add(new ContentIssue(file, line, $"{label}: {attribute}=\"{skill}\" is not a skill id, such as Leadership or Steward, so it counts as 0", isWarning: true));
            }

            return skill;
        }

        /// <summary>Another definition's id. A badly formed one is an error; whether it exists is checked when the camp uses it.</summary>
        private static string? ReadIdRef(XElement element, string attribute, string label, string example, string file, int line, List<ContentIssue> issues)
        {
            var value = Attr(element, attribute);
            if (value != null && !ContentIds.IsValid(value))
            {
                issues.Add(new ContentIssue(file, line, $"{label}: {attribute}=\"{value}\" must be an id such as \"{example}\""));
                return null;
            }

            return value;
        }

        private static List<CampOfficerModifier> ReadOfficerModifiers(XElement parent, string label, string file, List<ContentIssue> issues)
        {
            var modifiers = new List<CampOfficerModifier>();
            foreach (var child in parent.Elements())
            {
                var line = ScriptParser.LineOf(child);
                if (child.Name.LocalName != ModifierElement)
                {
                    issues.Add(new ContentIssue(file, line, $"{label}: <{child.Name.LocalName}> can't go here. Use <{ModifierElement}>"));
                    continue;
                }

                foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    var attributeName = attribute.Name.LocalName;
                    if (attributeName != "stat" && attributeName != "min" && attributeName != "max" && attributeName != "kind")
                    {
                        issues.Add(new ContentIssue(file, line, $"{label} <{ModifierElement}>: unknown attribute {attributeName}; a post's bonus has min and max, not value"));
                    }
                }

                var stat = Attr(child, "stat");
                if (stat == null)
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{ModifierElement}> needs a stat, e.g. stat=\"contract_gold\""));
                    continue;
                }

                if (!KnownStats.Contains(stat))
                {
                    issues.Add(new ContentIssue(file, line, $"{label}: stat \"{stat}\" is not one this version of LOA reads, so it does nothing yet", isWarning: true));
                }

                if (!ReadFloat(child, "min", out var min) || !ReadFloat(child, "max", out var max))
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{ModifierElement} stat=\"{stat}\">: min and max must be numbers, the bonus at aptitude 0 and 100, e.g. min=\"0.02\" max=\"0.15\""));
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

                modifiers.Add(new CampOfficerModifier(stat, min, max, kind));
            }

            return modifiers;
        }

        private static bool ReadFloat(XElement element, string attribute, out float value)
        {
            value = 0f;
            var text = Attr(element, attribute);
            return text != null && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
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

            var modifiers = ReadModifiers(element, label, file, issues, allowOthers: true);
            var firstWords = new List<string>();
            var secondWords = new List<string>();
            ReadNameWords(element, label, file, issues, firstWords, secondWords);
            var opensBands = ReadOpensBands(element, label, file, issues);
            if (modifiers.Count == 0 && !upcoming)
            {
                issues.Add(new ContentIssue(file, line, $"{label} grants nothing: add a <{ModifierElement}>, or upcoming=\"true\" if its bonus comes later", isWarning: true));
            }

            var order = ReadOrder(element, label, file, line, issues);
            var name = ReadText(element, "name", label, "mypack_purpose_name", file, line, issues);
            var description = ReadText(element, "description", label, "mypack_purpose_text", file, line, issues);
            var contracts = ReadText(element, "contracts", label, "mypack_purpose_contracts", file, line, issues);
            var art = ReadArt(element, label, file, line, issues);
            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            return new CampPurposeTemplate(id, name, description, contracts, upcoming, order, modifiers, Attr(element, "setting"), file, line, art,
                firstWords, secondWords, opensBands);
        }

        /// <summary>A purpose's &lt;OpensBands group=".." [culture="any|own"]/&gt; lines.</summary>
        private static List<PurposeBands> ReadOpensBands(XElement parent, string label, string file, List<ContentIssue> issues)
        {
            var result = new List<PurposeBands>();
            foreach (var child in parent.Elements().Where(e => e.Name.LocalName == OpensBandsElement))
            {
                var line = ScriptParser.LineOf(child);
                foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    if (attribute.Name.LocalName != "group" && attribute.Name.LocalName != "culture")
                    {
                        issues.Add(new ContentIssue(file, line, $"{label} <{OpensBandsElement}>: unknown attribute {attribute.Name.LocalName}"));
                    }
                }

                var group = Attr(child, "group");
                if (!BandDefinitions.IsGroupName(group))
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{OpensBandsElement}> needs a group of lower case letters, digits and underscores, e.g. group=\"caravan\""));
                    continue;
                }

                var culture = Attr(child, "culture") ?? "any";
                if (culture != "any" && culture != "own")
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{OpensBandsElement}>: culture=\"{culture}\" must be any or own"));
                    continue;
                }

                result.Add(new PurposeBands(group!, culture == "own"));
            }

            return result;
        }

        /// <summary>&lt;CultureNames id=".." culture=".."&gt; with &lt;NameWord&gt; lines in both parts.</summary>
        private static CampCultureNamesTemplate? ReadCultureNames(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            if (!ReadHead(element, CultureNamesElement, CultureNamesAttributes, "mypack:names_sturgia", file, line, issues, out id, out mode))
            {
                return null;
            }

            var label = $"<{CultureNamesElement} id=\"{id}\">";
            if (mode == ContentMode.Remove)
            {
                return null;
            }

            var culture = Attr(element, "culture");
            if (culture == null)
            {
                issues.Add(new ContentIssue(file, line, $"{label} needs a culture, the game's id such as culture=\"sturgia\", or culture=\"any\""));
            }

            foreach (var child in element.Elements().Where(c => c.Name.LocalName == ModifierElement))
            {
                issues.Add(new ContentIssue(file, ScriptParser.LineOf(child), $"{label}: <{ModifierElement}> can't go here. Use <{NameWordElement}>"));
            }

            var first = new List<string>();
            var second = new List<string>();
            ReadNameWords(element, label, file, issues, first, second);
            if (first.Count == 0 && !issues.Any(i => !i.IsWarning))
            {
                issues.Add(new ContentIssue(file, line, $"{label} needs <{NameWordElement}> lines in both parts, first and second"));
            }

            return issues.Any(i => !i.IsWarning) || culture == null
                ? null
                : new CampCultureNamesTemplate(id, culture, first, second, Attr(element, "setting"), file, line);
        }

        /// <summary>
        /// A purpose's &lt;NameWord part="first|second" text=".."/&gt; lines, for themed company names. Any other
        /// child but &lt;Modifier&gt; is an error. Words in only one part get a warning and give no names.
        /// </summary>
        private static void ReadNameWords(XElement parent, string label, string file, List<ContentIssue> issues, List<string> first, List<string> second)
        {
            foreach (var child in parent.Elements())
            {
                var name = child.Name.LocalName;
                if (name == ModifierElement || name == OpensBandsElement)
                {
                    continue;
                }

                var line = ScriptParser.LineOf(child);
                if (name != NameWordElement)
                {
                    issues.Add(new ContentIssue(file, line, $"{label}: <{name}> can't go here. Use <{ModifierElement}>, <{NameWordElement}> or <{OpensBandsElement}>"));
                    continue;
                }

                foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    if (attribute.Name.LocalName != "part" && attribute.Name.LocalName != "text")
                    {
                        issues.Add(new ContentIssue(file, line, $"{label} <{NameWordElement}>: unknown attribute {attribute.Name.LocalName}"));
                    }
                }

                var text = Attr(child, "text");
                if (text == null)
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{NameWordElement}> needs a text, e.g. text=\"{{=mypack_name_royal}}Royal\""));
                    continue;
                }

                if (!text.StartsWith("{=", StringComparison.Ordinal))
                {
                    issues.Add(new ContentIssue(file, line, $"{label} <{NameWordElement}>: text should have a text id so it can be translated, e.g. text=\"{{=mypack_name_word}}{text}\"", isWarning: true));
                }

                switch (Attr(child, "part"))
                {
                    case "first":
                        first.Add(text);
                        break;
                    case "second":
                        second.Add(text);
                        break;
                    default:
                        issues.Add(new ContentIssue(file, line, $"{label} <{NameWordElement}>: part must be first or second"));
                        break;
                }
            }

            if ((first.Count == 0) != (second.Count == 0))
            {
                issues.Add(new ContentIssue(file, ScriptParser.LineOf(parent), $"{label}: a themed name needs <{NameWordElement}> lines in both parts, first and second, so it gets none", isWarning: true));
                first.Clear();
                second.Clear();
            }
        }

        /// <summary>An art path: under the Modules folder, without ".png". A bad one is dropped with a warning.</summary>
        private static string? ReadArt(XElement element, string label, string file, int line, List<ContentIssue> issues) =>
            ContentArt.Read(element, label, file, line, issues);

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

        internal static List<CampModifier> ReadModifiers(XElement parent, string label, string file, List<ContentIssue> issues, bool allowOthers)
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
