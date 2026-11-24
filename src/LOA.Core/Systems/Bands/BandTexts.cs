using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.Localization;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// The player-facing text for bands and the market. Every string has a loa_ id so it can be translated.
    /// Console output is separate and plain English (Integration/Console/LoaBandCommands).
    /// </summary>
    internal static class BandTexts
    {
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
                    return new TextObject("{=loa_band_fail_capacity}Your company can't hold another band. Dismiss one, or raise your band capacity.");
                case BandFailure.AlreadySold:
                    return new TextObject("{=loa_band_fail_sold}This band has already been hired. The market restocks next week.");
                case BandFailure.NotInTown:
                    return new TextObject("{=loa_band_fail_town}You need to be in a town.");
                case BandFailure.NoOffer:
                    return new TextObject("{=loa_band_fail_no_offer}This band is no longer for sale.");
                default:
                    return new TextObject("{=loa_band_fail_other}That can't be done right now.");
            }
        }

        /// <summary>A price's parts, one per line, for a menu tooltip.</summary>
        public static TextObject PriceTooltip(PriceQuote quote, string? ownerName)
        {
            var lines = new StringBuilder();
            lines.Append(new TextObject("{=loa_price_base}Recruit price: {PER_MAN} per man × {MEN} = {BASE}")
                .SetTextVariable("PER_MAN", quote.PerMan)
                .SetTextVariable("MEN", quote.Men)
                .SetTextVariable("BASE", quote.BaseCost));

            if (quote.RelationFactor != 1f)
            {
                lines.Append('\n').Append(new TextObject("{=loa_price_relation}Relation with {OWNER}: {PERCENT}")
                    .SetTextVariable("OWNER", ownerName ?? "?")
                    .SetTextVariable("PERCENT", Percent(quote.RelationFactor - 1f)));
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

        /// <summary>The band capacity and its roster_capacity sources, for the market header.</summary>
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

        private static string Percent(float fraction) =>
            (fraction * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%";
    }
}
