using System.Linq;
using LOA.Services.Modifiers;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 2 note 3: which troop-class stats apply to a troop of a given kind and tier.</summary>
    public sealed class TroopClassStatTests
    {
        [Theory]
        [InlineData(false, false, 1, StatKeys.TroopBattleXpInfantry, StatKeys.BattleDeathsInfantry)]
        [InlineData(false, true, 2, StatKeys.TroopBattleXpArchers, StatKeys.BattleDeathsArchers)]
        [InlineData(true, false, 3, StatKeys.TroopBattleXpCavalry, StatKeys.BattleDeathsCavalry)]
        [InlineData(true, true, 1, StatKeys.TroopBattleXpHorseArchers, StatKeys.BattleDeathsHorseArchers)]
        public void EachKindGetsItsOwnStat(bool mounted, bool ranged, int tier, string xp, string deaths)
        {
            Assert.Equal(new[] { xp }, StatKeys.TroopClassKeys(true, mounted, ranged, tier).ToArray());
            Assert.Equal(new[] { deaths }, StatKeys.TroopClassKeys(false, mounted, ranged, tier).ToArray());
        }

        [Fact]
        public void TierFourAndUpAlsoCountAsVeterans()
        {
            Assert.Equal(new[] { StatKeys.TroopBattleXpInfantry, StatKeys.TroopBattleXpVeterans }, StatKeys.TroopClassKeys(true, false, false, 4).ToArray());
            Assert.Equal(new[] { StatKeys.BattleDeathsCavalry, StatKeys.BattleDeathsVeterans }, StatKeys.TroopClassKeys(false, true, false, 6).ToArray());
            Assert.DoesNotContain(StatKeys.BattleDeathsVeterans, StatKeys.TroopClassKeys(false, true, false, 3));
        }

        [Fact]
        public void FewerDeathsForAClassAreGoodNews()
        {
            Assert.True(StatKeys.LowerIsBetter(StatKeys.BattleDeathsArchers));
            Assert.False(StatKeys.LowerIsBetter(StatKeys.TroopBattleXpArchers));
        }
    }
}
