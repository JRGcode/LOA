using System;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using LOA.Systems.Camp;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.Localization;

namespace LOA.Systems.Rewards
{
    /// <summary>Player-facing reward pick text (C11). Every string has a loa_ text id.</summary>
    internal static class RewardTexts
    {
        public static TextObject PickTitle() => new TextObject("{=loa_reward_pick_title}Choose a reward");

        public static TextObject PickDescription(PendingPick pick) =>
            new TextObject("{=loa_reward_pick_description}{SOURCE} is done. Choose one reward to take. Hover over a reward to see what it gives.")
                .SetTextVariable("SOURCE", pick.SourceName.Length == 0 ? new TextObject("{=loa_reward_pick_source}The work").ToString() : pick.SourceName);

        public static TextObject TakeButton() => new TextObject("{=loa_reward_pick_take}Take it");

        /// <summary>The short line in the list.</summary>
        public static TextObject Title(RewardOption option)
        {
            switch (option.Kind)
            {
                case RewardKind.Gold:
                    return new TextObject("{=loa_reward_gold}{AMOUNT} gold").SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Prestige:
                    return new TextObject("{=loa_reward_prestige}{AMOUNT} Prestige").SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Band:
                    var template = BandTemplateOf(option);
                    return new TextObject("{=loa_reward_band}A band of {COUNT} {BAND}")
                        .SetTextVariable("COUNT", template?.Size ?? 0)
                        .SetTextVariable("BAND", BandName(option, template));
                case RewardKind.Bonus:
                    return new TextObject("{=loa_reward_bonus}{STAT} {VALUE} for {DAYS} days")
                        .SetTextVariable("STAT", CampTexts.StatName(option.Id ?? string.Empty))
                        .SetTextVariable("VALUE", BonusValue(option))
                        .SetTextVariable("DAYS", Days(option));
                case RewardKind.Skill:
                    return new TextObject("{=loa_reward_skill}+{AMOUNT} {SKILL}")
                        .SetTextVariable("AMOUNT", option.Amount)
                        .SetTextVariable("SKILL", SkillName(option.Id));
                case RewardKind.Attribute:
                    return new TextObject("{=loa_reward_attribute}{AMOUNT} attribute point(s)").SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Focus:
                    return new TextObject("{=loa_reward_focus}{AMOUNT} focus point(s)").SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Artifact:
                    return new TextObject("{=loa_reward_artifact}An artifact: {NAME}").SetTextVariable("NAME", ArtifactName(option));
                case RewardKind.Gear:
                    return new TextObject("{=loa_reward_gear}{ITEM} (tier {TIER})")
                        .SetTextVariable("ITEM", ItemName(option)).SetTextVariable("TIER", option.Amount);
                case RewardKind.Item:
                    return new TextObject("{=loa_reward_item}{AMOUNT} {ITEM}")
                        .SetTextVariable("AMOUNT", option.Amount).SetTextVariable("ITEM", ItemName(option));
                default:
                    return new TextObject("{=loa_reward_unknown}A reward");
            }
        }

        private static TextObject ItemName(RewardOption option) =>
            new TextObject((option.Id == null ? null : LoaServices.GearWorld?.ItemName(option.Id)) ?? option.Id ?? string.Empty);

