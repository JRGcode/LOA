using System;
using LOA.Services.Modifiers;

namespace LOA.Systems.Prestige
{
    /// <summary>
    /// The player's Prestige: a spendable fame earned from contracts (C07) and later artifacts and feasts, and
    /// spent on decisions and upgrades. A loss from an event or a dilemma can take it below 0, so the player can fall into
    /// Prestige debt; nothing can be spent until it is paid back. Renown stays the game's clan tier. Saved by PrestigeBehavior under the
    /// loa_prestige key (State/SaveIds.md).
    /// </summary>
    public sealed class PrestigeStore
    {
        private float _amount;

        /// <summary>Prestige held. Below 0 when losses have outrun it.</summary>
        public float Amount
        {
            get => _amount;
            set => _amount = float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
        }

        /// <summary>Prestige as menus show it, rounded down (-3 for a debt of 2.5).</summary>
        public int Whole => (int)Math.Floor(_amount);

        /// <summary>The Prestige paid each day by the prestige_daily bonus (famed artifacts and the like), never below 0.</summary>
        public static float Daily(ModifierService modifiers) => Math.Max(0f, modifiers.Calculate(StatKeys.PrestigeDaily).ApplyTo(0f));

        /// <summary>
        /// Gains Prestige, raised by the prestige_gain bonus when <paramref name="modifiers"/> is given. A loss
        /// (a negative amount) is never raised, and may take Prestige below 0. Returns the change made.
        /// </summary>
        public float Gain(float amount, ModifierService? modifiers)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount == 0f)
            {
                return 0f;
            }

            var change = amount > 0f && modifiers != null ? Raised(amount, modifiers) : amount;
            var before = _amount;
            Amount = _amount + change;
            return _amount - before;
        }

        /// <summary>Spends Prestige if there is enough. False, and nothing spent, if not.</summary>
        public bool TrySpend(float amount)
        {
            if (amount < 0f || amount > _amount)
            {
                return false;
            }

            Amount = _amount - amount;
            return true;
        }

        /// <summary>A gain after the prestige_gain bonus, rounded to whole Prestige.</summary>
        public static float Raised(float amount, ModifierService modifiers) =>
            (float)Math.Round(modifiers.Calculate(StatKeys.PrestigeGain).ApplyTo(amount));

        /// <summary>Puts the saved value back. A missing value (an old save) is 0.</summary>
        public void Load(float? amount)
        {
            Amount = amount ?? 0f;
        }
    }
}
