using System;
using System.Collections.Generic;

namespace LOA.Services.Modifiers
{
    /// <summary>
    /// The combat officers' battle numbers for the player's party, worked out from the modifier service. Plain C# so
    /// tests reach it; LoaAgentStatModel (troop hit points, horse speed), LoaAgentDamageModel (melee damage by weapon)
    /// and PartyHeroSkillPatch (hero weapon skills) apply them.
    /// </summary>
    public static class PartyCombat
    {
        /// <summary>The most a melee hit can be multiplied by from the weapon stats.</summary>
        public const float MaxMeleeFactor = 2f;

        /// <summary>The most horse speed can be multiplied by.</summary>
        public const float MaxMountSpeedFactor = 1.5f;

        /// <summary>The stats behind a troop's extra hit points: troop_hit_points, then its kind's and veterans' stats.</summary>
        public static IEnumerable<string> TroopHitPointKeys(bool mounted, bool ranged, int tier)
        {
            yield return StatKeys.TroopHitPoints;
            foreach (var key in StatKeys.TroopClassKeys(TroopStat.HitPoints, mounted, ranged, tier))
            {
                yield return key;
            }
        }

        /// <summary>The hit points to add to one of the player's troops, never below 0.</summary>
        public static float TroopHitPoints(ModifierService modifiers, bool mounted, bool ranged, int tier, float baseHitPoints = 0f, bool swornBand = false)
        {
            var total = swornBand ? modifiers.Calculate(StatKeys.SwornBandHitPoints).FlatTotal : 0f;
            foreach (var key in TroopHitPointKeys(mounted, ranged, tier))
            {
                var stat = modifiers.Calculate(key);
                total += stat.FlatTotal + baseHitPoints * stat.PercentTotal;
            }

            return Math.Max(0f, total);
        }

        /// <summary>
        /// A party hero's skill in battle: the game's value times 1 plus the skill stat's percent, rounded. A skill
        /// with no stat, or a bonus that sums to nothing, returns the value unchanged; it never goes below 0.
        /// </summary>
        public static int HeroSkill(ModifierService modifiers, string skillId, int skill)
        {
            var key = StatKeys.PartyHeroSkillOf(skillId);
            if (key == null)
            {
                return skill;
            }

            var percent = modifiers.Calculate(key).PercentTotal;
            return percent == 0f ? skill : Math.Max(0, (int)Math.Round(skill * (1f + percent), MidpointRounding.AwayFromZero));
        }

        /// <summary>What a melee hit is multiplied by, from the stat for its weapon's skill and strike: 1 when none applies.</summary>
        public static float MeleeFactor(ModifierService modifiers, string skillId, bool swing)
        {
            var key = StatKeys.MeleeDamageOf(skillId, swing);
            return key == null ? 1f : Clamp(1f + modifiers.Calculate(key).PercentTotal, 0f, MaxMeleeFactor);
        }

        /// <summary>What the speed of a horse the player's party rides is multiplied by.</summary>
        public static float MountSpeedFactor(ModifierService modifiers) =>
            Clamp(1f + modifiers.Calculate(StatKeys.CavalryMountSpeed).PercentTotal, 0.5f, MaxMountSpeedFactor);

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
