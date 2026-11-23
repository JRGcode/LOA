using System.Collections.Generic;
using LOA.Services;
using LOA.Services.Modifiers;
using LOA.State;
using Xunit;

namespace LOA.Tests
{
    public class SavedModifierTests
    {
        [Fact]
        public void PercentModifierWithEndDayRoundTrips()
        {
            var original = new Modifier(StatKeys.PartySpeed, 0.1f, ModifierKind.Percent, "loa:console_1", "{=loa_modifier_console}Console test", 830.5);

            Assert.True(SavedModifier.From(original).TryRestore(out var restored, out var error), error);

            Assert.Equal(original.ToString(), restored!.ToString());
            Assert.Equal(original.SourceName, restored.SourceName);
            Assert.Equal(830.5, restored.EndDay);
        }

        [Fact]
        public void FlatModifierWithoutEndDayRoundTrips()
        {
            var original = new Modifier(StatKeys.PartySpeed, 1f, ModifierKind.Flat, "loa:artifact_x", "{=loa_x}X");

            Assert.True(SavedModifier.From(original).TryRestore(out var restored, out _));

            Assert.Equal(ModifierKind.Flat, restored!.Kind);
            Assert.Equal(1f, restored.Value);
            Assert.Null(restored.EndDay);
        }

        [Fact]
        public void EndDayZeroIsKeptAndNotMistakenForNone()
        {
            var original = new Modifier(StatKeys.PartySpeed, 1f, ModifierKind.Flat, "loa:a", "A", 0d);

            Assert.True(SavedModifier.From(original).TryRestore(out var restored, out _));

            Assert.Equal(0d, restored!.EndDay);
        }

        [Fact]
        public void UnknownStatKeysStillLoad()
        {
            var record = new SavedModifier("mypack:stat_from_a_pack", 2f, (int)ModifierKind.Flat, "mypack:x", "X", false, 0d);

            Assert.True(record.TryRestore(out var restored, out _));
            Assert.Equal("mypack:stat_from_a_pack", restored!.Stat);
        }

        [Theory]
        [InlineData(null, "loa:a", 0, "no stat key")]
        [InlineData(" ", "loa:a", 0, "no stat key")]
        [InlineData("party_speed", null, 0, "no source id")]
        [InlineData("party_speed", "loa:a", 7, "unknown kind 7")]
        [InlineData("party_speed", "loa:a", -1, "unknown kind -1")]
        public void BadRecordsAreRejectedWithAReason(string? stat, string? source, int kind, string reason)
        {
            var record = new SavedModifier(stat, 1f, kind, source, "A", false, 0d);

            Assert.False(record.TryRestore(out var restored, out var error));
            Assert.Null(restored);
            Assert.Contains(reason, error);
        }

        [Theory]
        [InlineData(float.NaN, false, 0d)]
        [InlineData(float.PositiveInfinity, false, 0d)]
        [InlineData(1f, true, double.NaN)]
        public void NonNumbersAreRejected(float value, bool hasEnd, double end)
        {
            var record = new SavedModifier("party_speed", value, 0, "loa:a", "A", hasEnd, end);

            Assert.False(record.TryRestore(out _, out var error));
            Assert.Contains("not a number", error);
        }

        [Fact]
        public void NanEndDayIsIgnoredWhenThereIsNoEndDay()
        {
            var record = new SavedModifier("party_speed", 1f, 0, "loa:a", "A", false, double.NaN);

            Assert.True(record.TryRestore(out var restored, out _));
            Assert.Null(restored!.EndDay);
        }

        [Fact]
        public void MissingSourceNameFallsBackToTheSourceId()
        {
            var record = new SavedModifier("party_speed", 1f, 0, "loa:a", null, false, 0d);

            Assert.True(record.TryRestore(out var restored, out _));
            Assert.Equal("loa:a", restored!.SourceName);
        }

        [Fact]
        public void RestoreAllSkipsNullAndBadRecordsAndKeepsTheRest()
        {
            var saved = new List<SavedModifier?>
            {
                SavedModifier.From(new Modifier(StatKeys.PartySpeed, 0.1f, ModifierKind.Percent, "loa:a", "A")),
                null,
                new SavedModifier(null, 1f, 0, "loa:b", "B", false, 0d),
                SavedModifier.From(new Modifier(StatKeys.PartySpeed, 1f, ModifierKind.Flat, "loa:c", "C")),
            };

            var restored = SavedModifier.RestoreAll(saved, out var skipped);

            Assert.Equal(new[] { "loa:a", "loa:c" }, new[] { restored[0].SourceId, restored[1].SourceId });
            Assert.Equal(2, skipped.Count);
        }

