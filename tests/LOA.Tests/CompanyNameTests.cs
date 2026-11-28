using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Camp;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Testing fixes: themed company names given when a purpose is chosen.</summary>
    public class CompanyNameTests
    {
        private static CampPurposeTemplate Purpose(string[] first, string[] second) =>
            new CampPurposeTemplate("a:royal", "{=a}Royal", null, null, true, 0, new List<CampModifier>(), null, "camp.xml", 1,
                firstWords: first, secondWords: second);

        [Fact]
        public void AThemedNamePicksOneWordFromEachPartAndReachesThemAll()
        {
            var purpose = Purpose(new[] { "{=f1}Royal", "{=f2}Crown's", "{=f3}Loyal" }, new[] { "{=s1}Guard", "{=s2}Banner" });
            var random = new SeededRandom(5);
            var picks = Enumerable.Range(0, 300).Select(_ => CompanyName.PickThemed(purpose, random)!).ToList();

            Assert.All(picks, p => Assert.Contains(p.Item1, purpose.FirstWords));
            Assert.All(picks, p => Assert.Contains(p.Item2, purpose.SecondWords));
            Assert.Equal(3, picks.Select(p => p.Item1).Distinct().Count());
            Assert.Equal(2, picks.Select(p => p.Item2).Distinct().Count());
        }

        [Fact]
        public void APurposeWithoutWordsOrNoPurposeGivesNoName()
        {
            var random = new SeededRandom(1);
            Assert.Null(CompanyName.PickThemed(null, random));
            Assert.Null(CompanyName.PickThemed(Purpose(new string[0], new string[0]), random));
            Assert.Null(CompanyName.PickThemed(Purpose(new[] { "{=f1}Royal" }, new string[0]), random));
        }

        [Theory]
        [InlineData(null, null, false)]
        [InlineData("", null, false)]
        [InlineData("  ", "The Royal Guard", false)]
        [InlineData("The Royal Guard", "The Royal Guard", false)]
        [InlineData(" The  Royal Guard ", "The Royal Guard", false)]
        [InlineData("The Iron Hounds", null, true)]
        [InlineData("The Iron Hounds", "The Royal Guard", true)]
        public void OnlyANameLoaDidntGiveCountsAsThePlayers(string? current, string? given, bool chosen)
        {
            Assert.Equal(chosen, CompanyName.IsPlayerChosen(current, given));
        }
    }
}
