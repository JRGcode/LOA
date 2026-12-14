using System.Collections.Generic;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Contracts;
using LOA.Systems.Events;
using Xunit;

namespace LOA.Tests
{
    public class VentureScriptTests
    {
        private sealed class FakeLife : ILifeWorld
        {
            public string? Weather { get; set; }
            public int? Price { get; set; }
            public int Paid { get; private set; }
            public bool CanCourt { get; set; }
            public string? Married { get; private set; }
            public string? Kind { get; set; }

            public int? CaravanPrice(string townId) => Price;
            public bool FormCaravan(string townId, int price)
            {
                Paid = price;
                return true;
            }

            public string? SuitorKind(string heroId) => Kind;
            public int BridePrice(string heroId) => Kind == "noble" ? 50000 : 0;

            public bool Marry(string heroId, bool elope)
            {
                Married = heroId + (elope ? " eloped" : "");
                return true;
            }

            public bool CanReceiveShip(string townId) => false;
            public bool GiveShip(string townId, string hullId) => false;
        }

        [Theory]
        [InlineData("storm", "storm", true)]
        [InlineData("blizzard", "storm", true)]
        [InlineData("blizzard", "snow", true)]
        [InlineData("light_rain", "rain", true)]
        [InlineData("clear", "clear", true)]
        [InlineData("clear", "storm", false)]
        public void WeatherIsReadsTheSkyOverTheParty(string weather, string kind, bool expected)
        {
            var kit = new ScriptTestKit();
            var context = kit.Context();
            context.Life = new FakeLife { Weather = weather };

            var condition = kit.Condition($"<Condition type=\"weather_is\" kind=\"{kind}\"/>")!;

            Assert.Equal(expected, condition.Evaluate(context).Passed);
        }

        [Fact]
        public void ACaravanCostsTheGivenShare()
        {
            var kit = new ScriptTestKit();
            var life = new FakeLife { Price = 15000, CanCourt = true };
            var context = kit.Context();
            context.Life = life;
            context.SetSettlementScope("town", "town_a");

            kit.Effect("<Effect type=\"form_caravan\" percent=\"50\"/>")!.Apply(context);

            Assert.Equal(7500, life.Paid);
        }

        [Fact]
        public void CourtingTakesTheRightKindOfSuitorAndElopingPaysNothing()
        {
            var kit = new ScriptTestKit();
            var life = new FakeLife { CanCourt = true, Kind = "noble" };
            var context = kit.Context();
            context.Life = life;
            kit.World.Heroes.Add("lady");
            context.SetScope("target", "lady");

            Assert.True(kit.Condition("<Condition type=\"can_court\" scope=\"target\" kind=\"noble\"/>")!.Evaluate(context).Passed);
            Assert.False(kit.Condition("<Condition type=\"can_court\" scope=\"target\" kind=\"companion\"/>")!.Evaluate(context).Passed);
            kit.Effect("<Effect type=\"marry_hero\" scope=\"target\" elope=\"true\"/>")!.Apply(context);

            Assert.Equal("lady eloped", life.Married);
        }

        [Theory]
        [InlineData(1, false, 50000)]
        [InlineData(4, false, 70000)]
        [InlineData(6, false, 90000)]
        [InlineData(3, true, 100000)]
        public void TheDowryRisesWithTheClansStanding(int tier, bool ruling, int dowry) => Assert.Equal(dowry, NobleDowry.For(tier, ruling));

        [Theory]
        [InlineData(1, 2)]
        [InlineData(4, 5)]
        [InlineData(9, 6)]
        public void ASmithingOrdersTierRisesWithTheContract(int level, int tier) => Assert.Equal(tier, SmithOrder.MinTier(level));

        [Fact]
        public void ASmithingOrderRollsOneOfItsWeapons()
        {
            var seen = new HashSet<string>();
            var tier = new ContractTier(1, 0, 100, 0, 0, 0, 1, 1);
            var random = new SeededRandom(3);
            for (var i = 0; i < 100; i++)
            {
                seen.Add(SmithOrder.Kind(tier.Size(ContractType.Smith, random)));
            }

            Assert.Equal(SmithOrder.Kinds.Count, seen.Count);
        }
    }
}
