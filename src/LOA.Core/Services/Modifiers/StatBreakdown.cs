using System.Collections.Generic;

namespace LOA.Services.Modifiers
{
    /// <summary>
    /// What LOA adds to one stat right now: each active modifier, in the order added, plus how much the
    /// cap took off. Game models turn this into ExplainedNumber lines.
    /// </summary>
    public sealed class StatBreakdown
    {
        public StatBreakdown(string stat, IReadOnlyList<Modifier> modifiers, float flatTotal, float percentTotal, float capReduction)
        {
            Stat = stat;
            Modifiers = modifiers;
            FlatTotal = flatTotal;
            PercentTotal = percentTotal;
            CapReduction = capReduction;
        }

        public string Stat { get; }

        public IReadOnlyList<Modifier> Modifiers { get; }

        public float FlatTotal { get; }

        /// <summary>Summed percent fractions after the cap.</summary>
        public float PercentTotal { get; }

        /// <summary>How much the cap removed from the percent sum (0 when under the cap). Always 0 or more.</summary>
        public float CapReduction { get; }

        public bool IsEmpty => Modifiers.Count == 0;

        /// <summary>Applies the breakdown to a number the way ExplainedNumber does: flats first, then percents once.</summary>
        public float ApplyTo(float baseValue) => (baseValue + FlatTotal) * (1f + PercentTotal);
    }
}
