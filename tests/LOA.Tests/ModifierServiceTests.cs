using System.Collections.Generic;
using LOA.Services;
using LOA.Services.Modifiers;
using Xunit;

namespace LOA.Tests
{
    public class ModifierServiceTests
    {
        private sealed class FakeClock : IGameClock
        {
            public double Now { get; set; } = 100;
        }

        private static Modifier Percent(string source, float value, double? endDay = null, string stat = StatKeys.PartySpeed)
            => new Modifier(stat, value, ModifierKind.Percent, source, "{=loa_test}" + source, endDay);

        private static Modifier Flat(string source, float value, string stat = StatKeys.PartySpeed)
            => new Modifier(stat, value, ModifierKind.Flat, source, "{=loa_test}" + source);

        [Fact]
        public void FlatsAddFirstThenPercentsSumAndApplyOnce()
        {
            var service = new ModifierService(new FakeClock());
            service.Add(Flat("a", 1f));
            service.Add(Flat("b", 0.5f));
            service.Add(Percent("c", 0.10f));
            service.Add(Percent("d", 0.05f));

            var breakdown = service.Calculate(StatKeys.PartySpeed);

            Assert.Equal(1.5f, breakdown.FlatTotal, 4);
            Assert.Equal(0.15f, breakdown.PercentTotal, 4);
            Assert.Equal(0f, breakdown.CapReduction);
            Assert.Equal((4f + 1.5f) * 1.15f, breakdown.ApplyTo(4f), 4);
            Assert.Equal(4, breakdown.Modifiers.Count);
        }

        [Fact]
        public void CapClipsThePercentTotalAndReportsTheReduction()
        {
            var service = new ModifierService(new FakeClock());
            service.Add(Percent("a", 0.30f));
            service.Add(Percent("b", 0.25f));

            var breakdown = service.Calculate(StatKeys.PartySpeed);

            Assert.Equal(0.40f, breakdown.PercentTotal, 4);
            Assert.Equal(0.15f, breakdown.CapReduction, 4);
        }

        [Fact]
        public void CapDoesNotTouchMaluses()
        {
            var service = new ModifierService(new FakeClock());
            service.Add(Percent("a", -0.60f));

            var breakdown = service.Calculate(StatKeys.PartySpeed);

            Assert.Equal(-0.60f, breakdown.PercentTotal, 4);
            Assert.Equal(0f, breakdown.CapReduction);
        }

        [Fact]
        public void UncappedStatSumsFreely()
        {
            var stats = new[] { new StatDefinition("test_stat", null) };
            var service = new ModifierService(new FakeClock(), stats);
            service.Add(Percent("a", 2f, stat: "test_stat"));
            service.Add(Percent("b", 3f, stat: "test_stat"));

            var breakdown = service.Calculate("test_stat");

            Assert.Equal(5f, breakdown.PercentTotal, 4);
            Assert.Equal(0f, breakdown.CapReduction);
        }

        [Fact]
        public void SameSourceAndStatReplacesTheEarlierModifier()
        {
            var service = new ModifierService(new FakeClock());
            service.Add(Percent("a", 0.10f));
            service.Add(Percent("a", 0.20f));

            var breakdown = service.Calculate(StatKeys.PartySpeed);

            Assert.Single(breakdown.Modifiers);
            Assert.Equal(0.20f, breakdown.PercentTotal, 4);
        }

        [Fact]
        public void RemoveSourceRemovesEveryStatFromThatSource()
        {
            var stats = new[] { new StatDefinition(StatKeys.PartySpeed, 0.4f), new StatDefinition("other", null) };
            var service = new ModifierService(new FakeClock(), stats);
            service.Add(Percent("a", 0.10f));
            service.Add(Flat("a", 1f, stat: "other"));
            service.Add(Percent("b", 0.05f));

            Assert.Equal(2, service.RemoveSource("a"));
            Assert.Single(service.GetActive());
            Assert.Equal(0.05f, service.Calculate(StatKeys.PartySpeed).PercentTotal, 4);
        }

