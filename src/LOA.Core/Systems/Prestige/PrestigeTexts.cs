using System.Globalization;
using LOA.Services.Modifiers;
using TaleWorlds.Localization;

namespace LOA.Systems.Prestige
{
    /// <summary>How menus and the camp screen show the player's Prestige.</summary>
    public static class PrestigeTexts
    {
        /// <summary>"Prestige: 45", with "(+0.5 a day)" when something pays it daily.</summary>
        public static string Line(PrestigeStore store, ModifierService modifiers)
        {
            var daily = PrestigeStore.Daily(modifiers);
            var line = new TextObject("{=loa_prestige_line_short}Prestige: {PRESTIGE}").SetTextVariable("PRESTIGE", store.Whole).ToString();
            if (daily > 0f)
            {
                line += " " + new TextObject("{=loa_prestige_line_daily}(+{DAILY} a day)")
                    .SetTextVariable("DAILY", daily.ToString("0.##", CultureInfo.InvariantCulture)).ToString();
            }

            return line;
        }

        /// <summary>
        /// The number alone, for beside the Prestige icon (the notes batch after C25): "45", or "45 (+0.5)" when
        /// something pays it daily.
        /// </summary>
        public static string Amount(PrestigeStore store, ModifierService modifiers)
        {
            var daily = PrestigeStore.Daily(modifiers);
            var amount = store.Whole.ToString(CultureInfo.InvariantCulture);
            return daily > 0f
                ? new TextObject("{=loa_prestige_amount_daily}{PRESTIGE} (+{DAILY} a day)")
                    .SetTextVariable("PRESTIGE", amount)
                    .SetTextVariable("DAILY", daily.ToString("0.##", CultureInfo.InvariantCulture)).ToString()
                : amount;
        }

        /// <summary>The hover text: what Prestige is for.</summary>
        public static string Hint() =>
            new TextObject("{=loa_prestige_hint}Prestige is your company's fame. Contracts, famed artifacts and deeds earn it, and decisions and upgrades spend it. Equipped famed and illustrious artifacts add some each day.").ToString();
    }
}
