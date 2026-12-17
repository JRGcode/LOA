using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.State
{
    /// <summary>
    /// The band templates the player has unlocked for camp recruitment, whatever their culture or tier: a
    /// dilemma that wins the Khan's Guard to an imperial captain, say. Set by the unlock_band effect, read by
    /// the band_unlocked condition and the camp list. Saved by BandsBehavior under loa_unlocked_bands.
    /// Whole cultures unlocked by unlock_culture_bands are kept in the same saved list as "culture:&lt;id&gt;", so
    /// they need no new save id.
    /// </summary>
    public sealed class BandUnlocks
    {
        /// <summary>The prefix of a whole-culture unlock in the saved list.</summary>
        public const string CulturePrefix = "culture:";

        private readonly HashSet<string> _ids = new HashSet<string>(StringComparer.Ordinal);

        public int Count => _ids.Count;

        public bool? FounderIsFemale { get; private set; }

        public void RecordFounder(bool isFemale, bool fromCharacterCreation = false)
        {
            if (fromCharacterCreation || !FounderIsFemale.HasValue)
            {
                FounderIsFemale = isFemale;
            }
        }

        public bool IsUnlocked(string? templateId) => templateId != null && _ids.Contains(templateId);

        /// <summary>The cultures whose recruitable bands the player has unlocked, by culture id ("vlandia").</summary>
        public IEnumerable<string> UnlockedCultures => _ids
            .Where(id => id.StartsWith(CulturePrefix, StringComparison.Ordinal))
            .Select(id => id.Substring(CulturePrefix.Length))
            .OrderBy(id => id, StringComparer.Ordinal);

        public bool IsCultureUnlocked(string? cultureId) => !string.IsNullOrWhiteSpace(cultureId) && _ids.Contains(CulturePrefix + NormalizeCulture(cultureId!));

        /// <summary>Opens every recruitable band of a culture. Returns false if it was already open.</summary>
        public bool UnlockCulture(string cultureId)
        {
            if (string.IsNullOrWhiteSpace(cultureId))
            {
                throw new ArgumentException("A culture id is needed.", nameof(cultureId));
            }

            return _ids.Add(CulturePrefix + NormalizeCulture(cultureId));
        }

        /// <summary>"culture:vlandia" or " Vlandia " → "vlandia".</summary>
        public static string NormalizeCulture(string cultureId)
        {
            var id = cultureId.Trim();
            return (id.StartsWith(CulturePrefix, StringComparison.Ordinal) ? id.Substring(CulturePrefix.Length) : id).ToLowerInvariant();
        }

        /// <summary>Unlocks a band. Returns false if it was already unlocked.</summary>
        public bool Unlock(string templateId)
        {
            if (string.IsNullOrWhiteSpace(templateId))
            {
                throw new ArgumentException("A band id is needed.", nameof(templateId));
            }

            return _ids.Add(templateId.Trim());
        }

        /// <summary>Takes an unlock away. Returns false if it wasn't unlocked.</summary>
        public bool Lock(string templateId) => templateId != null && _ids.Remove(templateId.Trim());

        public void Clear()
        {
            _ids.Clear();
            FounderIsFemale = null;
        }

        /// <summary>Replaces the set with saved data. Blank ids are skipped.</summary>
        public void Load(IEnumerable<string>? templateIds)
        {
            _ids.Clear();
            foreach (var id in templateIds ?? Enumerable.Empty<string>())
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    _ids.Add(id.Trim());
                }
            }
        }

        /// <summary>The ids in a stable order, for saving and for the console.</summary>
        public List<string> ToList() => _ids.OrderBy(id => id, StringComparer.Ordinal).ToList();
    }
}