        [Fact]
        public void RemoveSourcesStartingWithClearsAPrefix()
        {
            var service = new ModifierService(new FakeClock());
            service.Add(Percent("loa:console_1", 0.10f));
            service.Add(Percent("loa:console_2", 0.10f));
            service.Add(Percent("loa:artifact_x", 0.10f));

            Assert.Equal(2, service.RemoveSourcesStartingWith("loa:console_"));
            Assert.Equal("loa:artifact_x", Assert.Single(service.GetActive()).SourceId);
        }

        [Fact]
        public void ExpiredModifiersDropOut()
        {
            var clock = new FakeClock { Now = 100 };
            var service = new ModifierService(clock);
            service.Add(Percent("short", 0.10f, endDay: 105));
            service.Add(Percent("forever", 0.05f));

            Assert.Equal(0.15f, service.Calculate(StatKeys.PartySpeed).PercentTotal, 4);

            clock.Now = 105;
            Assert.Equal(0.05f, service.Calculate(StatKeys.PartySpeed).PercentTotal, 4);
            Assert.Equal(1, service.RemoveExpired());
            Assert.Single(service.GetActive());
        }

        [Fact]
        public void ChangedFiresOnAddAndRealRemovesOnly()
        {
            var service = new ModifierService(new FakeClock());
            var count = 0;
            service.Changed += () => count++;

            service.Add(Percent("a", 0.1f));
            service.RemoveSource("missing");
            service.RemoveSource("a");

            Assert.Equal(2, count);
        }

        [Fact]
        public void EmptyStatGivesEmptyBreakdown()
        {
            var breakdown = new ModifierService(new FakeClock()).Calculate(StatKeys.PartySpeed);

            Assert.True(breakdown.IsEmpty);
            Assert.Equal(7f, breakdown.ApplyTo(7f));
        }

        [Fact]
        public void LoaServicesBuildsAFreshStackPerCampaign()
        {
            var clock = new FakeClock();
            LoaServices.Initialize(new SeededRandom(1), clock);
            LoaServices.Modifiers.Add(Percent("a", 0.1f));

            LoaServices.Initialize(new SeededRandom(1), clock);

            Assert.True(LoaServices.IsReady);
            Assert.Empty(LoaServices.Modifiers.GetActive());
        }
    }

    public class ModifierCommandTests
    {
        private sealed class FakeClock : IGameClock
        {
            public double Now => 50;
        }

        private static readonly ModifierService Service = new ModifierService(new FakeClock());

        private static bool Parse(out Modifier? modifier, out string error, params string[] args)
            => ModifierCommand.TryParseAdd(new List<string>(args), Service, 50, 3, out modifier, out error);

        [Fact]
        public void PercentWithDays()
        {
            Assert.True(Parse(out var modifier, out _, "party_speed", "10%", "30"));

            Assert.Equal(StatKeys.PartySpeed, modifier!.Stat);
            Assert.Equal(ModifierKind.Percent, modifier.Kind);
            Assert.Equal(0.10f, modifier.Value, 4);
            Assert.Equal(80, modifier.EndDay);
            Assert.Equal("loa:console_3", modifier.SourceId);
            Assert.StartsWith("{=loa_modifier_console}", modifier.SourceName);
        }

        [Fact]
        public void FlatWithoutDaysLastsUntilRemoved()
        {
            Assert.True(Parse(out var modifier, out _, "PARTY_SPEED", "-1.5"));

            Assert.Equal(ModifierKind.Flat, modifier!.Kind);
            Assert.Equal(-1.5f, modifier.Value, 4);
            Assert.Null(modifier.EndDay);
        }

        [Theory]
        [InlineData("party_speed")]
        [InlineData("party_speed", "10%", "30", "extra")]
        [InlineData("not_a_stat", "10%")]
        [InlineData("party_speed", "fast")]
        [InlineData("party_speed", "%")]
        [InlineData("party_speed", "10%", "0")]
        [InlineData("party_speed", "10%", "soon")]
        public void BadInputIsRejectedWithAMessage(params string[] args)
        {
            Assert.False(ModifierCommand.TryParseAdd(new List<string>(args), Service, 50, 1, out var modifier, out var error));
            Assert.Null(modifier);
            Assert.False(string.IsNullOrEmpty(error));
        }
    }
}
