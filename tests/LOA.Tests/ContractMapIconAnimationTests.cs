using LOA.UI.Contracts;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 5: a contract icon whose work is gone plays its pop-up backwards, then can be removed.</summary>
    public sealed class ContractMapIconAnimationTests
    {
        [Fact]
        public void ANewIconPopsUpAndComesToRest()
        {
            var pop = new ContractIconPop();
            Assert.Equal(56f, ContractIconPop.Offset(0f), 3);
            Assert.True(pop.Advance(0.3f) < 0f); // overshoots above its resting place
            Assert.Equal(0f, pop.Advance(1f), 3);
            Assert.False(pop.HasLeft);
        }

        [Fact]
        public void ALeavingIconRetracesThePopUpBackwards()
        {
            var pop = new ContractIconPop();
            pop.Advance(1f);
            pop.IsLeaving = true;

            var age = ContractIconPop.Seconds;
            for (var i = 0; i < 5; i++)
            {
                var offset = pop.Advance(0.06f);
                age -= 0.06f;
                Assert.Equal(ContractIconPop.Offset(age), offset, 3);
            }

            Assert.False(pop.HasLeft);
            Assert.Equal(56f, pop.Advance(1f), 3); // back where it started, below its resting place
            Assert.True(pop.HasLeft);
        }

        [Fact]
        public void AnIconLeavingMidPopGoesBackFromWhereItGot()
        {
            var pop = new ContractIconPop();
            pop.Advance(0.1f);
            pop.IsLeaving = true;

            Assert.Equal(ContractIconPop.Offset(0.05f), pop.Advance(0.05f), 3);
            pop.Advance(0.05f);
            Assert.True(pop.HasLeft);
        }

        [Fact]
        public void AnIconThatGetsWorkAgainPopsBackUp()
        {
            var pop = new ContractIconPop();
            pop.Advance(1f);
            pop.IsLeaving = true;
            pop.Advance(0.2f);

            var back = new ContractIconPop { Age = pop.Age };
            Assert.Equal(0.16f, back.Age, 4);
            back.Advance(1f);
            Assert.Equal(ContractIconPop.Seconds, back.Age, 4);
        }

        [Fact]
        public void ANegativeFrameTimeDoesNothing()
        {
            var pop = new ContractIconPop();
            pop.Advance(0.2f);
            pop.IsLeaving = true;
            pop.Advance(-5f);
            Assert.Equal(0.2f, pop.Age, 4);
        }
    }
}
