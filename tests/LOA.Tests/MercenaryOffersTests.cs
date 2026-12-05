using LOA.Systems.Landing;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 4 note 5: kingdoms offer an adventurer mercenary service only after 50 contracts or 10,000 Prestige.</summary>
    public sealed class MercenaryOffersTests
    {
        [Theory]
        [InlineData(0, 0f, false)]
        [InlineData(49, 9999f, false)]
        [InlineData(50, 0f, true)]
        [InlineData(120, 0f, true)]
        [InlineData(0, 10000f, false)]
        [InlineData(0, 10000.5f, true)]
        [InlineData(10, 25000f, true)]
        public void AnAdventurerQualifiesByContractsOrPrestige(int contracts, float prestige, bool qualified)
        {
            Assert.Equal(qualified, MercenaryOffers.Qualified(contracts, prestige));
        }

        [Fact]
        public void AnUnqualifiedAdventurerNeverMatchesTheTier()
        {
            // Vanilla offers when the clan's tier equals the eligible tier, and the lord dialogue when it is at least that.
            Assert.Equal(MercenaryOffers.NeverTier, MercenaryOffers.EligibleTier(true, false, 1, 1));
            Assert.Equal(MercenaryOffers.NeverTier, MercenaryOffers.EligibleTier(true, false, 1, 6));
        }

        [Fact]
        public void AQualifiedAdventurerMatchesAtAnyTierFromTheBase()
        {
            Assert.Equal(3, MercenaryOffers.EligibleTier(true, true, 1, 3));
            Assert.Equal(1, MercenaryOffers.EligibleTier(true, true, 1, 1));
            // Below the base tier the base stands, so a tier 0 clan still gets nothing.
            Assert.Equal(1, MercenaryOffers.EligibleTier(true, true, 1, 0));
        }

        [Fact]
        public void ALandedClanGetsTheBaseTier()
        {
            Assert.Equal(1, MercenaryOffers.EligibleTier(false, false, 1, 4));
            Assert.Equal(2, MercenaryOffers.EligibleTier(false, true, 2, 4));
        }
    }
}
