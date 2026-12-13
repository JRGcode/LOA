using LOA.Services.Spawning;
using Xunit;

namespace LOA.Tests
{
    public class ContractStrengthTests
    {
        [Fact]
        public void TheSettingRaisesContractEnemiesPastTheTemplateMaximum()
        {
            Assert.Equal(60, SpawnMath.Size(0.6f, 8, 60, 200, 1, contractOpponent: true));
            Assert.Equal(105, SpawnMath.Size(0.6f, 8, 60, 200, 1, contractOpponent: true, contractStrength: 1.75f));
            Assert.Equal(53, SpawnMath.Size(0.6f, 8, 60, 50, 1, contractOpponent: true, contractStrength: 1.75f));
        }

        [Fact]
        public void OtherPartiesKeepTheirSize() =>
            Assert.Equal(30, SpawnMath.Size(0.6f, 8, 60, 50, 1, contractStrength: 1.75f));
    }
}
