using LOA.Services.Modifiers;
using LOA.Systems.Traits;
using Xunit;

namespace LOA.Tests
{
    public class TerrainCombatTests
    {
        [Theory]
        [InlineData("ruralarea", "plains")]
        [InlineData("canyon", "hills")]
        [InlineData("dune", "desert")]
        [InlineData("fording", "river")]
        [InlineData("opensea", null)]
        [InlineData(null, null)]
        public void MapTerrainCountsAsItsTraitGround(string? terrain, string? group) => Assert.Equal(group, TerrainCombat.Group(terrain));

        [Fact]
        public void BonusesApplyOnlyOnTheirOwnGround()
        {
            var modifiers = new ModifierService(new FakeClock());
            modifiers.Add(new Modifier("terrain_damage_forest", 0.06f, ModifierKind.Percent, "t", "Woodland"));
            modifiers.Add(new Modifier("terrain_damage_taken_forest", -0.04f, ModifierKind.Percent, "t", "Woodland"));

            Assert.Equal(1.06f, TerrainCombat.DealtFactor(modifiers, "forest"), 3);
            Assert.Equal(0.96f, TerrainCombat.TakenFactor(modifiers, "forest"), 3);
            Assert.Equal(1f, TerrainCombat.DealtFactor(modifiers, "snow"));
        }
    }
}
