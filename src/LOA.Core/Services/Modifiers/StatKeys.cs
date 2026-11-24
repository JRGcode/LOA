using System.Collections.Generic;

namespace LOA.Services.Modifiers
{
    /// <summary>The stat keys modifiers can target. New keys are added as their consumers are built.</summary>
    public static class StatKeys
    {
        /// <summary>The player party's map speed, read by LoaPartySpeedModel.</summary>
        public const string PartySpeed = "party_speed";

        /// <summary>Extra bands the party can hold, on top of the base 3. Flat; read by BandService.</summary>
        public const string RosterCapacity = "roster_capacity";

        /// <summary>The price of bands in town markets. Percent (-0.10 = 10% cheaper); read by MarketRules.</summary>
        public const string MarketBandPrice = "market_band_price";

        /// <summary>The price of refilling a band's missing men. Percent; read by BandService.</summary>
        public const string BandRefillCost = "band_refill_cost";

        /// <summary>Extra offers in every town market. Flat; read by MarketRules.</summary>
        public const string MarketOffers = "market_offers";
    }

    /// <summary>A stat's rules. For now only the cap on LOA's summed percent bonus.</summary>
    public sealed class StatDefinition
    {
        public StatDefinition(string key, float? percentCap)
        {
            Key = key;
            PercentCap = percentCap;
        }

        public string Key { get; }

        /// <summary>Most LOA's percent modifiers on this stat can add together (0.40 = +40%), or null for no cap.</summary>
        public float? PercentCap { get; }
    }

    /// <summary>
    /// The known stats and their caps. Lives in C# until the content-pack loader exists, then moves to XML.
    /// Caps are from the design doc, "Troops and rewards", The bonus stack.
    /// </summary>
    public static class StatCatalog
    {
        public static IReadOnlyList<StatDefinition> Defaults { get; } = new[]
        {
            new StatDefinition(StatKeys.PartySpeed, 0.40f),
            new StatDefinition(StatKeys.RosterCapacity, null),
            new StatDefinition(StatKeys.MarketBandPrice, null),
            new StatDefinition(StatKeys.BandRefillCost, null),
            new StatDefinition(StatKeys.MarketOffers, null),
        };
    }
}
