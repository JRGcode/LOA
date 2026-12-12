using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Services.Modifiers
{
    /// <summary>
    /// Batch 3: the damage factors for one of the player's troops, from troop_damage and troop_damage_taken plus the
    /// stats for its kind and, from tier 4, veterans. Plain C# so tests reach it; LoaAgentDamageModel (field battles)
    /// and LoaCombatSimulationModel (simulated battles) multiply the game's damage by these.
    /// </summary>
    public static class TroopCombat
    {
        /// <summary>The most a troop's damage can be multiplied by, however many bonuses stack.</summary>
        public const float MaxDealt = 2f;

        /// <summary>The least share of damage a troop can take, however many bonuses stack.</summary>
        public const float MinTaken = 0.25f;

        /// <summary>The stats behind a troop's damage dealt: troop_damage, then its kind's and veterans' stats.</summary>
        public static IEnumerable<string> DealtKeys(bool mounted, bool ranged, int tier, string? weaponFamily = null)
        {
            yield return StatKeys.TroopDamage;
            foreach (var key in StatKeys.TroopClassKeys(TroopStat.Damage, mounted, ranged, tier))
            {
                yield return key;
            }

            if (weaponFamily != null)
            {
                foreach (var group in TroopWeaponStats.GroupsOf(mounted, ranged, tier))
                {
                    yield return TroopWeaponStats.Damage(group, weaponFamily);
                }
            }
        }

        /// <summary>The stats behind the damage a troop takes: troop_damage_taken, then its kind's and veterans' stats.</summary>
        public static IEnumerable<string> TakenKeys(bool mounted, bool ranged, int tier)
        {
            yield return StatKeys.TroopDamageTaken;
            foreach (var key in StatKeys.TroopClassKeys(TroopStat.DamageTaken, mounted, ranged, tier))
            {
                yield return key;
            }
        }

        /// <summary>What the troop's damage is multiplied by: 1 plus the summed percent, between 0 and <see cref="MaxDealt"/>.</summary>
        public static float DealtFactor(ModifierService modifiers, bool mounted, bool ranged, int tier, bool bandit = false, string? weaponFamily = null) =>
            Clamp(1f + Sum(modifiers, DealtKeys(mounted, ranged, tier, weaponFamily))
                + (bandit ? modifiers.Calculate(StatKeys.BanditDamage).PercentTotal : 0f), 0f, MaxDealt);

        public static int ExtraAmmunition(ModifierService modifiers, bool mounted, bool ranged, int tier)
        {
            var extra = TroopWeaponStats.GroupsOf(mounted, ranged, tier)
                .Sum(group => modifiers.Calculate(TroopWeaponStats.Ammunition(group)).FlatTotal);
            return (int)Math.Round(Clamp(extra, 0, short.MaxValue));
        }

        /// <summary>What damage to the troop is multiplied by: 1 plus the summed percent, between <see cref="MinTaken"/> and 2.</summary>
        public static float TakenFactor(ModifierService modifiers, bool mounted, bool ranged, int tier, bool bandit = false) =>
            Clamp(1f + Sum(modifiers, TakenKeys(mounted, ranged, tier))
                + (bandit ? modifiers.Calculate(StatKeys.BanditDamageTaken).PercentTotal : 0f), MinTaken, 2f);

        private static float Sum(ModifierService modifiers, IEnumerable<string> keys)
        {
            var total = 0f;
            foreach (var key in keys)
            {
                total += modifiers.Calculate(key).PercentTotal;
            }

            return total;
        }

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
