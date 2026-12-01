using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>How a company with a goal spends its days (C25).</summary>
    public enum AdventurerBehaviour
    {
        /// <summary>Takes contracts from the board, and buys bands with what it earns.</summary>
        Contracts,

        /// <summary>Travels between towns.</summary>
        Wander,
    }

    /// <summary>A &lt;Goal&gt;: what an NPC adventurer company is after.</summary>
    public sealed class AdventurerGoalTemplate
    {
        public AdventurerGoalTemplate(string id, string name, string description, AdventurerBehaviour behaviour, int weight)
        {
            Id = id;
            Name = name;
            Description = description;
            Behaviour = behaviour;
            Weight = weight;
        }

        public string Id { get; }

        public string Name { get; }

        /// <summary>What the leader says about it when the player asks.</summary>
        public string Description { get; }

        public AdventurerBehaviour Behaviour { get; }

        /// <summary>How often generated companies get it, against the other goals' weights. 0 for named companies only.</summary>
        public int Weight { get; }
    }

    /// <summary>A band a named company starts with.</summary>
    public sealed class AdventurerBandTemplate
    {
        public AdventurerBandTemplate(string bandId, int count)
        {
            BandId = bandId;
            Count = count;
        }

        public string BandId { get; }

        /// <summary>How many of the band.</summary>
        public int Count { get; }
    }

    /// <summary>An &lt;Adventurer&gt;: a named NPC adventurer from a content pack.</summary>
    public sealed class NamedAdventurerTemplate
    {
        public NamedAdventurerTemplate(string id, string name, string? companyName, string? culture, string goal, string? spawnNear, bool unique,
            int gold, string? setting, IReadOnlyList<AdventurerBandTemplate> bands, int line, string file)
        {
            Id = id;
            Name = name;
            CompanyName = companyName;
            Culture = culture;
            Goal = goal;
            SpawnNear = spawnNear;
            Unique = unique;
            Gold = gold;
            Setting = setting;
            Bands = bands;
            Line = line;
            File = file;
        }

        public string Id { get; }

        /// <summary>The leader's name text.</summary>
        public string Name { get; }

        public string? CompanyName { get; }

        /// <summary>A culture id ("vlandia"), or null for a random one.</summary>
        public string? Culture { get; }

        public string Goal { get; }

        /// <summary>A settlement id it appears at, or null for near the player.</summary>
        public string? SpawnNear { get; }

        /// <summary>True if only one can live at a time, and none comes back once it is gone.</summary>
        public bool Unique { get; }

        public int Gold { get; }

        public string? Setting { get; }

        public IReadOnlyList<AdventurerBandTemplate> Bands { get; }

        public int Line { get; }

        public string File { get; }
    }

    /// <summary>
    /// Reads an &lt;Adventurers&gt; file (C25).
    /// <code>
    /// &lt;Adventurers&gt;
    ///   &lt;Goal id="mypack:fortune_hunter" name="{=...}Fortune hunter" description="{=...}..." behaviour="contracts|wander" weight="3" [mode]/&gt;
    ///   &lt;Adventurer id="mypack:aldric" name="{=...}Aldric" [company="{=...}The Grey Lances"] [culture="vlandia"] goal="mypack:fortune_hunter"
    ///       [spawnNear="town_V1"] [unique="true"] [gold="2000"] [setting="calradia"] [mode]&gt;
    ///     &lt;Band template="loa:vlandian_footman" [count="2"]/&gt;
    ///   &lt;/Adventurer&gt;
    /// &lt;/Adventurers&gt;
    /// </code>
    /// </summary>
    internal static class AdventurerDefinitions
    {
        public const string RootElement = "Adventurers";
        public const string GoalElement = "Goal";
        public const string AdventurerElement = "Adventurer";
        public const string BandElement = "Band";

        private static readonly HashSet<string> GoalAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "description", "behaviour", "weight",
        };

        private static readonly HashSet<string> AdventurerAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "company", "culture", "goal", "spawnNear", "unique", "gold", "setting",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var issues = new List<ContentIssue>();
                bool applied;
                switch (element.Name.LocalName)
                {
                    case GoalElement:
                    {
                        var goal = ReadGoal(element, file, line, issues, out var id, out var mode);
                        set.AddIssues(issues);
                        applied = id.Length > 0 && (goal != null || mode == ContentMode.Remove) && !issues.Any(i => !i.IsWarning)
                            && set.AdventurerGoals.Apply(set, pack, id, mode, goal, file, line);
                        break;
                    }

                    case AdventurerElement:
                    {
                        var adventurer = ReadAdventurer(element, file, line, issues, out var id, out var mode);
                        set.AddIssues(issues);
                        applied = id.Length > 0 && (adventurer != null || mode == ContentMode.Remove) && !issues.Any(i => !i.IsWarning)
                            && set.NamedAdventurers.Apply(set, pack, id, mode, adventurer, file, line);
                        break;
                    }

                    default:
                        set.AddIssue(new ContentIssue(file, line,
                            $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <{GoalElement}> or <{AdventurerElement}>"));
                        continue;
                }

                if (applied)
                {
                    pack.DefinitionCount++;
                }
            }
        }

        /// <summary>Checks each named adventurer's goal and bands once every pack has loaded.</summary>
        public static void CheckAfterLoad(ContentSet set)
        {
            foreach (var entry in set.NamedAdventurers.Entries)
            {
                if (!set.AdventurerGoals.Contains(entry.Value.Goal))
                {
                    set.AddIssue(new ContentIssue(entry.File, entry.Line,
                        $"<Adventurer id=\"{entry.Id}\">: there is no goal \"{entry.Value.Goal}\". Check the id, and that the pack defining it is loaded"));
                }

                foreach (var band in entry.Value.Bands.Where(b => !set.Bands.Contains(b.BandId)))
                {
                    set.AddIssue(new ContentIssue(entry.File, entry.Line,
                        $"<Adventurer id=\"{entry.Id}\">: there is no band \"{band.BandId}\", so it starts without it", isWarning: true));
                }
            }
        }

        private static AdventurerGoalTemplate? ReadGoal(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Goal>", "mypack:fortune_hunter", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Goal id=\"{id}\">";
            CheckAttributes(element, GoalAttributes, where, file, line, issues);
            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode) || mode == ContentMode.Remove)
            {
                return null;
            }

            var name = EventDefinitions.Text(element, "name", where, file, line, issues);
            var description = EventDefinitions.Text(element, "description", where, file, line, issues);
            var behaviourText = EventDefinitions.Attr(element, "behaviour");
            AdventurerBehaviour behaviour;
            switch (behaviourText)
            {
                case "contracts":
                    behaviour = AdventurerBehaviour.Contracts;
                    break;
                case "wander":
                    behaviour = AdventurerBehaviour.Wander;
                    break;
                default:
                    issues.Add(new ContentIssue(file, line, $"{where} needs behaviour=\"contracts\" or \"wander\""));
                    return null;
            }

            var weight = EventDefinitions.Int(element, "weight", 1, 0, 1000, where, file, line, issues);
            return name == null || description == null ? null : new AdventurerGoalTemplate(id, name, description, behaviour, weight);
        }

        private static NamedAdventurerTemplate? ReadAdventurer(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            mode = ContentMode.Replace;
            id = EventDefinitions.Attr(element, "id") ?? string.Empty;
            if (!EventDefinitions.CheckId(id, "<Adventurer>", "mypack:aldric", file, line, issues))
            {
                id = string.Empty;
                return null;
            }

            var where = $"<Adventurer id=\"{id}\">";
            CheckAttributes(element, AdventurerAttributes, where, file, line, issues);
            if (!EventDefinitions.ReadMode(element, file, line, issues, ref mode) || mode == ContentMode.Remove)
            {
                return null;
            }

            var name = EventDefinitions.Text(element, "name", where, file, line, issues);
            var company = EventDefinitions.OptionalText(element, "company", where, file, line, issues);
            var goal = EventDefinitions.Attr(element, "goal");
            if (goal == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs goal=\"...\", a <Goal> id"));
            }

            var uniqueText = EventDefinitions.Attr(element, "unique");
            if (uniqueText != null && uniqueText != "true" && uniqueText != "false")
            {
                issues.Add(new ContentIssue(file, line, $"{where}: unique=\"{uniqueText}\" must be \"true\" or \"false\""));
            }

            var gold = EventDefinitions.Int(element, "gold", 1000, 0, 1000000, where, file, line, issues);
            var bands = new List<AdventurerBandTemplate>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName != BandElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <{child.Name.LocalName}> can't go here. Use <{BandElement} template=\"...\">"));
                    continue;
                }

                foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    if (attribute.Name.LocalName != "template" && attribute.Name.LocalName != "count")
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} <{BandElement}>: unknown attribute {attribute.Name.LocalName}"));
                    }
                }

                var template = EventDefinitions.Attr(child, "template");
                if (template == null)
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where} <{BandElement}> needs template=\"...\", a band id"));
                    continue;
                }

                bands.Add(new AdventurerBandTemplate(template, EventDefinitions.Int(child, "count", 1, 1, 10, $"{where} <{BandElement}>", file, childLine, issues)));
            }

            return name == null || goal == null
                ? null
                : new NamedAdventurerTemplate(id, name, company, EventDefinitions.Attr(element, "culture"), goal, EventDefinitions.Attr(element, "spawnNear"),
                    uniqueText != "false", gold, EventDefinitions.Attr(element, "setting"), bands, line, file);
        }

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
