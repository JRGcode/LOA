using System.Collections.Generic;
using LOA.Integration.Patches;
using Xunit;

namespace LOA.Tests
{
    /// <summary>
    /// Vanilla map incidents leave the troops alone while bands shape the player's party. The patch itself touches
    /// game types, so its targets are checked at start-up (LOA's log) and in the in-game check.
    /// </summary>
    public sealed class IncidentTroopGuardTests
    {
        [Fact]
        public void HeldSkipsTheOriginalAndReportsTheHeldLine()
        {
            var ran = false;
            var lines = IncidentTroopGuard.Run(() => true, () => { ran = true; return new List<string> { "2 troops died" }; }, () => "held");

            Assert.False(ran);
            Assert.Equal(new[] { "held" }, lines);
        }

        [Fact]
        public void NotHeldRunsTheOriginal()
        {
            var lines = IncidentTroopGuard.Run(() => false, () => new List<string> { "2 troops died" }, () => "held");

            Assert.Equal(new[] { "2 troops died" }, lines);
        }

        [Fact]
        public void NotHeldWithNoOriginalReportsNothing()
        {
            Assert.Empty(IncidentTroopGuard.Run<string>(() => false, null, () => "held"));
        }
    }
}
