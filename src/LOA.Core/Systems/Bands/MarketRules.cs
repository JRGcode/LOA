using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;

namespace LOA.Systems.Bands
{
    /// <summary>One band for sale in one town for one week.</summary>
    public sealed class MarketOffer
    {
        public MarketOffer(string townId, int week, int slot, string templateId, bool sold = false)
        {
            TownId = townId ?? throw new ArgumentNullException(nameof(townId));
            Week = week;
            Slot = slot;
            TemplateId = templateId ?? throw new ArgumentNullException(nameof(templateId));
            Sold = sold;
        }

        public string TownId { get; }

        /// <summary>The campaign week the offer was rolled in (day / 7, rounded down).</summary>
        public int Week { get; }

        /// <summary>Its place in the town's list, from 0.</summary>
        public int Slot { get; }

        public string TemplateId { get; }

        public bool Sold { get; internal set; }

        public override string ToString() => $"{TownId} week {Week} slot {Slot}: {TemplateId}{(Sold ? " (sold)" : string.Empty)}";
    }

    /// <summary>
    /// The market's numbers, in plain C# so tests reach them. Design: "Troops and rewards", Unit acquisition.
    /// The thresholds are decisions recorded in docs/tasks/C02-mercenary-market.md.
    /// </summary>
    public static class MarketRules
    {
        public const int BaseOffers = 3;
        public const int MinOffers = 1;
        public const int MaxOffers = 8;

        /// <summary>Prosperity for a 4th and a 5th offer.</summary>
        public const float FourthOfferProsperity = 4000f;
        public const float FifthOfferProsperity = 7000f;

        /// <summary>Below this prosperity the best band on sale is tier 3, below the next tier 4, otherwise 5.</summary>
        public const float Tier4Prosperity = 3000f;
        public const float Tier5Prosperity = 6000f;

        public const int DaysPerWeek = 7;

        public static int WeekOf(double day) => (int)Math.Floor(Math.Max(0d, day) / DaysPerWeek);

        /// <summary>How many bands a town offers: 3, more in prosperous towns, then market_offers, from 1 to 8.</summary>
        public static int OfferCount(float prosperity, StatBreakdown bonus)
        {
            var count = BaseOffers;
            if (prosperity >= FourthOfferProsperity)
            {
                count++;
            }

            if (prosperity >= FifthOfferProsperity)
            {
                count++;
            }

            var value = bonus == null ? count : bonus.ApplyTo(count);
            var rounded = float.IsNaN(value) ? count : (int)Math.Round(value, MidpointRounding.AwayFromZero);
            return Math.Max(MinOffers, Math.Min(MaxOffers, rounded));
        }

        /// <summary>The highest troop tier a town's market sells. Tier 6 bands are never sold.</summary>
        public static int MaxTier(float prosperity)
        {
            if (prosperity < Tier4Prosperity)
            {
                return 3;
            }

            return prosperity < Tier5Prosperity ? 4 : 5;
        }

        /// <summary>
        /// The templates a town may offer: sold in markets, a weight above 0, a troop the game has, a tier the
        /// town's prosperity allows, and a culture match. Sorted by id so a seeded roll repeats.
        /// </summary>
        public static List<BandTemplate> Eligible(IEnumerable<BandTemplate> templates, TownInfo town, Func<string, TroopInfo?> troop)
        {
            var maxTier = MaxTier(town.Prosperity);
            var result = new List<BandTemplate>();
            foreach (var template in templates ?? Enumerable.Empty<BandTemplate>())
            {
                if (!template.Market || template.Weight <= 0)
                {
                    continue;
                }

                var info = troop(template.TroopId);
                if (info == null || info.Tier > maxTier || !template.SoldIn(town.CultureId, info.CultureId))
                {
                    continue;
                }

                result.Add(template);
            }

            result.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return result;
        }

        /// <summary>Picks up to <paramref name="count"/> templates by weight, each at most once.</summary>
        public static List<BandTemplate> Pick(IReadOnlyList<BandTemplate> eligible, int count, IRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var pool = (eligible ?? Array.Empty<BandTemplate>()).Where(t => t.Weight > 0).ToList();
            var picked = new List<BandTemplate>();
            while (picked.Count < count && pool.Count > 0)
            {
                var total = pool.Sum(t => (long)t.Weight);
                var roll = random.Next((int)Math.Min(int.MaxValue, total));
                var index = 0;
                for (var running = 0L; index < pool.Count; index++)
                {
                    running += pool[index].Weight;
                    if (roll < running)
                    {
                        break;
                    }
                }

                index = Math.Min(index, pool.Count - 1);
                picked.Add(pool[index]);
                pool.RemoveAt(index);
            }

            return picked;
        }

        /// <summary>A band's market price: recruit price × size × relation factor, then market_band_price.</summary>
        public static PriceQuote Price(BandTemplate template, int perMan, int ownerRelation, StatBreakdown modifiers)
            => PriceQuote.Create(perMan, template.Size, PriceQuote.RelationFactorFor(ownerRelation), modifiers);
    }
}
