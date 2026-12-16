using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Systems.Landing;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 7 note 3: a ruler offers vassalage to a tier 3 company with 100 contracts and more than 5,000 Prestige.</summary>
    public sealed class VassalOffersTests
    {
        [Theory]
        [InlineData(3, 100, 5000.5f, true)]
        [InlineData(2, 100, 5000.5f, false)]
        [InlineData(3, 99, 5000.5f, false)]
        [InlineData(3, 100, 5000f, false)]
        [InlineData(6, 400, 20000f, true)]
        public void TierContractsAndPrestigeAreAllNeeded(int tier, int contracts, float prestige, bool expected)
        {
            Assert.Equal(expected, VassalOffers.Qualified(tier, contracts, prestige));
        }

        [Fact]
        public void TheEmployerAsksFirst()
        {
            var kingdoms = new List<KingdomOption>
            {
                new KingdomOption("vlandia", "derthert", false, 0f),
                new KingdomOption("sturgia", "raganvad", false, 0f),
                new KingdomOption("empire", "lucon", false, 0f),
            };

            for (var seed = 0; seed < 20; seed++)
            {
                Assert.Equal("sturgia", VassalOffers.Pick(kingdoms, "sturgia", new SeededRandom(seed))!.KingdomId);
            }
        }

        [Fact]
        public void KingdomsAtWarOrWithAHostileRulerNeverAsk()
        {
            var kingdoms = new List<KingdomOption>
            {
                new KingdomOption("vlandia", "derthert", true, 50f),
                new KingdomOption("sturgia", "raganvad", false, -11f),
                new KingdomOption("empire", "lucon", false, -10f),
            };

            // The employer at war is passed over too.
            var picks = Enumerable.Range(0, 50).Select(seed => VassalOffers.Pick(kingdoms, "vlandia", new SeededRandom(seed))!.KingdomId).Distinct().ToList();
            Assert.Equal(new[] { "empire" }, picks);
        }

        [Fact]
        public void WithNoKingdomOpenThereIsNoOffer()
        {
            var kingdoms = new List<KingdomOption> { new KingdomOption("vlandia", "derthert", true, 0f) };
            Assert.Null(VassalOffers.Pick(kingdoms, null, new SeededRandom(1)));
            Assert.Null(VassalOffers.Pick(new List<KingdomOption>(), null, new SeededRandom(1)));
        }

        [Fact]
        public void AnyOpenKingdomCanAskWhenThereIsNoEmployer()
        {
            var kingdoms = new List<KingdomOption>
            {
                new KingdomOption("vlandia", "derthert", false, 0f),
                new KingdomOption("sturgia", "raganvad", false, 0f),
            };

            var picks = Enumerable.Range(0, 100).Select(seed => VassalOffers.Pick(kingdoms, null, new SeededRandom(seed))!.KingdomId).Distinct().OrderBy(k => k).ToList();
            Assert.Equal(new[] { "sturgia", "vlandia" }, picks);
        }
    }
}
