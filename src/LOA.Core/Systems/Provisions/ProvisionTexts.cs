using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Modifiers;
using TaleWorlds.Localization;

namespace LOA.Systems.Provisions
{
    /// <summary>Player-facing provision text. Every string has a loa_provisions_ id.</summary>
    internal static class ProvisionTexts
    {
        /// <summary>"Provisions: 120 of 170, about 15 days of marching." for the camp header.</summary>
        public static TextObject CampLine(ProvisionService service)
        {
            var days = service.DaysLeft;
            var line = days < 0
                ? new TextObject("{=loa_provisions_camp_idle}Provisions: {AMOUNT} of {CAPACITY}.")
                : new TextObject("{=loa_provisions_camp}Provisions: {AMOUNT} of {CAPACITY}, about {DAYS} days of marching.").SetTextVariable("DAYS", days);
            line.SetTextVariable("AMOUNT", service.Store.Whole).SetTextVariable("CAPACITY", service.Capacity);
            if (service.Store.IsEmpty)
            {
                return new TextObject("{=loa_provisions_camp_empty}{LINE} Your men are starving: buy provisions in a town.").SetTextVariable("LINE", line);
            }

            return line;
        }

        /// <summary>"120 (15 days)" beside the apple in the camp header.</summary>
        public static string HeaderAmount(ProvisionService service)
        {
            var days = service.DaysLeft;
            return days < 0
                ? service.Store.Whole.ToString(CultureInfo.CurrentCulture)
                : new TextObject("{=loa_provisions_header}{AMOUNT} ({DAYS} days)")
                    .SetTextVariable("AMOUNT", service.Store.Whole).SetTextVariable("DAYS", days).ToString();
        }

        /// <summary>What the stores teach the captain, for the header tooltip.</summary>
        public static string StewardLine(ProvisionService service) =>
            new TextObject("{=loa_provisions_steward}Keeping the stores teaches Steward: {XP} experience a day now, up to {MAX} with {FULL} days of supplies or more.")
                .SetTextVariable("XP", ProvisionRules.StewardXpFor(service.DaysOfSupply))
                .SetTextVariable("MAX", ProvisionRules.StewardXpPerDay)
                .SetTextVariable("FULL", (int)ProvisionRules.StewardFullDays).ToString();

        /// <summary>The daily use and the sources that change it, one per line, for a tooltip.</summary>
        public static string UseLines(ProvisionService service)
        {
            var lines = new List<string>
            {
                new TextObject("{=loa_provisions_use}Marching use: about {USE} a day for {MEN} men on open ground")
                    .SetTextVariable("USE", service.DailyMarchCost.ToString("0.#", CultureInfo.InvariantCulture))
                    .SetTextVariable("MEN", service.Men).ToString(),
                new TextObject("{=loa_provisions_ground}Roads cost less, forests, rivers and swamps more, mountains, deserts and snow the most.").ToString(),
            };
            var extra = service.ExtraRations;
            if (extra >= 0.5f)
            {
                lines.Add(new TextObject("{=loa_provisions_veterans}Seasoned troops eat more: your tier 4 and higher men eat as much as {EXTRA} more recruits.")
                    .SetTextVariable("EXTRA", (int)Math.Round(extra)).ToString());
            }

            lines.AddRange(Sources(service.UseBreakdown).Concat(Sources(service.TerrainBreakdown)).Concat(Sources(service.CapacityBreakdown)));
            return string.Join("\n", lines);
        }

        /// <summary>"The market can spare 40 more provisions." or the sold-out line, for the buy menu.</summary>
        public static TextObject MarketLine(int stock) => stock > 0
            ? new TextObject("{=loa_provisions_market}The market can spare {STOCK} more provisions. It restocks over a week.").SetTextVariable("STOCK", stock)
            : new TextObject("{=loa_provisions_market_empty}The market has no more provisions to spare. It restocks over a week.");

        public static TextObject Starved(IReadOnlyDictionary<string, int> dead)
        {
            var total = dead.Values.Sum();
            return new TextObject("{=loa_provisions_starved}Your company has no provisions. {COUNT} of your men starved to death.").SetTextVariable("COUNT", total);
        }

        public static TextObject RunningLow(int days) =>
            new TextObject("{=loa_provisions_low}Your provisions will last about {DAYS} more days of marching.").SetTextVariable("DAYS", days);

        public static TextObject Converted(int provisions) =>
            new TextObject("{=loa_provisions_converted}Your company's food is pooled into provisions: {AMOUNT} provisions.").SetTextVariable("AMOUNT", provisions);

        public static TextObject ReturnedAsFood(int grain) =>
            new TextObject("{=loa_provisions_returned}Your company no longer lives on provisions. What was left is stored as food again: {AMOUNT} grain.").SetTextVariable("AMOUNT", grain);

        /// <summary>U01: the price lines for the buy tooltip, one per provisions_price source.</summary>
        public static string PriceLines(StatBreakdown price) => string.Join("\n", Sources(price));

        private static IEnumerable<string> Sources(StatBreakdown breakdown) =>
            breakdown.Modifiers.Select(m => new TextObject("{=loa_price_modifier}{SOURCE}: {VALUE}")
                .SetTextVariable("SOURCE", m.SourceName)
                .SetTextVariable("VALUE", m.Kind == ModifierKind.Percent
                    ? (m.Value * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%"
                    : m.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture))
                .ToString());
    }
}
