using System;

namespace LOA.Systems.Bands
{
    /// <summary>How closely a band is tied to its captain, from the battles it has stood in the line.</summary>
    public enum BondLevel
    {
        /// <summary>Under 5 battles: hired hands.</summary>
        Green = 0,

        /// <summary>5 battles: they know each other's names.</summary>
        Seasoned = 1,

        /// <summary>15 battles: they trust the captain's call.</summary>
        Veteran = 2,

        /// <summary>30 battles: they follow the captain, and only the captain can send them away.</summary>
        Sworn = 3,
    }

    /// <summary>
    /// The rules for a band's bond. Every band counts the battles it has fought in your company. They count for two
    /// things: how bonded the band is (<see cref="LevelFor"/>, never reset, so a promoted band keeps it), and how many it
    /// has fought since its last rank (<see cref="BandPromotion"/> asks for <see cref="BattlesForTier"/> of them before
    /// the band can move up, so a rank is earned in the line and not bought off a pool of experience). A sworn band never
    /// walks out on its own. Plain C#.
    /// </summary>
    public static class BandBond
    {
        public const int SeasonedAt = 5;
        public const int VeteranAt = 15;
        public const int SwornAt = 30;

        /// <summary>The battles a band must fight at its rank for each tier of the rank it is promoted to.</summary>
        public const int BattlesPerTier = 3;

        /// <summary>The hit points each man of a sworn band has in battle, over his troop's own.</summary>
        public const int SwornHitPoints = 10;

        /// <summary>A battle counts only against at least this many men, so a raid on a handful of looters earns nothing.</summary>
        public const int MinEnemyMen = 8;

        public static BondLevel LevelFor(int battles) =>
            battles >= SwornAt ? BondLevel.Sworn
            : battles >= VeteranAt ? BondLevel.Veteran
            : battles >= SeasonedAt ? BondLevel.Seasoned
            : BondLevel.Green;

        public static BondLevel LevelOf(Band band) => LevelFor((band ?? throw new ArgumentNullException(nameof(band))).Battles);

        /// <summary>The battles at its current rank a band needs before it can be promoted to a troop of this tier.</summary>
        public static int BattlesForTier(int targetTier) => Math.Max(1, targetTier) * BattlesPerTier;

        /// <summary>
        /// A battle counts when the enemy brought at least <see cref="MinEnemyMen"/> men and at least half as many as the
        /// player's own side, so it is a fight and not a hunt for stragglers.
        /// </summary>
        public static bool Counts(int enemyMen, int ownMen) => enemyMen >= MinEnemyMen && enemyMen * 2 >= ownMen;

        /// <summary>True for a band that stays with its captain whatever the morale: it can only be sent away on purpose.</summary>
        public static bool NeverWalksOut(Band band) => LevelOf(band) == BondLevel.Sworn;
    }
}
