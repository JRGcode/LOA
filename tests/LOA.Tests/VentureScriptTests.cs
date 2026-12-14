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

            public int? CaravanPrice(string townId) => Price;
            public bool FormCaravan(string townId, int price)
            {
                Paid = price;
                return true;
            }

            public bool MarryCommoner(string townId)
            {
                Married = townId;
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
        public void ACaravanCostsTheGivenShareAndAWeddingHappensInTheScopedTown()
        {
            var kit = new ScriptTestKit();
            var life = new FakeLife { Price = 15000, CanCourt = true };
            var context = kit.Context();
            context.Life = life;
            context.SetSettlementScope("town", "town_a");

            kit.Effect("<Effect type=\"form_caravan\" percent=\"50\"/>")!.Apply(context);
            kit.Effect("<Effect type=\"marry_commoner\"/>")!.Apply(context);

            Assert.Equal(7500, life.Paid);
            Assert.Equal("town_a", life.Married);
        }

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
