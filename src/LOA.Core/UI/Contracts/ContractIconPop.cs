using System;

namespace LOA.UI.Contracts
{
    /// <summary>
    /// A contract map icon's pop-up: it starts 56 units below its resting place, springs a little above it and
    /// settles, over 0.36 seconds. Batch 5: when the town's work is gone the icon plays the same motion
    /// backwards from wherever it had got to, and is removed once <see cref="HasLeft"/>. Plain C# so tests reach it.
    /// </summary>
    internal sealed class ContractIconPop
    {
        public const float Seconds = 0.36f;
        public const float Distance = 56f;

        private float _age;

        /// <summary>How far through the pop-up the icon is, 0 to <see cref="Seconds"/>.</summary>
        public float Age
        {
            get => _age;
            set => _age = Math.Max(0f, Math.Min(Seconds, value));
        }

        /// <summary>True once the town's last offer has gone (taken, expired or withdrawn): the pop-up runs backwards.</summary>
        public bool IsLeaving { get; set; }

        /// <summary>True when a leaving icon is back at the start of its pop-up and can be removed.</summary>
        public bool HasLeft => IsLeaving && _age <= 0f;

        /// <summary>
        /// Moves the pop-up on by <paramref name="dt"/> seconds, or back while leaving, and returns how far below its
        /// resting place the icon sits now, in unscaled UI units.
        /// </summary>
        public float Advance(float dt)
        {
            var step = Math.Max(0f, dt);
            Age = IsLeaving ? _age - step : _age + step;
            return Offset(_age);
        }

        /// <summary>The curve: <see cref="Distance"/> below at age 0, a small overshoot above, at rest at <see cref="Seconds"/>.</summary>
        public static float Offset(float age)
        {
            var remaining = 1f - Math.Max(0f, Math.Min(Seconds, age)) / Seconds;
            return Distance * remaining * remaining * (2.6f * remaining - 1.6f);
        }
    }
}
