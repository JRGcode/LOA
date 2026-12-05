using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Systems.Camp
{
    /// <summary>Why a company name was refused.</summary>
    public enum CompanyNameFailure
    {
        None,
        Empty,
        TooLong,
        BadCharacters,
    }

    /// <summary>
    /// U01: checks a company name the player types on the camp screen. The name becomes the main party's custom
    /// name (PartyBase.SetCustomName, which the game saves itself: refs/1.5.7 PartyBase.cs, SaveableProperty 216).
    /// Braces and angle brackets are refused, since the game reads them as text variables and markup.
    /// </summary>
    public static class CompanyName
    {
        public const int MaxLength = 40;

        /// <summary>The name trimmed, with runs of spaces closed up.</summary>
        public static string Clean(string? name)
        {
            var parts = (name ?? string.Empty).Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", parts);
        }

        public static CompanyNameFailure Check(string? name)
        {
            var clean = Clean(name);
            if (clean.Length == 0)
            {
                return CompanyNameFailure.Empty;
            }

            if (clean.Length > MaxLength)
            {
                return CompanyNameFailure.TooLong;
            }

            foreach (var c in clean)
            {
                if (c == '{' || c == '}' || c == '<' || c == '>' || char.IsControl(c))
                {
                    return CompanyNameFailure.BadCharacters;
                }
            }

            return CompanyNameFailure.None;
        }

        /// <summary>
        /// A themed name's two words for a purpose, one picked at random from each of its NameWord parts, as texts
        /// with ids. Null when the purpose has no words for one part.
        /// </summary>
        public static Tuple<string, string>? PickThemed(CampPurposeTemplate? purpose, IRandom random)
        {
            if (purpose == null || purpose.FirstWords.Count == 0 || purpose.SecondWords.Count == 0)
            {
                return null;
            }

            var first = purpose.FirstWords[random.Next(purpose.FirstWords.Count)];
            var second = purpose.SecondWords[random.Next(purpose.SecondWords.Count)];
            return Tuple.Create(first, second);
        }

        /// <summary>
        /// A first name's two words for the player's culture: the words for that culture, or for "any" when it has
        /// none. Null when there are no words for it.
        /// </summary>
        public static Tuple<string, string>? PickForCulture(IEnumerable<CampCultureNamesTemplate>? names, string? cultureId, IRandom random)
        {
            var all = (names ?? Enumerable.Empty<CampCultureNamesTemplate>()).Where(n => n.FirstWords.Count > 0 && n.SecondWords.Count > 0).ToList();
            var pool = all.Where(n => string.Equals(n.Culture, cultureId, StringComparison.Ordinal)).ToList();
            if (pool.Count == 0)
            {
                pool = all.Where(n => n.Culture == "any").ToList();
            }

            if (pool.Count == 0)
            {
                return null;
            }

            var first = pool.SelectMany(n => n.FirstWords).ToList();
            var second = pool.SelectMany(n => n.SecondWords).ToList();
            return Tuple.Create(first[random.Next(first.Count)], second[random.Next(second.Count)]);
        }

        /// <summary>
        /// True when the player has named the company: it has a custom name that isn't the last one LOA gave it.
        /// A themed name only replaces a name LOA gave, or none.
        /// </summary>
        public static bool IsPlayerChosen(string? current, string? given)
        {
            var name = Clean(current);
            return name.Length > 0 && !string.Equals(name, Clean(given), StringComparison.Ordinal);
        }
    }
}
