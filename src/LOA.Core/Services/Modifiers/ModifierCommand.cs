using System;
using System.Collections.Generic;
using System.Globalization;

namespace LOA.Services.Modifiers
{
    /// <summary>
    /// Parses the arguments of the loa.add_modifier console command, kept out of the command class so
    /// tests can reach it. Format: &lt;stat&gt; &lt;value&gt;[%] [days]. "10%" is a percent modifier, "2" is flat.
    /// </summary>
    public static class ModifierCommand
    {
        /// <summary>Source ids of modifiers added from the console start with this, so they can be cleared together.</summary>
        public const string ConsoleSourcePrefix = "loa:console_";

        public const string ConsoleSourceName = "{=loa_modifier_console}Console test";

        public const string AddUsage = "Format is \"loa.add_modifier <stat> <value>[%] [days]\", e.g. \"loa.add_modifier party_speed 10% 30\".";

        /// <summary>
        /// The next free console source number: one above the highest console source in the stack. Worked out
        /// from the stack, not a counter, so modifiers restored from a save are never overwritten.
        /// </summary>
        public static int NextSourceNumber(ModifierService service)
        {
            var highest = 0;
            foreach (var modifier in service.GetActive())
            {
                if (modifier.SourceId.StartsWith(ConsoleSourcePrefix, StringComparison.Ordinal)
                    && int.TryParse(modifier.SourceId.Substring(ConsoleSourcePrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                    && number > highest)
                {
                    highest = number;
                }
            }

            return highest + 1;
        }

        public static bool TryParseAdd(IReadOnlyList<string> args, ModifierService service, double now, int sourceNumber, out Modifier? modifier, out string error)
        {
            modifier = null;
            error = string.Empty;

            if (args.Count < 2 || args.Count > 3)
            {
                error = AddUsage;
                return false;
            }

            var stat = args[0].Trim().ToLowerInvariant();
            if (service.GetDefinition(stat) == null)
            {
                error = $"Unknown stat \"{stat}\". Known stats: {StatKeys.PartySpeed}.";
                return false;
            }

            var valueText = args[1].Trim();
            var kind = ModifierKind.Flat;
            if (valueText.EndsWith("%", StringComparison.Ordinal))
            {
                kind = ModifierKind.Percent;
                valueText = valueText.Substring(0, valueText.Length - 1);
            }

            if (!float.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || float.IsNaN(value) || float.IsInfinity(value))
            {
                error = $"\"{args[1]}\" is not a number. {AddUsage}";
                return false;
            }

            if (kind == ModifierKind.Percent)
            {
                value /= 100f;
            }

            double? endDay = null;
            if (args.Count == 3)
            {
                if (!float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var days) || days <= 0f)
                {
                    error = $"\"{args[2]}\" is not a positive number of days. {AddUsage}";
                    return false;
                }

                endDay = now + days;
            }

            modifier = new Modifier(stat, value, kind, ConsoleSourcePrefix + sourceNumber, ConsoleSourceName, endDay);
            return true;
        }
    }
}
