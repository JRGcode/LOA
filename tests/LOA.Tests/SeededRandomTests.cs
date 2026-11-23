using System.Linq;
using LOA.Services;
using Xunit;

namespace LOA.Tests
{
    public class SeededRandomTests
    {
        [Fact]
        public void SameSeedGivesSameRolls()
        {
            var a = new SeededRandom(42);
            var b = new SeededRandom(42);

            var rollsA = Enumerable.Range(0, 50).Select(_ => a.Next(1000)).ToList();
            var rollsB = Enumerable.Range(0, 50).Select(_ => b.Next(1000)).ToList();

            Assert.Equal(rollsA, rollsB);
        }

        [Fact]
        public void RangesMatchTheInterface()
        {
            var random = new SeededRandom(7);

            for (var i = 0; i < 10_000; i++)
            {
                Assert.InRange(random.Next(5), 0, 4);
                Assert.InRange(random.Next(-3, 3), -3, 2);

                var f = random.NextFloat();
                Assert.True(f >= 0f && f < 1f, $"NextFloat returned {f}");
            }
        }

        [Fact]
        public void LoaServicesHandsOutTheConfiguredRandom()
        {
            var random = new SeededRandom(1);

            LoaServices.Initialize(random);

            Assert.Same(random, LoaServices.Random);
        }
    }
}
