using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Starts;
using LOA.UI.Events;

namespace LOA.UI.Starts
{
    /// <summary>
    /// Short rich-text lines for what a start gives, for the start screen and the creation screen: a vanilla icon in
    /// front of each line instead of a label, numbers in gold, and trait levels in green or red. Every sprite here is in
    /// vanilla's ui_group1 category, which is always loaded, so they draw on the main menu.
    /// </summary>
    public static class StartLines
    {
        public const string GoldSprite = "General\\Icons\\Coin@2x";
        public const string HeroSprite = "General\\Icons\\Level@2x";
        public const string BandSprite = "General\\Icons\\Party@2x";
        public const string PurposeSprite = "General\\Icons\\Influence@2x";
        public const string PointsSprite = "General\\Icons\\PartyCost@2x";
        public const string StorySprite = "General\\Icons\\icon_story_quest_active";
        public const string ArtifactSprite = "General\\EquipmentIcons\\equipment_type_default";

        /// <summary>An inline sprite, a little taller than the text.</summary>
        public static string Icon(string sprite, int extend = 6) =>
            "<img src=\"" + sprite + "\" extend=\"" + extend.ToString(CultureInfo.InvariantCulture) + "\">";

        /// <summary>Text in the gold of the window's borders, for numbers and names.</summary>
        public static string Gold(string text) => "<a style=\"Loa.Event.Gold\">" + text + "</a>";

        public static string Row(string sprite, string text) => Icon(sprite) + " " + text;

        /// <summary>A skill's small vanilla icon: SPGeneral\Skills\gui_skills_icon_twohanded_tiny for TwoHanded.</summary>
        public static string SkillSprite(string skillId) => "SPGeneral\\Skills\\gui_skills_icon_" + skillId.ToLowerInvariant() + "_tiny";

        /// <summary>A trait's vanilla icon at its level, SPGeneral\SPTraits\valor_2. Levels past 2 use the 2 icon.</summary>
        public static string? TraitSprite(string traitId, int level)
        {
            var clamped = Math.Max(-2, Math.Min(2, level));
            return clamped == 0 ? null : "SPGeneral\\SPTraits\\" + traitId.ToLowerInvariant() + "_" + clamped.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Each skill as its icon and value: one short line.</summary>
        public static string Skills(IEnumerable<StartSkill> skills) =>
            string.Join("   ", skills.Select(s => Icon(SkillSprite(s.Id), 4) + " " + Gold(s.Value.ToString(CultureInfo.InvariantCulture))));

        /// <summary>Each trait as its icon, name and a green or red level.</summary>
        public static string Traits(IEnumerable<StartTrait> traits) =>
            string.Join("   ", traits.Where(t => t.Value != 0).Select(t =>
            {
                var sprite = TraitSprite(t.Id, t.Value);
                var level = t.Value > 0 ? "+" + t.Value.ToString(CultureInfo.InvariantCulture) : t.Value.ToString(CultureInfo.InvariantCulture);
                return (sprite == null ? string.Empty : Icon(sprite, 4) + " ") + StartTexts.TraitName(t.Id) + " " + ScriptLineText.Colour(level, t.Value > 0);
            }));

        /// <summary>The icon of the slot an artifact goes in: the helm, mail, blade or standard icon, or a plain one.</summary>
        public static string ArtifactSlotSprite(string artifactId)
        {
            var content = LoaServices.Content;
            var artifact = content?.Artifacts.Find(artifactId);
            var slot = artifact == null ? null : content!.ArtifactTypes.Find(artifact.TypeId)?.Slot;
            switch (slot)
            {
                case "helmet": return "General\\EquipmentIcons\\equipment_type_head_armor";
                case "armour": return "General\\EquipmentIcons\\equipment_type_body_armor";
                case "weapon": return "General\\EquipmentIcons\\equipment_type_one_handed";
                case "banner": return "General\\EquipmentIcons\\equipment_type_banner";
                default: return ArtifactSprite;
            }
        }

        /// <summary>Each artifact as its slot icon and name.</summary>
        public static string Artifacts(IEnumerable<string> artifactIds) =>
            string.Join("   ", artifactIds.Select(id => Icon(ArtifactSlotSprite(id), 4) + " " + StartTexts.ArtifactName(id)));
    }
}
