using LOA.State;
using Xunit;

namespace LOA.Tests
{
    public class AdventurerStartTests
    {
        [Theory]
        [InlineData(true, true, true, true)]    // Life of Adventure on the main menu
        [InlineData(true, false, true, false)]  // vanilla sandbox or story mode
        [InlineData(false, false, true, true)]  // LOA added to an existing save
        [InlineData(true, false, false, true)]  // starts switched off, so there is no button
        public void OnlyLoasMenuMakesANewGameAnAdventurers(bool newGame, bool fromMenu, bool startsEnabled, bool expected) =>
            Assert.Equal(expected, AdventurerState.StartsAsAdventurer(newGame, fromMenu, startsEnabled));
    }
}
