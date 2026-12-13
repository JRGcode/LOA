using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Systems.Events
{
    /// <summary>One ambusher as the stakes see them: troop tier and what their kit is worth.</summary>
    public readonly struct Ambusher
    {
        public Ambusher(int tier, int equipmentValue)
        {
            Tier = tier;
            EquipmentValue = equipmentValue;
        }

        public int Tier { get; }
        public int EquipmentValue { get; }
    }

    /// <summary>The sums of a town ambush: how many attack, and the gold won or lost.</summary>
    public static class AmbushStakes
    {
        public const int MinBandits = 2;
        public const int MaxBandits = 10;
        public const int MaxTier = 6;

        /// <summary>From this tier, trained soldiers gone bad join the pool: bandit troops alone stop short of good kit.</summary>
        public const int DeserterTier = 3;

        /// <summary>Two bandits, one more for every four levels of the player, ten at most.</summary>
        public static int Count(int playerLevel) => Math.Max(MinBandits, Math.Min(MaxBandits, MinBandits + Math.Max(0, playerLevel) / 4));

        /// <summary>The troop tier a player of this level meets: one more for every six levels.</summary>
        public static int Tier(int playerLevel) => Math.Max(1, Math.Min(MaxTier, 1 + Math.Max(0, playerLevel) / 6));

        /// <summary>What the bandits are worth: each one's tier and a fiftieth of their kit.</summary>
        public static int Reward(IReadOnlyCollection<Ambusher> bandits) =>
            bandits.Sum(b => (30 * Math.Max(1, b.Tier)) + (Math.Max(0, b.EquipmentValue) / 50));

        /// <summary>What a beaten player loses: more at higher levels and to a stronger band, never more than they carry.</summary>
        public static int Loss(int playerLevel, IReadOnlyCollection<Ambusher> bandits, int gold) =>
            Math.Max(0, Math.Min(gold, 100 + (25 * Math.Max(0, playerLevel)) + (2 * Reward(bandits))));
    }
}
