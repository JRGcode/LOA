using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Spawns&gt; file: the parties contracts, events and schemes put on the map.
    /// <code>
    /// &lt;Spawns&gt;
    ///   &lt;Spawn id="mypack:road_raiders" [name="{=mypack_spawn_raiders}Road raiders"] [allegiance="bandit"]
    ///          [clan="clan:looters"] [template="party_template:looters_template"]
    ///          [strength="1"] min="6" max="40" behaviour="patrol|ambush|travel|flee|hold|hunt"
    ///          [radius="4"] [distance="3"] [lifetime="5"] [tracked="true|false"] [setting="calradia"] [mode="replace|remove"]&gt;
    ///     &lt;Troop id="troop:looter" [weight="1"]/&gt;
    ///   &lt;/Spawn&gt;
    /// &lt;/Spawns&gt;
    /// </code>
    /// A spawn needs a party template, &lt;Troop&gt;s or both. Spawns can't be merged: replace the whole spawn.
    /// Clan, template and troop ids are checked when the party spawns, as the game has them then.
    /// </summary>
    internal static class SpawnDefinitions
    {
        public const string RootElement = "Spawns";
        public const string SpawnElement = "Spawn";
        public const string TroopElement = "Troop";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "name", "allegiance", "clan", "template", "strength", "min", "max", "behaviour",
            "radius", "distance", "lifetime", "tracked", "setting", "artifact", "artifact_chance",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var name = element.Name.LocalName;
                if (name != SpawnElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{SpawnElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var template = Read(element, file, line, issues, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (set.Spawns.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private static SpawnTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, out string id, out ContentMode mode)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;

            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, "<Spawn> needs an id, e.g. id=\"mypack:road_raiders\""));
                return null;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"mypack:road_raiders\""));
                id = string.Empty;
                return null;
            }

            var where = $"<Spawn id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var modeText = Attr(element, "mode");
            switch (modeText)
            {
                case null:
                case "replace":
                    break;
                case "remove":
                    mode = ContentMode.Remove;
                    return null;
                default:
                    issues.Add(new ContentIssue(file, line, $"mode=\"{modeText}\" must be replace or remove"));
                    return null;
            }

            var allegiance = SpawnAllegiance.Bandit;
            var allegianceText = Attr(element, "allegiance");
            if (allegianceText == "faction")
            {
                allegiance = SpawnAllegiance.Faction;
                if (Attr(element, "clan") != null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: a faction party serves its settlement's clan, so it takes no clan attribute"));
                }
            }
            else if (allegianceText != null && allegianceText != "bandit")
            {
                issues.Add(new ContentIssue(file, line, $"{where}: allegiance=\"{allegianceText}\" must be bandit or faction"));
            }

            var clan = StripPrefix(Attr(element, "clan"), "clan:") ?? SpawnTemplate.DefaultClan;
            if (clan.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: clan=\"clan:\" names no clan"));
            }

            var partyTemplate = StripPrefix(Attr(element, "template"), "party_template:");
            if (partyTemplate != null && partyTemplate.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: template=\"party_template:\" names no party template"));
            }

            var troops = new List<SpawnTroop>();
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                if (child.Name.LocalName != TroopElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"<{child.Name.LocalName}> can't go in <{SpawnElement}>. Use <{TroopElement}>"));
                    continue;
                }

                var troop = StripPrefix(Attr(child, "id"), "troop:");
                if (string.IsNullOrEmpty(troop))
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <Troop> needs an id, e.g. id=\"troop:looter\""));
                    continue;
                }

                var weight = 1;
                var weightText = Attr(child, "weight");
                if (weightText != null && (!int.TryParse(weightText, NumberStyles.Integer, CultureInfo.InvariantCulture, out weight) || weight < 1 || weight > 1000))
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where}: <Troop id=\"troop:{troop}\"> weight=\"{weightText}\" must be a whole number from 1 to 1000"));
                    continue;
                }

                troops.Add(new SpawnTroop(troop!, weight));
            }

            if (partyTemplate == null && troops.Count == 0 && allegiance == SpawnAllegiance.Bandit)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs a template=\"party_template:...\", <Troop> entries or both"));
            }

            var strength = ReadFloat(element, "strength", SpawnTemplate.DefaultStrength, 0.01f, 20f, where, file, line, issues);
            var min = ReadInt(element, "min", where, file, line, issues);
            var max = ReadInt(element, "max", where, file, line, issues);
            if (min.HasValue && max.HasValue && min > max)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: min=\"{min}\" is more than max=\"{max}\""));
            }

            var behaviour = SpawnBehaviour.Patrol;
            var behaviourText = Attr(element, "behaviour");
            if (behaviourText == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs a behaviour: patrol, ambush, travel, flee, hold or hunt"));
            }
            else if (!TryBehaviour(behaviourText, out behaviour))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: behaviour=\"{behaviourText}\" must be patrol, ambush, travel, flee, hold or hunt"));
            }

            var radius = ReadFloat(element, "radius", SpawnTemplate.DefaultRadius, 0.5f, 50f, where, file, line, issues);
            var distance = ReadFloat(element, "distance", SpawnTemplate.DefaultDistance, 0f, 50f, where, file, line, issues);
            var lifetime = ReadFloat(element, "lifetime", SpawnTemplate.DefaultLifetimeDays, 0.1f, 365f, where, file, line, issues);

            var tracked = false;
            var trackedText = Attr(element, "tracked");
            if (trackedText != null && !bool.TryParse(trackedText, out tracked))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: tracked=\"{trackedText}\" must be true or false"));
            }

            var displayName = Attr(element, "name");
            if (displayName != null && !displayName.StartsWith("{=", StringComparison.Ordinal))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: name should have a text id so it can be translated, e.g. name=\"{{=mypack_spawn_name}}{displayName}\"", isWarning: true));
            }

            var artifact = Attr(element, "artifact");
            if (artifact != null && !ContentIds.IsValid(artifact))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: artifact=\"{artifact}\" must be an artifact id, e.g. \"mypack:wolf_helm\""));
            }

            var artifactChance = 1f;
            var chanceText = Attr(element, "artifact_chance");
            if (chanceText != null && (!float.TryParse(chanceText, NumberStyles.Float, CultureInfo.InvariantCulture, out artifactChance) || artifactChance < 0f || artifactChance > 1f))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: artifact_chance=\"{chanceText}\" must be a number from 0 to 1", isWarning: true));
                artifactChance = 1f;
            }

            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            return new SpawnTemplate(id, displayName, allegiance, clan, partyTemplate, troops, strength, min!.Value, max!.Value,
                behaviour, radius, distance, lifetime, tracked, Attr(element, "setting"), file, line, artifact, artifactChance);
        }

        /// <summary>Reads a behaviour name as content and the console write it.</summary>
        public static bool TryBehaviour(string text, out SpawnBehaviour behaviour)
        {
            switch (text)
            {
                case "patrol": behaviour = SpawnBehaviour.Patrol; return true;
                case "ambush": behaviour = SpawnBehaviour.Ambush; return true;
                case "travel": behaviour = SpawnBehaviour.Travel; return true;
                case "flee": behaviour = SpawnBehaviour.Flee; return true;
                case "hold": behaviour = SpawnBehaviour.Hold; return true;
                case "hunt": behaviour = SpawnBehaviour.Hunt; return true;
                default: behaviour = SpawnBehaviour.Patrol; return false;
            }
        }

        private static int? ReadInt(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs {name}=\"...\", a whole number from {SpawnTemplate.MinSizeLimit} to {SpawnTemplate.MaxSizeLimit}"));
                return null;
            }

            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                || value < SpawnTemplate.MinSizeLimit || value > SpawnTemplate.MaxSizeLimit)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name}=\"{text}\" must be a whole number from {SpawnTemplate.MinSizeLimit} to {SpawnTemplate.MaxSizeLimit}"));
                return null;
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

        private static string? StripPrefix(string? value, string prefix) =>
            value != null && value.StartsWith(prefix, StringComparison.Ordinal) ? value.Substring(prefix.Length) : value;

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
