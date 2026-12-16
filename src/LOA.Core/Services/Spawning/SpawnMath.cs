using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Services.Spawning
{
    /// <summary>The spawner's sums: party size, troop rolls and where to go. No game code, so tests reach it.</summary>
    public static class SpawnMath
    {
        /// <summary>Each owner tier above 1 adds this share of the base size.</summary>
        public const float TierStep = 0.25f;

        /// <summary>The player's Prestige for each troop tier their renown adds to contract enemies.</summary>
        public const int PrestigePerTier = 500;

        /// <summary>The player levels for each troop tier their level adds to contract enemies.</summary>
        public const int LevelsPerTier = 10;

        /// <summary>The most troop tiers above its own tier a contract's enemies are trained.</summary>
        public const int MaxTierBonus = 1;

        /// <summary>The company a contract of each tier, 1 to 5, is written for. Its enemies are sized mostly from this.</summary>
        private static readonly int[] ContractCompany = { 20, 40, 65, 95, 130 };

        /// <summary>The share of a contract's enemy size that follows the player's own party instead of the tier.</summary>
        public const float ContractPartyShare = 0.25f;

        /// <summary>
        /// How many troop tiers above the contract's own the player's renown trains its enemies: one for
        /// <see cref="PrestigePerTier"/> Prestige or <see cref="LevelsPerTier"/> levels gained after level 1, never more
        /// than <see cref="MaxTierBonus"/>, so the contract's difficulty decides what the player meets.
        /// </summary>
        public static int TierBonus(int prestige, int playerLevel) =>
            Math.Max(0, Math.Min(MaxTierBonus, Math.Max(0, prestige) / PrestigePerTier + Math.Max(0, playerLevel - 1) / LevelsPerTier));

        /// <summary>
        /// Men in the party: the player's party size x strength, raised by the tier, kept between min and max. A
        /// contract's opponents follow its tier instead: most of the size is the company that tier is written for,
        /// and only <see cref="ContractPartyShare"/> of it follows the player's party.
        /// Design: "strength scales with the player's party strength x contract tier, between a min and a max".
        /// LOA counts men for now, not the game's strength rating.
        /// </summary>
        public static int Size(float strength, int min, int max, int playerPartySize, int tier, bool contractOpponent = false, float contractStrength = 1f)
        {
            var extraTiers = Math.Max(0, tier - 1);
            var scale = 1f + TierStep * extraTiers;
            if (contractOpponent)
            {
                // The difficulty setting raises the limits too, or a large company would sit on the old maximum.
                strength *= contractStrength;
                max = (int)Math.Round(max * contractStrength, MidpointRounding.AwayFromZero);
                min = Math.Min(max, (int)Math.Round(min * contractStrength, MidpointRounding.AwayFromZero) + 3 * extraTiers);
            }

            var raw = Math.Max(0, playerPartySize) * strength * scale;
            if (contractOpponent)
            {
                var company = ContractCompany[Math.Min(ContractCompany.Length - 1, extraTiers)];
                raw = (company + ((Math.Max(0, playerPartySize) - company) * ContractPartyShare)) * strength;
            }

            var size = (int)Math.Round(raw, MidpointRounding.AwayFromZero);
            return Math.Max(min, Math.Min(max, size));
        }

        /// <summary>Rolls each man from the pool by weight. Returns troop ids and counts, most first, then by id.</summary>
        public static IReadOnlyList<KeyValuePair<string, int>> RollTroops(IReadOnlyList<SpawnTroop> pool, int size, IRandom random)
        {
            if (pool == null)
            {
                throw new ArgumentNullException(nameof(pool));
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var weighted = pool.Where(t => t.Weight > 0).ToList();
            var total = weighted.Sum(t => t.Weight);
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            if (total <= 0 || size <= 0)
            {
                return new List<KeyValuePair<string, int>>();
            }

            for (var i = 0; i < size; i++)
            {
                var roll = random.Next(total);
                foreach (var troop in weighted)
                {
                    roll -= troop.Weight;
                    if (roll < 0)
                    {
                        counts.TryGetValue(troop.TroopId, out var count);
                        counts[troop.TroopId] = count + 1;
                        break;
                    }
                }
            }

            return counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).ToList();
        }

        /// <summary>A point the given distance from the centre, in a random direction.</summary>
        public static MapPoint PointAround(MapPoint centre, float distance, IRandom random)
        {
            if (distance <= 0)
            {
                return centre;
            }

            var angle = random.NextFloat() * 2 * Math.PI;
            return new MapPoint(centre.X + (float)(Math.Cos(angle) * distance), centre.Y + (float)(Math.Sin(angle) * distance));
        }

        /// <summary>The point the given distance from where the party stands, straight away from the threat.</summary>
        public static MapPoint FleePoint(MapPoint from, MapPoint threat, float distance)
        {
            var dx = from.X - threat.X;
            var dy = from.Y - threat.Y;
            var length = (float)Math.Sqrt((dx * dx) + (dy * dy));
            if (length < 0.01f)
            {
                dx = 1f;
                dy = 0f;
                length = 1f;
            }

            return new MapPoint(from.X + (dx / length * distance), from.Y + (dy / length * distance));
        }
    }
}
