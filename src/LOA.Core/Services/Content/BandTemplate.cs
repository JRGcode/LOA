using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Services.Content
{
    /// <summary>
    /// A kind of band a pack defines: one troop type and the band's full size. Bands in the party are made
    /// from these (Systems/Bands). Design: "Troops and rewards", Unit acquisition.
    /// </summary>
    public sealed class BandTemplate : ISettingTagged
    {
        /// <summary>The value of cultures="any": heroes of every culture can recruit the band.</summary>
        public const string AnyCulture = "any";

        public const int MinSize = 1;

        public const int MaxSize = 50;

        public BandTemplate(string id, string troopId, int size, bool recruitable, IReadOnlyList<string> cultures, string? name, string? setting, string file, int line, bool optional = false, bool bandit = false,
            string? group = null)
        {
            Group = string.IsNullOrWhiteSpace(group) ? null : group!.Trim();
            Id = id;
            TroopId = troopId;
            Size = size;
            Recruitable = recruitable;
            Cultures = cultures ?? Array.Empty<string>();
            Name = name;
            Setting = setting;
            File = file;
            Line = line;
            Optional = optional;
            Bandit = bandit;
        }

        public string Id { get; }

        /// <summary>The game's troop id, without the "troop:" prefix, e.g. "imperial_legionary".</summary>
        public string TroopId { get; }

        /// <summary>How many men the band has when full.</summary>
        public int Size { get; }

        /// <summary>
        /// True if heroes of its cultures can recruit it from the camp. False for bands that only rewards give or
        /// unlocks open (unlock_band).
        /// </summary>
        public bool Recruitable { get; }

        /// <summary>
        /// Culture ids (without "culture:") whose heroes can recruit it, or "any". Empty means the troop's own culture.
        /// </summary>
        public IReadOnlyList<string> Cultures { get; }

        /// <summary>The band's display name as a text object string ("{=id}Text"), or null to name it after the troop.</summary>
        public string? Name { get; }

        /// <summary>The setting tag, e.g. "calradia", or null. Filtering by setting comes with compat profiles.</summary>
        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }

        /// <summary>
        /// True if the troop may not be in every game, such as a DLC's or another mod's troop. When the game has no
        /// such troop the band is skipped quietly instead of reported as an error.
        /// </summary>
        public bool Optional { get; }

        public bool Bandit { get; }

        /// <summary>
        /// The band's group, such as "caravan", "militia" or "noble", or null. A company purpose's &lt;OpensBands
        /// group="..."&gt; opens every band of the group, recruitable or not.
        /// </summary>
        public string? Group { get; }

        /// <summary>The &lt;AutoBands&gt; rule that made this band from the game's troop list, or null for a written &lt;Band&gt;.</summary>
        public string? AutoRule { get; internal init; }

        /// <summary>True if the band is meant for heroes of this culture, given the troop's own culture.</summary>
        public bool IsForCulture(string? heroCultureId, string? troopCultureId)
        {
            if (Cultures.Contains(AnyCulture))
            {
                return true;
            }

            if (string.IsNullOrEmpty(heroCultureId))
            {
                return false;
            }

            if (Cultures.Count == 0)
            {
                return string.Equals(heroCultureId, troopCultureId, StringComparison.Ordinal);
            }

            return Cultures.Any(c => string.Equals(c, heroCultureId, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// What the content loader needs to know about the game's troops, so it can report a band whose troop
    /// doesn't exist. Tests pass a fake; in game it is backed by CharacterObject.Find.
    /// </summary>
    public interface ITroopCatalog
    {
        /// <summary>True if a non-hero troop with this id exists.</summary>
        bool TroopExists(string troopId);
    }
}
