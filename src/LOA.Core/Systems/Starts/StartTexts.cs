using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Artifacts;
using LOA.Systems.Camp;
using TaleWorlds.Localization;

namespace LOA.Systems.Starts
{
    /// <summary>
    /// Player-facing text for starts. The start screen is on the main menu, before a game has loaded its skills,
    /// traits, cultures and troops, so their names here are LOA's own text ids rather than the game's objects.
    /// </summary>
    public static class StartTexts
    {
        private static readonly Dictionary<string, string> SkillNames = new Dictionary<string, string>
        {
            ["OneHanded"] = "{=loa_start_skill_onehanded}One Handed",
            ["TwoHanded"] = "{=loa_start_skill_twohanded}Two Handed",
            ["Polearm"] = "{=loa_start_skill_polearm}Polearm",
            ["Bow"] = "{=loa_start_skill_bow}Bow",
            ["Crossbow"] = "{=loa_start_skill_crossbow}Crossbow",
            ["Throwing"] = "{=loa_start_skill_throwing}Throwing",
            ["Riding"] = "{=loa_start_skill_riding}Riding",
            ["Athletics"] = "{=loa_start_skill_athletics}Athletics",
            ["Crafting"] = "{=loa_start_skill_crafting}Smithing",
            ["Scouting"] = "{=loa_start_skill_scouting}Scouting",
            ["Tactics"] = "{=loa_start_skill_tactics}Tactics",
            ["Roguery"] = "{=loa_start_skill_roguery}Roguery",
            ["Charm"] = "{=loa_start_skill_charm}Charm",
            ["Leadership"] = "{=loa_start_skill_leadership}Leadership",
            ["Trade"] = "{=loa_start_skill_trade}Trade",
            ["Steward"] = "{=loa_start_skill_steward}Steward",
            ["Medicine"] = "{=loa_start_skill_medicine}Medicine",
            ["Engineering"] = "{=loa_start_skill_engineering}Engineering",
            ["Mariner"] = "{=loa_start_skill_mariner}Mariner",
            ["Boatswain"] = "{=loa_start_skill_boatswain}Boatswain",
            ["Shipmaster"] = "{=loa_start_skill_shipmaster}Shipmaster",
        };

        private static readonly Dictionary<string, string> TraitNames = new Dictionary<string, string>
        {
            ["mercy"] = "{=loa_start_trait_mercy}Mercy",
            ["valor"] = "{=loa_start_trait_valor}Valor",
            ["honor"] = "{=loa_start_trait_honor}Honor",
            ["generosity"] = "{=loa_start_trait_generosity}Generosity",
            ["calculating"] = "{=loa_start_trait_calculating}Calculating",
        };

        private static readonly Dictionary<string, string> CultureNames = new Dictionary<string, string>
        {
            ["aserai"] = "{=loa_start_culture_aserai}Aserai",
            ["battania"] = "{=loa_start_culture_battania}Battania",
            ["empire"] = "{=loa_start_culture_empire}Empire",
            ["khuzait"] = "{=loa_start_culture_khuzait}Khuzait",
            ["sturgia"] = "{=loa_start_culture_sturgia}Sturgia",
            ["vlandia"] = "{=loa_start_culture_vlandia}Vlandia",
            ["nord"] = "{=loa_start_culture_nord}Nords",
        };

        public static string SkillName(string id) => SkillNames.TryGetValue(id, out var text) ? new TextObject(text).ToString() : id;

        public static string TraitName(string id) => TraitNames.TryGetValue(id, out var text) ? new TextObject(text).ToString() : id;

        public static string CultureName(string? id) =>
            id == null ? string.Empty : CultureNames.TryGetValue(id, out var text) ? new TextObject(text).ToString() : Pretty(id);

        /// <summary>"Valor +1" or "Mercy -2".</summary>
        public static string TraitLine(StartTrait trait) =>
            new TextObject("{=loa_start_trait_line}{TRAIT} {LEVEL}")
                .SetTextVariable("TRAIT", TraitName(trait.Id))
                .SetTextVariable("LEVEL", trait.Value > 0 ? "+" + trait.Value : trait.Value.ToString(CultureInfo.InvariantCulture))
                .ToString();

        /// <summary>"Leadership 60 (2 focus)".</summary>
        public static string SkillLine(StartSkill skill) =>
            skill.Focus > 0
                ? new TextObject("{=loa_start_skill_line_focus}{SKILL} {VALUE} ({FOCUS} focus)")
                    .SetTextVariable("SKILL", SkillName(skill.Id)).SetTextVariable("VALUE", skill.Value).SetTextVariable("FOCUS", skill.Focus).ToString()
                : new TextObject("{=loa_start_skill_line}{SKILL} {VALUE}")
                    .SetTextVariable("SKILL", SkillName(skill.Id)).SetTextVariable("VALUE", skill.Value).ToString();

