using LOA.Systems.Chains;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 4 note 2: the story tab hears where a talk_to objective's hero is once a day.</summary>
    public sealed class WhereaboutsTests
    {
        [Fact]
        public void TheFirstLookOfADayFindsTheHeroAndLaterLooksThatDayRepeatIt()
        {
            var cache = new WhereaboutsCache();
            var looks = 0;
            var place = "Epicrotea";
            HeroWhereabouts Locate(string id)
            {
                looks++;
                return new HeroWhereabouts(WhereaboutsKind.Near, place);
            }

            Assert.Equal("Epicrotea", cache.Get("varek", 10.1, Locate).Place);
            place = "Danustica";
            Assert.Equal("Epicrotea", cache.Get("varek", 10.9, Locate).Place);
            Assert.Equal(1, looks);

            // A new day: the hero has moved.
            var next = cache.Get("varek", 11.0, Locate);
            Assert.Equal("Danustica", next.Place);
            Assert.Equal(WhereaboutsKind.Near, next.Kind);
            Assert.Equal(2, looks);
        }

        [Fact]
        public void EachHeroIsLookedForSeparately()
        {
            var cache = new WhereaboutsCache();
            Assert.Equal("Tyal", cache.Get("a", 3, _ => new HeroWhereabouts(WhereaboutsKind.In, "Tyal")).Place);
            Assert.Equal("Ortysia", cache.Get("b", 3, _ => new HeroWhereabouts(WhereaboutsKind.Prisoner, "Ortysia")).Place);
            Assert.Equal(WhereaboutsKind.Prisoner, cache.Get("b", 3.5, _ => HeroWhereabouts.Unknown).Kind);
        }

        [Fact]
        public void NoPlaceMeansNoTrace()
        {
            Assert.Equal(WhereaboutsKind.Unknown, new HeroWhereabouts(WhereaboutsKind.Near, string.Empty).Kind);
            Assert.Equal(WhereaboutsKind.Unknown, new WhereaboutsCache().Get(string.Empty, 1, _ => new HeroWhereabouts(WhereaboutsKind.In, "Tyal")).Kind);
        }

        [Fact]
        public void ClearForgetsTheDay()
        {
            var cache = new WhereaboutsCache();
            cache.Get("a", 1, _ => new HeroWhereabouts(WhereaboutsKind.In, "Tyal"));
            cache.Clear();
            Assert.Equal("Sargot", cache.Get("a", 1, _ => new HeroWhereabouts(WhereaboutsKind.In, "Sargot")).Place);
        }
    }
}
