using System;
using System.Collections.Generic;
using LOA.Services.Content;

namespace LOA.Systems.Decisions
{
    /// <summary>Which heading a decision is listed under on the Decisions tab.</summary>
    public enum DecisionSectionKind
    {
        /// <summary>A decision's own section, such as Activities.</summary>
        Named,

        /// <summary>A culture's decisions, such as Khuzait.</summary>
        Culture,

        Major,

        Minor,
    }

    /// <summary>One heading on the Decisions tab and the decisions under it, in the order they were listed.</summary>
    public sealed class DecisionSection<T>
    {
        internal DecisionSection(DecisionSectionKind kind, string? title)
        {
            Kind = kind;
            Title = title;
        }

        public DecisionSectionKind Kind { get; }

        /// <summary>The "{=..}" title of a named or culture section; null for Major and Minor, whose titles are the tab's own.</summary>
        public string? Title { get; }

        /// <summary>Stays the same across refreshes, so the tab can remember which sections the player closed.</summary>
        public string Key => Kind + ":" + (Title ?? string.Empty);

        public List<T> Items { get; } = new List<T>();
    }

    /// <summary>
    /// Sorts decisions into the Decisions tab's headings: the named sections first (such as Activities), then the
    /// culture sections, then Major and Minor decisions. Named and culture sections keep the order their first
    /// decision was listed in. Sections with nothing in them are left out.
    /// </summary>
    public static class DecisionSections
    {
        public static List<DecisionSection<T>> Group<T>(IEnumerable<T> items, Func<T, DecisionTemplate> template)
        {
            var named = new List<DecisionSection<T>>();
            var cultures = new List<DecisionSection<T>>();
            var byTitle = new Dictionary<string, DecisionSection<T>>(StringComparer.Ordinal);
            var major = new DecisionSection<T>(DecisionSectionKind.Major, null);
            var minor = new DecisionSection<T>(DecisionSectionKind.Minor, null);
            foreach (var item in items)
            {
                var decision = template(item);
                if (decision.Section is string section)
                {
                    Add(named, byTitle, DecisionSectionKind.Named, section).Items.Add(item);
                }
                else if (decision.CultureSection is string culture)
                {
                    Add(cultures, byTitle, DecisionSectionKind.Culture, culture).Items.Add(item);
                }
                else
                {
                    (decision.Major ? major : minor).Items.Add(item);
                }
            }

            var all = new List<DecisionSection<T>>(named);
            all.AddRange(cultures);
            if (major.Items.Count > 0)
            {
                all.Add(major);
            }

            if (minor.Items.Count > 0)
            {
                all.Add(minor);
            }

            return all;
        }

        private static DecisionSection<T> Add<T>(List<DecisionSection<T>> list, Dictionary<string, DecisionSection<T>> byTitle, DecisionSectionKind kind, string title)
        {
            var key = kind + ":" + title;
            if (!byTitle.TryGetValue(key, out var section))
            {
                section = new DecisionSection<T>(kind, title);
                byTitle.Add(key, section);
                list.Add(section);
            }

            return section;
        }
    }
}
