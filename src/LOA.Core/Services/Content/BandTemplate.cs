using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Services.Content
{
    /// <summary>
    /// A kind of band a pack defines: one troop type and the band's full size. Bands in the party are made
    /// from these (Systems/Bands). Design: "Troops and rewards", Unit acquisition.
    /// </summary>
    public sealed class BandTemplate
    {
        /// <summary>The value of cultures="any": the band is sold in towns of every culture.</summary>
        public const string AnyCulture = "any";

        public const int DefaultWeight = 10;

        public const int MinSize = 1;

        public const int MaxSize = 50;

        public BandTemplate(string id, string troopId, int size, bool market, int weight, IReadOnlyList<string> cultures, string? name, string? setting, string file, int line)
        {
            Id = id;
            TroopId = troopId;
            Size = size;
            Market = market;
            Weight = weight;
            Cultures = cultures ?? Array.Empty<string>();
            Name = name;
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>The game's troop id, without the "troop:" prefix, e.g. "imperial_legionary".</summary>
        public string TroopId { get; }

        /// <summary>How many men the band has when full.</summary>
        public int Size { get; }

        /// <summary>True if town markets may sell it. False for reward-only bands.</summary>
        public bool Market { get; }

        /// <summary>How likely a market is to offer it, against other eligible bands. 0 is never.</summary>
        public int Weight { get; }

        /// <summary>
        /// Culture ids (without "culture:") whose towns sell it, or "any". Empty means the troop's own culture.
        /// </summary>
        public IReadOnlyList<string> Cultures { get; }

        /// <summary>The band's display name as a text object string ("{=id}Text"), or null to name it after the troop.</summary>
        public string? Name { get; }

        /// <summary>The setting tag, e.g. "calradia", or null. Filtering by setting comes with compat profiles.</summary>
        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }

        /// <summary>True if towns of this culture may sell the band, given the troop's own culture.</summary>
        public bool SoldIn(string? townCultureId, string? troopCultureId)
        {
            if (string.IsNullOrEmpty(townCultureId))
            {
                return false;
            }

            if (Cultures.Count == 0)
            {
                return string.Equals(townCultureId, troopCultureId, StringComparison.Ordinal);
            }

            return Cultures.Any(c => c == AnyCulture || string.Equals(c, townCultureId, StringComparison.Ordinal));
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
