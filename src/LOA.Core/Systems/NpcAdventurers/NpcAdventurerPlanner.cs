using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Systems.NpcAdventurers
{
    /// <summary>What a company decided to do on its planning day.</summary>
    public enum NpcDecisionKind
    {
        /// <summary>Stay put until the next planning day.</summary>
        Rest,

        /// <summary>Ride to a town to take an offer posted there.</summary>
        TakeOffer,

        /// <summary>Ride to a town for no job in particular.</summary>
        Travel,
    }

    /// <summary>A planning day's choice. OfferId is set for TakeOffer, TownId for TakeOffer and Travel.</summary>
    public readonly struct NpcDecision
    {
        public NpcDecision(NpcDecisionKind kind, string? townId = null, string? offerId = null)
        {
            Kind = kind;
            TownId = townId;
            OfferId = offerId;
        }

        public NpcDecisionKind Kind { get; }

        public string? TownId { get; }

        public string? OfferId { get; }

        public static NpcDecision Rest => new NpcDecision(NpcDecisionKind.Rest);
    }

    /// <summary>An offer with the company's distance to its town.</summary>
    public readonly struct NpcOfferChoice
    {
        public NpcOfferChoice(NpcOffer offer, float distance)
        {
            Offer = offer;
            Distance = distance;
        }

        public NpcOffer Offer { get; }

        public float Distance { get; }
    }

    /// <summary>A band a company could buy, priced for it.</summary>
    public readonly struct NpcBandChoice
    {
        public NpcBandChoice(string bandId, string troopId, int size, int cost)
        {
            BandId = bandId;
            TroopId = troopId;
            Size = size;
            Cost = cost;
        }

        public string BandId { get; }

        public string TroopId { get; }

        public int Size { get; }

        public int Cost { get; }
    }

    /// <summary>
    /// The daily planner's rules (C25), pure logic over a seeded <see cref="IRandom"/> so tests can check the choices.
    /// A fortune hunter takes the best-paying offer it is strong enough for, weighing pay against the ride; a wanderer
    /// rides to a town near it. Bands are bought with spare gold, keeping a reserve.
    /// </summary>
    public static class NpcAdventurerPlanner
    {
        /// <summary>A company takes on an offer whose enemy has at most this many times its men.</summary>
        public const float StrengthMargin = 1.2f;

        /// <summary>Offers farther than this (map units) are ignored.</summary>
        public const float MaxOfferDistance = 250f;

        /// <summary>Distance at which an offer's appeal halves.</summary>
        public const float DistanceHalving = 40f;

        /// <summary>Gold a company keeps after buying a band.</summary>
        public const int GoldReserve = 500;

        /// <summary>A company stops buying bands at this many men.</summary>
        public const int MaxMen = 60;

        /// <summary>A band costs a company this many times its troops' recruit price.</summary>
        public const float BandPriceFactor = 1.5f;

        /// <summary>How many of the nearest towns a company may ride to with no job.</summary>
        public const int NearTowns = 6;

        /// <summary>The chance a wanderer rests instead of moving on.</summary>
        public const float WanderRestChance = 0.25f;

        /// <summary>The planning day's choice for a company with this goal behaviour.</summary>
        public static NpcDecision Choose(AdventurerBehaviour behaviour, int men, string? currentTownId, IReadOnlyList<NpcOfferChoice> offers,
            IReadOnlyList<string> nearTowns, IRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (behaviour == AdventurerBehaviour.Contracts)
            {
                var offer = ChooseOffer(men, offers, random);
                if (offer != null)
                {
                    return new NpcDecision(NpcDecisionKind.TakeOffer, offer.TownId, offer.Id);
                }
            }
            else if (random.NextFloat() < WanderRestChance)
            {
                return NpcDecision.Rest;
            }

            var towns = (nearTowns ?? Array.Empty<string>()).Where(t => t != currentTownId).Take(NearTowns).ToList();
            return towns.Count == 0 ? NpcDecision.Rest : new NpcDecision(NpcDecisionKind.Travel, towns[random.Next(towns.Count)]);
        }

        /// <summary>True if a company with this many men takes on an enemy this size.</summary>
        public static bool StrongEnough(int men, int enemyMen) => enemyMen <= men * StrengthMargin;

        /// <summary>How much a company wants an offer: its pay, halved for every <see cref="DistanceHalving"/> of ride.</summary>
        public static float Appeal(int gold, float distance) => gold / (1f + Math.Max(0f, distance) / DistanceHalving);

        /// <summary>
        /// One of the three most appealing offers the company is strong enough for and can reach, weighted 3, 2, 1, or
        /// null if there is none.
        /// </summary>
        public static NpcOffer? ChooseOffer(int men, IReadOnlyList<NpcOfferChoice> offers, IRandom random)
        {
            var best = (offers ?? Array.Empty<NpcOfferChoice>())
                .Where(o => o.Distance <= MaxOfferDistance && StrongEnough(men, o.Offer.EnemyMen))
                .OrderByDescending(o => Appeal(o.Offer.Gold, o.Distance))
                .ThenBy(o => o.Offer.Id, StringComparer.Ordinal)
                .Take(3)
                .ToList();
            if (best.Count == 0)
            {
                return null;
            }

            var weights = new[] { 3, 2, 1 };
            var total = weights.Take(best.Count).Sum();
            var roll = random.Next(total);
            for (var i = 0; i < best.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0)
                {
                    return best[i].Offer;
                }
            }

            return best[0].Offer;
        }

        /// <summary>
        /// The band a company buys with spare gold: a random one of those it can afford while keeping
        /// <see cref="GoldReserve"/>, or null when it can't afford one or already has <see cref="MaxMen"/>.
        /// </summary>
        public static NpcBandChoice? ChooseBand(int men, int gold, IReadOnlyList<NpcBandChoice> bands, IRandom random)
        {
            if (men >= MaxMen)
            {
                return null;
            }

            var affordable = (bands ?? Array.Empty<NpcBandChoice>()).Where(b => b.Cost > 0 && b.Cost + GoldReserve <= gold).ToList();
            return affordable.Count == 0 ? (NpcBandChoice?)null : affordable[random.Next(affordable.Count)];
        }

        /// <summary>What a band costs a company.</summary>
        public static int BandCost(int troopCost, int size) => (int)Math.Ceiling(Math.Max(0, troopCost) * Math.Max(0, size) * BandPriceFactor);

        /// <summary>The chance a company carries out a contract against an enemy this size: 0.9 with no enemy, else 0.1 to 0.95.</summary>
        public static float SuccessChance(int men, int enemyMen)
        {
            if (enemyMen <= 0)
            {
                return 0.9f;
            }

            var ratio = men / (float)enemyMen;
            return Math.Max(0.1f, Math.Min(0.95f, 0.25f + 0.45f * ratio));
        }

        /// <summary>Days a contract keeps a company busy: 2 plus its tier, plus up to 2 more.</summary>
        public static int WorkDays(int tier, IRandom random) => 2 + Math.Max(1, tier) + random.Next(3);

        /// <summary>Days until a company plans again: 2 to 4, so companies don't all plan on the same day.</summary>
        public static int PlanGap(IRandom random) => 2 + random.Next(3);

        /// <summary>What the player pays to hire a company: 200 plus 25 a man, a quarter more per point of rivalry, to the nearest 50.</summary>
        public static int HireCost(int men, int rivalry)
        {
            var cost = (200 + 25 * Math.Max(0, men)) * (1f + 0.25f * Math.Max(0, rivalry));
            return (int)Math.Round(cost / 50f) * 50;
        }

        /// <summary>Picks a goal for a generated company by weight, or null if no goal has weight.</summary>
        public static AdventurerGoalTemplate? ChooseGoal(IReadOnlyList<AdventurerGoalTemplate> goals, IRandom random)
        {
            var weighted = (goals ?? Array.Empty<AdventurerGoalTemplate>()).Where(g => g.Weight > 0).OrderBy(g => g.Id, StringComparer.Ordinal).ToList();
            var total = weighted.Sum(g => g.Weight);
            if (total <= 0)
            {
                return null;
            }

            var roll = random.Next(total);
            foreach (var goal in weighted)
            {
                roll -= goal.Weight;
                if (roll < 0)
                {
                    return goal;
                }
            }

            return weighted[weighted.Count - 1];
        }
    }
}
