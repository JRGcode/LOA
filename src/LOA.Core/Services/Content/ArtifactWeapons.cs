using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Modifiers;

namespace LOA.Services.Content
{
    public static class ArtifactWeapons
    {
        public static IReadOnlyList<string> Families { get; } = new[]
        {
            "sword", "dagger", "axe", "mace", "polearm", "bow", "crossbow", "sling",
            "javelin", "throwing_axe", "throwing_knife",
        };

        private static readonly string[] Effects = { "damage", "speed", "accuracy", "skill" };

        public static string Stat(string family, string effect) => $"artifact_{family}_{effect}";

        internal static IEnumerable<StatDefinition> Definitions() =>
            from family in Families
            from effect in Effects
            select new StatDefinition(Stat(family, effect), effect == "damage" ? 0.50f : effect == "skill" ? (float?)null : 0.30f);

        internal static bool Matches(string family, string stat) => Effects.Any(effect => stat == Stat(family, effect))
            || TroopWeaponStats.TryDescribe(stat, out var troopStat) && troopStat.Family == family;

        internal static bool Allows(string family, string stat) =>
            Matches(family, stat) || (!Families.Any(other => Matches(other, stat)) && LegacyEffect(stat) == null
                && stat != StatKeys.PersonalRangedDamage && stat != StatKeys.PersonalSneakDamage);

        internal static string? LegacyEffect(string stat) => stat switch
        {
            StatKeys.OneHandedDamage or StatKeys.TwoHandedDamage or StatKeys.PolearmDamage or StatKeys.BowDamage
                or StatKeys.CrossbowDamage or StatKeys.ThrowingDamage or StatKeys.SwordDamage => "damage",
            StatKeys.OneHandedSpeed or StatKeys.TwoHandedSpeed or StatKeys.PolearmSpeed or StatKeys.BowSpeed
                or StatKeys.CrossbowSpeed or StatKeys.ThrowingSpeed => "speed",
            StatKeys.BowAccuracy or StatKeys.CrossbowAccuracy or StatKeys.ThrowingAccuracy => "accuracy",
            _ => null,
        };
    }
}
