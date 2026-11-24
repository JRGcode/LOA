using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LOA.Systems.Camp
{
    /// <summary>The upgrade being built: which one, to which tier, how many days are left and what was paid.</summary>
    public sealed class CampBuild
    {
        public CampBuild(string upgradeId, int tier, int daysLeft, int goldPaid)
        {
            UpgradeId = upgradeId;
            Tier = tier;
            DaysLeft = daysLeft;
            GoldPaid = goldPaid;
        }

        public string UpgradeId { get; }

        public int Tier { get; }

        public int DaysLeft { get; internal set; }

        /// <summary>Refunded in full if the build is cancelled.</summary>
        public int GoldPaid { get; }
    }

    /// <summary>
    /// The player's camp: the tier each upgrade has reached, the one build under way, and the company
    /// purpose. Saved by CampBehavior as plain values (State/SaveIds.md); no game types.
    /// </summary>
    public sealed class CampState
    {
        private readonly Dictionary<string, int> _tiers = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Built tiers by upgrade id. An upgrade with no entry is unbuilt.</summary>
        public IReadOnlyDictionary<string, int> Tiers => _tiers;

        /// <summary>The build under way, or null. One at a time.</summary>
        public CampBuild? Build { get; internal set; }

        /// <summary>The company purpose's id, or null before the first choice.</summary>
        public string? PurposeId { get; internal set; }

        /// <summary>The campaign day the purpose was last chosen, or null.</summary>
        public double? PurposeDay { get; internal set; }

        public int TierOf(string upgradeId) => _tiers.TryGetValue(upgradeId, out var tier) ? tier : 0;

        internal void SetTier(string upgradeId, int tier)
        {
            if (tier <= 0)
            {
                _tiers.Remove(upgradeId);
            }
            else
            {
                _tiers[upgradeId] = tier;
            }
        }

        /// <summary>Clears everything. Used when a campaign starts, before the save is loaded.</summary>
        public void Clear()
        {
            _tiers.Clear();
            Build = null;
            PurposeId = null;
            PurposeDay = null;
        }

        // ---- Save form ----

        /// <summary>Built tiers as "id=tier" strings, the form CampBehavior saves.</summary>
        public List<string> SaveTiers() =>
            _tiers.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "=" + t.Value.ToString(CultureInfo.InvariantCulture)).ToList();

        /// <summary>
        /// Loads saved values. Bad entries are skipped and counted, so a damaged save loads what it can.
        /// An empty build id means no build; a negative purpose day means none.
        /// </summary>
        public int Load(IEnumerable<string>? tiers, string? buildId, int buildTier, int buildDaysLeft, int buildPaid, string? purposeId, double purposeDay)
        {
            Clear();
            var skipped = 0;
            foreach (var entry in tiers ?? Enumerable.Empty<string>())
            {
                var split = entry?.LastIndexOf('=') ?? -1;
                if (split <= 0 || !int.TryParse(entry!.Substring(split + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tier) || tier <= 0)
                {
                    skipped++;
                    continue;
                }

                _tiers[entry.Substring(0, split)] = tier;
            }

            if (!string.IsNullOrEmpty(buildId))
            {
                if (buildTier > 0)
                {
                    Build = new CampBuild(buildId!, buildTier, Math.Max(0, buildDaysLeft), Math.Max(0, buildPaid));
                }
                else
                {
                    skipped++;
                }
            }

            PurposeId = string.IsNullOrEmpty(purposeId) ? null : purposeId;
            PurposeDay = PurposeId == null || purposeDay < 0 ? (double?)null : purposeDay;
            return skipped;
        }
    }
}