        [Fact]
        public void RestoreAllOfNothingIsEmpty()
        {
            Assert.Empty(SavedModifier.RestoreAll(null, out var skipped));
            Assert.Empty(skipped);
        }
    }

    public class ModifierServiceRestoreTests
    {
        private sealed class Clock : IGameClock
        {
            public double Now { get; set; }
        }

        [Fact]
        public void RestoreReplacesEverythingAndRaisesChangedOnce()
        {
            var service = new ModifierService(new Clock());
            service.Add(new Modifier(StatKeys.PartySpeed, 0.5f, ModifierKind.Percent, "loa:old", "Old"));
            var changes = 0;
            service.Changed += () => changes++;

            service.Restore(new[]
            {
                new Modifier(StatKeys.PartySpeed, 0.1f, ModifierKind.Percent, "loa:a", "A"),
                new Modifier(StatKeys.PartySpeed, 1f, ModifierKind.Flat, "loa:b", "B"),
            });

            Assert.Equal(1, changes);
            Assert.Equal(new[] { "loa:a", "loa:b" }, new[] { service.GetActive()[0].SourceId, service.GetActive()[1].SourceId });
            Assert.Equal(0.1f, service.Calculate(StatKeys.PartySpeed).PercentTotal, 3);
        }

        [Fact]
        public void RestoreKeepsOneModifierPerSourceAndStat()
        {
            var service = new ModifierService(new Clock());

            service.Restore(new[]
            {
                new Modifier(StatKeys.PartySpeed, 0.1f, ModifierKind.Percent, "loa:a", "A"),
                new Modifier(StatKeys.PartySpeed, 0.2f, ModifierKind.Percent, "loa:a", "A"),
            });

            Assert.Single(service.GetActive());
            Assert.Equal(0.2f, service.GetActive()[0].Value);
        }

        [Fact]
        public void SaveThenRestoreGivesTheSameBreakdown()
        {
            var clock = new Clock { Now = 100 };
            var before = new ModifierService(clock);
            before.Add(new Modifier(StatKeys.PartySpeed, 0.3f, ModifierKind.Percent, "loa:a", "A", 120));
            before.Add(new Modifier(StatKeys.PartySpeed, 0.3f, ModifierKind.Percent, "loa:b", "B"));
            before.Add(new Modifier(StatKeys.PartySpeed, 2f, ModifierKind.Flat, "loa:c", "C"));
            before.Add(new Modifier(StatKeys.PartySpeed, 0.5f, ModifierKind.Percent, "loa:expired", "E", 50));

            var saved = new List<SavedModifier?>();
            foreach (var modifier in before.GetActive())
            {
                saved.Add(SavedModifier.From(modifier));
            }

            var after = new ModifierService(clock);
            after.Restore(SavedModifier.RestoreAll(saved, out var skipped));

            Assert.Empty(skipped);
            Assert.Equal(3, saved.Count);
            Assert.Equal(before.Calculate(StatKeys.PartySpeed).PercentTotal, after.Calculate(StatKeys.PartySpeed).PercentTotal, 4);
            Assert.Equal(before.Calculate(StatKeys.PartySpeed).FlatTotal, after.Calculate(StatKeys.PartySpeed).FlatTotal, 4);

            clock.Now = 121;
            Assert.Equal(1, after.RemoveExpired());
        }

        [Fact]
        public void ConsoleNumbersContinueAfterRestoredModifiers()
        {
            var service = new ModifierService(new Clock());
            Assert.Equal(1, ModifierCommand.NextSourceNumber(service));

            service.Restore(new[]
            {
                new Modifier(StatKeys.PartySpeed, 0.1f, ModifierKind.Percent, ModifierCommand.ConsoleSourcePrefix + "3", "A"),
                new Modifier(StatKeys.PartySpeed, 1f, ModifierKind.Flat, ModifierCommand.ConsoleSourcePrefix + "1", "B"),
                new Modifier(StatKeys.PartySpeed, 1f, ModifierKind.Flat, "loa:artifact_99", "C"),
                new Modifier("other_stat", 1f, ModifierKind.Flat, ModifierCommand.ConsoleSourcePrefix + "x", "D"),
            });

            Assert.Equal(4, ModifierCommand.NextSourceNumber(service));
        }
    }
}
