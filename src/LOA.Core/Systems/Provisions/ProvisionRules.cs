using System;

namespace LOA.Systems.Provisions
{
    /// <summary>
    /// The kinds of ground LOA prices marching over. The adapter maps the game's TerrainType onto these; the
    /// map has no road terrain, so farmland and bridges (RuralArea, Bridge) stand in for roads.
    /// </summary>
    public enum Ground
    {
        Open,
        Road,
        Rough,
        Hard,
    }

    /// <summary>
    /// The numbers behind provisions. Design: "Troops and rewards", Provisions. Kept in C# for this slice;
    /// they can move to XML when a content pack needs to change them. Decisions are in docs/tasks/C04-provisions.md.
    /// </summary>
    public static class ProvisionRules
    {
        /// <summary>
        /// U01: a provision's town price after LOA's provisions_price modifiers (the Sutler's cart), from the
        /// grain price the town asks. Never below MinTownPrice.
        /// </summary>
        public static int TownPrice(int grainPrice, LOA.Services.Modifiers.StatBreakdown? price)
        {
            var raw = Math.Max(MinTownPrice, grainPrice);
            if (price == null || price.IsEmpty)
            {
                return raw;
            }

            return Math.Max(MinTownPrice, (int)Math.Round(price.ApplyTo(raw)));
        }

        /// <summary>Provisions one man uses for each map unit marched on open ground, before modifiers.</summary>
        public const float UsePerManPerUnit = 0.002f;

        /// <summary>Roughly how far a party marches in a full day, used only for the "days left" estimate.</summary>
        public const float UnitsPerMarchingDay = 100f;

        /// <summary>Hourly moves longer than this are teleports (loading, escaping captivity) and cost nothing.</summary>
        public const float MaxHourlyDistance = 30f;

        /// <summary>The stockpile before men and camp upgrades: 50 plus 3 per man.</summary>
        public const float BaseCapacity = 50f;

        public const float CapacityPerMan = 3f;

        /// <summary>The share of regular men lost each day the camp has no provisions, at least one.</summary>
        public const float StarvationDeathShare = 0.04f;

        /// <summary>The cheapest a provision sells for in a town, in denars.</summary>
        public const int MinTownPrice = 2;

        /// <summary>Provisions one food item turns into when an adventurer's food is converted.</summary>
        public const int ProvisionsPerFoodItem = 1;

        /// <summary>Mounted men cost this much more to refill, as vanilla charges more for a horse.</summary>
        public const float MountedRefillFactor = 1.5f;

        /// <summary>The largest morale line while the camp is supplied: cancels vanilla's "no food variety" penalty.</summary>
        public const float SuppliedMorale = 2f;

        /// <summary>
        /// The morale line while supplied: exactly cancels vanilla's food-variety penalty (-2 at 0 or 1 kinds of
        /// food, -1 at 2, none at 3 or more, none with the Warrior's Diet perk), so provisions are neutral when stocked.
        /// Mirrors DefaultPartyMoraleModel.CalculateFoodVarietyMoraleBonus in refs/1.5.7.
        /// </summary>
        public static float SuppliedMoraleFor(int foodVariety, bool warriorsDiet)
        {
            if (warriorsDiet || foodVariety >= 3)
            {
                return 0f;
            }

            return foodVariety == 2 ? 1f : SuppliedMorale;
        }

        public const float StarvingMorale = -40f;

        /// <summary>The current stockpile in full days of marching. Negative means the company uses no provisions.</summary>
        public static float ShortageMoraleFor(int daysLeft) => daysLeft switch
        {
            0 => -10f,
            1 or 2 => -5f,
            _ => 0f,
        };

        /// <summary>How much more (or less) a map unit costs on each ground. Open ground is 1.</summary>
        public static float GroundCost(Ground ground)
        {
            switch (ground)
            {
                case Ground.Road:
                    return 0.8f;
                case Ground.Rough:
                    return 1.25f;
                case Ground.Hard:
                    return 1.5f;
                default:
                    return 1f;
            }
        }

        /// <summary>
        /// Provisions per man to refill a band, by troop tier. Steep, like the game's gold prices: tier 1 is 1,
        /// tier 6 is 30. Mounted troops cost half as much again.
        /// </summary>
        public static int RefillPerMan(int tier, bool mounted)
        {
            int perMan;
            if (tier <= 1)
            {
                perMan = 1;
            }
            else if (tier == 2)
            {
                perMan = 2;
            }
            else if (tier == 3)
            {
                perMan = 4;
            }
            else if (tier == 4)
            {
                perMan = 8;
            }
            else if (tier == 5)
            {
                perMan = 15;
            }
            else
            {
                perMan = 30;
            }

            return mounted ? (int)Math.Round(perMan * MountedRefillFactor, MidpointRounding.AwayFromZero) : perMan;
        }

        /// <summary>Men who die on a day without provisions: 4% of the regulars, at least one while any are left.</summary>
        public static int StarvationDeaths(int regulars) =>
            regulars <= 0 ? 0 : Math.Max(1, (int)Math.Round(regulars * StarvationDeathShare, MidpointRounding.AwayFromZero));
    }
}
