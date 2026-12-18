using System;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Artifacts;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Artifacts made to order: types, bonus slots, picks, prices and the artifact_craft effect.</summary>
    public class ArtifactCraftTests : IDisposable
    {
        private const string Content =
            "<ArtifactType id=\"a:crossbow\" slot=\"weapon\" name=\"{=a_crossbow}Crossbow\">"
            + "<Roll stat=\"party_morale\" min=\"2\" max=\"4\" kind=\"flat\"/>"
            + "<Roll stat=\"party_speed\" min=\"0.02\" max=\"0.04\"/>"
            + "<Roll stat=\"map_sight\" min=\"0.04\" max=\"0.08\"/>"
            + "<Roll stat=\"party_healing\" min=\"0.05\" max=\"0.1\"/>"
            + "<Roll stat=\"roster_capacity\" min=\"1\" max=\"1\" kind=\"flat\"/>"
            + "</ArtifactType>"
            + "<ArtifactType id=\"a:book\" slot=\"trinket\" randomFinds=\"false\" name=\"{=a_book}Book\">"
            + "<Roll stat=\"party_morale\" min=\"2\" max=\"4\" kind=\"flat\"/>"
            + "</ArtifactType>"
            + "<ArtifactNames id=\"a:names_any\" culture=\"any\"><Word text=\"{=a_iron}Iron\"/></ArtifactNames>";

        private static readonly ArtifactCraftPrices Prices = new ArtifactCraftPrices(new[] { 1000, 2000, 3000, 4000 }, new[] { 100, 200, 300, 400 });

        private readonly XmlPack _pack = new XmlPack();
        private readonly FakeWorld _world = new FakeWorld();
        private readonly ContentSet _set;

        public ArtifactCraftTests()
        {
            _world.Cultures["main_hero"] = "sturgia";
            _set = _pack.Load(("Artifacts", Content));
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
        }

        public void Dispose() => _pack.Dispose();

        private ArtifactService Service(int seed = 7) =>
            new ArtifactService(new ArtifactState(), _set.ArtifactTypes, _set.Artifacts, _set.ArtifactNames, _world, new FakeArtifactWorld(),
                new ModifierService(new FakeClock()), new PrestigeStore(), new SeededRandom(seed), new FakeClock(), null, true, LoaServices.DefaultDaysInYear);

        private ArtifactTypeTemplate Crossbow => Service().CraftableTypes().Single();

        [Fact]
        public void OnlyTypesThatTurnUpAsFindsCanBeMade()
        {
            Assert.Equal(new[] { "a:crossbow" }, Service().CraftableTypes().Select(type => type.Id));
        }

        [Fact]
        public void SlotsFollowRarityAndACommonPieceCannotCarryABand()
        {
            Assert.Equal(1, ArtifactService.CraftSlots(Crossbow, ArtifactRarity.Common));
            Assert.Equal(4, ArtifactService.CraftSlots(Crossbow, ArtifactRarity.Illustrious));
            Assert.DoesNotContain(ArtifactService.CraftPool(Crossbow, ArtifactRarity.Common), roll => roll.Stat == StatKeys.RosterCapacity);
            Assert.Contains(ArtifactService.CraftPool(Crossbow, ArtifactRarity.Famed), roll => roll.Stat == StatKeys.RosterCapacity);
        }

        [Fact]
        public void NamedBonusesAreKeptAndEachOneAddsItsPrice()
        {
            _world.Gold["main_hero"] = 10000;
            var result = Service().Craft("a:crossbow", ArtifactRarity.Famed, new string?[] { "map_sight", null, "party_healing" }, Prices, "test");

            Assert.True(result.Ok, result.Failure.ToString());
            var artifact = result.Artifact!;
            Assert.Equal(ArtifactRarity.Famed, artifact.Rarity);
            Assert.Equal(3, artifact.Bonuses.Count);
            Assert.Equal("map_sight", artifact.Bonuses[0].Stat);
            Assert.Equal("party_healing", artifact.Bonuses[2].Stat);
            Assert.Equal(3, artifact.Bonuses.Select(bonus => bonus.Stat).Distinct().Count());
            Assert.InRange(artifact.Bonuses[0].Value, 0.04f * 2f, 0.08f * 2f);
            Assert.Equal(3000 + (2 * 300), result.Gold);
            Assert.Equal(10000 - 3600, _world.Gold["main_hero"]);
        }

        [Fact]
        public void LeavingEveryBonusToTheSmithCostsOnlyTheBasePrice()
        {
            _world.Gold["main_hero"] = 1000;
            var result = Service().Craft("a:crossbow", ArtifactRarity.Common, new string?[] { null }, Prices, "test");

            Assert.True(result.Ok, result.Failure.ToString());
            Assert.Single(result.Artifact!.Bonuses);
            Assert.NotEqual(StatKeys.RosterCapacity, result.Artifact.Bonuses[0].Stat);
            Assert.Equal(0, _world.Gold["main_hero"]);
        }

        [Fact]
        public void ShortGoldChargesNothingAndMakesNothing()
        {
            _world.Gold["main_hero"] = 1099;
            var service = Service();
            var result = service.Craft("a:crossbow", ArtifactRarity.Common, new string?[] { "party_speed" }, Prices, "test");

            Assert.Equal(ArtifactFailure.NotEnoughGold, result.Failure);
            Assert.Equal(1099, _world.Gold["main_hero"]);
            Assert.Empty(service.Owned);
        }

        [Theory]
        [InlineData("map_sight", "map_sight")]
        [InlineData("battle_loot", null)]
        public void RejectsRepeatedOrUnknownPicks(string first, string? second)
        {
            _world.Gold["main_hero"] = 100000;
            var result = Service().Craft("a:crossbow", ArtifactRarity.Masterwork, new[] { first, second }, Prices, "test");
            Assert.Equal(ArtifactFailure.BrokenContent, result.Failure);
            Assert.Equal(100000, _world.Gold["main_hero"]);
        }

        [Fact]
        public void RejectsTheWrongNumberOfSlotsAndTypesThatCantBeMade()
        {
            _world.Gold["main_hero"] = 100000;
            var service = Service();
            Assert.Equal(ArtifactFailure.BrokenContent, service.Craft("a:crossbow", ArtifactRarity.Famed, new string?[] { null }, Prices, "test").Failure);
            Assert.Equal(ArtifactFailure.NotFound, service.Craft("a:book", ArtifactRarity.Common, new string?[] { null }, Prices, "test").Failure);
        }

        [Fact]
        public void PricesNeedFourWholeNumbers()
        {
            Assert.Equal(new[] { 1, 2, 3, 4 }, ArtifactCraftPrices.Parse("1 2 3 4", out var error));
            Assert.Null(error);
            Assert.Null(ArtifactCraftPrices.Parse(null, out error));
            Assert.Null(error);
            ArtifactCraftPrices.Parse("1 2 3", out error);
            Assert.NotNull(error);
            ArtifactCraftPrices.Parse("1 2 x 4", out error);
            Assert.NotNull(error);
        }

        [Fact]
        public void EffectReadsPricesAndReportsBadOnes()
        {
            var kit = new ScriptTestKit();
            var effect = Assert.IsType<ArtifactCraftEffect>(kit.Effect("<Effect type=\"artifact_craft\" prices=\"1 2 3 4\" bonusPrices=\"5 6 7 8\"/>"));
            Assert.Equal(4, effect.Prices.BasePrice(ArtifactRarity.Illustrious));
            Assert.Equal(6, effect.Prices.BonusPrice(ArtifactRarity.Masterwork));
            Assert.Empty(kit.Issues);

            kit.Effect("<Effect type=\"artifact_craft\" bonusPrices=\"5 6\"/>");
            Assert.Contains(kit.Issues, issue => issue.Message.Contains("bonusPrices"));
        }

        [Fact]
        public void EffectOpensThePagesWithItsPricesOrSkips()
        {
            var kit = new ScriptTestKit();
            var effect = kit.Effect("<Effect type=\"artifact_craft\"/>")!;
            var context = kit.Context();
            Assert.False(effect.Apply(context).Applied);

            context.Artifacts = Service();
            Assert.False(effect.Apply(context).Applied);

            ArtifactCraftPrices? passed = null;
            context.OpenArtifactCraft = (_, prices) =>
            {
                passed = prices;
                return true;
            };
            Assert.True(effect.Apply(context).Applied);
            Assert.Equal(2500, passed!.BasePrice(ArtifactRarity.Common));
        }
    }
}
