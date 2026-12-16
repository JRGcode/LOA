using LOA.Services.Spawning;
using Xunit;

namespace LOA.Tests
{
    public class ContractStrengthTests
    {
        [Fact]
        public void TheSettingRaisesContractEnemiesPastTheTemplateMaximum()
        {
            Assert.Equal(60, SpawnMath.Size(0.6f, 8, 60, 400, 1, contractOpponent: true));
            Assert.Equal(105, SpawnMath.Size(0.6f, 8, 60, 400, 1, contractOpponent: true, contractStrength: 1.75f));
            Assert.Equal(29, SpawnMath.Size(0.6f, 8, 60, 50, 1, contractOpponent: true, contractStrength: 1.75f));
        }

        [Fact]
        public void ContractEnemiesFollowTheTierMoreThanTheParty()
        {
            // Town thugs against a company of 73 at two stars: one gang, at the default strength.
            Assert.Equal(34, SpawnMath.Size(0.4f, 6, 40, 73, 2, contractOpponent: true, contractStrength: 1.75f));
            Assert.Equal(48, SpawnMath.Size(1f, 5, 200, 73, 2, contractOpponent: true));
            Assert.Equal(67, SpawnMath.Size(1f, 5, 200, 73, 3, contractOpponent: true));
            Assert.Equal(73, SpawnMath.Size(1f, 5, 200, 173, 2, contractOpponent: true));
        }

        [Fact]
        public void OtherPartiesKeepTheirSize() =>
            Assert.Equal(30, SpawnMath.Size(0.6f, 8, 60, 50, 1, contractStrength: 1.75f));
    }
}
