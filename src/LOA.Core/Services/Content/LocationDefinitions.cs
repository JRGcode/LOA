using System;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>A place worth seeing: the first visit by each hero gives trait XP.</summary>
    public sealed class LocationTemplate : ISettingTagged
    {
        public const string DefaultEvent = "loa:location_visit";

        public LocationTemplate(string id, string settlementId, string name, string text, string trait, int xp, string eventId, string? setting)
        {
            Id = id;
            SettlementId = settlementId;
            Name = name;
            Text = text;
            Trait = trait;
            Xp = xp;
            EventId = eventId;
            Setting = setting;
        }

        public string Id { get; }

        /// <summary>The game settlement's string id, without the kind in front.</summary>
        public string SettlementId { get; }

        public string Name { get; }
        public string Text { get; }

        /// <summary>A leveled trait id (it has a colon) or a personality trait name.</summary>
        public string Trait { get; }

        public int Xp { get; }

        /// <summary>The acknowledgement event shown on the first visit.</summary>
        public string EventId { get; }

        public string? Setting { get; }

        public bool IsLeveledTrait => Trait.Contains(":");
    }

    /// <summary>
    /// Reads a &lt;Locations&gt; file:
    /// &lt;Location id="mypack:old_library" settlement="town:town_ES4" name="{=..}" text="{=..}" trait="loa:roadwise" xp="30" [event=".."] [setting=".."] [mode=".."]/&gt;
    /// </summary>
    internal static class LocationDefinitions
    {
        public const string RootElement = "Locations";
        private static readonly string[] Known = { "id", "mode", "settlement", "name", "text", "trait", "xp", "event", "setting" };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                if (element.Name.LocalName != "Location")
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{element.Name.LocalName}> can't go in <{RootElement}>. Use <Location>"));
                    continue;
                }

                var id = EventDefinitions.Attr(element, "id") ?? string.Empty;
                var issues = new System.Collections.Generic.List<ContentIssue>();
                if (!EventDefinitions.CheckId(id, "<Location>", "mypack:old_library", file, line, issues))
                {
                    set.AddIssues(issues);
                    continue;
                }

                var mode = ContentMode.Replace;
                var template = EventDefinitions.ReadMode(element, file, line, issues, ref mode)
                    ? Read(element, id, file, line, issues, parser) : null;
                set.AddIssues(issues);
                if ((template != null || mode == ContentMode.Remove) && !issues.Any(i => !i.IsWarning)
                    && set.Locations.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private static LocationTemplate? Read(XElement element, string id, string file, int line,
            System.Collections.Generic.List<ContentIssue> issues, ScriptParser parser)
        {
            var where = $"<Location id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration && !Known.Contains(a.Name.LocalName)))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
            }

            var settlement = EventDefinitions.Attr(element, "settlement");
            var parts = settlement?.Split(':');
            if (parts == null || parts.Length != 2 || (parts[0] != "town" && parts[0] != "castle" && parts[0] != "village") || parts[1].Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs settlement=\"town:id\", \"castle:id\" or \"village:id\""));
            }

            var name = EventDefinitions.Text(element, "name", where, file, line, issues);
            var text = EventDefinitions.Text(element, "text", where, file, line, issues);
            var trait = EventDefinitions.Attr(element, "trait") ?? string.Empty;
            var leveled = trait.Contains(":");
            if (leveled ? !ContentIds.IsValid(trait) : !TraitNames.IsKnown(trait))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: trait must be a leveled trait id or one of {string.Join(", ", TraitNames.All)}"));
            }
            else if (leveled)
            {
                parser.References.Add(new ScriptReference(ScriptReferenceKind.LeveledTrait, trait, file, line));
            }

            var xp = EventDefinitions.Int(element, "xp", 0, 1, 500, where, file, line, issues);
            if (xp <= 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs xp from 1 to 500"));
            }

            var eventId = EventDefinitions.Attr(element, "event") ?? LocationTemplate.DefaultEvent;
            parser.References.Add(new ScriptReference(ScriptReferenceKind.Event, eventId, file, line));

            return issues.Any(i => !i.IsWarning) ? null
                : new LocationTemplate(id, parts![1], name!, text!, trait, xp, eventId, EventDefinitions.Attr(element, "setting"));
        }
    }
}
