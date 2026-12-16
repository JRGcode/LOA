using System;

namespace LOA.Services.Modifiers
{
    /// <summary>The arithmetic behind the hero's personal gear stats, apart from the game so tests reach it.</summary>
    public static class PersonalGear
    {
        /// <summary>
        /// The share of their weight the weapons keep, never under half: a stat's cap only limits rises, and lighter
        /// weapons are a fall.
        /// </summary>
        public static float WeightFactor(float statFactor) => Math.Max(0.5f, statFactor);

        /// <summary>
        /// What the hero's top speed is multiplied by when their weapons weigh <paramref name="weightFactor"/> times as
        /// much. The game's speed falls as 2w / (2w + armour + weapons), w being the body's weight
        /// (SandboxAgentStatCalculateModel.CalculateMaximumSpeedMultiplier, refs/1.5.7).
        /// </summary>
        public static float SpeedForWeaponWeight(float bodyWeight, float armour, float weapons, float weightFactor)
        {
            var before = bodyWeight * 2f + armour + weapons;
            var after = bodyWeight * 2f + armour + weapons * Math.Max(0f, weightFactor);
            return before > 0f && after > 0f ? before / after : 1f;
        }
    }
}
