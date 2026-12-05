using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.Systems.Bands;
using LOA.Systems.Camp;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.Localization;

namespace LOA.UI.Events
{
    /// <summary>
    /// Turns a <see cref="ScriptLine"/> into the player's language (C15): the template is a localization string, and
    /// each "@kind:id" value is looked up in the game. Checked against refs/1.5.7: TextObject.SetTextVariable,
    /// Skills.All (TaleWorlds.CampaignSystem.Extensions), PropertyObject.Name, DefaultTraits and Hero.Name.
    /// </summary>
    internal static class ScriptLineText
    {
        /// <summary>What an option or decision with no effects says it does.</summary>
        public static string NothingHappens => new TextObject("{=loa_script_nothing_happens}Nothing happens.").ToString();

        public static string Render(ScriptLine line, ScriptContext? context)
        {
            try
            {
                var text = new TextObject(line.Template);
                foreach (var pair in line.Variables)
                {
                    text.SetTextVariable(pair.Key, Value(pair.Value, context));
                }

                return text.ToString();
            }
            catch (Exception ex)
            {
                LoaLog.Warn("Events", $"Could not show the line {line.Template}: {ex.Message}");
                return line.Plain();
            }
        }

        /// <summary>The lines one per row, each coloured green or red the way vanilla's tooltips are.</summary>
        public static string RenderAll(IEnumerable<ScriptLine> lines, ScriptContext? context, bool coloured = true) =>
            string.Join("\n", lines.Select(l => coloured ? Colour(Render(l, context), l.IsGood) : Render(l, context)));

        public static string Colour(string text, bool good) => $"<a style=\"{(good ? "Loa.Event.Good" : "Loa.Event.Bad")}\">{text}</a>";

        private static string Value(string value, ScriptContext? context)
        {
            if (value.StartsWith("{=", StringComparison.Ordinal))
            {
                return new TextObject(value).ToString();
            }

            if (!value.StartsWith("@", StringComparison.Ordinal))
            {
                return value;
            }

            var colon = value.IndexOf(':');
            if (colon < 0)
            {
                return value;
            }

            var kind = value.Substring(1, colon - 1);
            var id = value.Substring(colon + 1);
            switch (kind)
            {
                case "stat":
                    return new TextObject(CampTexts.StatNameTemplate(id)).ToString();
                case "skill":
                    return Skills.All.FirstOrDefault(s => string.Equals(s.StringId, id, StringComparison.OrdinalIgnoreCase))?.Name?.ToString() ?? id;
                case "trait":
                    return TraitName(id);
                case "traitlevel":
                    return TraitLevelName(id);
                case "scope":
                    return HeroName(id, context);
                case "hero":
                    return CampaignContracts.FindHero(id)?.Name?.ToString() ?? new TextObject("{=loa_event_someone}someone").ToString();
                case "secret":
                    var secret = LoaServices.Content?.Secrets.Find(id);
                    return secret?.Name == null ? id : new TextObject(secret.Name).ToString();
                case "artifact":
                    // A tiered template such as loa:charm_masterwork has no name of its own: "a masterwork charm".
                    var artifact = LoaServices.Content?.Artifacts.Find(id);
                    return artifact == null ? id : LOA.Systems.Artifacts.ArtifactTexts.TemplateName(artifact);
                case "culture":
                    return CampaignRestoration.Adjective(id);
                case "band":
                    return BandName(id) ?? id;
                default:
                    return id;
            }
        }

        internal static string? BandName(string id)
        {
            var band = LoaServices.Content?.Bands.Find(id);
            return band == null ? null : BandTexts.NameOf(band.Id, band.TroopId);
        }

        private static string HeroName(string scope, ScriptContext? context)
        {
            string? heroId = null;
            if (scope == ScriptContext.Root)
            {
                heroId = LoaServices.World.MainHeroId;
            }
            else if (context != null && context.HeroScopes.TryGetValue(scope, out var id))
            {
                heroId = id;
            }

            var hero = heroId == null ? null : CampaignContracts.FindHero(heroId);
            return hero?.Name?.ToString() ?? new TextObject("{=loa_event_someone}someone").ToString();
        }

        /// <summary>"valor/2" as the game names that level, e.g. "Fearless"; the trait's name and level when it has none.</summary>
        private static string TraitLevelName(string id)
        {
            var slash = id.LastIndexOf('/');
            if (slash < 0 || !int.TryParse(id.Substring(slash + 1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var level))
            {
                return TraitName(id);
            }

            var trait = id.Substring(0, slash);
            var name = LOA.Adapters.CampaignHeroes.TraitLevelName(trait, level);
            return name.Length > 0 ? name : TraitName(trait) + " " + ScriptLine.Signed(level);
        }

        private static string TraitName(string trait)
        {
            TraitObject? traitObject;
            switch (trait)
            {
                case TraitNames.Mercy: traitObject = DefaultTraits.Mercy; break;
                case TraitNames.Valor: traitObject = DefaultTraits.Valor; break;
                case TraitNames.Honor: traitObject = DefaultTraits.Honor; break;
                case TraitNames.Generosity: traitObject = DefaultTraits.Generosity; break;
                case TraitNames.Calculating: traitObject = DefaultTraits.Calculating; break;
                default: traitObject = null; break;
            }

            return traitObject?.Name?.ToString() ?? trait;
        }
    }
}
