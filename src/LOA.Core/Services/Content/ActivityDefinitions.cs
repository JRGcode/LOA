using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>One stage of an activity's run, such as the hunt's tracking, with how many dilemmas it draws.</summary>
    public sealed class ActivityPhase
    {
        public ActivityPhase(string id, int dilemmas, bool stretch, string name = "")
        {
            Id = id;
            Dilemmas = dilemmas;
            Stretch = stretch;
            Name = name;
        }

        public string Id { get; }

        /// <summary>The phase's name in the activity window, such as "{=loa_hunt_phase_tracking}Tracking". Empty when not given.</summary>
        public string Name { get; }

        public int Dilemmas { get; }

        /// <summary>Takes the extra dilemmas when the settings ask for more than the phases add up to.</summary>
        public bool Stretch { get; }
    }

    /// <summary>A risk level the activity's quarry can have: its base chance and the prestige and renown a success gives.</summary>
    public sealed class ActivityRisk
    {
        public ActivityRisk(string id, int chance, int prestige, float renown)
        {
            Id = id;
            Chance = chance;
            Prestige = prestige;
            Renown = renown;
        }

        public string Id { get; }

        public int Chance { get; }

        public int Prestige { get; }

        public float Renown { get; }
    }

    /// <summary>What a &lt;Chance&gt; line counts.</summary>
    public enum ActivityChanceKind
    {
        /// <summary>The player's best skill of the listed ones: value / per, at most max.</summary>
        Skill,

        /// <summary>A trait's level times per.</summary>
        Trait,

        /// <summary>A modifier stat's flat total, one line per source.</summary>
        Stat,

        /// <summary>A flat value while a camp attachment is built.</summary>
        Attachment,

        /// <summary>The camp officer's best listed skill: value / per, at most max.</summary>
        Officer,

        /// <summary>A flat value while the player is wounded.</summary>
        Wounded,
    }

    /// <summary>One part of an activity's success chance, shown as its own tooltip line.</summary>
    public sealed class ActivityChanceRule
    {
        public ActivityChanceRule(ActivityChanceKind kind, string label, IReadOnlyList<string> skills, string? trait, string? stat, string? attachment,
            string? officer, int per, int max, int value, IReadOnlyList<string> risks, IReadOnlyList<string> terrains)
        {
            Kind = kind;
            Label = label;
            Skills = skills;
            Trait = trait;
            Stat = stat;
            Attachment = attachment;
            Officer = officer;
            Per = per;
            Max = max;
            Value = value;
            Risks = risks;
            Terrains = terrains;
        }

        public ActivityChanceKind Kind { get; }

        /// <summary>"{=..}Weapon skill": the tooltip line's name.</summary>
        public string Label { get; }

        public IReadOnlyList<string> Skills { get; }

        public string? Trait { get; }

        public string? Stat { get; }

        public string? Attachment { get; }

        public string? Officer { get; }

        /// <summary>Skill points (or, for a trait, chance points per level) for one point of chance.</summary>
        public int Per { get; }

        /// <summary>The most it adds. 0 for no cap.</summary>
        public int Max { get; }

        /// <summary>The flat value of an attachment or wounded line.</summary>
        public int Value { get; }

        /// <summary>Counts only for quarry of these risks. Empty for any.</summary>
        public IReadOnlyList<string> Risks { get; }

        /// <summary>Counts only on these terrains (lower case). Empty for any.</summary>
        public IReadOnlyList<string> Terrains { get; }
    }

    /// <summary>
    /// An outcome tier: the final roll lands here when it beats the chance by at least <see cref="Margin"/> (or always,
    /// when it has none) and the quarry's risk is one of <see cref="Risks"/>. Its event shows the result and gives
    /// the rewards.
    /// </summary>
    public sealed class ActivityOutcome
    {
        public ActivityOutcome(string id, int? margin, string eventId, IReadOnlyList<string> risks)
        {
            Id = id;
            Margin = margin;
            EventId = eventId;
            Risks = risks;
        }

        public string Id { get; }

        /// <summary>The chance minus the roll (0–99) must be at least this. Above 0 means the roll succeeded.</summary>
        public int? Margin { get; }

        public string EventId { get; }

        public IReadOnlyList<string> Risks { get; }

        public bool Success => Margin > 0;
    }

    /// <summary>
    /// An &lt;Activity&gt; (Activities phase): something the player plans from the camp's Decisions tab, travels to,
    /// and plays as a run of dilemmas ending in one roll. The hunt is the first. The run's code is generic; its
    /// numbers, phases, chance and outcomes are all here.
    /// </summary>
    public sealed class ActivityTemplate : ISettingTagged
    {
        public ActivityTemplate(string id, string title, string text, string? art, string? setting, int cost, int cooldownDays, float travelDays,
            int siteDays, string startEvent, string category, int minChance, int maxChance, int minHours, int maxHours,
            IReadOnlyList<ActivityPhase> phases, IReadOnlyList<ActivityRisk> risks, IReadOnlyList<ActivityChanceRule> chance,
            IReadOnlyList<ActivityOutcome> outcomes)
        {
            Id = id;
            Title = title;
            Text = text;
            Art = art;
            Setting = setting;
            Cost = cost;
            CooldownDays = cooldownDays;
            TravelDays = travelDays;
            SiteDays = siteDays;
            StartEvent = startEvent;
            Category = category;
            MinChance = minChance;
            MaxChance = maxChance;
            MinHours = minHours;
            MaxHours = maxHours;
            Phases = phases;
            Risks = risks;
            Chance = chance;
            Outcomes = outcomes;
        }

        public string Id { get; }

        public string Title { get; }

        public string Text { get; }

        public string? Art { get; }

        public string? Setting { get; }

        /// <summary>Gold paid when the player confirms the grounds.</summary>
        public int Cost { get; }

        /// <summary>Days from planning before it can be planned again.</summary>
        public int CooldownDays { get; }

        /// <summary>How far, in days of the party's travel, the planning map offers grounds.</summary>
        public float TravelDays { get; }

        /// <summary>Days the site waits for the party before the plan lapses.</summary>
        public int SiteDays { get; }

        /// <summary>The event shown on arrival, where the player picks the quarry.</summary>
        public string StartEvent { get; }

        /// <summary>The event category its dilemmas carry (trigger="activity").</summary>
        public string Category { get; }

        public int MinChance { get; }

        public int MaxChance { get; }

        /// <summary>Campaign hours between dilemmas: a random whole number from min to max.</summary>
        public int MinHours { get; }

        public int MaxHours { get; }

        public IReadOnlyList<ActivityPhase> Phases { get; }

        public IReadOnlyList<ActivityRisk> Risks { get; }

        public IReadOnlyList<ActivityChanceRule> Chance { get; }

        public IReadOnlyList<ActivityOutcome> Outcomes { get; }

        public ActivityRisk? Risk(string id) => Risks.FirstOrDefault(r => r.Id == id);

        /// <summary>How many dilemmas each phase draws when the settings ask for <paramref name="wanted"/> in all.</summary>
        public IReadOnlyList<int> DilemmaCounts(int wanted)
        {
            var counts = Phases.Select(p => p.Dilemmas).ToList();
            var extra = wanted - counts.Sum();
            var stretch = Phases.Select((p, i) => (p, i)).Where(x => x.p.Stretch).Select(x => x.i).ToList();
            for (var n = 0; extra > 0 && stretch.Count > 0; n++, extra--)
            {
                counts[stretch[n % stretch.Count]]++;
            }

            return counts;
        }
    }

    /// <summary>
    /// A &lt;Quarry&gt;: what an activity's start event offers, by risk. The hunt offers one of each risk that fits the
    /// grounds' culture and terrain.
    /// </summary>
    public sealed class QuarryTemplate : ISettingTagged
    {
        public QuarryTemplate(string id, string activity, string risk, string name, string trophy, IReadOnlyList<string> cultures,
            IReadOnlyList<string> terrains, int weight, string? setting)
        {
            Id = id;
            Activity = activity;
            Risk = risk;
            Name = name;
            Trophy = trophy;
            Cultures = cultures;
            Terrains = terrains;
            Weight = weight;
            Setting = setting;
        }

        public string Id { get; }

        public string Activity { get; }

        public string Risk { get; }

        /// <summary>"{=..}red deer": used in the start event's and dilemmas' text as {QUARRY}.</summary>
        public string Name { get; }

        /// <summary>The artifact type its trophy is made as (give_activity_trophy).</summary>
        public string Trophy { get; }

        /// <summary>Culture ids whose lands it lives in. Empty for anywhere.</summary>
        public IReadOnlyList<string> Cultures { get; }

        /// <summary>Lower-case terrain names it prefers. Empty for any.</summary>
        public IReadOnlyList<string> Terrains { get; }

        public int Weight { get; }

        public string? Setting { get; }
    }

    /// <summary>
    /// Reads an &lt;Activities&gt; file.
    /// <code>
    /// &lt;Activities&gt;
    ///   &lt;Activity id="loa:hunt" title="{=..}" text="{=..}" [art=".."] cost="300" cooldownDays="30" travelDays="2" siteDays="5"
    ///             startEvent="loa:hunt_quarry" category="loa:hunt" [minChance="5"] [maxChance="80"] [minHours="2"] [maxHours="4"]&gt;
    ///     &lt;Phase id="tracking" dilemmas="2" [stretch="true"]/&gt;
    ///     &lt;Risk id="low" chance="55" prestige="5" renown="3"/&gt;
    ///     &lt;Chance type="skill|trait|stat|attachment|officer|wounded" label="{=..}" .../&gt;
    ///     &lt;Outcome id="famed" [margin="40"] event="loa:hunt_end_famed" [risks="medium high"]/&gt;
    ///   &lt;/Activity&gt;
    ///   &lt;Quarry id="loa:red_deer" activity="loa:hunt" risk="low" name="{=..}" trophy="loa:trophy_antlers"
    ///          [cultures="vlandia empire"] [terrain="forest plain"] [weight="10"] [setting="calradia"]/&gt;
    /// &lt;/Activities&gt;
    /// </code>
    /// Neither can be merged: replace the whole element.
    /// </summary>
    internal static class ActivityDefinitions
    {
        public const string RootElement = "Activities";
        public const string ActivityElement = "Activity";
        public const string QuarryElement = "Quarry";

        private static readonly HashSet<string> ActivityAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "title", "text", "art", "setting", "cost", "cooldownDays", "travelDays", "siteDays", "startEvent", "category",
            "minChance", "maxChance", "minHours", "maxHours",
        };

        private static readonly HashSet<string> QuarryAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "activity", "risk", "name", "trophy", "cultures", "terrain", "weight", "setting",
        };

        private static readonly HashSet<string> ChanceAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "type", "label", "skills", "trait", "stat", "attachment", "officer", "per", "max", "value", "risks", "terrain",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var issues = new List<ContentIssue>();
                var name = element.Name.LocalName;
                if (name == ActivityElement)
                {
                    var template = ReadActivity(element, file, line, issues, out var id, out var mode);
                    set.AddIssues(issues);
                    if (id.Length > 0 && (template != null || mode == ContentMode.Remove) && !issues.Any(i => !i.IsWarning)
                        && set.Activities.Apply(set, pack, id, mode, template, file, line))
                    {
                        pack.DefinitionCount++;
                    }
                }
                else if (name == QuarryElement)
                {
                    var quarry = ReadQuarry(element, file, line, issues, out var id, out var mode);
                    set.AddIssues(issues);
                    if (id.Length > 0 && (quarry != null || mode == ContentMode.Remove) && !issues.Any(i => !i.IsWarning)
                        && set.Quarries.Apply(set, pack, id, mode, quarry, file, line))
                    {
                        pack.DefinitionCount++;
                    }
                }
                else
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{ActivityElement}> or <{QuarryElement}>"));
                }
            }
        }

        /// <summary>After every pack: the events, categories and artifact types the activities and quarries name must exist.</summary>
        public static void CheckAfterLoad(ContentSet set)
        {
            foreach (var entry in set.Activities.Entries)
            {
                var activity = entry.Value;
                var where = $"<Activity id=\"{activity.Id}\">";
                foreach (var eventId in new[] { activity.StartEvent }.Concat(activity.Outcomes.Select(o => o.EventId)))
                {
                    if (!set.Events.Contains(eventId))
                    {
                        set.AddIssue(new ContentIssue(entry.File, entry.Line, $"{where} names event \"{eventId}\", which no pack defines"));
                    }
                }

                if (!set.Events.Entries.Any(e => e.Value.Trigger == EventTriggers.Activity && e.Value.Category == activity.Category))
                {
                    set.AddIssue(new ContentIssue(entry.File, entry.Line,
                        $"{where} has no dilemmas: no event has trigger=\"activity\" and category=\"{activity.Category}\"", isWarning: true));
                }

                foreach (var risk in activity.Risks)
                {
                    if (!set.Quarries.Entries.Any(q => q.Value.Activity == activity.Id && q.Value.Risk == risk.Id))
                    {
                        set.AddIssue(new ContentIssue(entry.File, entry.Line, $"{where} has no <Quarry> of risk \"{risk.Id}\"", isWarning: true));
                    }
                }
            }

            foreach (var entry in set.Quarries.Entries)
            {
                var quarry = entry.Value;
                var where = $"<Quarry id=\"{quarry.Id}\">";
                var activity = set.Activities.Find(quarry.Activity);
                if (activity == null)
                {
                    set.AddIssue(new ContentIssue(entry.File, entry.Line, $"{where} names activity \"{quarry.Activity}\", which no pack defines"));
                }
                else if (activity.Risk(quarry.Risk) == null)
                {
                    set.AddIssue(new ContentIssue(entry.File, entry.Line,
                        $"{where} has risk=\"{quarry.Risk}\"; {quarry.Activity} has {string.Join(", ", activity.Risks.Select(r => r.Id))}"));
                }

                if (!set.ArtifactTypes.Contains(quarry.Trophy))
                {
                    set.AddIssue(new ContentIssue(entry.File, entry.Line, $"{where} names trophy type \"{quarry.Trophy}\", which no pack defines"));
                }
            }
        }

        private static ActivityTemplate? ReadActivity(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Activity>", "mypack:falconry", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Activity id=\"{id}\">";
            CheckAttributes(element, ActivityAttributes, where, file, line, issues);
            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode) || mode == ContentMode.Remove)
            {
                return null;
            }

            var title = EventDefinitions.Text(element, "title", where, file, line, issues) ?? string.Empty;
            var text = EventDefinitions.Text(element, "text", where, file, line, issues) ?? string.Empty;
            var cost = EventDefinitions.Int(element, "cost", 0, 0, 1000000, where, file, line, issues);
            var cooldown = EventDefinitions.Int(element, "cooldownDays", 0, 0, 3650, where, file, line, issues);
            var siteDays = EventDefinitions.Int(element, "siteDays", 5, 1, 60, where, file, line, issues);
            var minChance = EventDefinitions.Int(element, "minChance", 5, 0, 100, where, file, line, issues);
            var maxChance = EventDefinitions.Int(element, "maxChance", 95, 0, 100, where, file, line, issues);
            var minHours = EventDefinitions.Int(element, "minHours", 2, 1, 48, where, file, line, issues);
            var maxHours = EventDefinitions.Int(element, "maxHours", 4, 1, 48, where, file, line, issues);
            if (minChance > maxChance)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: minChance is above maxChance"));
            }

            if (minHours > maxHours)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: minHours is above maxHours"));
            }

            var travelDays = 2f;
            var travelText = EventDefinitions.Attr(element, "travelDays");
            if (travelText != null && (!float.TryParse(travelText, NumberStyles.Float, CultureInfo.InvariantCulture, out travelDays) || travelDays <= 0f || travelDays > 30f))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: travelDays=\"{travelText}\" must be a number above 0 and at most 30"));
            }

            var startEvent = RequireId(element, "startEvent", where, "mypack:falconry_start", file, line, issues);
            var category = RequireId(element, "category", where, "mypack:falconry", file, line, issues);

            var phases = new List<ActivityPhase>();
            var risks = new List<ActivityRisk>();
            var chance = new List<ActivityChanceRule>();
            var outcomes = new List<ActivityOutcome>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                switch (child.Name.LocalName)
                {
                    case "Phase":
                        var phaseId = EventDefinitions.Attr(child, "id") ?? string.Empty;
                        if (!ScopeNames.IsValid(phaseId) || phases.Any(p => p.Id == phaseId))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where}: each <Phase> needs its own id of lower case letters and underscores"));
                            break;
                        }

                        phases.Add(new ActivityPhase(phaseId, EventDefinitions.Int(child, "dilemmas", 1, 1, 8, where, file, childLine, issues),
                            EventDefinitions.Attr(child, "stretch") == "true",
                            EventDefinitions.OptionalText(child, "name", where + " <Phase>", file, childLine, issues) ?? string.Empty));
                        break;
                    case "Risk":
                        var riskId = EventDefinitions.Attr(child, "id") ?? string.Empty;
                        if (!ScopeNames.IsValid(riskId) || risks.Any(r => r.Id == riskId))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where}: each <Risk> needs its own id of lower case letters and underscores"));
                            break;
                        }

                        var renownText = EventDefinitions.Attr(child, "renown");
                        var renown = 0f;
                        if (renownText != null && (!float.TryParse(renownText, NumberStyles.Float, CultureInfo.InvariantCulture, out renown) || renown < 0f))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where}: <Risk id=\"{riskId}\"> renown must be a number of 0 or more"));
                        }

                        risks.Add(new ActivityRisk(riskId, EventDefinitions.Int(child, "chance", 50, 0, 100, where, file, childLine, issues),
                            EventDefinitions.Int(child, "prestige", 0, 0, 1000, where, file, childLine, issues), renown));
                        break;
                    case "Chance":
                        var rule = ReadChance(child, where, file, childLine, issues);
                        if (rule != null)
                        {
                            chance.Add(rule);
                        }

                        break;
                    case "Outcome":
                        var outcomeId = EventDefinitions.Attr(child, "id") ?? string.Empty;
                        if (!ScopeNames.IsValid(outcomeId))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where}: each <Outcome> needs an id of lower case letters and underscores"));
                            break;
                        }

                        var marginText = EventDefinitions.Attr(child, "margin");
                        int? margin = null;
                        if (marginText != null)
                        {
                            if (int.TryParse(marginText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= -100 && parsed <= 100)
                            {
                                margin = parsed;
                            }
                            else
                            {
                                issues.Add(new ContentIssue(file, childLine, $"{where}: <Outcome id=\"{outcomeId}\"> margin must be a whole number from -100 to 100"));
                            }
                        }

                        var eventId = RequireId(child, "event", where, "mypack:falconry_end", file, childLine, issues);
                        outcomes.Add(new ActivityOutcome(outcomeId, margin, eventId, List(child, "risks")));
                        break;
                    default:
                        issues.Add(new ContentIssue(file, childLine, $"<{child.Name.LocalName}> can't go in <{ActivityElement}>. Use <Phase>, <Risk>, <Chance> or <Outcome>"));
                        break;
                }
            }

            if (phases.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <Phase>"));
            }

            if (risks.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs at least one <Risk>"));
            }

            foreach (var outcome in outcomes)
            {
                foreach (var risk in outcome.Risks.Where(r => risks.All(k => k.Id != r)))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: <Outcome id=\"{outcome.Id}\"> names risk \"{risk}\", which the activity doesn't have"));
                }
            }

            foreach (var rule in chance)
            {
                foreach (var risk in rule.Risks.Where(r => risks.All(k => k.Id != r)))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: a <Chance> line names risk \"{risk}\", which the activity doesn't have"));
                }
            }

            // Every roll must land somewhere: the last outcome for each risk needs no margin.
            foreach (var risk in risks)
            {
                if (!outcomes.Any(o => o.Margin == null && (o.Risks.Count == 0 || o.Risks.Contains(risk.Id))))
                {
                    issues.Add(new ContentIssue(file, line, $"{where} needs an <Outcome> with no margin that risk \"{risk.Id}\" can reach, so every roll has an outcome"));
                }
            }

            return new ActivityTemplate(id, title, text, EventDefinitions.Attr(element, "art"), EventDefinitions.Attr(element, "setting"), cost, cooldown,
                travelDays, siteDays, startEvent, category, minChance, maxChance, minHours, maxHours, phases, risks, chance, outcomes);
        }

        private static ActivityChanceRule? ReadChance(XElement element, string where, string file, int line, List<ContentIssue> issues)
        {
            CheckAttributes(element, ChanceAttributes, where + " <Chance>", file, line, issues);
            var typeText = EventDefinitions.Attr(element, "type") ?? string.Empty;
            ActivityChanceKind kind;
            switch (typeText)
            {
                case "skill": kind = ActivityChanceKind.Skill; break;
                case "trait": kind = ActivityChanceKind.Trait; break;
                case "stat": kind = ActivityChanceKind.Stat; break;
                case "attachment": kind = ActivityChanceKind.Attachment; break;
                case "officer": kind = ActivityChanceKind.Officer; break;
                case "wounded": kind = ActivityChanceKind.Wounded; break;
                default:
                    issues.Add(new ContentIssue(file, line, $"{where}: <Chance> type must be skill, trait, stat, attachment, officer or wounded, not \"{typeText}\""));
                    return null;
            }

            // A stat line shows each modifier under its own source name, so it needs no label.
            var label = kind == ActivityChanceKind.Stat
                ? EventDefinitions.Attr(element, "label") ?? string.Empty
                : EventDefinitions.Text(element, "label", where + " <Chance>", file, line, issues) ?? string.Empty;
            var skills = List(element, "skills");
            var trait = EventDefinitions.Attr(element, "trait");
            var stat = EventDefinitions.Attr(element, "stat");
            var attachment = EventDefinitions.Attr(element, "attachment");
            var officer = EventDefinitions.Attr(element, "officer");
            var per = EventDefinitions.Int(element, "per", 1, 1, 1000, where, file, line, issues);
            var max = EventDefinitions.Int(element, "max", 0, 0, 100, where, file, line, issues);
            var value = EventDefinitions.Int(element, "value", 0, -100, 100, where, file, line, issues);
            switch (kind)
            {
                case ActivityChanceKind.Skill when skills.Count == 0:
                case ActivityChanceKind.Officer when skills.Count == 0 || officer == null:
                    issues.Add(new ContentIssue(file, line, $"{where}: <Chance type=\"{typeText}\"> needs skills{(kind == ActivityChanceKind.Officer ? " and officer" : string.Empty)}"));
                    return null;
                case ActivityChanceKind.Trait when trait == null:
                    issues.Add(new ContentIssue(file, line, $"{where}: <Chance type=\"trait\"> needs trait"));
                    return null;
                case ActivityChanceKind.Stat when stat == null || !StatCatalog.Defaults.Any(s => s.Key == stat):
                    issues.Add(new ContentIssue(file, line, $"{where}: <Chance type=\"stat\"> needs a known stat, not \"{stat}\""));
                    return null;
                case ActivityChanceKind.Attachment when attachment == null || value == 0:
                    issues.Add(new ContentIssue(file, line, $"{where}: <Chance type=\"attachment\"> needs attachment and a value other than 0"));
                    return null;
                case ActivityChanceKind.Wounded when value == 0:
                    issues.Add(new ContentIssue(file, line, $"{where}: <Chance type=\"wounded\"> needs a value other than 0"));
                    return null;
            }

            return new ActivityChanceRule(kind, label, skills, trait, stat, attachment, officer, per, max, value, List(element, "risks"),
                List(element, "terrain").Select(t => t.ToLowerInvariant()).ToList());
        }

        private static QuarryTemplate? ReadQuarry(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Quarry>", "mypack:wild_goat", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Quarry id=\"{id}\">";
            CheckAttributes(element, QuarryAttributes, where, file, line, issues);
            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode) || mode == ContentMode.Remove)
            {
                return null;
            }

            var activity = RequireId(element, "activity", where, "loa:hunt", file, line, issues);
            var risk = EventDefinitions.Attr(element, "risk") ?? string.Empty;
            if (risk.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs a risk, such as low, medium or high"));
            }

            var name = EventDefinitions.Text(element, "name", where, file, line, issues) ?? string.Empty;
            var trophy = RequireId(element, "trophy", where, "loa:trophy_antlers", file, line, issues);
            var weight = EventDefinitions.Int(element, "weight", 10, 1, 1000, where, file, line, issues);
            return new QuarryTemplate(id, activity, risk, name, trophy, List(element, "cultures"),
                List(element, "terrain").Select(t => t.ToLowerInvariant()).ToList(), weight, EventDefinitions.Attr(element, "setting"));
        }

        private static string RequireId(XElement element, string name, string where, string example, string file, int line, List<ContentIssue> issues)
        {
            var value = EventDefinitions.Attr(element, name) ?? string.Empty;
            if (!ContentIds.IsValid(value))
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs {name}, an id such as \"{example}\""));
            }

            return value;
        }

        private static IReadOnlyList<string> List(XElement element, string name) =>
            (EventDefinitions.Attr(element, name) ?? string.Empty).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);

        private static void CheckAttributes(XElement element, HashSet<string> known, string where, string file, int line, List<ContentIssue> issues)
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
