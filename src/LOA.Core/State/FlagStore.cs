using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace LOA.State
{
    /// <summary>
    /// Named story flags (C15), such as "loa:spared_the_deserter", that events, decisions and chains set and test.
    /// A flag may expire on a given day. Saved by the events behaviour under loa_flags as one line per flag,
    /// "name|expiry", where expiry is a day number or -1 for never.
    /// </summary>
    public sealed class FlagStore
    {
        public const double Never = -1;

        private static readonly Regex NamePattern = new Regex(@"^([a-z0-9_]+:)?[a-z0-9_]+$", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, double> _flags = new Dictionary<string, double>(StringComparer.Ordinal);

        public static bool IsValidName(string? name) => name != null && name.Length <= 80 && NamePattern.IsMatch(name);

        /// <summary>Every flag that hasn't expired on <paramref name="now"/>.</summary>
        public IEnumerable<KeyValuePair<string, double>> Active(double now) => _flags.Where(f => f.Value < 0 || f.Value > now);

        public bool Has(string name, double now) => _flags.TryGetValue(name, out var expiry) && (expiry < 0 || expiry > now);

        /// <summary>Sets a flag for <paramref name="days"/> days, or for good when days is null or not above zero.</summary>
        public void Set(string name, double now, double? days = null)
        {
            if (!IsValidName(name))
            {
                throw new ArgumentException($"\"{name}\" is not a valid flag name.", nameof(name));
            }

            _flags[name] = days.HasValue && days.Value > 0 ? now + days.Value : Never;
        }

        public bool Clear(string name) => _flags.Remove(name);

        /// <summary>Drops flags that expired before <paramref name="now"/>.</summary>
        public int Prune(double now)
        {
            var gone = _flags.Where(f => f.Value >= 0 && f.Value <= now).Select(f => f.Key).ToList();
            foreach (var name in gone)
            {
                _flags.Remove(name);
            }

            return gone.Count;
        }

        public List<string> Save() =>
            _flags.OrderBy(f => f.Key, StringComparer.Ordinal)
                .Select(f => f.Key + "|" + f.Value.ToString("R", CultureInfo.InvariantCulture))
                .ToList();

        /// <summary>Replaces the flags with saved lines. Returns how many damaged lines were skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            _flags.Clear();
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var parts = (line ?? string.Empty).Split('|');
                if (parts.Length != 2 || !IsValidName(parts[0])
                    || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var expiry))
                {
                    skipped++;
                    continue;
                }

                _flags[parts[0]] = expiry < 0 ? Never : expiry;
            }

            return skipped;
        }
    }
}
