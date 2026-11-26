using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using TaleWorlds.Localization;

namespace LOA.Systems.Camp
{
    /// <summary>Player-facing camp text. Every string has a loa_ text id.</summary>
    internal static class CampTexts
    {
        private static readonly Dictionary<string, string> StatNames = new Dictionary<string, string>
        {
            [StatKeys.PartySpeed] = "{=loa_stat_party_speed}Map speed",
            [StatKeys.RosterCapacity] = "{=loa_stat_roster_capacity}Bands in your company",
            [StatKeys.BandRecruitCost] = "{=loa_stat_band_recruit_cost}Band recruit prices",
            [StatKeys.BandRefillCost] = "{=loa_stat_band_refill_cost}Band refill prices",
            [StatKeys.ProvisionsUse] = "{=loa_stat_provisions_use}Provisions used on the march",
            [StatKeys.ProvisionsCapacity] = "{=loa_stat_provisions_capacity}Provisions carried",
            [StatKeys.ProvisionsTerrainCost] = "{=loa_stat_provisions_terrain_cost}Extra cost of hard ground",
            [StatKeys.PartyHealing] = "{=loa_stat_party_healing}Daily healing",
            [StatKeys.BattleDeaths] = "{=loa_stat_battle_deaths}Deaths among the struck down",
            [StatKeys.MapSight] = "{=loa_stat_map_sight}Map sight",
            [StatKeys.BattleGold] = "{=loa_stat_battle_gold}Share of plundered gold",
            [StatKeys.BattleLoot] = "{=loa_stat_battle_loot}Value of battle loot",
            [StatKeys.ContractGold] = "{=loa_stat_contract_gold}Contract pay",
            [StatKeys.PrestigeGain] = "{=loa_stat_prestige_gain}Prestige gained",
        };

        /// <summary>A stat's player-facing name, or its key when it has none.</summary>
        public static string StatName(string stat) => StatNames.TryGetValue(stat, out var text) ? new TextObject(text).ToString() : stat;

        public static string NameOf(CampUpgradeTemplate upgrade) => upgrade.Name == null ? upgrade.Id : new TextObject(upgrade.Name).ToString();

        public static string NameOf(CampPurposeTemplate purpose) => purpose.Name == null ? purpose.Id : new TextObject(purpose.Name).ToString();

        public static string NameOfUpgrade(string id, CampService camp)
        {
            var upgrade = camp.FindUpgrade(id);
            return upgrade == null ? id : NameOf(upgrade);
        }