        public static string TypeName(string type) => type switch
        {
            StartTypes.Featured => new TextObject("{=loa_start_type_featured}Featured character").ToString(),
            StartTypes.Random => new TextObject("{=loa_start_type_random}Random adventurer").ToString(),
            _ => new TextObject("{=loa_start_type_custom}Create your own").ToString(),
        };

        public static string StoryLevelName(string? level) => level switch
        {
            StartStoryLevels.High => new TextObject("{=loa_start_story_high}Story: a full chain").ToString(),
            StartStoryLevels.Medium => new TextObject("{=loa_start_story_medium}Story: some").ToString(),
            StartStoryLevels.Low => new TextObject("{=loa_start_story_low}Story: a little").ToString(),
            _ => string.Empty,
        };

        /// <summary>A band's name: its own, the game's troop name once a game is loaded, or the troop id made readable.</summary>
        public static string BandName(string templateId)
        {
            var template = LoaServices.Content?.Bands.Find(templateId);
            if (template?.Name != null)
            {
                return new TextObject(template.Name).ToString();
            }

            var troopId = template?.TroopId ?? templateId;
            var bare = troopId.Contains(":") ? troopId.Substring(troopId.IndexOf(':') + 1) : troopId;
            if (LoaServices.IsReady)
            {
                try
                {
                    var troop = LoaServices.Troops.GetTroop(troopId);
                    if (troop != null)
                    {
                        return troop.Name;
                    }
                }
                catch (System.InvalidOperationException)
                {
                    // No troop world yet: fall through to the id.
                }
            }

            return Pretty(bare);
        }

        public static string PurposeName(string purposeId)
        {
            var purpose = LoaServices.Content?.CampPurposes.Find(purposeId);
            return purpose == null ? Pretty(purposeId) : CampTexts.NameOf(purpose);
        }

        public static string ArtifactName(string templateId)
        {
            var template = LoaServices.Content?.Artifacts.Find(templateId);
            return template == null ? Pretty(templateId) : ArtifactTexts.TemplateName(template);
        }

        /// <summary>What an offer gives: "Veteran warriors (2 bands)", a purpose or an artifact.</summary>
        public static string OfferName(StartOffer offer) => offer.Kind switch
        {
            StartOfferKind.Purpose => PurposeName(offer.Id),
            StartOfferKind.Artifact => ArtifactName(offer.Id),
            _ => offer.Count > 1
                ? new TextObject("{=loa_start_offer_bands}{BAND} ({COUNT} bands)").SetTextVariable("BAND", BandName(offer.Id)).SetTextVariable("COUNT", offer.Count).ToString()
                : BandName(offer.Id),
        };

        /// <summary>"Veteran warriors: 3 points".</summary>
        public static string OfferLine(StartOffer offer) =>
            new TextObject("{=loa_start_offer_line}{NAME}: {COST} points")
                .SetTextVariable("NAME", OfferName(offer))
                .SetTextVariable("COST", offer.Cost)
                .ToString();

        public static string OfferHint(StartOffer offer)
        {
            switch (offer.Kind)
            {
                case StartOfferKind.Purpose:
                    var purpose = LoaServices.Content?.CampPurposes.Find(offer.Id);
                    return purpose?.Description == null ? string.Empty : new TextObject(purpose.Description).ToString();
                case StartOfferKind.Artifact:
                    var artifact = LoaServices.Content?.Artifacts.Find(offer.Id);
                    return artifact?.Description == null ? string.Empty : new TextObject(artifact.Description).ToString();
                default:
                    return new TextObject("{=loa_start_offer_band_hint}A band that marches with you from the first day.").ToString();
            }
        }

        /// <summary>A list as one line: "a, b and c".</summary>
        public static string Join(IEnumerable<string> items)
        {
            var list = items.Where(i => !string.IsNullOrEmpty(i)).ToList();
            if (list.Count == 0)
            {
                return new TextObject("{=loa_start_none}none").ToString();
            }

            return list.Count == 1
                ? list[0]
                : new TextObject("{=loa_start_list_and}{FIRST} and {LAST}")
                    .SetTextVariable("FIRST", string.Join(", ", list.Take(list.Count - 1)))
                    .SetTextVariable("LAST", list[list.Count - 1])
                    .ToString();
        }

        /// <summary>"sturgian_veteran_warrior" as "Sturgian veteran warrior", for ids with no name to show.</summary>
        public static string Pretty(string id)
        {
            var bare = id.Contains(":") ? id.Substring(id.IndexOf(':') + 1) : id;
            var words = bare.Replace('_', ' ').Trim();
            return words.Length == 0 ? id : char.ToUpper(words[0], CultureInfo.InvariantCulture) + words.Substring(1);
        }
    }
}
