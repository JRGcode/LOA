using System.Globalization;
using LOA.Services.Content;
using LOA.Systems.Camp;
using TaleWorlds.Localization;

namespace LOA.Systems.Paths
{
    /// <summary>Player-facing path text (C13). Every string has a loa_ text id.</summary>
    internal static class PathTexts
    {
        public static string NameOf(PathTemplate path) => path.Name == null ? path.Id : new TextObject(path.Name).ToString();

        public static string NameOf(PerkTreeTemplate tree) => tree.Name == null ? tree.Id : new TextObject(tree.Name).ToString();

        public static string NameOf(PerkTemplate perk) => perk.Name == null ? perk.Id : new TextObject(perk.Name).ToString();

        public static string NameOf(PathTraitTemplate trait) => trait.Name == null ? trait.Id : new TextObject(trait.Name).ToString();

        public static string DescriptionOf(string? description) => description == null ? string.Empty : new TextObject(description).ToString();

        public static string AttributeName(string attributeId)
        {
            switch (attributeId)
            {
                case "vigor":
                    return new TextObject("{=loa_path_attribute_vigor}Vigor").ToString();
                case "control":
                    return new TextObject("{=loa_path_attribute_control}Control").ToString();
                case "endurance":
                    return new TextObject("{=loa_path_attribute_endurance}Endurance").ToString();
                case "cunning":
                    return new TextObject("{=loa_path_attribute_cunning}Cunning").ToString();
                case "social":
                    return new TextObject("{=loa_path_attribute_social}Social").ToString();
                case "intelligence":
                    return new TextObject("{=loa_path_attribute_intelligence}Intelligence").ToString();
                default:
                    return attributeId;
            }
        }

        public static string ActivityName(string activity)
        {
            switch (activity)
            {
                case PathActivities.BattleWon:
                    return new TextObject("{=loa_path_activity_battle_won}Winning a battle").ToString();
                case PathActivities.ContractDone:
                    return new TextObject("{=loa_path_activity_contract_done}Finishing a contract").ToString();
                case PathActivities.CampBuilt:
                    return new TextObject("{=loa_path_activity_camp_built}Finishing a camp build").ToString();
                case PathActivities.BandHired:
                    return new TextObject("{=loa_path_activity_band_hired}Hiring a band").ToString();
                case PathActivities.ArtifactFound:
                    return new TextObject("{=loa_path_activity_artifact_found}Finding an artifact").ToString();
                case PathActivities.ArtifactRepaired:
                    return new TextObject("{=loa_path_activity_artifact_repaired}Repairing an artifact").ToString();
                case PathActivities.SettlementDiscovered:
                    return new TextObject("{=loa_path_activity_settlement_discovered}Visiting a new settlement").ToString();
                case PathActivities.Travelled:
                    return new TextObject("{=loa_path_activity_travelled}Travelling the map").ToString();
                default:
                    return activity;
            }
        }

        /// <summary>"Winning a battle 40 XP, Finishing a contract 60 XP" plus the daily attribute XP.</summary>
        public static string Gains(PathTemplate path)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var gain in path.Gains)
            {
                parts.Add(new TextObject("{=loa_path_gain}{ACTIVITY}: {XP} XP")
                    .SetTextVariable("ACTIVITY", ActivityName(gain.Key))
                    .SetTextVariable("XP", gain.Value.ToString("0.#", CultureInfo.InvariantCulture)).ToString());
            }

            parts.Add(new TextObject("{=loa_path_gain_daily}Each day: {XP} XP for each point of {ATTRIBUTE}")
                .SetTextVariable("XP", PathService.DailyXpPerAttribute.ToString("0.#", CultureInfo.InvariantCulture))
                .SetTextVariable("ATTRIBUTE", AttributeName(path.Attribute)).ToString());
            return string.Join("\n", parts);
        }

        public static string Effects(System.Collections.Generic.IEnumerable<CampModifier> bonuses) => CampTexts.Effects(bonuses);

        public static TextObject LevelUp(PathTemplate path, int level) =>
            new TextObject("{=loa_path_level_up}Your {PATH} path reaches level {LEVEL}. You have a point to spend on its perks in the camp screen's Paths tab.")
                .SetTextVariable("PATH", NameOf(path))
                .SetTextVariable("LEVEL", level);

        public static TextObject PerkTaken(PerkTemplate perk) =>
            new TextObject("{=loa_path_perk_taken}You learn {PERK}.").SetTextVariable("PERK", NameOf(perk));

        public static TextObject TraitGained(PathTraitTemplate trait) =>
            new TextObject("{=loa_path_trait_gained}You finish the tree and gain the trait {TRAIT}.").SetTextVariable("TRAIT", NameOf(trait));

        public static TextObject FocusSet(PathTemplate path) =>
            new TextObject("{=loa_path_focus_set}You focus on the {PATH} path. It learns half again as fast.").SetTextVariable("PATH", NameOf(path));

        public static TextObject Failure(PathFailure failure, double cooldownDays = 0)
        {
            switch (failure)
            {
                case PathFailure.Disabled:
                    return new TextObject("{=loa_path_fail_disabled}Paths are switched off in the LOA settings.");
                case PathFailure.NotFound:
                    return new TextObject("{=loa_path_fail_not_found}There's no such path or perk.");
                case PathFailure.AlreadyTaken:
                    return new TextObject("{=loa_path_fail_taken}You already have that perk.");
                case PathFailure.NeedsEarlierPerk:
                    return new TextObject("{=loa_path_fail_order}Take the perk before it in the tree first.");
                case PathFailure.NoPoints:
                    return new TextObject("{=loa_path_fail_points}You have no point to spend on this path.");
                case PathFailure.SameFocus:
                    return new TextObject("{=loa_path_fail_same_focus}That path is already your focus.");
                case PathFailure.FocusCooldown:
                    return new TextObject("{=loa_path_fail_cooldown}You can change your focus again in {DAYS} days.")
                        .SetTextVariable("DAYS", System.Math.Ceiling(cooldownDays).ToString("0", CultureInfo.InvariantCulture));
                default:
                    return new TextObject("{=loa_path_fail_unknown}That can't be done.");
            }
        }
    }
}
