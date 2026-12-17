using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace LOA.Services.Content
{
    /// <summary>A troop as the auto band rule sees it: the game's troop list, read once the game has loaded its troops.</summary>
    public sealed class ListedTroop
    {
        public ListedTroop(string id, int tier, string? cultureId, string occupation)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Tier = tier;
            CultureId = cultureId;
            Occupation = (occupation ?? string.Empty).ToLowerInvariant();
        }

        /// <summary>The game's troop id, without "troop:".</summary>
        public string Id { get; }

        public int Tier { get; }

        /// <summary>The troop's culture id without "culture:", or null.</summary>
        public string? CultureId { get; }

        /// <summary>The game's occupation in lower case, such as "soldier", "mercenary" or "bandit".</summary>
        public string Occupation { get; }
    }

    /// <summary>
    /// Every regular troop the game has: not heroes, templates or obsolete troops. Lets an &lt;AutoBands&gt; rule make
    /// bands for troops no pack wrote one for. In game it is Adapters/CampaignTroops; tests pass a fake.
    /// </summary>
    public interface ITroopListing
    {
        IEnumerable<ListedTroop> AllTroops();
    }

    /// <summary>
    /// An &lt;AutoBands&gt; rule in a &lt;Bands&gt; file: once the game's troops have loaded, it makes a band for every troop
    /// it covers that no band names yet, so an overhaul's hundreds of troops don't need a &lt;Band&gt; each.
    /// <code>
    /// &lt;AutoBands id="mypack:every_troop" [recruitable="true"] [minTier="1"] [maxTier="7"] [sizes="13 13 11 9 8 6 4"]
    ///            [occupations="soldier mercenary bandit caravanguard"] [cultures="empire vlandia"] [exclude="troop:a mp_* *_contender*"]
    ///            [setting="calradia"] [mode="replace|remove"]/&gt;
    /// </code>
    /// Each band it makes has the id "&lt;rule's namespace&gt;:auto_&lt;troop id&gt;", the troop's own culture, a size by
    /// tier, and bandit="true" when the troop is a bandit. A &lt;Band&gt; for the same troop always wins.
    /// </summary>
    public sealed class AutoBandRule : ISettingTagged
    {
        /// <summary>Band sizes by tier, from tier 0: the culture bands' table. Tiers past the end take the last size.</summary>
        public static readonly IReadOnlyList<int> DefaultSizes = new[] { 13, 13, 11, 9, 8, 6, 4 };

        /// <summary>The occupations of fighting men, which the rule covers unless it names its own.</summary>
        public static readonly IReadOnlyList<string> DefaultOccupations = new[] { "soldier", "mercenary", "bandit", "caravanguard" };

        public const string IdPrefix = "auto_";

        public AutoBandRule(string id, bool recruitable, int minTier, int maxTier, IReadOnlyList<int> sizes, IReadOnlyList<string> occupations,
            IReadOnlyList<string> cultures, IReadOnlyList<string> exclude, string? setting, string file, int line)
        {
            Id = id;
            Recruitable = recruitable;
            MinTier = minTier;
            MaxTier = maxTier;
            Sizes = sizes.Count > 0 ? sizes : DefaultSizes;
            Occupations = occupations.Count > 0 ? occupations : DefaultOccupations;
            Cultures = cultures;
            Exclude = exclude;
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>True (the default, as for &lt;Band&gt;) if heroes of each troop's culture can recruit its band from the camp, up to the tier the Barracks tents allow.</summary>
        public bool Recruitable { get; }

        public int MinTier { get; }

        public int MaxTier { get; }

        /// <summary>Band sizes by tier, from tier 0.</summary>
        public IReadOnlyList<int> Sizes { get; }

        /// <summary>Occupations covered, in lower case.</summary>
        public IReadOnlyList<string> Occupations { get; }

        /// <summary>The troop cultures covered, without "culture:". Empty for every culture.</summary>
        public IReadOnlyList<string> Cultures { get; }

        /// <summary>Troop ids, without "troop:", the rule leaves out. * matches any run of characters and ? any one, so "mp_*" leaves out every troop whose id starts "mp_".</summary>
        public IReadOnlyList<string> Exclude { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }

        /// <summary>The band size for a troop of this tier.</summary>
        public int SizeFor(int tier) => Sizes[Math.Max(0, Math.Min(tier, Sizes.Count - 1))];

        /// <summary>True if the rule makes a band for this troop, when no band names it.</summary>
        public bool Covers(ListedTroop troop) =>
            troop.Tier >= MinTier && troop.Tier <= MaxTier
            && Occupations.Contains(troop.Occupation)
            && (Cultures.Count == 0 || (troop.CultureId != null && Cultures.Contains(troop.CultureId)))
            && !Exclude.Any(pattern => Matches(pattern, troop.Id));

        /// <summary>True if a troop id matches an exclude entry: the same id, or a pattern with * and ?.</summary>
        public static bool Matches(string pattern, string troopId)
        {
            if (pattern.IndexOf('*') < 0 && pattern.IndexOf('?') < 0)
            {
                return string.Equals(pattern, troopId, StringComparison.Ordinal);
            }

            // Greedy match with backtracking to the last *.
            int p = 0, t = 0, star = -1, mark = 0;
            while (t < troopId.Length)
            {
                if (p < pattern.Length && (pattern[p] == '?' || pattern[p] == troopId[t]))
                {
                    p++;
                    t++;
                }
                else if (p < pattern.Length && pattern[p] == '*')
                {
                    star = p++;
                    mark = t;
                }
                else if (star >= 0)
                {
                    p = star + 1;
                    t = ++mark;
                }
                else
                {
                    return false;
                }
            }

            while (p < pattern.Length && pattern[p] == '*')
            {
                p++;
            }

            return p == pattern.Length;
        }

        /// <summary>The id of the band the rule makes for a troop: the rule's namespace, "auto_" and the troop id in lower case.</summary>
        public string BandIdFor(string troopId)
        {
            var name = new StringBuilder(IdPrefix);
            foreach (var c in troopId.ToLowerInvariant())
            {
                name.Append((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c : '_');
            }

            return ContentIds.NamespaceOf(Id) + ":" + name;
        }
    }

    /// <summary>Applies the loaded &lt;AutoBands&gt; rules to the game's troop list.</summary>
    public static class AutoBands
    {
        /// <summary>
        /// Adds a band for every troop a rule covers that no band names yet, rules in id order. Runs once the game's
        /// troops are loaded, after bands with missing troops were dropped. Returns how many bands it added.
        /// </summary>
        public static int Apply(ContentSet set, ITroopListing troops)
        {
            if (set == null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            if (troops == null)
            {
                throw new ArgumentNullException(nameof(troops));
            }

            if (set.AutoBandRules.Count == 0)
            {
                return 0;
            }

            List<ListedTroop> listed;
            try
            {
                listed = troops.AllTroops().Where(t => t != null && t.Id.Length > 0).ToList();
            }
            catch (Exception ex)
            {
                set.AddIssue(new ContentIssue("bands", 0, $"auto bands: could not list the game's troops: {ex.Message}", isWarning: true));
                return 0;
            }

            var covered = new HashSet<string>(set.Bands.Entries.Select(e => e.Value.TroopId), StringComparer.Ordinal);
            var added = 0;
            foreach (var entry in set.AutoBandRules.Entries)
            {
                var rule = entry.Value;
                foreach (var troop in listed.Where(t => !covered.Contains(t.Id) && rule.Covers(t)).OrderBy(t => t.Id, StringComparer.Ordinal))
                {
                    var id = rule.BandIdFor(troop.Id);
                    if (set.Bands.Contains(id))
                    {
                        // Two troop ids that differ only in case or punctuation: the first keeps the id.
                        set.AddIssue(new ContentIssue(entry.File, entry.Line, $"auto bands {rule.Id}: band \"{id}\" already exists, so troop \"{troop.Id}\" got none", isWarning: true));
                        continue;
                    }

                    var band = new BandTemplate(id, troop.Id, Math.Max(BandTemplate.MinSize, Math.Min(BandTemplate.MaxSize, rule.SizeFor(troop.Tier))),
                        rule.Recruitable, Array.Empty<string>(), null, rule.Setting, entry.File, entry.Line, optional: false, bandit: troop.Occupation == "bandit")
                    {
                        AutoRule = rule.Id,
                    };
                    if (set.Bands.AddGenerated(id, band, entry.PackId, entry.File, entry.Line))
                    {
                        covered.Add(troop.Id);
                        added++;
                    }
                }
            }

            return added;
        }

        /// <summary>Reads a space- or comma-separated list of ids, dropping a prefix such as "troop:".</summary>
        internal static List<string> ReadList(string? text, string prefix, bool lowerCase = false)
        {
            var list = new List<string>();
            foreach (var part in (text ?? string.Empty).Split(new[] { ' ', ',', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var value = part.StartsWith(prefix, StringComparison.Ordinal) ? part.Substring(prefix.Length) : part;
                if (lowerCase)
                {
                    value = value.ToLowerInvariant();
                }

                if (value.Length > 0 && !list.Contains(value))
                {
                    list.Add(value);
                }
            }

            return list;
        }

        internal static bool TryInt(string? text, out int value) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
