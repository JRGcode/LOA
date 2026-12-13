using LOA.Systems.Events;
using Xunit;

namespace LOA.Tests
{
    public class AmbushStakesTests
    {
        [Fact]
        public void MoreAndStrongerBanditsComeForAHigherLevel()
        {
            Assert.Equal(2, AmbushStakes.Count(1));
            Assert.Equal(5, AmbushStakes.Count(15));
            Assert.Equal(10, AmbushStakes.Count(60));
            Assert.Equal(1, AmbushStakes.Tier(1));
            Assert.Equal(3, AmbushStakes.Tier(15));
            Assert.Equal(6, AmbushStakes.Tier(40));
        }

        [Fact]
        public void TheStakesGrowWithLevelNumbersAndKitButNeverPastThePurse()
        {
            var two = new[] { new Ambusher(1, 200), new Ambusher(1, 200) };
            var better = new[] { new Ambusher(3, 2000), new Ambusher(3, 2000), new Ambusher(3, 2000) };

            Assert.Equal(68, AmbushStakes.Reward(two));
            Assert.True(AmbushStakes.Reward(better) > AmbushStakes.Reward(two));
            Assert.Equal(486, AmbushStakes.Loss(10, two, 10000));
            Assert.True(AmbushStakes.Loss(20, two, 10000) > AmbushStakes.Loss(10, two, 10000));
            Assert.Equal(75, AmbushStakes.Loss(10, better, 75));
        }
    }
}
