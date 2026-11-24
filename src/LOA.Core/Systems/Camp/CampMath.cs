using System;

namespace LOA.Systems.Camp
{
    /// <summary>The sums the camp's game models do, kept here so tests can reach them.</summary>
    public static class CampMath
    {
        /// <summary>
        /// Scales the chance of dying (1 - survival) by 1 + percent, so battle_deaths -0.10 means a tenth
        /// fewer deaths. The result stays from 0 to 1.
        /// </summary>
        public static float SurvivalWithDeaths(float survival, float percent)
        {
            if (percent == 0f || survival >= 1f)
            {
                return survival;
            }

            var death = Math.Max(0f, 1f - survival) * Math.Max(0f, 1f + percent);
            return Math.Max(0f, Math.Min(1f, 1f - death));
        }

        /// <summary>A value scaled by 1 + percent, never below 0 (battle_gold, battle_loot).</summary>
        public static float Scaled(float value, float percent) => Math.Max(0f, value * (1f + percent));
    }
}
