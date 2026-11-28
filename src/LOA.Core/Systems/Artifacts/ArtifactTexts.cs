using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Camp;
using TaleWorlds.Localization;

namespace LOA.Systems.Artifacts
{
    /// <summary>
    /// The game's artifact namer: builds names through TextObject so the pattern can be translated. Each
    /// part keeps its own {=loa_...} id from the content.
    /// </summary>
    internal sealed class GameArtifactNamer : IArtifactNamer
    {
        public string Name(ArtifactInstance artifact)
        {
            if (artifact.FixedName != null)
            {
                return new TextObject(artifact.FixedName).ToString();
            }

            var noun = Part(artifact.Noun);
            if (noun.Length == 0)
            {
                noun = new TextObject("{=loa_artifact_noun_default}Artifact").ToString();
            }

            var adjective = Part(artifact.Adjective);
            var word = Part(artifact.Word);
            TextObject text;
            if (adjective.Length > 0 && word.Length > 0)
            {
                text = new TextObject("{=loa_artifact_name_full}The {ADJECTIVE} {WORD}-{NOUN}");
            }
            else if (word.Length > 0)
            {
                text = new TextObject("{=loa_artifact_name_word}The {WORD}-{NOUN}");
            }
            else if (adjective.Length > 0)
            {
                text = new TextObject("{=loa_artifact_name_adjective}The {ADJECTIVE} {NOUN}");
            }
            else
            {
                text = new TextObject("{=loa_artifact_name_plain}The {NOUN}");
            }

            return text.SetTextVariable("ADJECTIVE", adjective).SetTextVariable("WORD", word).SetTextVariable("NOUN", noun).ToString();
        }

        private static string Part(string? text) => string.IsNullOrEmpty(text) ? string.Empty : new TextObject(text).ToString();
    }

    /// <summary>Player-facing artifact text (C12). Every string has a loa_ text id.</summary>
    internal static class ArtifactTexts
    {
        public static string RarityName(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Masterwork:
                    return new TextObject("{=loa_artifact_rarity_masterwork}Masterwork").ToString();
                case ArtifactRarity.Famed:
                    return new TextObject("{=loa_artifact_rarity_famed}Famed").ToString();
                case ArtifactRarity.Illustrious:
                    return new TextObject("{=loa_artifact_rarity_illustrious}Illustrious").ToString();
                default:
                    return new TextObject("{=loa_artifact_rarity_common}Common").ToString();
            }
        }

