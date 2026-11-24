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
                .SetTextVariable("BAND", NameOf(band))
                .SetTextVariable("CURRENT", band.Current)
                .SetTextVariable("FULL", band.FullSize);

        /// <summary>The company factor line in the camp header.</summary>
        public static TextObject CompanyFactorLine(float factor, int bands, int fullSize) =>
            new TextObject("{=loa_camp_factor}A company of {BANDS} band(s) and {MEN} men costs ×{FACTOR} to recruit for and refill. The bigger the company, the more each man costs.")
                .SetTextVariable("BANDS", bands)
                .SetTextVariable("MEN", fullSize)
                .SetTextVariable("FACTOR", Factor(factor));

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
            if (choice.ByUnlock)
            {
                lines.Append(new TextObject("{=loa_camp_choice_unlocked}Won to your banner.")).Append('\n');
            }

            if (!choice.CanRecruit)
            {
                lines.Append(Failure(choice.Failure)).Append("\n\n");
            }

            lines.Append(PriceTooltip(choice.Quote));
            return new TextObject("{=loa_camp_choice_hint}{LINES}").SetTextVariable("LINES", lines.ToString());
        }

        /// <summary>A price's parts, one per line, for a menu tooltip or list hint.</summary>
        public static TextObject PriceTooltip(PriceQuote quote, bool inProvisions = false)
        {
            var lines = new StringBuilder();
            var label = inProvisions
                ? new TextObject("{=loa_price_base_provisions}Provisions: {PER_MAN} per man × {MEN} = {BASE}")
                : new TextObject("{=loa_price_base}Recruit price: {PER_MAN} per man × {MEN} = {BASE}");
            lines.Append(label
                .SetTextVariable("PER_MAN", quote.PerMan)
                .SetTextVariable("MEN", quote.Men)
                .SetTextVariable("BASE", quote.BaseCost));

            if (quote.CompanyFactor != 1f)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_company}Company size: ×{FACTOR}")
                    .SetTextVariable("FACTOR", Factor(quote.CompanyFactor)));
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
