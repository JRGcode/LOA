using System;
using System.Collections.Generic;
using System.Linq;

namespace CharacterCreator.Creation
{
    /// <summary>One of vanilla's four starting ages, the unspent points it gives and the free skill levels.</summary>
    internal sealed class CreatorAge
    {
        public CreatorAge(int age, int focus, int attributes, int skillLevels)
        {
            Age = age;
            Focus = focus;
            Attributes = attributes;
            SkillLevels = skillLevels;
        }

        public int Age { get; }

        public int Focus { get; }

        public int Attributes { get; }

        /// <summary>
        /// Skill levels the player spends for free, in the panel's steps. They stand in for the levels vanilla's
        /// background menus give, which the creator skips.
        /// </summary>
        public int SkillLevels { get; }
    }

    /// <summary>
    /// The creator's fixed choices and small rules, kept free of game types so tests can reach them.
    /// The ages and points are vanilla's age menu (CharacterCreationCampaignBehavior.GetAgeSelection*OptionArgs in
    /// refs/1.5.7). The free skill levels start at what vanilla's five background menus give (+10 to about two
    /// skills each, so about 100) and grow by 20 an age, so an older hero knows more; the outfits are the occupations its equipment getter knows (_occupationToEquipmentMapping).
    /// </summary>
    internal static class CreatorRules
    {
        public const int MaxNameLength = 40;

        /// <summary>The most a skill can reach with bought levels: the game's own cheat cap (CampaignCheats.MaxSkillValue).</summary>
        public const int MaxSkill = 300;

        public static readonly IReadOnlyList<CreatorAge> Ages = new[]
        {
            new CreatorAge(20, 2, 1, 100),
            new CreatorAge(30, 4, 2, 120),
            new CreatorAge(40, 6, 3, 140),
            new CreatorAge(50, 8, 4, 160),
        };

        /// <summary>Vanilla's default outfit first, then the rural and the urban ones.</summary>
        public static readonly IReadOnlyList<string> Outfits = new[]
        {
            "guard", "retainer", "mercenary", "infantry", "skirmisher", "kern", "hunter", "farmer", "herder", "healer",
            "bard", "merchant_urban", "vagabond_urban", "artisan_urban", "physician_urban",
        };

        /// <summary>The index one step along, wrapping at both ends. 0 when there is nothing to cycle.</summary>
        public static int Cycle(int index, int count, int step)
        {
            if (count <= 0)
            {
                return 0;
            }

            var next = (index + step) % count;
            return next < 0 ? next + count : next;
        }

        /// <summary>A typed name, trimmed, with runs of spaces made one. Empty when nothing is left.</summary>
        public static string CleanName(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var words = text!.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var name = string.Join(" ", words);
            return name.Length > MaxNameLength ? name.Substring(0, MaxNameLength).TrimEnd() : name;
        }

        /// <summary>The index of the age closest to the one given, so an odd starting age still lands on a choice.</summary>
        public static int NearestAge(float age) =>
            Ages.Select((a, i) => (i, gap: Math.Abs(a.Age - age))).OrderBy(x => x.gap).First().i;
    }
}
