using LOA.Services.Modifiers;

namespace LOA.Systems.Traits
{
    /// <summary>
    /// The terrain traits' combat bonuses: terrain_damage_* and terrain_damage_taken_* for the ground under the player's
    /// party. They cover everyone in that party, heroes included, in field battles fought or simulated.
    /// </summary>
    public static class TerrainCombat
    {
        /// <summary>The trait ground a map terrain counts as (lower-case TerrainType names), or null.</summary>
        public static string? Group(string? terrain) => terrain switch
        {
                "plain" or "ruralarea" => "plains",
                "forest" => "forest",
                "mountain" or "canyon" or "cliff" => "hills",
                "snow" => "snow",
                "desert" or "dune" => "desert",
                "steppe" => "steppe",
                "swamp" => "swamp",
                "river" or "fording" or "bridge" => "river",
                _ => null,
        };

        public static float DealtFactor(ModifierService modifiers, string? terrain) => Factor(modifiers, "terrain_damage_", terrain);

        public static float TakenFactor(ModifierService modifiers, string? terrain) => Factor(modifiers, "terrain_damage_taken_", terrain);

        private static float Factor(ModifierService modifiers, string prefix, string? terrain) =>
            Group(terrain) is { } group ? 1f + modifiers.Calculate(prefix + group).PercentTotal : 1f;
    }
}
