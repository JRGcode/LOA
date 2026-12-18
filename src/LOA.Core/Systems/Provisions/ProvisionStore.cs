using System;
using System.Collections.Generic;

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

        /// <summary>
        /// Provisions bought from each town (by settlement id) that the town has not yet restocked. A town with no
        /// entry is fully stocked. Saved under loa_provisions_town_sold (State/SaveIds.md).
        /// </summary>
        public Dictionary<string, float> TownSold { get; } = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>Puts saved values back. A missing amount (an old save) is 0 and not yet converted.</summary>
        public void Load(float? amount, bool converted, IDictionary<string, float>? townSold = null)
        {
            Amount = amount ?? 0f;
            Converted = converted;
            TownSold.Clear();
            if (townSold == null)
            {
                return;
            }

            foreach (var entry in townSold)
            {
                if (!string.IsNullOrEmpty(entry.Key) && entry.Value > 0f && !float.IsNaN(entry.Value) && !float.IsInfinity(entry.Value))
                {
                    TownSold[entry.Key] = entry.Value;
                }
            }
        }
    }
}
