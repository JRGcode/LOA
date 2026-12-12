using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Services.Modifiers
{
    public static class TroopWeaponStats
    {
        private static readonly string[] Groups = { "infantry", "archers", "cavalry", "horse_archers", "veterans" };

        private static readonly IReadOnlyDictionary<string, (string Group, string? Family)> Stats = Groups
            .SelectMany(group => ArtifactWeapons.Families.Select(family => (Group: group, Family: (string?)family))
                .Concat(new[] { (Group: group, Family: (string?)null) }))
            .ToDictionary(stat => stat.Family is string family ? Damage(stat.Group, family) : Ammunition(stat.Group), StringComparer.Ordinal);

        public static string Damage(string group, string family) => $"troop_{group}_{family}_damage";

        public static string Ammunition(string group) => $"troop_{group}_ammunition";

        public static bool TryDescribe(string key, out (string Group, string? Family) stat) => Stats.TryGetValue(key, out stat);

        internal static IEnumerable<StatDefinition> Definitions() =>
            Stats.Select(stat => new StatDefinition(stat.Key, stat.Value.Family == null ? (float?)null : 0.50f));

        internal static IEnumerable<string> GroupsOf(bool mounted, bool ranged, int tier)
        {
            yield return Groups[StatKeys.TroopClassIndex(mounted, ranged)];
            if (tier >= StatKeys.VeteranTier)
            {
                yield return "veterans";
            }
        }
    }
}
