using System;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Testing notes batch 6, item 4: figures="auto|player|none" on events, and the events that show the player.</summary>
    public sealed class EventFigureTests : IDisposable
    {
        private static readonly string[] CharacterMoments =
        {
            "loa:portrait_painter", "loa:morning_drill", "loa:fireside_tale", "loa:still_water",
            "loa:victory_speech", "loa:hard_lesson", "loa:minstrels_verse",
        };

        private static readonly Lazy<ContentSet> Shipped = new Lazy<ContentSet>(LoadShipped);

        private readonly XmlPack _pack = new XmlPack();

        public void Dispose() => _pack.Dispose();

        private static string Event(string attributes) =>
            $"<Event id=\"a:meet\" title=\"{{=a_t}}Title\" text=\"{{=a_x}}Text\" trigger=\"followup\" {attributes}><Option id=\"go\" text=\"{{=a_go}}Go\"/></Event>";

        // ----- The rule -----

        [Theory]
        [InlineData(EventFigures.Auto, false, true, false, true)]
        [InlineData(EventFigures.Auto, false, false, false, false)]
        [InlineData(EventFigures.Auto, false, false, true, true)]
        [InlineData(EventFigures.Player, false, false, false, true)]
        [InlineData(EventFigures.Player, false, false, true, true)]
        [InlineData(EventFigures.None, false, true, false, false)]
        [InlineData(EventFigures.None, false, false, true, false)]
        [InlineData(EventFigures.Player, true, false, false, false)]
        [InlineData(EventFigures.Auto, true, true, true, false)]
        public void FiguresFollowTheRule(EventFigures figures, bool previewArt, bool defaultArt, bool hasActor, bool shows) =>
            Assert.Equal(shows, EventFigureRule.Show(figures, previewArt, defaultArt, hasActor));

        [Theory]
        [InlineData(null, EventFigures.Auto)]
        [InlineData("auto", EventFigures.Auto)]
        [InlineData("player", EventFigures.Player)]
        [InlineData("none", EventFigures.None)]
        public void KnownNamesParse(string? name, EventFigures expected)
        {
            Assert.True(EventFigureRule.TryParse(name, out var figures));
            Assert.Equal(expected, figures);
        }

        [Fact]
        public void AnUnknownNameDoesNotParse() =>
            Assert.False(EventFigureRule.TryParse("Player", out _));

        // ----- Loading -----

        [Fact]
        public void FiguresDefaultToAuto()
        {
            var set = _pack.Load(("Events", Event(string.Empty)));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal(EventFigures.Auto, set.Events.Find("a:meet")!.Figures);
        }

        [Fact]
        public void FiguresLoad()
        {
            var set = _pack.Load(("Events", Event("figures=\"player\"")));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal(EventFigures.Player, set.Events.Find("a:meet")!.Figures);
        }

        [Fact]
        public void AnUnknownFiguresValueIsAnError()
        {
            var set = _pack.Load(("Events", Event("figures=\"everyone\"")));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("figures=\"everyone\" must be one of auto, player, none"));
        }

        // ----- Shipped content -----

        [Fact]
        public void ShippedContentLoadsCleanly() =>
            Assert.True(Shipped.Value.ErrorCount == 0, string.Join(Environment.NewLine, Shipped.Value.Issues.Where(i => !i.IsWarning)));

        [Fact]
        public void TheCharacterMomentsShowThePlayer()
        {
            foreach (var id in CharacterMoments)
            {
                var template = Shipped.Value.Events.Find(id);
                Assert.True(template != null, $"{id} is missing");
                Assert.Equal(EventFigures.Player, template!.Figures);
                Assert.True(template.IsRandom, $"{id} should be a random event");
                Assert.True(template.Weight > 0 && template.CooldownDays > 0, $"{id} needs a weight and a cooldown");
                Assert.Contains(template.Poses, p => p.Who == PoseTarget.Player);
                Assert.All(template.Options, o => Assert.Contains(o.Poses, p => p.Who == PoseTarget.Player));
                Assert.Contains(template.Options, o => o.ShowIf == null && o.ValidIf == null);
            }
        }

        [Fact]
        public void EveryShippedEventWithItsOwnArtShowsSomeone()
        {
            // Batch 6: the player asked to see their character in more events. Every LOA event either has someone on
            // the right, or says figures="player", except the artifact commission events, which Codex owns.
            var hidden = Shipped.Value.Events.Entries.Select(e => e.Value)
                .Where(e => e.Id.StartsWith("loa:", StringComparison.Ordinal) && !e.Id.StartsWith("loa:commission_", StringComparison.Ordinal))
                .Where(e => e.Actor == null && e.Figures != EventFigures.Player)
                .Select(e => e.Id)
                .ToList();
            Assert.True(hidden.Count == 0, "No figures in: " + string.Join(", ", hidden));
        }

        private static ContentSet LoadShipped()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "LOA.sln")))
                {
                    var source = new PackSource("LOA", Path.Combine(dir.FullName, "src", "LOA.Content", "ModuleData", "LOA"));
                    return new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { source });
                }
            }

            throw new InvalidOperationException("Could not find LOA.sln above " + AppContext.BaseDirectory);
        }
    }
}
