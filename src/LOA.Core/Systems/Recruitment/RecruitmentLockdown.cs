using LOA.Services;

namespace LOA.Systems.Recruitment
{
    /// <summary>
    /// The lockdown rules, in plain C# so tests can reach them. The game models ask these and do nothing else.
    /// Design: "Troops and rewards", Vanilla systems removed or changed.
    /// </summary>
    public static class RecruitmentLockdown
    {
        /// <summary>True when a clan may not take volunteers from notables.</summary>
        public static bool ClosesVolunteers(ILoaSettings settings, bool isAdventurer)
            => isAdventurer && settings.RecruitmentLockdown;

        /// <summary>True when a clan's prisoners may never become recruitable.</summary>
        public static bool ClosesPrisoners(ILoaSettings settings, bool isAdventurer)
            => isAdventurer && settings.RecruitmentLockdown && settings.LockdownIncludesPrisoners;

        /// <summary>
        /// True when an adventurer may not hire tavern mercenaries: camp recruitment replaces them. Needs both the
        /// lockdown and the Bands switch on, so turning off either brings vanilla mercenaries back.
        /// </summary>
        public static bool ClosesTavernMercenaries(ILoaSettings settings, bool isAdventurer)
            => isAdventurer && settings.RecruitmentLockdown && settings.BandsEnabled;

        /// <summary>
        /// True when an NPC adventurer company may not recruit at all: no volunteers, no prisoners, no settlement
        /// recruiting. It grows only through its bands, so this follows the NPC adventurer and Bands switches, not the
        /// player's lockdown. With Bands off, companies recruit as vanilla parties do, so they don't wither away.
        /// </summary>
        public static bool ClosesNpcCompany(ILoaSettings settings, bool isNpcCompany)
            => isNpcCompany && settings.NpcAdventurersEnabled && settings.BandsEnabled;

        /// <summary>One line for the console and the log.</summary>
        public static string Describe(ILoaSettings settings)
        {
            if (!settings.RecruitmentLockdown)
            {
                return "off";
            }

            return settings.LockdownIncludesPrisoners ? "on (volunteers and prisoners)" : "volunteers only";
        }
    }
}
