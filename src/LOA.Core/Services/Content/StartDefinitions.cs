using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Starts&gt; file (Phase 6): the choices on LOA's start screen.
    /// <code>
    /// &lt;Starts&gt;
    ///   &lt;Start id="mypack:varek" type="featured" name="{=..}Varek the Exile" text="{=..}..." culture="sturgia"
    ///          [suggestedTown="town:town_S5"] [storyLevel="low|medium|high"] [art="LOA/..."] [order="10"] [setting="calradia"] [mode="replace|remove"]&gt;
    ///     &lt;Hero [name="{=..}Varek"] [female="false"] [age="34"] [face="key"] [equipment="troop_id"] [focusPoints="2"] [attributePoints="1"]&gt;
    ///       &lt;Skill id="TwoHanded" value="120" [focus="3"]/&gt;
    ///       &lt;Trait id="valor" value="1"/&gt;
    ///     &lt;/Hero&gt;
    ///     &lt;Companion scope="sworn" name="{=..}Ingrith" [female="true"] [age="29"] [culture="sturgia"] [template="wanderer_id"]
    ///                [face="key"] [equipment="troop_id"]&gt; Skill and Trait as for Hero &lt;/Companion&gt;
    ///     &lt;Gold value="2000"/&gt;
    ///     &lt;Band template="mypack:huscarls" [count="1"]/&gt;
    ///     &lt;Artifact id="mypack:varek_axe"/&gt;
    ///     &lt;Purpose id="loa:legitimist"/&gt;
    ///     &lt;Intro event="mypack:varek_intro" [delayDays="1"]/&gt;
    ///     &lt;Chain id="mypack:varek_reclaims_tyal"/&gt;
    ///   &lt;/Start&gt;
    ///   &lt;Start id="mypack:random" type="random" name=".." text=".."&gt;
    ///     &lt;Culture id="sturgia" [equipment="troop_id"] bands="loa:a loa:b"/&gt;
    ///     &lt;Roll [skills="3"] [skillMin="30"] [skillMax="80"] [focus="2"] [traits="1"] [artifactRarity="common|none"]
    ///           [skillPool="OneHanded Bow"] [traitPool="valor honor"]/&gt;
    ///     &lt;Gold value="1000"/&gt;
    ///   &lt;/Start&gt;
    ///   &lt;Start id="mypack:custom" type="custom" name=".." text=".." points="10"&gt;
    ///     &lt;Offer purpose|band|artifact="loa:..." [cost="3"] [count="1"]/&gt;
    ///     &lt;Gold value="1000"/&gt;
    ///   &lt;/Start&gt;
    /// &lt;/Starts&gt;
    /// </code>
    /// Starts can't be merged: replace the whole start.
    /// </summary>
    internal static class StartDefinitions
    {
        public const string RootElement = "Starts";
        public const string StartElement = "Start";
        public const int MaxSkill = 300;
        public const int MaxGold = 1000000;

        private static readonly Regex GameIdPattern = new Regex("^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant);

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "type", "name", "text", "storyLevel", "culture", "suggestedTown", "art", "order", "setting", "points",
        };

        private static readonly HashSet<string> FeaturedChildren = new HashSet<string>(StringComparer.Ordinal)
        {
            "Hero", "Companion", "Gold", "Band", "Artifact", "Purpose", "Intro", "Chain",
        };

        /// <summary>The most companions a start can give.</summary>
        public const int MaxCompanions = 4;

        private static readonly HashSet<string> RandomChildren = new HashSet<string>(StringComparer.Ordinal) { "Culture", "Roll", "Gold", "Intro", "Chain" };

        private static readonly HashSet<string> CustomChildren = new HashSet<string>(StringComparer.Ordinal) { "Offer", "Gold", "Intro", "Chain", "Power", "StatRates" };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                if (element.Name.LocalName != StartElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{StartElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var firstReference = parser.References.Count;
                var template = Read(element, file, line, issues, parser, firstReference, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.Starts.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        /// <summary>
        /// Checks what can only be checked once every pack has loaded: the bands, artifacts and purposes a start
        /// names exist, and every chain's &lt;Entry type="start"&gt; names a start.
        /// </summary>
        public static void CheckAfterLoad(ContentSet set)
        {
            foreach (var entry in set.Starts.Entries)
            {
                var start = entry.Value;
                var where = $"start \"{start.Id}\"";
                foreach (var band in start.Bands)
                {
                    Missing(set, set.Bands.Contains(band.TemplateId), start.File, start.Line, $"{where}: there is no band \"{band.TemplateId}\"");
                }

                foreach (var artifact in start.Artifacts)
                {
                    Missing(set, set.Artifacts.Contains(artifact), start.File, start.Line, $"{where}: there is no artifact \"{artifact}\"");
                }

                if (start.Purpose != null)
                {
                    Missing(set, set.CampPurposes.Contains(start.Purpose), start.File, start.Line, $"{where}: there is no camp purpose \"{start.Purpose}\"");
                }

                foreach (var culture in start.Cultures)
                {
                    foreach (var band in culture.Bands)
                    {
                        Missing(set, set.Bands.Contains(band), start.File, start.Line, $"{where} culture \"{culture.CultureId}\": there is no band \"{band}\"");
                    }
                }

                foreach (var offer in start.Offers)
                {
                    var exists = offer.Kind == StartOfferKind.Band ? set.Bands.Contains(offer.Id)
                        : offer.Kind == StartOfferKind.Artifact ? set.Artifacts.Contains(offer.Id)
                        : set.CampPurposes.Contains(offer.Id);
                    Missing(set, exists, start.File, offer.Line, $"{where}: there is no {offer.Kind.ToString().ToLowerInvariant()} \"{offer.Id}\" to offer");
                }
            }

            foreach (var entry in set.Chains.Entries)
            {
                foreach (var chainEntry in entry.Value.Entries.Where(e => e.Type == ChainEntryTypes.Start))
                {
                    if (!set.Starts.Contains(chainEntry.Id))
                    {
                        set.AddIssue(new ContentIssue(entry.Value.File, chainEntry.Line, $"chain \"{entry.Id}\": there is no start \"{chainEntry.Id}\"", isWarning: true));
                    }
                }
            }
        }

        private static void Missing(ContentSet set, bool exists, string file, int line, string message)
        {
            if (!exists)
            {
                set.AddIssue(new ContentIssue(file, line, message + ". Check the id, and that the pack defining it is loaded", isWarning: true));
            }
        }

        private static StartTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, ScriptParser parser, int firstReference, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Start>", "mypack:varek", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Start id=\"{id}\">";
            Unknown(element, KnownAttributes, where, file, line, issues);
            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode))
            {
                return null;
            }

            var type = EventDefinitions.Attr(element, "type");
            if (type == null || !StartTypes.All.Contains(type))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs type= one of {string.Join(", ", StartTypes.All)}"));
                return null;
            }

            var name = EventDefinitions.Text(element, "name", where, file, line, issues) ?? string.Empty;
            var text = EventDefinitions.Text(element, "text", where, file, line, issues) ?? string.Empty;
            var storyLevel = EventDefinitions.Attr(element, "storyLevel");
            if (storyLevel != null && !StartStoryLevels.All.Contains(storyLevel))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: storyLevel=\"{storyLevel}\" must be one of {string.Join(", ", StartStoryLevels.All)}"));
            }

            var culture = EventDefinitions.Attr(element, "culture");
            if (culture != null && !GameIdPattern.IsMatch(culture))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: culture=\"{culture}\" must be the game's culture id, e.g. culture=\"sturgia\""));
            }

            if (type == StartTypes.Featured && culture == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: a featured start needs culture=\"...\", e.g. culture=\"sturgia\""));
            }

            var suggestedTown = EventDefinitions.Attr(element, "suggestedTown");
            if (suggestedTown != null && !suggestedTown.StartsWith("town:", StringComparison.Ordinal))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: suggestedTown=\"{suggestedTown}\" must be a town, e.g. suggestedTown=\"town:town_S5\""));
            }

            var order = EventDefinitions.Int(element, "order", 100, 0, 10000, where, file, line, issues);
            var points = EventDefinitions.Int(element, "points", 0, 0, 1000, where, file, line, issues);
            if (type != StartTypes.Custom && EventDefinitions.Attr(element, "points") != null)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: only a custom start has points", isWarning: true));
            }

            var allowed = type == StartTypes.Featured ? FeaturedChildren : type == StartTypes.Random ? RandomChildren : CustomChildren;
            int? gold = null;
            StartHero? hero = null;
            StartRoll? roll = null;
            string? purpose = null;
            string? intro = null;
            var introDelay = 1;
            var bands = new List<StartBand>();
            var artifacts = new List<string>();
            var chains = new List<string>();
            var cultures = new List<StartCultureOption>();
            var offers = new List<StartOffer>();
            var powerLevels = new List<StartPowerLevel>();
            var companions = new List<StartCompanion>();
            StartStatRates? statRates = null;
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var childName = child.Name.LocalName;
                if (!allowed.Contains(childName))
                {
                    issues.Add(new ContentIssue(file, childLine, $"<{childName}> can't go in a {type} <Start>. Use {string.Join(", ", allowed.Select(a => "<" + a + ">"))}"));
                    continue;
                }

                var childWhere = $"{where} <{childName}>";
                switch (childName)
                {
                    case "Hero":
                        if (hero != null)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <Hero>"));
                            break;
                        }

                        hero = ReadHero(child, childWhere, file, childLine, issues);
                        break;
                    case "Companion":
                        var companion = ReadCompanion(child, childWhere, file, childLine, issues);
                        if (companion == null)
                        {
                            break;
                        }

                        if (companions.Any(c => c.Scope == companion.Scope))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has two companions with scope=\"{companion.Scope}\". Give each its own scope name"));
                        }
                        else if (companions.Count >= MaxCompanions)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has more than {MaxCompanions} companions"));
                        }
                        else
                        {
                            companions.Add(companion);
                        }

                        break;
                    case "Gold":
                        Unknown(child, new HashSet<string> { "value" }, childWhere, file, childLine, issues);
                        if (gold != null)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <Gold>"));
                        }

                        gold = EventDefinitions.Int(child, "value", 0, 0, MaxGold, childWhere, file, childLine, issues);
                        break;
                    case "Band":
                        Unknown(child, new HashSet<string> { "template", "count" }, childWhere, file, childLine, issues);
                        var band = ContentRef(child, "template", childWhere, file, childLine, issues);
                        if (band != null)
                        {
                            bands.Add(new StartBand(band, EventDefinitions.Int(child, "count", 1, 1, 10, childWhere, file, childLine, issues)));
                        }

                        break;
                    case "Artifact":
                        Unknown(child, new HashSet<string> { "id" }, childWhere, file, childLine, issues);
                        var artifact = ContentRef(child, "id", childWhere, file, childLine, issues);
                        if (artifact != null)
                        {
                            artifacts.Add(artifact);
                        }

                        break;
                    case "Purpose":
                        Unknown(child, new HashSet<string> { "id" }, childWhere, file, childLine, issues);
                        if (purpose != null)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <Purpose>"));
                        }

                        purpose = ContentRef(child, "id", childWhere, file, childLine, issues);
                        break;
                    case "Intro":
                        Unknown(child, new HashSet<string> { "event", "delayDays" }, childWhere, file, childLine, issues);
                        if (intro != null)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <Intro>"));
                        }

                        intro = ContentRef(child, "event", childWhere, file, childLine, issues);
                        introDelay = EventDefinitions.Int(child, "delayDays", 1, 0, 365, childWhere, file, childLine, issues);
                        if (intro != null)
                        {
                            parser.References.Add(new ScriptReference(ScriptReferenceKind.Event, intro, file, childLine));
                        }

                        break;
                    case "Chain":
                        Unknown(child, new HashSet<string> { "id" }, childWhere, file, childLine, issues);
                        var chain = ContentRef(child, "id", childWhere, file, childLine, issues);
                        if (chain != null)
                        {
                            chains.Add(chain);
                            parser.References.Add(new ScriptReference(ScriptReferenceKind.Chain, chain, file, childLine));
                        }

                        break;
                    case "Culture":
                        var option = ReadCulture(child, childWhere, file, childLine, issues);
                        if (option != null)
                        {
                            if (cultures.Any(c => c.CultureId == option.CultureId))
                            {
                                issues.Add(new ContentIssue(file, childLine, $"{where} lists culture \"{option.CultureId}\" twice"));
                            }
                            else
                            {
                                cultures.Add(option);
                            }
                        }

                        break;
                    case "Roll":
                        if (roll != null)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <Roll>"));
                            break;
                        }

                        roll = ReadRoll(child, childWhere, file, childLine, issues);
                        break;
                    case "Power":
                        var power = ReadPower(child, childWhere, file, childLine, issues);
                        if (power != null)
                        {
                            if (powerLevels.Any(p => p.Id == power.Id))
                            {
                                issues.Add(new ContentIssue(file, childLine, $"{where} lists power level \"{power.Id}\" twice"));
                            }
                            else
                            {
                                powerLevels.Add(power);
                            }
                        }

                        break;
                    case "StatRates":
                        Unknown(child, new HashSet<string> { "focus", "attribute", "skillStep", "skillStepCost" }, childWhere, file, childLine, issues);
                        if (statRates != null)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} has more than one <StatRates>"));
                            break;
                        }

                        statRates = new StartStatRates(
                            EventDefinitions.Int(child, "focus", StartStatRates.Default.FocusCost, 0, 100, childWhere, file, childLine, issues),
                            EventDefinitions.Int(child, "attribute", StartStatRates.Default.AttributeCost, 0, 100, childWhere, file, childLine, issues),
                            EventDefinitions.Int(child, "skillStep", StartStatRates.Default.SkillStep, 1, 100, childWhere, file, childLine, issues),
                            EventDefinitions.Int(child, "skillStepCost", StartStatRates.Default.SkillStepCost, 0, 100, childWhere, file, childLine, issues));
                        break;
                    case "Offer":
                        var offer = ReadOffer(child, childWhere, file, childLine, issues);
                        if (offer != null)
                        {
                            offers.Add(offer);
                        }

                        break;
                }
            }

            if (type == StartTypes.Random && cultures.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: a random start needs at least one <Culture id=\"...\" bands=\"...\"/> to roll from"));
            }

            if (type == StartTypes.Custom && offers.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: a custom start needs at least one <Offer> to spend its points on", isWarning: true));
            }

            var references = parser.References.Skip(firstReference).ToList();
            return new StartTemplate(id, type, name, text, storyLevel, culture, suggestedTown, EventDefinitions.Attr(element, "art"),
                EventDefinitions.Attr(element, "setting"), order, gold, hero, bands, artifacts, purpose, intro, introDelay, chains,
                cultures, type == StartTypes.Random ? roll ?? StartRoll.Default : null, points, offers, references, file, line,
                powerLevels, statRates, companions);
        }

        /// <summary>A &lt;Power id="..." points="..." name="{=...}..."/&gt;, or null when it can't be read.</summary>
        private static StartPowerLevel? ReadPower(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            Unknown(element, new HashSet<string> { "id", "points", "name" }, where, file, line, issues);
            var id = EventDefinitions.Attr(element, "id");
            if (id == null || !GameIdPattern.IsMatch(id))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs a plain id=, e.g. id=\"seasoned\""));
                return null;
            }

            if (EventDefinitions.Attr(element, "points") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs points="));
                return null;
            }

            var name = EventDefinitions.Text(element, "name", where, file, line, issues);
            if (name == null)
            {
                return null;
            }

            return new StartPowerLevel(id, name, EventDefinitions.Int(element, "points", 0, 0, 1000, where, file, line, issues));
        }

        private static StartHero ReadHero(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            Unknown(element, new HashSet<string> { "name", "female", "age", "face", "equipment", "focusPoints", "attributePoints" }, where, file, line, issues);
            var name = EventDefinitions.OptionalText(element, "name", where, file, line, issues);
            bool? female = null;
            var femaleText = EventDefinitions.Attr(element, "female");
            if (femaleText != null)
            {
                if (femaleText == "true" || femaleText == "false")
                {
                    female = femaleText == "true";
                }
                else
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: female=\"{femaleText}\" must be true or false"));
                }
            }

            int? age = EventDefinitions.Attr(element, "age") == null ? (int?)null : EventDefinitions.Int(element, "age", 20, 18, 80, where, file, line, issues);
            var equipment = GameId(element, "equipment", where, file, line, issues);
            var focus = EventDefinitions.Int(element, "focusPoints", 0, 0, 50, where, file, line, issues);
            var attributes = EventDefinitions.Int(element, "attributePoints", 0, 0, 20, where, file, line, issues);
            ReadSkillsAndTraits(element, where, file, issues, out var skills, out var traits);
            return new StartHero(name, female, age, EventDefinitions.Attr(element, "face"), equipment, focus, attributes, skills, traits);
        }

        /// <summary>
        /// A &lt;Companion&gt;: a scope name, a first name and what the companion is made from, with the same
        /// &lt;Skill&gt; and &lt;Trait&gt; children as &lt;Hero&gt;. Null when it can't be read.
        /// </summary>
        private static StartCompanion? ReadCompanion(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            Unknown(element, new HashSet<string> { "scope", "name", "female", "age", "culture", "template", "face", "equipment" }, where, file, line, issues);
            var scope = EventDefinitions.Attr(element, "scope");
            if (!ScopeNames.IsValid(scope))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs scope=\"...\", lower case with underscores, e.g. scope=\"sworn\". The start's intro event and chains know the companion by it"));
                return null;
            }

            var name = EventDefinitions.Text(element, "name", where, file, line, issues);
            if (name == null)
            {
                return null;
            }

            bool? female = null;
            var femaleText = EventDefinitions.Attr(element, "female");
            if (femaleText != null)
            {
                if (femaleText == "true" || femaleText == "false")
                {
                    female = femaleText == "true";
                }
                else
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: female=\"{femaleText}\" must be true or false"));
                }
            }

            int? age = EventDefinitions.Attr(element, "age") == null ? (int?)null : EventDefinitions.Int(element, "age", 20, 18, 80, where, file, line, issues);
            var culture = GameId(element, "culture", where, file, line, issues);
            var template = GameId(element, "template", where, file, line, issues);
            var equipment = GameId(element, "equipment", where, file, line, issues);
            ReadSkillsAndTraits(element, where, file, issues, out var skills, out var traits);
            return new StartCompanion(scope!, name, female, age, culture, template, EventDefinitions.Attr(element, "face"), equipment, skills, traits, line);
        }

        /// <summary>The &lt;Skill&gt; and &lt;Trait&gt; children of a &lt;Hero&gt; or &lt;Companion&gt;.</summary>
        private static void ReadSkillsAndTraits(XElement element, string where, string file, List<ContentIssue> issues,
            out List<StartSkill> skills, out List<StartTrait> traits)
        {
            skills = new List<StartSkill>();
            traits = new List<StartTrait>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var childWhere = $"{where} <{child.Name.LocalName}>";
                switch (child.Name.LocalName)
                {
                    case "Skill":
                        Unknown(child, new HashSet<string> { "id", "value", "focus" }, childWhere, file, childLine, issues);
                        var skill = GameId(child, "id", childWhere, file, childLine, issues);
                        if (skill == null)
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{childWhere} needs id=\"...\", the game's skill id, e.g. id=\"OneHanded\""));
                        }
                        else if (skills.Any(s => s.Id == skill))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where} lists skill \"{skill}\" twice"));
                        }
                        else
                        {
                            skills.Add(new StartSkill(skill, EventDefinitions.Int(child, "value", 0, 0, MaxSkill, childWhere, file, childLine, issues),
                                EventDefinitions.Int(child, "focus", 0, 0, 5, childWhere, file, childLine, issues)));
                        }

                        break;
                    case "Trait":
                        Unknown(child, new HashSet<string> { "id", "value" }, childWhere, file, childLine, issues);
                        var trait = EventDefinitions.Attr(child, "id");
                        if (trait == null || !StartRoll.DefaultTraits.Contains(trait))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{childWhere} needs id= one of {string.Join(", ", StartRoll.DefaultTraits)}"));
                        }
                        else
                        {
                            traits.Add(new StartTrait(trait, EventDefinitions.Int(child, "value", 1, -2, 2, childWhere, file, childLine, issues)));
                        }

                        break;
                    default:
                        issues.Add(new ContentIssue(file, childLine, $"<{child.Name.LocalName}> can't go in <{element.Name.LocalName}>. Use <Skill> or <Trait>"));
                        break;
                }
            }

        }

        private static StartCultureOption? ReadCulture(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            Unknown(element, new HashSet<string> { "id", "equipment", "bands" }, where, file, line, issues);
            var id = GameId(element, "id", where, file, line, issues);
            if (id == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs id=\"...\", the game's culture id, e.g. id=\"sturgia\""));
                return null;
            }

            var bands = Words(EventDefinitions.Attr(element, "bands"));
            foreach (var band in bands.Where(b => !ContentIds.IsValid(b)))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: band \"{band}\" must be a content id, e.g. \"loa:sturgian_warrior\""));
            }

            if (bands.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs bands=\"...\", the bands a start of this culture can roll", isWarning: true));
            }

            return new StartCultureOption(id, GameId(element, "equipment", where, file, line, issues), bands.Where(ContentIds.IsValid).ToList());
        }

        private static StartRoll ReadRoll(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            Unknown(element, new HashSet<string> { "skills", "skillMin", "skillMax", "focus", "traits", "artifactRarity", "skillPool", "traitPool" }, where, file, line, issues);
            var d = StartRoll.Default;
            var skillMin = EventDefinitions.Int(element, "skillMin", d.SkillMin, 0, MaxSkill, where, file, line, issues);
            var skillMax = EventDefinitions.Int(element, "skillMax", d.SkillMax, 0, MaxSkill, where, file, line, issues);
            if (skillMax < skillMin)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: skillMax must be at least skillMin"));
            }

            ArtifactRarity? rarity = d.ArtifactRarity;
            var rarityText = EventDefinitions.Attr(element, "artifactRarity");
            if (rarityText == "none")
            {
                rarity = null;
            }
            else if (rarityText != null)
            {
                if (ArtifactRarities.TryParse(rarityText, out var parsed))
                {
                    rarity = parsed;
                }
                else
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: artifactRarity=\"{rarityText}\" must be none or {string.Join(", ", ArtifactRarities.All.Select(ArtifactRarities.Name))}"));
                }
            }

            var skillPool = Words(EventDefinitions.Attr(element, "skillPool"));
            var traitPool = Words(EventDefinitions.Attr(element, "traitPool"));
            foreach (var trait in traitPool.Where(t => !StartRoll.DefaultTraits.Contains(t)))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: trait \"{trait}\" must be one of {string.Join(", ", StartRoll.DefaultTraits)}"));
            }

            var skills = skillPool.Count == 0 ? d.Skills : skillPool;
            var traits = traitPool.Count == 0 ? d.Traits : traitPool;
            return new StartRoll(
                EventDefinitions.Int(element, "skills", d.SkillCount, 0, skills.Count, where, file, line, issues),
                skillMin,
                Math.Max(skillMin, skillMax),
                EventDefinitions.Int(element, "traits", d.TraitCount, 0, traits.Count, where, file, line, issues),
                EventDefinitions.Int(element, "focus", d.Focus, 0, 5, where, file, line, issues),
                rarity,
                skills,
                traits);
        }

        private static StartOffer? ReadOffer(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            Unknown(element, new HashSet<string> { "purpose", "band", "artifact", "cost", "count" }, where, file, line, issues);
            var kinds = new[] { ("purpose", StartOfferKind.Purpose), ("band", StartOfferKind.Band), ("artifact", StartOfferKind.Artifact) }
                .Where(k => EventDefinitions.Attr(element, k.Item1) != null).ToList();
            if (kinds.Count != 1)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs exactly one of purpose=, band= or artifact="));
                return null;
            }

            var (attribute, kind) = kinds[0];
            var id = ContentRef(element, attribute, where, file, line, issues);
            if (id == null)
            {
                return null;
            }

            if (kind != StartOfferKind.Band && EventDefinitions.Attr(element, "count") != null)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: only a band offer has a count", isWarning: true));
            }

            return new StartOffer(kind, id, EventDefinitions.Int(element, "cost", 0, 0, 1000, where, file, line, issues),
                kind == StartOfferKind.Band ? EventDefinitions.Int(element, "count", 1, 1, 10, where, file, line, issues) : 1, line);
        }

        private static string? ContentRef(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var id = EventDefinitions.Attr(element, name);
            if (id == null || !ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs {name}=\"mypack:...\"" + (id == null ? string.Empty : $", not \"{id}\"")));
                return null;
            }

            return id;
        }

        private static string? GameId(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var id = EventDefinitions.Attr(element, name);
            if (id != null && !GameIdPattern.IsMatch(id))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name}=\"{id}\" must be the game's id, letters, digits and underscores"));
                return null;
            }

            return id;
        }

        private static List<string> Words(string? text) =>
            text == null ? new List<string>() : text.Split(new[] { ' ', ',', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();

        private static void Unknown(XElement element, HashSet<string> known, string where, string file, int line, List<ContentIssue> issues)
        {
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!known.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }
        }
    }
}
