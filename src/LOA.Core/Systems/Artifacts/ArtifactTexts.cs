using System;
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
            if (artifact.NameQuality != null)
            {
                var quality = Part(artifact.NameQuality);
                var format = (adjective.Length > 0, word.Length > 0) switch
                {
                    (true, true) => "{=loa_artifact_modular_full}{QUALITY} {ADJECTIVE} {NOUN} of the {WORD}",
                    (true, false) => "{=loa_artifact_modular_culture}{QUALITY} {ADJECTIVE} {NOUN}",
                    (false, true) => "{=loa_artifact_modular_dedication}{QUALITY} {NOUN} of the {WORD}",
                    _ => "{=loa_artifact_modular_plain}{QUALITY} {NOUN}",
                };
                return new TextObject(format).SetTextVariable("QUALITY", quality).SetTextVariable("ADJECTIVE", adjective)
                    .SetTextVariable("NOUN", noun).SetTextVariable("WORD", word).ToString();
            }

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
                    return new TextObject("{=loa_artifact_slot_head}Head").ToString();
                case ArtifactSlots.Armour:
                    return new TextObject("{=loa_artifact_slot_torso}Torso").ToString();
                case ArtifactSlots.Shoulders:
                    return new TextObject("{=loa_artifact_slot_shoulders}Shoulders").ToString();
                case ArtifactSlots.Arms:
                    return new TextObject("{=loa_artifact_slot_arms}Arms").ToString();
                case ArtifactSlots.Legs:
                    return new TextObject("{=loa_artifact_slot_legs}Legs").ToString();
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
                case ArtifactSlots.Figurehead:
                    return new TextObject("{=loa_artifact_slot_figurehead}Figurehead").ToString();
                case ArtifactSlots.TrophyRack:
                    return new TextObject("{=loa_artifact_slot_trophy_rack}Trophy rack").ToString();
                default:
                    return slot;
            }
        }

        public static string PositionName(string slot)
        {
            var index = ArtifactSlots.Trinkets.ToList().IndexOf(slot);
            return index < 0 ? SlotName(slot) : new TextObject("{=loa_artifact_trinket_position}Trinket {NUMBER}")
                .SetTextVariable("NUMBER", index + 1).ToString();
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

        public static string Bonuses(IEnumerable<CampModifier> bonuses) => CampTexts.Effects(bonuses, "\n");

        public static string Durability(ArtifactInstance artifact) =>
            artifact.IsBroken
                ? new TextObject("{=loa_artifact_broken}Broken").ToString()
                : new TextObject("{=loa_artifact_durability}{VALUE}%").SetTextVariable("VALUE", artifact.Durability.ToString("0", CultureInfo.InvariantCulture)).ToString();

        // The pinned CampaignTime uses the campaign's acceleration setting for week and year lengths.
        internal static string ServiceLife(ArtifactInstance artifact, ArtifactService service)
        {
            var remaining = service.RemainingServiceDays(artifact);
            if (double.IsPositiveInfinity(remaining))
            {
                return new TextObject("{=loa_artifact_service_life_no_wear}No daily wear while equipped").ToString();
            }

            var daysInYear = service.DaysInYear;
            var daysInWeek = Math.Max(1, TaleWorlds.CampaignSystem.CampaignTime.DaysInWeek);
            return new TextObject("{=loa_artifact_service_life}About {YEARS}y {WEEKS}w {DAYS}d at daily wear")
                .SetTextVariable("YEARS", Math.Floor(remaining / daysInYear).ToString("N0", CultureInfo.CurrentCulture))
                .SetTextVariable("WEEKS", (int)(remaining % daysInYear) / daysInWeek)
                .SetTextVariable("DAYS", (int)(remaining % daysInYear) % daysInWeek).ToString();
        }

        public static string HistoryLine(ArtifactEvent line)
        {
            var day = Date(line.Day);
            switch (line.Kind)
            {
                case ArtifactEvents.Found when IsPlainSource(line.Detail):
                    return new TextObject("{=loa_artifact_history_found}{DAY}: found ({SOURCE}).").SetTextVariable("DAY", day).SetTextVariable("SOURCE", line.Detail).ToString();
                case ArtifactEvents.Found:
                    // A start, script or console grant records an id ("start:loa:mercenary"), not words to show.
                    return new TextObject("{=loa_artifact_history_gained}{DAY}: came into your hands.").SetTextVariable("DAY", day).ToString();
                case ArtifactEvents.Broken:
                    return new TextObject("{=loa_artifact_history_broken}{DAY}: broke.").SetTextVariable("DAY", day).ToString();
                case ArtifactEvents.Improved:
                    return new TextObject("{=loa_artifact_history_improved}{DAY}: improved by master smiths ({LEVEL} of {MAX}).")
                        .SetTextVariable("DAY", day).SetTextVariable("LEVEL", line.Detail).SetTextVariable("MAX", ArtifactService.MaxImprovements).ToString();
                case ArtifactEvents.Repaired:
                    return new TextObject("{=loa_artifact_history_repaired}{DAY}: repaired for {GOLD} gold.").SetTextVariable("DAY", day).SetTextVariable("GOLD", line.Detail).ToString();
                default:
                    return day + ": " + line.Kind;
            }
        }

        /// <summary>
        /// A campaign day as the game writes dates ("Summer 1, 1084"): CampaignTime.ToString in refs/1.5.7, which uses
        /// the str_date_format game text. Outside a campaign (tests) it falls back to the day number.
        /// </summary>
        internal static string Date(double day)
        {
            try
            {
                if (TaleWorlds.CampaignSystem.Campaign.Current != null)
                {
                    return TaleWorlds.CampaignSystem.CampaignTime.Days((float)day).ToString();
                }
            }
            catch (Exception)
            {
                // Fall through to the plain day number.
            }

            return new TextObject("{=loa_date_day}Day {DAY}").SetTextVariable("DAY", ((int)day).ToString(CultureInfo.InvariantCulture)).ToString();
        }

        /// <summary>True when a found line's source is words to show (a reward's name), not an id or empty.</summary>
        internal static bool IsPlainSource(string? source) =>
            !string.IsNullOrWhiteSpace(source) && source!.IndexOf(':') < 0 && source != "console";

        public static string Description(ArtifactInstance artifact, ArtifactService service)
        {
            var description = service.DescriptionOf(artifact);
            if (description == null && artifact.Rarity == ArtifactRarity.Illustrious)
            {
                description = "{=loa_artifact_illustrious_description_default}Few people can agree how {ARTIFACT} first earned such a name. The marks left by long use tell more than the claims made over it.";
            }

            return description == null ? Generic(artifact) : new TextObject(description)
                .SetTextVariable("ARTIFACT", service.NameOf(artifact)).ToString();
        }

        /// <summary>
        /// A short description using the rarity and noun when an artifact has no written lore.
        /// </summary>
        public static string Generic(ArtifactInstance artifact)
        {
            var noun = string.IsNullOrEmpty(artifact.Noun) ? SlotName(artifact.Slot) : new TextObject(artifact.Noun).ToString();
            noun = noun.ToLower(CultureInfo.CurrentCulture);
            switch (artifact.Rarity)
            {
                case ArtifactRarity.Masterwork:
                    return new TextObject("{=loa_artifact_generic_masterwork}Masterwork {NOUN}. Its quality is apparent on a closer look. Someone took care to preserve it.").SetTextVariable("NOUN", noun).ToString();
                case ArtifactRarity.Famed:
                    return new TextObject("{=loa_artifact_generic_famed}Famed {NOUN}. The sort of piece people in camp ask to examine for themselves when word of it gets around.").SetTextVariable("NOUN", noun).ToString();
                default:
                    return new TextObject("{=loa_artifact_generic_common}Common {NOUN}. An unassuming addition to the company's collection, with room for its own story.").SetTextVariable("NOUN", noun).ToString();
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
            var slot = PositionName(artifact.EquippedSlot).ToLower(CultureInfo.CurrentCulture);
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

        public static TextObject RepairedAll(int count, int gold) =>
            new TextObject("{=loa_artifact_repaired_all}The smiths repair your damaged artifacts ({COUNT}) for {GOLD} gold.").SetTextVariable("COUNT", count).SetTextVariable("GOLD", gold);

        public static TextObject Improved(ArtifactInstance artifact, int prestige, ArtifactService service) =>
            new TextObject("{=loa_artifact_improved}Master smiths improve {NAME} for {PRESTIGE} Prestige. Its bonuses are stronger now.")
                .SetTextVariable("NAME", service.NameOf(artifact)).SetTextVariable("PRESTIGE", prestige);

        public static TextObject Sold(ArtifactInstance artifact, int gold, ArtifactService service) =>
            new TextObject("{=loa_artifact_sold}You sell {NAME} for {GOLD} gold.").SetTextVariable("NAME", service.NameOf(artifact)).SetTextVariable("GOLD", gold);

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
                case ArtifactFailure.InvalidSlot:
                    return new TextObject("{=loa_artifact_fail_slot}That artifact does not fit this slot.");
                case ArtifactFailure.NotEquipped:
                    return new TextObject("{=loa_artifact_fail_not_equipped}That artifact isn't equipped.");
                case ArtifactFailure.NotDamaged:
                    return new TextObject("{=loa_artifact_fail_not_damaged}That artifact needs no repair.");
                case ArtifactFailure.NotInTown:
                    return new TextObject("{=loa_artifact_fail_town}Only a town's smiths can repair artifacts.");
                case ArtifactFailure.NotInTownToSell:
                    return new TextObject("{=loa_artifact_fail_town_sell}Only a town's merchants buy artifacts.");
                case ArtifactFailure.NotEnoughGold:
                    return new TextObject("{=loa_artifact_fail_gold}You don't have the gold for the repair.");
                case ArtifactFailure.FullyImproved:
                    return new TextObject("{=loa_artifact_fail_improved}That artifact has been improved as far as any smith can take it.");
                case ArtifactFailure.NotEnoughPrestige:
                    return new TextObject("{=loa_artifact_fail_prestige}You don't have the Prestige for that. Master smiths work only for famous captains.");
                default:
                    return new TextObject("{=loa_artifact_fail_unknown}That can't be done.");
            }
        }
    }
}