        /// <summary>The rarity's colour on the camp screen.</summary>
        public static string RarityColor(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Masterwork:
                    return "#7FB2E5FF";
                case ArtifactRarity.Famed:
                    return "#C78CE6FF";
                case ArtifactRarity.Illustrious:
                    return "#F2C14EFF";
                default:
                    return "#D8D0C0FF";
            }
        }

        public static string SlotName(string slot)
        {
            switch (slot)
            {
                case ArtifactSlots.Helmet:
                    return new TextObject("{=loa_artifact_slot_helmet}Helmet").ToString();
                case ArtifactSlots.Armour:
                    return new TextObject("{=loa_artifact_slot_armour}Armour").ToString();
                case ArtifactSlots.Weapon:
                    return new TextObject("{=loa_artifact_slot_weapon}Weapon").ToString();
                case ArtifactSlots.Regalia:
                    return new TextObject("{=loa_artifact_slot_regalia}Regalia").ToString();
                case ArtifactSlots.Trinket:
                    return new TextObject("{=loa_artifact_slot_trinket}Trinket").ToString();
                case ArtifactSlots.Banner:
                    return new TextObject("{=loa_artifact_slot_banner}Banner").ToString();
                case ArtifactSlots.WarTable:
                    return new TextObject("{=loa_artifact_slot_war_table}War table").ToString();
                case ArtifactSlots.Reliquary:
                    return new TextObject("{=loa_artifact_slot_reliquary}Reliquary").ToString();
                case ArtifactSlots.TrophyRack:
                    return new TextObject("{=loa_artifact_slot_trophy_rack}Trophy rack").ToString();
                default:
                    return slot;
            }
        }

        /// <summary>A template's name for rewards and lists: its fixed name, or "a masterwork helm".</summary>
        public static string TemplateName(ArtifactTemplate template)
        {
            if (template.Name != null)
            {
                return new TextObject(template.Name).ToString();
            }

            var type = LoaServices.Content?.ArtifactTypes.Find(template.TypeId);
            var typeName = type?.Name != null ? new TextObject(type.Name).ToString() : type?.Noun != null ? new TextObject(type.Noun).ToString() : template.TypeId;
            return new TextObject("{=loa_artifact_template_generated}a {RARITY} {TYPE}")
                .SetTextVariable("RARITY", RarityName(template.Rarity).ToLower(CultureInfo.CurrentCulture))
                .SetTextVariable("TYPE", typeName.ToLower(CultureInfo.CurrentCulture))
                .ToString();
        }

        public static string Bonuses(IEnumerable<CampModifier> bonuses) => CampTexts.Effects(bonuses);

        public static string Durability(ArtifactInstance artifact) =>
            artifact.IsBroken
                ? new TextObject("{=loa_artifact_broken}Broken").ToString()
                : new TextObject("{=loa_artifact_durability}{VALUE}%").SetTextVariable("VALUE", artifact.Durability.ToString("0", CultureInfo.InvariantCulture)).ToString();

        public static string HistoryLine(ArtifactEvent line)
        {
            var day = ((int)line.Day).ToString(CultureInfo.InvariantCulture);
            switch (line.Kind)
            {
                case ArtifactEvents.Found:
                    return new TextObject("{=loa_artifact_history_found}Day {DAY}: found ({SOURCE}).").SetTextVariable("DAY", day).SetTextVariable("SOURCE", line.Detail).ToString();
                case ArtifactEvents.Broken:
                    return new TextObject("{=loa_artifact_history_broken}Day {DAY}: broke.").SetTextVariable("DAY", day).ToString();
                case ArtifactEvents.Repaired:
                    return new TextObject("{=loa_artifact_history_repaired}Day {DAY}: repaired for {GOLD} gold.").SetTextVariable("DAY", day).SetTextVariable("GOLD", line.Detail).ToString();
                default:
                    return day + ": " + line.Kind;
            }
        }

        public static TextObject Found(ArtifactInstance artifact, ArtifactService service) =>
            new TextObject("{=loa_artifact_found}You gain {NAME}, a {RARITY} artifact. Equip it from the camp screen's Artifacts tab.")
                .SetTextVariable("NAME", service.NameOf(artifact))
                .SetTextVariable("RARITY", RarityName(artifact.Rarity).ToLower(CultureInfo.CurrentCulture));

        public static TextObject BrokeMessage(ArtifactInstance artifact, ArtifactService service) =>
            new TextObject("{=loa_artifact_broke}{NAME} is broken and gives nothing until a town's smiths repair it.").SetTextVariable("NAME", service.NameOf(artifact));

        public static TextObject Equipped(ArtifactInstance artifact, ArtifactInstance? replaced, ArtifactService service)
        {
            var slot = SlotName(artifact.Slot).ToLower(CultureInfo.CurrentCulture);
            return replaced == null
                ? new TextObject("{=loa_artifact_equipped}{NAME} is now in your {SLOT} slot.")
                    .SetTextVariable("NAME", service.NameOf(artifact)).SetTextVariable("SLOT", slot)
                : new TextObject("{=loa_artifact_equipped_swap}{NAME} is now in your {SLOT} slot. {OLD} goes back to storage.")
                    .SetTextVariable("NAME", service.NameOf(artifact)).SetTextVariable("SLOT", slot).SetTextVariable("OLD", service.NameOf(replaced));
        }

        public static TextObject Unequipped(ArtifactInstance artifact, ArtifactService service) =>
            new TextObject("{=loa_artifact_unequipped}{NAME} goes back to storage.").SetTextVariable("NAME", service.NameOf(artifact));

        public static TextObject Repaired(ArtifactInstance artifact, int gold, ArtifactService service) =>
            new TextObject("{=loa_artifact_repaired}The smiths repair {NAME} for {GOLD} gold.").SetTextVariable("NAME", service.NameOf(artifact)).SetTextVariable("GOLD", gold);

        public static TextObject Failure(ArtifactFailure failure)
        {
            switch (failure)
            {
                case ArtifactFailure.Disabled:
                    return new TextObject("{=loa_artifact_fail_disabled}Artifacts are switched off in the LOA settings.");
                case ArtifactFailure.NotFound:
                    return new TextObject("{=loa_artifact_fail_not_found}There's no such artifact.");
                case ArtifactFailure.AlreadyOwned:
                    return new TextObject("{=loa_artifact_fail_owned}You already own that artifact, and there is only one.");
                case ArtifactFailure.BrokenContent:
                    return new TextObject("{=loa_artifact_fail_content}That artifact's content is broken. The LOA log says why.");
                case ArtifactFailure.AlreadyEquipped:
                    return new TextObject("{=loa_artifact_fail_equipped}That artifact is already equipped.");
                case ArtifactFailure.NotEquipped:
                    return new TextObject("{=loa_artifact_fail_not_equipped}That artifact isn't equipped.");
                case ArtifactFailure.NotDamaged:
                    return new TextObject("{=loa_artifact_fail_not_damaged}That artifact needs no repair.");
                case ArtifactFailure.NotInTown:
                    return new TextObject("{=loa_artifact_fail_town}Only a town's smiths can repair artifacts.");
                case ArtifactFailure.NotEnoughGold:
                    return new TextObject("{=loa_artifact_fail_gold}You don't have the gold for the repair.");
                default:
                    return new TextObject("{=loa_artifact_fail_unknown}That can't be done.");
            }
        }
    }
}
