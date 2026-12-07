using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using LOA.Systems.Decisions;
using LOA.Systems.Events;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    public sealed class RoadAndResearchTests
    {
        private static readonly Lazy<ContentSet> Shipped = new Lazy<ContentSet>(() =>
            new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) }));

        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeContractWorld _world = new FakeContractWorld();
        private readonly FakePartyWorld _parties = new FakePartyWorld();
        private readonly ContractState _state = new ContractState();
        private readonly EventState _queue = new EventState();
        private readonly SpawnRegistry _registry = new SpawnRegistry();
        private readonly ContractService _contracts;
        private readonly EventService _events;

        public RoadAndResearchTests()
        {
            var set = Shipped.Value;
            var spawner = new PartySpawner(_registry, set.Spawns, _parties, new SeededRandom(17), _kit.Clock);
            _events = new EventService(set.Events, set.EventCategories, _queue, new SeededRandom(9), _kit.Clock, Context);
            _contracts = new ContractService(_state, set.Contracts, _world, new FakeContractJournal(), spawner,
                new PrestigeStore(), _kit.Modifiers, new SeededRandom(23), _kit.Clock, null, Context);
            _registry.Ended += _contracts.OnSpawnEnded;
            _state.Ended += end => _queue.RemoveOwnedBy(end.Contract.SpawnOwner);
            _kit.World.Heroes.Add("notable_1");
            _parties.Clans.UnionWith(new[] { "mountain_bandits", "steppe_bandits" });
            _parties.Templates["mountain_bandits_template"] = _parties.Templates["looters_template"];
            _parties.Templates["steppe_bandits_template"] = _parties.Templates["looters_template"];
            foreach (var town in new[] { "town_b", "town_c", "town_d", "town_e" })
            {
                _world.Notables[town] = new List<string>();
                _world.Positions[town] = new MapPoint(30 * _world.Notables.Count, 0);
                _world.Cultures[town] = town == "town_e" ? "town_c" : town;
            }
        }

        private ScriptContext Context(string source)
        {
            var context = _kit.Context(source);
            context.Events = _events;
            context.EndContract = (id, outcome) => _contracts.End(id, outcome);
            context.ContractAction = (owner, action) => _contracts.RunAction(owner, action);
            return context;
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, false)]
        [InlineData(false, true)]
        public void VillageDefenceResolvesForVictoryDefeatOrTimeout(bool win, bool timeout)
        {
            var result = _contracts.StartDirect("loa:stop_village_raid", 1, "town_a");
            Assert.True(result.Ok, result.Error);
            var active = result.Contract!;
            var raider = Assert.Single(active.PartyIds);
            Assert.Equal((active.TargetId, (bool?)null), Assert.Single(_world.RaidChanges));

            if (timeout)
            {
                _kit.Clock.Now = active.DueDay;
                _contracts.DailyTick();
            }
            else
            {
                _contracts.OnBattleResult(new[] { raider }, win);
            }

            Assert.Equal((active.TargetId, (bool?)!win), _world.RaidChanges.Last());
            Assert.Equal(win, _world.Gold > 0);
            Assert.Empty(_state.Active);
            Assert.Empty(_registry.Records);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void APartyThatCatchesTheTravellerForcesAChoice(bool fight)
        {
            var result = _contracts.StartDirect("loa:escort_person", 1, "town_a");
            Assert.True(result.Ok, result.Error);
            var active = result.Contract!;
            var cover = Assert.IsType<PendingEvent>(_events.NextDue("town_a"));
            Assert.NotNull(_events.Resolve(cover, "refuse"));
            Assert.Equal(PursuitStage.Following, active.Pursuit);
            var hunter = Assert.Single(active.PartyIds);
            _world.PartyPositions[hunter] = _world.PlayerPosition!.Value;
            _contracts.TickPursuits();
            _contracts.TickPursuits();
            Assert.Equal(PursuitStage.Confronting, active.Pursuit);
            Assert.Equal(0, _contracts.OnArrived(active.TargetId));
            var roundTrip = new ContractState();
            Assert.Equal(0, roundTrip.Load(_state.Save()));
            Assert.Equal(PursuitStage.Confronting, Assert.Single(roundTrip.Active).Pursuit);

            var demand = Assert.IsType<PendingEvent>(_events.NextDue(null));
            Assert.Equal("loa:traveller_bounty_demand", demand.Template.Id);
            Assert.NotNull(_events.Resolve(demand, fight ? "fight" : "surrender"));
            if (fight)
            {
                Assert.Equal(PursuitStage.Fighting, active.Pursuit);
                _contracts.OnBattleResult(new[] { hunter }, won: true);
                Assert.Equal(1, _contracts.OnArrived(active.TargetId));
            }

            Assert.Equal(fight, _world.Gold > 0);
            Assert.Empty(_world.Vips);
            Assert.Empty(_state.Active);
        }

        [Fact]
        public void ScholarStopsAreDifferentCulturesAndOnlyTheReturnCompletesTheTour()
        {
            _kit.World.Gold["main_hero"] = 800;
            var result = _contracts.StartDirect("loa:scholar_cultural_tour", 2, "town_a");
            Assert.True(result.Ok, result.Error);
            var active = result.Contract!;
            Assert.Equal(3, active.Itinerary.Select(stop => _world.Cultures[stop]).Distinct().Count());
            Assert.Equal(0, _contracts.OnArrived(active.TownId));
            Assert.Null(_events.NextDue(active.TownId));

            foreach (var town in active.Itinerary)
            {
                _world.PlayerSettlementId = town;
                var stop = Assert.IsType<PendingEvent>(_events.NextDue(town));
                Assert.True(_events.BeginDisplay(stop, town));
                Assert.NotNull(_events.Resolve(stop, "pay"));
            }

            Assert.Equal(200, _kit.World.GetGold("main_hero"));
            Assert.Equal(3, active.Defeated);
            var roundTrip = new ContractState();
            Assert.Equal(0, roundTrip.Load(_state.Save()));
            Assert.Equal(active.Itinerary, Assert.Single(roundTrip.Active).Itinerary);
            Assert.Equal(1, _contracts.OnArrived(active.TownId));
            Assert.Empty(_state.Active);
        }

        [Fact]
        public void PetNamesAndMissingDogsAreSaveableAndReversible()
        {
            var state = new PetState();
            Assert.False(state.Adopt("dog", "<invalid>"));
            Assert.False(state.Adopt("dog", " "));
            Assert.True(state.Adopt("dog", "  Rook  "));
            Assert.False(state.Adopt("cat", "Ash"));
            Assert.True(state.ChangeDogState("missing"));
            var loaded = new PetState();
            loaded.Load(state.Save());
            Assert.True(loaded.Is("dog_missing"));
            Assert.Equal("Rook", loaded.Name);
            Assert.True(loaded.ChangeDogState("return"));
            Assert.True(loaded.Is("dog"));
            Assert.True(loaded.ChangeDogState("missing"));
            Assert.True(loaded.ChangeDogState("leave"));
            Assert.True(loaded.Is("none"));
        }
    }
}