        /// <summary>"Provisions carried +25%, Provisions used on the march -5%".</summary>
        public static string Effects(IEnumerable<CampModifier> modifiers)
        {
            return string.Join(", ", modifiers.Select(m =>
            {
                var name = StatNames.TryGetValue(m.Stat, out var text) ? new TextObject(text).ToString() : m.Stat;
                var value = m.Kind == ModifierKind.Percent
                    ? (m.Value * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%"
                    : m.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
                return new TextObject("{=loa_camp_effect}{STAT} {VALUE}").SetTextVariable("STAT", name).SetTextVariable("VALUE", value).ToString();
            }));
        }

        // ---- The camp menu header ----

        public static string HeaderLines(CampService camp)
        {
            var text = new StringBuilder();
            var build = camp.State.Build;
            if (build != null)
            {
                text.Append(new TextObject("{=loa_camp_building}Building: {UPGRADE}, tier {TIER}. {DAYS} day(s) left.")
                    .SetTextVariable("UPGRADE", NameOfUpgrade(build.UpgradeId, camp))
                    .SetTextVariable("TIER", build.Tier)
                    .SetTextVariable("DAYS", build.DaysLeft));
            }
            else
            {
                text.Append(new TextObject("{=loa_camp_not_building}Nothing is being built."));
            }

            var built = camp.Upgrades.Where(u => camp.TierOf(u.Id) > 0)
                .Select(u => new TextObject("{=loa_camp_built_item}{UPGRADE} (tier {TIER} of {MAX})")
                    .SetTextVariable("UPGRADE", NameOf(u))
                    .SetTextVariable("TIER", camp.TierOf(u.Id))
                    .SetTextVariable("MAX", u.Tiers.Count).ToString())
                .ToList();
            text.Append('\n');
            text.Append(built.Count == 0
                ? new TextObject("{=loa_camp_built_none}No upgrades built yet.")
                : new TextObject("{=loa_camp_built}Built: {LIST}.").SetTextVariable("LIST", string.Join(", ", built)));

            var purpose = camp.Purpose;
            text.Append('\n');
            if (purpose == null)
            {
                text.Append(new TextObject("{=loa_camp_purpose_none}Your company has no purpose yet. The first choice is free."));
            }
            else
            {
                text.Append(new TextObject("{=loa_camp_purpose_line}Purpose: {PURPOSE}.").SetTextVariable("PURPOSE", NameOf(purpose)));
            }

            return text.ToString();
        }

        // ---- Upgrades ----

        public static string UpgradeTitle(CampUpgradeChoice choice)
        {
            var name = NameOf(choice.Template);
            if (choice.Next == null)
            {
                return new TextObject("{=loa_camp_upgrade_full}{UPGRADE}: fully built (tier {TIER})")
                    .SetTextVariable("UPGRADE", name).SetTextVariable("TIER", choice.Tier).ToString();
            }

            return new TextObject("{=loa_camp_upgrade_item}{UPGRADE}, tier {TIER} of {MAX}: {GOLD} denars, {DAYS} day(s)")
                .SetTextVariable("UPGRADE", name)
                .SetTextVariable("TIER", choice.Tier + 1)
                .SetTextVariable("MAX", choice.Template.Tiers.Count)
                .SetTextVariable("GOLD", choice.Next.Gold)
                .SetTextVariable("DAYS", choice.Next.Days)
                .ToString();
        }

        public static string UpgradeHint(CampUpgradeChoice choice)
        {
            var lines = new List<string>();
            if (choice.Template.Description != null)
            {
                lines.Add(new TextObject(choice.Template.Description).ToString());
            }

            var now = choice.Template.Tier(choice.Tier);
            lines.Add(now == null
                ? new TextObject("{=loa_camp_upgrade_now_none}Now: not built.").ToString()
                : new TextObject("{=loa_camp_upgrade_now}Now: {EFFECTS}.").SetTextVariable("EFFECTS", Effects(now.Modifiers)).ToString());
            if (choice.Next != null)
            {
                lines.Add(new TextObject("{=loa_camp_upgrade_next}Next tier: {EFFECTS}.").SetTextVariable("EFFECTS", Effects(choice.Next.Modifiers)).ToString());
            }

            if (!choice.CanBuild && choice.Failure != CampFailure.MaxTier)
            {
                lines.Add(Failure(choice.Failure).ToString());
            }

            return string.Join("\n", lines);
        }

        // ---- Purposes ----

        public static string PurposeTitle(CampPurposeTemplate purpose, bool current)
        {
            var name = NameOf(purpose);
            return current ? new TextObject("{=loa_camp_purpose_current}{PURPOSE} (your purpose)").SetTextVariable("PURPOSE", name).ToString() : name;
        }

        public static string PurposeHint(CampPurposeTemplate purpose, CampService camp)
        {
            var lines = new List<string>();
            if (purpose.Description != null)
            {
                lines.Add(new TextObject(purpose.Description).ToString());
            }

            if (purpose.Upcoming)
            {
                lines.Add(new TextObject("{=loa_camp_purpose_upcoming}Its bonuses come with contracts.").ToString());
            }
            else if (purpose.Modifiers.Count > 0)
            {
                lines.Add(new TextObject("{=loa_camp_purpose_bonus}Bonus: {EFFECTS}.").SetTextVariable("EFFECTS", Effects(purpose.Modifiers)).ToString());
            }

            if (purpose.Contracts != null)
            {
                lines.Add(new TextObject("{=loa_camp_purpose_contracts}Favours: {CONTRACTS}.").SetTextVariable("CONTRACTS", new TextObject(purpose.Contracts).ToString()).ToString());
            }

            var failure = camp.WhyNotPurpose(purpose.Id);
            if (failure != CampFailure.None && failure != CampFailure.SamePurpose)
            {
                lines.Add(PurposeFailure(failure, camp).ToString());
            }

            return string.Join("\n", lines);
        }

        public static TextObject PurposeOption(CampService camp) => camp.State.PurposeId == null
            ? new TextObject("{=loa_camp_purpose_choose}Choose your company's purpose (free)")
            : new TextObject("{=loa_camp_purpose_change}Change your company's purpose ({GOLD} denars)").SetTextVariable("GOLD", camp.PurposeCost);

        public static TextObject PurposeFailure(CampFailure failure, CampService camp) => failure == CampFailure.PurposeCooldown
            ? new TextObject("{=loa_camp_fail_cooldown}Your company changed its purpose too recently. It can change again in {DAYS} day(s).")
                .SetTextVariable("DAYS", (int)System.Math.Ceiling(camp.PurposeCooldownLeft))
            : Failure(failure);

        public static TextObject Failure(CampFailure failure)
        {
            switch (failure)
            {
                case CampFailure.NotFound:
                    return new TextObject("{=loa_camp_fail_not_found}That is no longer in the camp's content.");
                case CampFailure.BuildInProgress:
                    return new TextObject("{=loa_camp_fail_building}Your camp is already building something. Finish or cancel it first.");
                case CampFailure.MaxTier:
                    return new TextObject("{=loa_camp_fail_max}It is fully built.");
                case CampFailure.NotEnoughGold:
                    return new TextObject("{=loa_camp_fail_gold}You don't have enough gold.");
                case CampFailure.NoBuild:
                    return new TextObject("{=loa_camp_fail_no_build}Nothing is being built.");
                case CampFailure.SamePurpose:
                    return new TextObject("{=loa_camp_fail_same}That is already your company's purpose.");
                case CampFailure.PurposeCooldown:
                    return new TextObject("{=loa_camp_fail_cooldown_short}Your company changed its purpose too recently.");
                default:
                    return new TextObject("{=loa_camp_fail_unknown}That can't be done now.");
            }
        }
    }
}
