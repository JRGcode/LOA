using System.Linq;
using LOA.Services.Modifiers;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 3: the damage factors that replace troop experience in LOA's content.</summary>
    public sealed class TroopCombatTests
    {
        private static ModifierService With(params (string Stat, float Value)[] bonuses)
        {
            var modifiers = new ModifierService(new FakeClock());
            var n = 0;
            foreach (var (stat, value) in bonuses)
            {
                modifiers.Add(new Modifier(stat, value, ModifierKind.Percent, "test:" + n++, "Test"));
            }

            return modifiers;
        }

        [Fact]
        public void NoBonusesLeaveDamageAlone()
        {
            var modifiers = With();
            Assert.Equal(1f, TroopCombat.DealtFactor(modifiers, false, false, 2));
            Assert.Equal(1f, TroopCombat.TakenFactor(modifiers, true, true, 5));
        }

        [Fact]
        public void TheGeneralAndClassStatsAddUp()
        {
            var modifiers = With((StatKeys.TroopDamage, 0.10f), (StatKeys.TroopDamageArchers, 0.15f), (StatKeys.TroopDamageVeterans, 0.05f));
            Assert.Equal(1.25f, TroopCombat.DealtFactor(modifiers, false, true, 3), 3);
            Assert.Equal(1.30f, TroopCombat.DealtFactor(modifiers, false, true, 4), 3);
            Assert.Equal(1.10f, TroopCombat.DealtFactor(modifiers, true, false, 2), 3);
        }

        [Fact]
        public void LessDamageTakenOnlyForTheRightKind()
        {
            var modifiers = With((StatKeys.TroopDamageTakenInfantry, -0.10f));
            Assert.Equal(0.90f, TroopCombat.TakenFactor(modifiers, false, false, 1), 3);
            Assert.Equal(1f, TroopCombat.TakenFactor(modifiers, true, false, 1), 3);
        }

        [Fact]
        public void StackedBonusesAreCapped()
        {
            var modifiers = With((StatKeys.TroopDamage, 3f), (StatKeys.TroopDamageTaken, -3f));
            Assert.Equal(TroopCombat.MaxDealt, TroopCombat.DealtFactor(modifiers, false, false, 1));
            Assert.Equal(TroopCombat.MinTaken, TroopCombat.TakenFactor(modifiers, false, false, 1));
        }

        [Fact]
        public void KeysFollowTheTroopKind()
        {
            Assert.Equal(new[] { StatKeys.TroopDamage, StatKeys.TroopDamageHorseArchers, StatKeys.TroopDamageVeterans },
                TroopCombat.DealtKeys(true, true, 4).ToArray());
            Assert.Equal(new[] { StatKeys.TroopDamageTaken, StatKeys.TroopDamageTakenCavalry },
                TroopCombat.TakenKeys(true, false, 3).ToArray());
        }

        [Fact]
        public void LessDamageTakenIsGoodNews()
        {
            Assert.True(StatKeys.LowerIsBetter(StatKeys.TroopDamageTakenArchers));
            Assert.False(StatKeys.LowerIsBetter(StatKeys.TroopDamageArchers));
        }
    }
}
