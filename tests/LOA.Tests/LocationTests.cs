using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.State;
using LOA.Systems.Events;
using Xunit;

namespace LOA.Tests
{
    public class LocationTests
    {
        private static readonly LocationTemplate Zeonica =
            new LocationTemplate("loa:capital_zeonica", "town_EW2", "n", "t", "loa:arms_veteran", 30, LocationTemplate.DefaultEvent, null);

        [Fact]
        public void EachHeroSeesAPlaceOnce()
        {
            var flags = new FlagStore();
            var all = new[] { Zeonica };
            Assert.Same(Zeonica, LocationVisits.Next(all, "town_EW2", "main_hero", flags, 0, true));
            flags.Set(LocationVisits.Flag(Zeonica.Id, "main_hero"), 0);
            Assert.Null(LocationVisits.Next(all, "town_EW2", "main_hero", flags, 1, true));
            Assert.Same(Zeonica, LocationVisits.Next(all, "town_EW2", "Heir_Hero.2", flags, 1, true));
        }

        [Fact]
        public void APlaceWaitsWhileItsTraitsAreSwitchedOff() =>
            Assert.Null(LocationVisits.Next(new[] { Zeonica }, "town_EW2", "main_hero", new FlagStore(), 0, false));

        [Fact]
        public void EveryCapitalLoadsWithATraitThatExists()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });
            Assert.Equal(9, set.Locations.Entries.Count());
        }
    }
}
