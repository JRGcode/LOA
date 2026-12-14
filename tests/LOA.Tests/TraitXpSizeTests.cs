using System.IO;
using System.Linq;
using System.Xml.Linq;
using LOA.Systems.Traits;
using Xunit;

namespace LOA.Tests
{
    public class TraitXpSizeTests
    {
        /// <summary>One event or visit moves a leveled trait a little: 2 to 6 XP against ranks of 30, 90 and 180.</summary>
        [Fact]
        public void ShippedContractAwardsAreTwoToSixToo()
        {
            var awards = XDocument.Load(Path.Combine(ShippedContent.LoaPack, "traits", "leveled_traits.xml"))
                .Descendants("LeveledTrait").Select(e => (int)e.Attribute("contractXp")!).ToList();

            Assert.NotEmpty(awards);
            Assert.All(awards, xp => Assert.InRange(xp, 2, 6));
        }

        [Fact]
        public void AnOldSaveKeepsItsDeedRanks()
        {
            var state = new LeveledTraitState();
            state.Load(new[] { "main_hero|a:deeds|90|0", "main_hero|a:contracts|90|0" });

            state.Rescale(id => id == "a:deeds");

            Assert.Equal(26, state.Get("main_hero", "a:deeds").Xp);
            Assert.Equal(90, state.Get("main_hero", "a:contracts").Xp);
            var again = new LeveledTraitState();
            again.Load(state.Save());
            Assert.False(again.NeedsRescale);
        }

        [Fact]
        public void ShippedEventsAndLocationsAwardTwoToSixLeveledTraitXp()
        {
            var sizes = Directory.GetFiles(ShippedContent.LoaPack, "*.xml", SearchOption.AllDirectories)
                .SelectMany(file => XDocument.Load(file).Descendants())
                .Select(e => (string?)e.Attribute("type") == "add_leveled_trait_xp" ? (string?)e.Attribute("value")
                    : e.Name.LocalName == "Location" ? (string?)e.Attribute("xp") : null)
                .Where(value => value != null)
                .Select(value => int.Parse(value!))
                .ToList();

            Assert.NotEmpty(sizes);
            Assert.All(sizes, size => Assert.InRange(size, 2, 6));
        }
    }
}