        /// <summary>The tooltip: what taking it does.</summary>
        public static TextObject Hint(RewardOption option, PendingPick pick)
        {
            switch (option.Kind)
            {
                case RewardKind.Gold:
                    return new TextObject("{=loa_reward_gold_hint}{AMOUNT} gold, paid now.").SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Prestige:
                    return new TextObject("{=loa_reward_prestige_hint}{AMOUNT} Prestige, added now. Your Prestige bonuses are already counted.")
                        .SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Band:
                    var template = BandTemplateOf(option);
                    return new TextObject("{=loa_reward_band_hint}{COUNT} {BAND} join your company now as one band. This may take you over your band capacity.")
                        .SetTextVariable("COUNT", template?.Size ?? 0)
                        .SetTextVariable("BAND", BandName(option, template));
                case RewardKind.Bonus:
                    return new TextObject("{=loa_reward_bonus_hint}{STAT} {VALUE} for {DAYS} days. It shows in the stat's tooltip as \"{SOURCE}\".")
                        .SetTextVariable("STAT", CampTexts.StatName(option.Id ?? string.Empty))
                        .SetTextVariable("VALUE", BonusValue(option))
                        .SetTextVariable("DAYS", Days(option))
                        .SetTextVariable("SOURCE", pick.SourceName);
                case RewardKind.Skill:
                    var hero = LoaServices.World.MainHeroId;
                    var now = 0;
                    var known = hero != null && option.Id != null && LoaServices.World.TryGetSkill(hero, option.Id, out now);
                    return known
                        ? new TextObject("{=loa_reward_skill_hint}Your {SKILL} skill rises from {NOW} to {NEW}. Skill gains don't count against your focus or attributes.")
                            .SetTextVariable("SKILL", SkillName(option.Id))
                            .SetTextVariable("NOW", now)
                            .SetTextVariable("NEW", now + option.Amount)
                        : new TextObject("{=loa_reward_skill_hint_plain}Your {SKILL} skill rises by {AMOUNT}.")
                            .SetTextVariable("SKILL", SkillName(option.Id))
                            .SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Gear:
                case RewardKind.Item:
                    return new TextObject("{=loa_reward_item_hint}{ITEM} goes to your inventory.").SetTextVariable("ITEM", ItemName(option));
                case RewardKind.Attribute:
                    return new TextObject("{=loa_reward_attribute_hint}{AMOUNT} unspent attribute point(s) to spend on the character screen.").SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Focus:
                    return new TextObject("{=loa_reward_focus_hint}{AMOUNT} unspent focus point(s) to spend on the character screen.").SetTextVariable("AMOUNT", option.Amount);
                case RewardKind.Artifact:
                    var artifact = option.Id == null ? null : LoaServices.Content?.Artifacts.Find(option.Id);
                    var description = artifact?.Description == null ? string.Empty : " " + new TextObject(artifact.Description);
                    return new TextObject("{=loa_reward_artifact_hint}{NAME}, a {RARITY} artifact, goes to your storage. Equip it from the camp screen's Artifacts tab.{DESCRIPTION}")
                        .SetTextVariable("NAME", ArtifactName(option))
                        .SetTextVariable("RARITY", artifact == null ? string.Empty : ArtifactTexts.RarityName(artifact.Rarity).ToLower(CultureInfo.CurrentCulture))
                        .SetTextVariable("DESCRIPTION", description);
                default:
                    return new TextObject("{=loa_reward_unknown}A reward");
            }
        }

        public static TextObject Taken(RewardOption option) =>
            new TextObject("{=loa_reward_taken}You took {REWARD}.").SetTextVariable("REWARD", Title(option));

        public static TextObject NotGiven(RewardOption option) =>
            new TextObject("{=loa_reward_not_given}{REWARD} could no longer be given. The LOA log says why.").SetTextVariable("REWARD", Title(option));

        private static BandTemplate? BandTemplateOf(RewardOption option) => option.Id == null ? null : LoaServices.Content?.Bands.Find(option.Id);

        private static string BandName(RewardOption option, BandTemplate? template) =>
            template == null ? option.Id ?? string.Empty : BandTexts.NameOf(template.Id, template.TroopId);

        private static string ArtifactName(RewardOption option)
        {
            var artifact = option.Id == null ? null : LoaServices.Content?.Artifacts.Find(option.Id);
            return artifact == null ? option.Id ?? string.Empty : ArtifactTexts.TemplateName(artifact);
        }

        private static string SkillName(string? skillId)
        {
            var skill = Skills.All.FirstOrDefault(s => string.Equals(s.StringId, skillId, StringComparison.OrdinalIgnoreCase));
            return skill?.Name?.ToString() ?? skillId ?? string.Empty;
        }

        private static string BonusValue(RewardOption option) =>
            option.Percent
                ? (option.Value * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%"
                : option.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);

        private static string Days(RewardOption option) => option.Days.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
