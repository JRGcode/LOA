using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LOA.Systems.Camp
{
    /// <summary>
    /// What is being built: an upgrade's next tier, or one of its attachments (U01). It says which, how many
    /// days are left and what was paid.
    /// </summary>
    public sealed class CampBuild
    {
        public CampBuild(string upgradeId, int tier, int daysLeft, int goldPaid, string? attachmentId = null)
        {
            UpgradeId = upgradeId;
            Tier = tier;
            DaysLeft = daysLeft;
            GoldPaid = goldPaid;
            AttachmentId = string.IsNullOrEmpty(attachmentId) ? null : attachmentId;
        }

        /// <summary>The upgrade built, or for an attachment the building it belongs to.</summary>
        public string UpgradeId { get; }

        /// <summary>The tier being built; 0 for an attachment.</summary>
        public int Tier { get; }

        /// <summary>The attachment being built, or null for an upgrade tier.</summary>
        public string? AttachmentId { get; }

        public bool IsAttachment => AttachmentId != null;

        public int DaysLeft { get; internal set; }

        /// <summary>Refunded in full if the build is cancelled.</summary>
        public int GoldPaid { get; }
    }

    /// <summary>
    /// The player's camp: the tier each upgrade has reached, the attachments built, the one build under way,
    /// the company purpose and who holds each officer post. Saved by CampBehavior as plain values
    /// (State/SaveIds.md); no game types.
    /// </summary>
    public sealed class CampState
    {
        private readonly Dictionary<string, int> _tiers = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<string> _attachments = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _officers = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Built tiers by upgrade id. An upgrade with no entry is unbuilt.</summary>
        public IReadOnlyDictionary<string, int> Tiers => _tiers;

        /// <summary>The build under way, or null. One at a time.</summary>
        public CampBuild? Build { get; internal set; }

        /// <summary>The company purpose's id, or null before the first choice.</summary>
        public string? PurposeId { get; internal set; }

        /// <summary>The campaign day the purpose was last chosen, or null.</summary>
        public double? PurposeDay { get; internal set; }

        /// <summary>
        /// The last themed name LOA gave the company when a purpose was chosen, or null. A custom name that differs
        /// from it was set by the player, so LOA leaves it alone.
        /// </summary>
        public string? GivenName { get; set; }

        /// <summary>
        /// Batch 7 note 4: the campaign day the company was landed, while its camp's bonuses fade; null while it is an
        /// adventurer company, and in saves from before the fade (so a clan landed then has no fading bonuses).
        /// </summary>
        public double? LandedDay { get; set; }

        public int TierOf(string upgradeId) => _tiers.TryGetValue(upgradeId, out var tier) ? tier : 0;

        /// <summary>The ids of the attachments built (U01).</summary>
        public IReadOnlyCollection<string> Attachments => _attachments;

        public bool HasAttachment(string attachmentId) => _attachments.Contains(attachmentId);

        /// <summary>Officer posts and the hero id holding each (U01).</summary>
        public IReadOnlyDictionary<string, string> Officers => _officers;

        /// <summary>The hero id holding a post, or null.</summary>
        public string? OfficerOf(string postId) => _officers.TryGetValue(postId, out var hero) ? hero : null;

        internal void SetAttachment(string attachmentId, bool built)
        {
            if (built)
            {
                _attachments.Add(attachmentId);
            }
            else
            {
                _attachments.Remove(attachmentId);
            }
        }

        /// <summary>Puts a hero in a post, or empties it with null. It doesn't take the hero out of other posts.</summary>
        internal void SetOfficer(string postId, string? heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                _officers.Remove(postId);
            }
            else
            {
                _officers[postId] = heroId!;
            }
        }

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
            _attachments.Clear();
            _officers.Clear();
            Build = null;
            PurposeId = null;
            PurposeDay = null;
            GivenName = null;
            LandedDay = null;
        }

        // ---- Save form ----

        /// <summary>Built tiers as "id=tier" strings, the form CampBehavior saves.</summary>
        public List<string> SaveTiers() =>
            _tiers.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "=" + t.Value.ToString(CultureInfo.InvariantCulture)).ToList();

        /// <summary>The attachments built, sorted, the form CampBehavior saves.</summary>
        public List<string> SaveAttachments() => _attachments.OrderBy(a => a, StringComparer.Ordinal).ToList();

        /// <summary>Officers as "post=hero" strings, the form CampBehavior saves.</summary>
        public List<string> SaveOfficers() =>
            _officers.OrderBy(o => o.Key, StringComparer.Ordinal).Select(o => o.Key + "=" + o.Value).ToList();

        /// <summary>
        /// Loads saved values. Bad entries are skipped and counted, so a damaged save loads what it can.
        /// An empty build id means no build; a negative purpose day means none. A save from before U01 has no
        /// attachments, attachment build or officers: they load as none.
        /// </summary>
        public int Load(IEnumerable<string>? tiers, string? buildId, int buildTier, int buildDaysLeft, int buildPaid, string? purposeId, double purposeDay,
            IEnumerable<string>? attachments = null, string? buildAttachment = null, IEnumerable<string>? officers = null, string? givenName = null)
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

            foreach (var entry in attachments ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrEmpty(entry))
                {
                    skipped++;
                    continue;
                }

                _attachments.Add(entry);
            }

            foreach (var entry in officers ?? Enumerable.Empty<string>())
            {
                // Post ids never hold "=", so the first one splits it; a hero id may hold anything after it.
                var split = entry?.IndexOf('=') ?? -1;
                if (split <= 0 || split == entry!.Length - 1)
                {
                    skipped++;
                    continue;
                }

                _officers[entry.Substring(0, split)] = entry.Substring(split + 1);
            }

            if (!string.IsNullOrEmpty(buildId))
            {
                if (!string.IsNullOrEmpty(buildAttachment))
                {
                    Build = new CampBuild(buildId!, 0, Math.Max(0, buildDaysLeft), Math.Max(0, buildPaid), buildAttachment);
                }
                else if (buildTier > 0)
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
            GivenName = string.IsNullOrEmpty(givenName) ? null : givenName;
            return skipped;
        }
    }
}
