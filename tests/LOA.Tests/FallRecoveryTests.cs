using LOA.Services;
using Xunit;

namespace LOA.Tests
{
    public class FallRecoveryTests
    {
        private const float Route = 27.1f;

        [Fact]
        public void FallingOffTheRoutePutsThemBackOnceTheyHaveLanded()
        {
            var fall = new FallRecovery(Route);
            Assert.False(fall.Tick(Route, 0.5f));

            Assert.False(fall.Tick(21.5f, 0.6f));
            Assert.True(fall.Tick(21.5f, 0.6f));
            Assert.False(fall.Tick(21.5f, 0.6f));
        }

        [Fact]
        public void TheWayDownToTheExitIsNotAFall()
        {
            var fall = new FallRecovery(Route);
            fall.Tick(Route, 1f);

            Assert.False(fall.Tick(24.2f, 10f));
        }

        [Fact]
        public void TheGroundOnTheWayInIsNotAFall()
        {
            var fall = new FallRecovery(Route);

            Assert.False(fall.Tick(19.5f, 10f));
        }
    }
}
