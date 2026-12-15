using System.Linq;
using LOA.Services.Incidents;
using Xunit;

namespace LOA.Tests
{
    public sealed class IncidentHintLinesTests
    {
        private static HintNode Effect(string text, float chance = 1f, params HintNode[] children) =>
            new HintNode(text, HintKind.Effect, chance, children);

        [Fact]
        public void ARootHasNoLineOfItsOwnAndEffectsBecomeLines()
        {
            var root = new HintNode(null, HintKind.Root, 1f, new[] { Effect("Lose 50 denars"), Effect("Gain 10 renown") });

            Assert.Equal(new[] { "Lose 50 denars", "Gain 10 renown" }, IncidentHintLines.Flatten(root).ToArray());
        }

        [Fact]
        public void ALowChanceGoesInFrontAndASureEffectHasNone()
        {
            var root = new HintNode(null, HintKind.Root, 1f, new[] { Effect("A troop is wounded", 0.4f), Effect("Gain morale", 0.999f) });

            Assert.Equal(new[] { "40%: A troop is wounded", "Gain morale" }, IncidentHintLines.Flatten(root).ToArray());
        }

        [Fact]
        public void AGroupHeadingIsFollowedByItsLinesIndented()
        {
            var group = new HintNode("One of these", HintKind.Select, 1f, new[] { Effect("Gain wood"), Effect("Gain iron") });
            var root = new HintNode(null, HintKind.Root, 1f, new[] { group });

            Assert.Equal(new[] { "One of these", "  - Gain wood", "  - Gain iron" }, IncidentHintLines.Flatten(root).ToArray());
        }

        [Fact]
        public void NoHintGivesNoLines()
        {
            Assert.Empty(IncidentHintLines.Flatten(null));
            Assert.Empty(IncidentHintLines.Flatten(new HintNode(null, HintKind.Root, 1f)));
        }
    }
}
