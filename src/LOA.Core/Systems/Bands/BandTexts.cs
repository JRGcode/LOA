using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.Localization;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// The player-facing text for bands and the camp. Every string has a loa_ id so it can be translated.
    /// Console output is separate and plain English (Integration/Console/LoaBandCommands).
    /// </summary>
    internal static class BandTexts
    {
        /// <summary>The coin icon, set on each text that shows a price, as GuardsCampaignBehavior does in refs/1.5.7.</summary>
        public const string GoldIcon = "{=!}<img src=\"General\\Icons\\Coin@2x\" extend=\"6\">";

        /// <summary>The provisions icon, vanilla's food sprite, for rich text.</summary>
        public const string ProvisionsIcon = "{=!}<img src=\"General\\Icons\\Food@2x\" extend=\"6\">";

        /// <summary>The band's display name: the template's name if it has one, otherwise the troop's.</summary>
        public static string NameOf(string templateId, string troopId)
        {
            var template = LoaServices.Content?.Bands.Find(templateId);
            if (template?.Name != null)
            {
                return new TextObject(template.Name).ToString();
            }

            return LoaServices.Troops.GetTroop(troopId)?.Name ?? troopId;
        }

        public static string NameOf(Band band) => NameOf(band.TemplateId, band.TroopId);

        /// <summary>One band in the camp header and the disband list: number, name and strength.</summary>
        public static TextObject BandLine(Band band) =>
            new TextObject("{=loa_camp_band_line}#{NUMBER} {BAND}: {CURRENT}/{FULL}")
                .SetTextVariable("NUMBER", band.Number)
                .SetTextVariable("BAND", BandBond.LevelOf(band) == BondLevel.Green
                    ? NameOf(band)
                    : new TextObject("{=loa_camp_band_bonded}{BAND} ({LEVEL})").SetTextVariable("BAND", NameOf(band)).SetTextVariable("LEVEL", BondName(BandBond.LevelOf(band))).ToString())
                .SetTextVariable("CURRENT", band.Current)
                .SetTextVariable("FULL", band.FullSize);

        /// <summary>The company factor line in the camp header.</summary>
        public static TextObject CompanyFactorLine(float factor, int bands, int fullSize) =>
            new TextObject("{=loa_camp_factor}A company of {BANDS} band(s) and {MEN} men costs ×{FACTOR} to recruit for and refill. The bigger the company, the more each man costs.")
                .SetTextVariable("BANDS", bands)
                .SetTextVariable("MEN", fullSize)
                .SetTextVariable("FACTOR", Factor(factor));

        /// <summary>One promotion in the list: where it leads, the men and what it takes, with the experience and battles as held/needed.</summary>
        public static string PromotionLine(PromotionOption option) =>
            new TextObject("{=loa_band_promote_line}{TARGET} (tier {TIER}): {MEN} men, {GOLD} gold, {PRESTIGE} Prestige, experience {POOL} of {NEEDED}, battles {BATTLES} of {BATTLES_NEEDED}")
                .SetTextVariable("BATTLES", option.Battles)
                .SetTextVariable("BATTLES_NEEDED", option.BattlesNeeded)
                .SetTextVariable("TARGET", option.TargetName)
                .SetTextVariable("TIER", option.TargetTier)
                .SetTextVariable("MEN", option.Men)
                .SetTextVariable("GOLD", option.Gold)
                .SetTextVariable("PRESTIGE", option.Prestige)
                .SetTextVariable("POOL", option.XpPool)
                .SetTextVariable("NEEDED", option.XpNeeded).ToString();

        /// <summary>The line on a band's card: its shared experience against what the first promotion needs, or empty at the top of a tree.</summary>
        public static string PoolLine(PromotionOption? option) => option == null
            ? string.Empty
            : new TextObject("{=loa_band_pool_line}Experience {POOL} / {NEEDED}, battles {BATTLES} / {BATTLES_NEEDED}")
                .SetTextVariable("POOL", option.XpPool).SetTextVariable("NEEDED", option.XpNeeded)
                .SetTextVariable("BATTLES", option.Battles).SetTextVariable("BATTLES_NEEDED", option.BattlesNeeded).ToString();

        /// <summary>The name of a bond level.</summary>
        public static string BondName(BondLevel level)
        {
            switch (level)
            {
                case BondLevel.Seasoned:
                    return new TextObject("{=loa_band_bond_seasoned}Seasoned").ToString();
                case BondLevel.Veteran:
                    return new TextObject("{=loa_band_bond_veteran}Veteran").ToString();
                case BondLevel.Sworn:
                    return new TextObject("{=loa_band_bond_sworn}Sworn").ToString();
                default:
                    return new TextObject("{=loa_band_bond_green}Green").ToString();
            }
        }

        /// <summary>The bond line on a band's card and in its tooltip: the level, its battles and what the next level brings.</summary>
        public static string BondLine(Band band)
        {
            var level = BandBond.LevelOf(band);
            var text = new TextObject("{=loa_band_bond_line}{LEVEL}: {BATTLES} battles in your company")
                .SetTextVariable("LEVEL", BondName(level)).SetTextVariable("BATTLES", band.Battles).ToString();
            var effect = level == BondLevel.Sworn
                ? new TextObject("{=loa_band_bond_sworn_effect}They follow you, and fight with 10 more hit points each. Only you can send them away.")
                : new TextObject("{=loa_band_bond_next_effect}At {NEXT} battles they bond further. At {SWORN} they are sworn: 10 more hit points each in battle, and they never walk out on their own.")
                    .SetTextVariable("NEXT", level == BondLevel.Green ? BandBond.SeasonedAt : level == BondLevel.Seasoned ? BandBond.VeteranAt : BandBond.SwornAt)
                    .SetTextVariable("SWORN", BandBond.SwornAt);
            return text + "\n" + effect;
        }

        public static TextObject Failure(BandFailure failure)
        {
            switch (failure)
            {
                case BandFailure.NoTroop:
                    return new TextObject("{=loa_band_fail_no_troop}This band's troop doesn't exist in this game.");
                case BandFailure.NoMenAdded:
                    return new TextObject("{=loa_band_fail_no_men}No men could join the party.");
                case BandFailure.NotFound:
                    return new TextObject("{=loa_band_fail_not_found}That band is no longer in your party.");
                case BandFailure.AlreadyFull:
                    return new TextObject("{=loa_band_fail_full}The band is already at full strength.");
                case BandFailure.NotEnoughGold:
                    return new TextObject("{=loa_band_fail_gold}You don't have enough gold.");
                case BandFailure.OverCapacity:
                    return new TextObject("{=loa_band_fail_capacity}Your company can't hold another band. Disband one, or raise your band capacity.");
                case BandFailure.UnknownBand:
                    return new TextObject("{=loa_band_fail_unknown}No band with that id is loaded.");
                case BandFailure.NotEnoughProvisions:
                    return new TextObject("{=loa_band_fail_provisions}You don't have enough provisions.");
                case BandFailure.NoProvisions:
                    return new TextObject("{=loa_band_fail_no_provisions}Provisions are switched off.");
                case BandFailure.AtUnitCap:
                    return new TextObject("{=loa_band_fail_unit_cap}This band is at your unit cap. Camp upgrades such as the Barracks tents raise it.");
                case BandFailure.AtBaseSize:
                    return new TextObject("{=loa_band_fail_base_size}This band is at its smallest size.");
                case BandFailure.TierLocked:
                    return new TextObject("{=loa_band_fail_tier}Your company can't train troops this good yet. Upgrade the Barracks tents to recruit higher tiers.");
                case BandFailure.NoPromotion:
                    return new TextObject("{=loa_band_fail_no_promotion}This band has no higher rank to be promoted to.");
                case BandFailure.NotBattleTested:
                    return new TextObject("{=loa_band_fail_battles}The band hasn't fought enough battles at its rank. Promotion is earned in the line, not bought with experience alone.");
                case BandFailure.NotEnoughXp:
                    return new TextObject("{=loa_band_fail_xp}The band's shared experience isn't enough to promote every man in it yet.");
                case BandFailure.NotEnoughPrestige:
                    return new TextObject("{=loa_band_fail_prestige}You don't have enough Prestige.");
                case BandFailure.TargetLocked:
                    return new TextObject("{=loa_band_fail_target_locked}You can't field that rank yet. Unlock its band, or raise the camp's tier ladder, first.");
                case BandFailure.NotRecruitable:
                    return new TextObject("{=loa_band_fail_not_recruitable}You can't recruit this band. Only your own people's bands, and bands won to your banner, march with you.");
                default:
                    return new TextObject("{=loa_band_fail_other}That can't be done right now.");
            }
        }

        /// <summary>The hint for one band in the recruit list: why it is open, its price, or why it is greyed out.</summary>
        public static TextObject ChoiceHint(RecruitChoice choice)
        {
            var lines = new StringBuilder();
            switch (choice.OpenedBy)
            {
                case BandOpening.Marriage:
                    lines.Append(new TextObject("{=loa_camp_choice_marriage}Recruited through your spouse's culture.")).Append('\n');
                    break;
                case BandOpening.Region:
                    lines.Append(new TextObject("{=loa_camp_choice_region}Recruited through your standing with this people's lords.")).Append('\n');
                    break;
                case BandOpening.Purpose:
                    lines.Append(new TextObject("{=loa_camp_choice_purpose}Open to your company through its purpose.")).Append('\n');
                    break;
                case BandOpening.Offer:
                    lines.Append(new TextObject("{=loa_camp_choice_offer}Offering to join you on the road.")).Append('\n');
                    break;
                case BandOpening.Unlock:
                case BandOpening.Outlaw:
                    lines.Append(new TextObject("{=loa_camp_choice_unlocked}Won to your banner.")).Append('\n');
                    break;
            }

            if (!choice.CanRecruit)
            {
                lines.Append(choice.Failure == BandFailure.TierLocked ? TierLocked(choice.Troop.Tier, choice.MaxTier, choice.TopTierNeedsClan) : Failure(choice.Failure))
                    .Append("\n\n");
            }

            lines.Append(PriceSummary(choice.Quote));
            return new TextObject("{=loa_camp_choice_hint}{LINES}").SetTextVariable("LINES", lines.ToString());
        }

        /// <summary>Why a band's tier is out of reach: the tier the company can train now, and what raises it.</summary>
        public static TextObject TierLocked(int tier, int maxTier, bool needsClan)
        {
            var text = needsClan
                ? new TextObject("{=loa_band_fail_tier_clan}These are tier {TIER} troops. Your Barracks tents could train them, but the finest troops follow only a clan of tier {CLAN} or higher.")
                    .SetTextVariable("CLAN", CampRecruitment.TopTierClanTier)
                : new TextObject("{=loa_band_fail_tier_max}These are tier {TIER} troops, and your company can recruit up to tier {MAX}. Upgrade the Barracks tents to recruit higher tiers.")
                    .SetTextVariable("MAX", maxTier);
            return text.SetTextVariable("TIER", tier);
        }

        /// <summary>
        /// A price without the sums (the notes batch after C25): the cost, then each bonus that changed it by its
        /// source name, so every bonus still shows where it comes from.
        /// </summary>
        public static TextObject PriceSummary(PriceQuote quote, bool inProvisions = false)
        {
            var lines = new StringBuilder();
            lines.Append((inProvisions
                    ? new TextObject("{=loa_price_summary_provisions}Cost: {TOTAL}{ICON}").SetTextVariable("ICON", ProvisionsIcon)
                    : new TextObject("{=loa_price_summary}Cost: {TOTAL}{ICON}").SetTextVariable("ICON", GoldIcon))
                .SetTextVariable("TOTAL", quote.Total));
            if (quote.Markup != 1d)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_band_markup}Band markup: ×{FACTOR}")
                    .SetTextVariable("FACTOR", quote.Markup.ToString("0.###", CultureInfo.InvariantCulture)));
            }

            if (quote.TierMarkup != 1d)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_tier_markup}Seasoned troops (tier {TIER}+): ×{FACTOR}")
                    .SetTextVariable("TIER", PriceQuote.HighTierFrom)
                    .SetTextVariable("FACTOR", quote.TierMarkup.ToString("0.###", CultureInfo.InvariantCulture)));
            }

            foreach (var modifier in quote.Modifiers.Modifiers)
            {
                var value = modifier.Kind == ModifierKind.Percent
                    ? Percent(modifier.Value)
                    : modifier.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
                lines.Append('\n').Append(new TextObject("{=loa_price_modifier}{SOURCE}: {VALUE}")
                    .SetTextVariable("SOURCE", modifier.SourceName)
                    .SetTextVariable("VALUE", value));
            }

            return new TextObject("{=loa_price_tooltip}{LINES}").SetTextVariable("LINES", lines.ToString());
        }

        /// <summary>A price's parts, one per line, for a menu tooltip or list hint.</summary>
        public static TextObject PriceTooltip(PriceQuote quote, bool inProvisions = false, TextObject? baseLabel = null)
        {
            var lines = new StringBuilder();
            var label = baseLabel ?? (inProvisions
                ? new TextObject("{=loa_price_base_provisions}Provisions: {PER_MAN} per man × {MEN} = {BASE}")
                : new TextObject("{=loa_price_base}Recruit price: {PER_MAN} per man × {MEN} = {BASE}"));
            lines.Append(label
                .SetTextVariable("PER_MAN", quote.PerMan)
                .SetTextVariable("MEN", quote.Men)
                .SetTextVariable("BASE", quote.BaseCost));

            if (quote.CompanyFactor != 1f)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_company}Company size: ×{FACTOR}")
                    .SetTextVariable("FACTOR", Factor(quote.CompanyFactor)));
            }

            if (quote.Markup != 1d)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_band_markup}Band markup: ×{FACTOR}")
                    .SetTextVariable("FACTOR", quote.Markup.ToString("0.###", CultureInfo.InvariantCulture)));
            }

            if (quote.TierMarkup != 1d)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_tier_markup}Seasoned troops (tier {TIER}+): ×{FACTOR}")
                    .SetTextVariable("TIER", PriceQuote.HighTierFrom)
                    .SetTextVariable("FACTOR", quote.TierMarkup.ToString("0.###", CultureInfo.InvariantCulture)));
            }

            foreach (var modifier in quote.Modifiers.Modifiers)
            {
                var value = modifier.Kind == ModifierKind.Percent
                    ? Percent(modifier.Value)
                    : modifier.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
                lines.Append('\n').Append(new TextObject("{=loa_price_modifier}{SOURCE}: {VALUE}")
                    .SetTextVariable("SOURCE", modifier.SourceName)
                    .SetTextVariable("VALUE", value));
            }

            if (quote.FloorApplied)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_floor}Discounts can't take off more than half the price."));
            }

            lines.Append('\n').Append(new TextObject("{=loa_price_total}Total: {TOTAL}").SetTextVariable("TOTAL", quote.Total));
            return new TextObject("{=loa_price_tooltip}{LINES}").SetTextVariable("LINES", lines.ToString());
        }

        /// <summary>A band's size line: its men, its full size and the most it can grow to.</summary>
        public static TextObject SizeLine(Band band, int maxSize, int unitCap) =>
            new TextObject("{=loa_band_size_line_plain}Full size {FULL} of {MAX} men")
                .SetTextVariable("FULL", band.FullSize)
                .SetTextVariable("MAX", maxSize);

        /// <summary>The hint on a band's Grow button: what growing does, the unit cap and its sources, and the fee.</summary>
        public static TextObject GrowHint(Band band, int maxSize, int unitCap, StatBreakdown capSources, PriceQuote? fee)
        {
            var lines = new StringBuilder();
            if (fee != null)
            {
                lines.Append(new TextObject("{=loa_band_grow_what}Grow the band by {STEP} men, to {NEXT}. The fee buys the places; fill them with a refill.")
                    .SetTextVariable("STEP", band.BaseSize)
                    .SetTextVariable("NEXT", band.FullSize + band.BaseSize)).Append("\n\n");
            }

            // No sums here (the notes batch after C25): the most the band can hold, and the bonuses that raise it by source.
            lines.Append(new TextObject("{=loa_band_grow_cap_plain}At most {MAX} men in this band.")
                .SetTextVariable("MAX", maxSize));
            foreach (var modifier in capSources.Modifiers)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_modifier}{SOURCE}: {VALUE}")
                    .SetTextVariable("SOURCE", modifier.SourceName)
                    .SetTextVariable("VALUE", modifier.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture)));
            }

            lines.Append("\n\n");
            if (fee == null)
            {
                lines.Append(Failure(BandFailure.AtUnitCap));
            }
            else
            {
                lines.Append(PriceSummary(fee));
            }

            return new TextObject("{=loa_band_grow_hint}{LINES}").SetTextVariable("LINES", lines.ToString());
        }

        /// <summary>The band capacity's roster_capacity sources, for the camp header.</summary>
        public static string CapacitySources(StatBreakdown breakdown)
        {
            if (breakdown.IsEmpty)
            {
                return string.Empty;
            }

            return string.Join(", ", breakdown.Modifiers.Select(m => new TextObject("{=loa_price_modifier}{SOURCE}: {VALUE}")
                .SetTextVariable("SOURCE", m.SourceName)
                .SetTextVariable("VALUE", m.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture))
                .ToString()));
        }

        public static string Factor(float factor) => factor.ToString("0.##", CultureInfo.InvariantCulture);

        private static string Percent(float fraction) =>
            (fraction * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%";
    }
}
