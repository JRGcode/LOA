using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Systems.Events;

namespace LOA.Systems.Intrigue
{
    /// <summary>What the player knows of one hero's secret (C21). A hero seeded with no secret has a null <see cref="SecretId"/>.</summary>
    public sealed class SecretRecord
    {
        public SecretRecord(string heroId, string? secretId)
        {
            HeroId = heroId;
            SecretId = secretId;
        }

        public string HeroId { get; }

        public string? SecretId { get; }

        public bool Known { get; set; }

        /// <summary>Exposed or held over them as leverage; it can't be used again.</summary>
        public bool Used { get; set; }
    }

    /// <summary>
    /// A favour a hero owes the player (C21). A weak favour expires or is spent on use. A
    /// strong one is leverage from a secret: it is never spent, but rests between uses.
    /// </summary>
    public sealed class FavourRecord
    {
        public FavourRecord(string heroId, bool strong, double lastUsedDay, double expiresOn)
        {
            HeroId = heroId;
            Strong = strong;
            LastUsedDay = lastUsedDay;
            ExpiresOn = expiresOn;
        }

        public string HeroId { get; }

        public bool Strong { get; set; }

        /// <summary>The day it was last used, or a negative number if never.</summary>
        public double LastUsedDay { get; set; }

        public double ExpiresOn { get; }

        public bool IsExpired(double now) => !Strong && now >= ExpiresOn;
    }

    /// <summary>
    /// Everything intrigue saves (C21), kept as plain lines under the save key <c>loa_intrigue</c>:
    /// <c>X|hero|secret|known|used</c> and <c>F|hero|weak or strong|last used|expiry</c>.
    /// </summary>
    public sealed class IntrigueState
    {
        private readonly Dictionary<string, SecretRecord> _secrets = new Dictionary<string, SecretRecord>(StringComparer.Ordinal);
        private readonly Dictionary<string, FavourRecord> _favours = new Dictionary<string, FavourRecord>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, SecretRecord> Secrets => _secrets;

        public IReadOnlyDictionary<string, FavourRecord> Favours => _favours;

        public SecretRecord? SecretOf(string heroId) => _secrets.TryGetValue(heroId, out var record) ? record : null;

        public SecretRecord SetSecret(string heroId, string? secretId)
        {
            var record = new SecretRecord(heroId, secretId);
            _secrets[heroId] = record;
            return record;
        }

        public FavourRecord? FavourOf(string heroId) => _favours.TryGetValue(heroId, out var favour) ? favour : null;

        /// <summary>Adds a favour. A strong one replaces a weak one; a weak one never weakens a strong one.</summary>
        public FavourRecord AddFavour(string heroId, bool strong, double now)
        {
            if (_favours.TryGetValue(heroId, out var existing) && !existing.IsExpired(now))
            {
                existing.Strong |= strong;
                return existing;
            }

            var favour = new FavourRecord(heroId, strong, -1, now + IntrigueService.MinorFavourDays);
            _favours[heroId] = favour;
            return favour;
        }

        public bool RemoveFavour(string heroId) => _favours.Remove(heroId);

        public void ExpireFavours(double now)
        {
            foreach (var favour in _favours.Values.Where(f => f.IsExpired(now)).ToArray())
            {
                _favours.Remove(favour.HeroId);
            }
        }

        /// <summary>Drops everything about a hero who left the game.</summary>
        public void ForgetHero(string heroId)
        {
            _secrets.Remove(heroId);
            _favours.Remove(heroId);
        }

        public void Clear()
        {
            _secrets.Clear();
            _favours.Clear();
        }

        public List<string> Save()
        {
            var lines = new List<string>();
            foreach (var record in _secrets.Values.OrderBy(r => r.HeroId, StringComparer.Ordinal))
            {
                if (EventState.IsSaveable(record.HeroId) && (record.SecretId == null || EventState.IsSaveable(record.SecretId)))
                {
                    lines.Add(string.Join("|", "X", record.HeroId, record.SecretId ?? string.Empty, record.Known ? "1" : "0", record.Used ? "1" : "0"));
                }
            }

            foreach (var favour in _favours.Values.OrderBy(h => h.HeroId, StringComparer.Ordinal))
            {
                if (EventState.IsSaveable(favour.HeroId))
                {
                    lines.Add(string.Join("|", "F", favour.HeroId, favour.Strong ? "strong" : "weak", Number(favour.LastUsedDay),
                        Number(favour.Strong ? -1 : favour.ExpiresOn)));
                }
            }

            return lines;
        }

        /// <summary>Replaces the state with saved lines. Returns how many damaged lines were skipped.</summary>
        public int Load(IEnumerable<string>? lines, double now)
        {
            Clear();
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var parts = (line ?? string.Empty).Split('|');
                switch (parts[0])
                {
                    case "X" when parts.Length == 5 && parts[1].Length > 0 && (parts[3] == "0" || parts[3] == "1") && (parts[4] == "0" || parts[4] == "1"):
                        var record = SetSecret(parts[1], parts[2].Length == 0 ? null : parts[2]);
                        record.Known = parts[3] == "1";
                        record.Used = parts[4] == "1";
                        break;
                    case "F" when (parts.Length == 4 || parts.Length == 5) && parts[1].Length > 0
                        && (parts[2] == "weak" || parts[2] == "strong") && TryNumber(parts[3], out var used):
                        var expiry = now + IntrigueService.MinorFavourDays;
                        if (parts.Length == 5 && !TryNumber(parts[4], out expiry))
                        {
                            skipped++;
                            break;
                        }

                        var favour = new FavourRecord(parts[1], parts[2] == "strong", used, expiry);
                        if (!favour.IsExpired(now))
                        {
                            _favours[parts[1]] = favour;
                        }
                        break;
                    default:
                        skipped++;
                        break;
                }
            }

            return skipped;
        }

        private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static bool TryNumber(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
