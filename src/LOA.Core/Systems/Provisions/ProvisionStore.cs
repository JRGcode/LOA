using System;

namespace LOA.Systems.Provisions
{
    /// <summary>
    /// The player's provisions stockpile, and whether the party's food has been turned into provisions yet.
    /// Saved by ProvisionsBehavior under the loa_provisions and loa_provisions_converted keys (State/SaveIds.md).
    /// </summary>
    public sealed class ProvisionStore
    {
        private float _amount;

        /// <summary>Provisions held, never below 0. Fractions build up from hourly marching.</summary>
        public float Amount
        {
            get => _amount;
            set => _amount = float.IsNaN(value) || float.IsInfinity(value) ? 0f : Math.Max(0f, value);
        }

        /// <summary>True once the party's food items were converted. Cleared when provisions end and the stockpile goes back to grain, so a company that takes to the road again pools its food again.</summary>
        public bool Converted { get; set; }

        /// <summary>Provisions as the menus and map bar show them: whole provisions, rounded down.</summary>
        public int Whole => (int)Math.Floor(_amount);

        public bool IsEmpty => _amount <= 0f;

        /// <summary>Puts saved values back. A missing amount (an old save) is 0 and not yet converted.</summary>
        public void Load(float? amount, bool converted)
        {
            Amount = amount ?? 0f;
            Converted = converted;
        }
    }
}
