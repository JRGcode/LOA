using System;
using LOA.Services.Modifiers;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// A band price with each of its parts, so the menu tooltip can show where the number came from.
    /// Total = per man × men × company factor × the band markup × the tier markup, then LOA's modifiers, never below
    /// half of the price before modifiers.
    /// </summary>
    public sealed class PriceQuote
    {
        /// <summary>The most LOA's modifiers can take off: half the price before modifiers.</summary>
        public const float MinPriceFraction = 0.5f;

        /// <summary>Bands cost a quarter more than the game's recruit price for their men (the notes batch after C25).</summary>
        public const double BandMarkup = 1.25d;

        public const double RecruitmentMarkup = BandMarkup * 1.5d;

        /// <summary>Troops of this tier and up cost <see cref="HighTierMarkup"/> times as much in gold.</summary>
        public const int HighTierFrom = 3;

        /// <summary>The gold markup on troops of tier <see cref="HighTierFrom"/> and up: 10% more.</summary>
        public const double HighTierMarkup = 1.1d;

        /// <summary>The tier markup for a troop tier: <see cref="HighTierMarkup"/> from tier <see cref="HighTierFrom"/>, else 1.</summary>
        public static double TierMarkupFor(int tier) => tier >= HighTierFrom ? HighTierMarkup : 1d;

        private PriceQuote(int perMan, int men, int baseCost, float companyFactor, StatBreakdown modifiers, double markup, int total, bool floorApplied,
            double tierMarkup)
        {
            TierMarkup = tierMarkup;
            PerMan = perMan;
            Men = men;
            BaseCost = baseCost;
            CompanyFactor = companyFactor;
            Modifiers = modifiers;
            Markup = markup;
            Total = total;
            FloorApplied = floorApplied;
        }

        /// <summary>The game's recruit price for one man.</summary>
        public int PerMan { get; }

        public int Men { get; }

        /// <summary>PerMan × Men.</summary>
        public int BaseCost { get; }

        /// <summary>The company factor: 1 for one small band, more the bigger the company (BandService.CompanyFactorFor).</summary>
        public float CompanyFactor { get; }

        /// <summary>LOA's modifiers on the price stat. Each has a source name for the tooltip.</summary>
        public StatBreakdown Modifiers { get; }

        public double Markup { get; }

        /// <summary>The higher-tier markup (<see cref="TierMarkupFor"/>), 1 when there is none.</summary>
        public double TierMarkup { get; }

        public int Total { get; }

        /// <summary>True if the discounts went past half price and were cut back.</summary>
        public bool FloorApplied { get; }

        public static PriceQuote Create(int perMan, int men, float companyFactor, StatBreakdown modifiers, double markup = BandMarkup,
            double tierMarkup = 1d)
        {
            if (modifiers == null)
            {
                throw new ArgumentNullException(nameof(modifiers));
            }

            perMan = Math.Max(0, perMan);
            men = Math.Max(0, men);
            var baseCost = (int)Math.Min(int.MaxValue, (long)perMan * men);
            if (float.IsNaN(companyFactor) || float.IsInfinity(companyFactor) || companyFactor <= 0f)
            {
                companyFactor = 1f;
            }

            markup = Math.Max(0d, markup);
            tierMarkup = double.IsNaN(tierMarkup) || double.IsInfinity(tierMarkup) || tierMarkup <= 0d ? 1d : tierMarkup;
            var beforeModifiers = baseCost * (double)companyFactor * markup * tierMarkup;
            var modified = modifiers.ApplyTo((float)beforeModifiers);
            var floor = beforeModifiers * MinPriceFraction;
            var floorApplied = modified < floor;
            var total = floorApplied ? floor : modified;
            var rounded = (int)Math.Min(int.MaxValue, Math.Max(0d, Math.Round(total, MidpointRounding.AwayFromZero)));
            return new PriceQuote(perMan, men, baseCost, companyFactor, modifiers, markup, rounded, floorApplied && baseCost > 0, tierMarkup);
        }
    }
}
