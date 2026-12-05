using System;
using System.Collections.Generic;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// The plain logic behind <see cref="IncidentTroopEffectsPatch"/>, kept apart from the game so tests can reach it.
    /// </summary>
    internal static class IncidentTroopGuard
    {
        /// <summary>
        /// Runs a native incident effect's own consequence, unless <paramref name="held"/> says the bands hold the
        /// party's troops, in which case the consequence never runs and the one held line is reported instead.
        /// </summary>
        public static List<T> Run<T>(Func<bool> held, Func<List<T>>? original, Func<T> heldLine)
        {
            if (held())
            {
                return new List<T> { heldLine() };
            }

            return original?.Invoke() ?? new List<T>();
        }
    }
}
