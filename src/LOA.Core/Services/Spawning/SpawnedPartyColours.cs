namespace LOA.Services.Spawning
{
    /// <summary>
    /// The map nameplate colours for parties LOA spawned, so contract parties stand apart from the game's own.
    /// Plain ARGB values, so the choice runs in tests; the nameplate patch turns them into the game's colour strings.
    /// </summary>
    public static class SpawnedPartyColours
    {
        /// <summary>Gold, for spawned parties that are not hostile to the player: caravans to escort, patrols.</summary>
        public const uint Friendly = 0xFFE8B030u;

        /// <summary>Violet, for spawned parties at war with the player: raiders, wanted outlaws, hired riders.</summary>
        public const uint Hostile = 0xFFB04CE0u;

        /// <summary>The colour for a spawned party, or null to leave the game's colour alone.</summary>
        /// <param name="enabled">The Contract party colours switch.</param>
        /// <param name="spawned">Whether the spawner owns the party.</param>
        /// <param name="hostile">Whether the game coloured the party as hostile to the player.</param>
        public static uint? Pick(bool enabled, bool spawned, bool hostile)
        {
            if (!enabled || !spawned)
            {
                return null;
            }

            return hostile ? Hostile : Friendly;
        }
    }
}
