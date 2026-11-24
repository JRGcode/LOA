using System;
using LOA.Services.Modifiers;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// A band price with each of its parts, so the menu tooltip can show where the number came from.
    /// Total = per man × men × relation factor, then LOA's modifiers, never below half the base.
    /// </summary>
    public sealed class PriceQuote
    {
        /// <summary>The most any mix of relation and modifiers can take off: half the base price.</summary>
        public const float MinPriceFraction = 0.5f;

        private PriceQuote(int perMan, int men, int baseCost, float relationFactor, StatBreakdown modifiers, int total, bool floorApplied)
        {
            PerMan = perMan;
            Men = men;
            BaseCost = baseCost;
            RelationFactor = relationFactor;
            Modifiers = modifiers;
            Total = total;
            FloorApplied = floorApplied;
        }

        /// <summary>The game's recruit price for one man.</summary>
        public int PerMan { get; }

        public int Men { get; }

        /// <summary>PerMan × Men.</summary>
        public int BaseCost { get; }

        /// <summary>1 for no change, below 1 for a discount from good relations.</summary>
        public float RelationFactor { get; }

        /// <summary>LOA's modifiers on the price stat. Each has a source name for the tooltip.</summary>
        public StatBreakdown Modifiers { get; }

        public int Total { get; }

        /// <summary>True if the discounts went past half price and were cut back.</summary>
        public bool FloorApplied { get; }

        public static PriceQuote Create(int perMan, int men, float relationFactor, StatBreakdown modifiers)
        {
            if (modifiers == null)
            {
                throw new ArgumentNullException(nameof(modifiers));
            }

            perMan = Math.Max(0, perMan);
            men = Math.Max(0, men);
            var baseCost = (int)Math.Min(int.MaxValue, (long)perMan * men);
            if (float.IsNaN(relationFactor) || float.IsInfinity(relationFactor))
            {
                relationFactor = 1f;
            }

            var modified = modifiers.ApplyTo(baseCost * relationFactor);
            var floor = baseCost * MinPriceFraction;
            var floorApplied = modified < floor;
            var total = floorApplied ? floor : modified;
            var rounded = (int)Math.Min(int.MaxValue, Math.Max(0d, Math.Round(total, MidpointRounding.AwayFromZero)));
            return new PriceQuote(perMan, men, baseCost, relationFactor, modifiers, rounded, floorApplied && baseCost > 0);
        }

        /// <summary>The relation part of a market price: +100 relation is 25% off, -100 is 25% more.</summary>
        public static float RelationFactorFor(int relation) => 1f - (Math.Max(-100, Math.Min(100, relation)) / 400f);
    }
}
