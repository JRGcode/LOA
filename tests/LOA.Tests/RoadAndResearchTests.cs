using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using LOA.Systems.Artifacts;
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
        private ArtifactService? _artifacts;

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
            _parties.Templates["mountain_bandits_template"] = new List<SpawnTroop>
            {
                new SpawnTroop("looter", 3),
                new SpawnTroop("bandit_chief", 1),
            };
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
            context.Artifacts = _artifacts;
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

        [Theory]
        [InlineData(true, ArtifactRarity.Masterwork)]
        [InlineData(false, ArtifactRarity.Famed)]
        public void ScholarOnlyGrantsOneArtifactOnReturnAndSavesItsReceipt(bool exceptional, ArtifactRarity rarity)
        {
            var content = Shipped.Value;
            _artifacts = new ArtifactService(new ArtifactState(), content.ArtifactTypes, content.Artifacts, content.ArtifactNames,
                _kit.World, null, _kit.Modifiers, null, new SeededRandom(17), _kit.Clock, null, true, LoaServices.DefaultDaysInYear);
            _kit.World.Gold["main_hero"] = 800;
            var result = _contracts.StartDirect("loa:scholar_cultural_tour", 2, "town_a");
            Assert.True(result.Ok, result.Error);
            var active = result.Contract!;
            Assert.Equal(3, active.Itinerary.Select(stop => _world.Cultures[stop]).Distinct().Count());
            Assert.Equal(0, _contracts.OnArrived(active.TownId));
            Assert.Empty(_artifacts.Owned);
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
            if (!exceptional)
            {
                _kit.Clock.Now = active.DueDay - 1;
            }

            Assert.Equal(1, _contracts.OnArrived(active.TownId));
            Assert.Equal(0, _contracts.OnArrived(active.TownId));
            var artifact = Assert.Single(_artifacts.Owned);
            Assert.Equal(rarity, artifact.Rarity);
            Assert.Equal(0, roundTrip.Load(_state.Save()));
            Assert.Equal((artifact.Id, active.GiverId), Assert.Single(roundTrip.ScholarReceipts));
            roundTrip.AcknowledgeScholarReceipt(artifact.Id);
            Assert.Empty(roundTrip.ScholarReceipts);
            Assert.Empty(_state.Active);
        }

        [Fact]
        public void RaidersAreAsNumerousAsTheVillagesDefenders()
        {
            foreach (var village in _world.Villages["town_a"])
            {
                _world.Defenders[village] = 137;
            }

            var result = _contracts.StartDirect("loa:stop_village_raid", 1, "town_a");

            Assert.True(result.Ok, result.Error);
            Assert.Equal(137, _parties.Created.Last().Troops.Sum(t => t.Value));
        }

        [Fact]
        public void HigherRaidTiersSpawnMoreTroopsAndLootingEndsTheContractEarly()
        {
            var sizes = new List<int>();
            foreach (var tier in new[] { 1, 3, 5 })
            {
                var result = _contracts.StartDirect("loa:stop_village_raid", tier, "town_a");
                Assert.True(result.Ok, result.Error);
                var contract = result.Contract!;
                sizes.Add(_parties.Created.Last().Troops.Sum(t => t.Value));
                var raider = Assert.Single(contract.PartyIds);
                _contracts.OnContractVillageLooted(contract.TargetId, "another_party");
                Assert.Same(contract, Assert.Single(_state.Active));
                _contracts.OnContractVillageLooted(contract.TargetId, raider);
                Assert.Empty(_state.Active);
                Assert.Equal((contract.TargetId, (bool?)true), _world.RaidChanges.Last());
            }

            Assert.True(sizes[1] >= 54);
            Assert.True(sizes[1] > sizes[0]);
            Assert.True(sizes[2] > sizes[1]);
            Assert.Equal(0, _world.Gold);
        }

        [Fact]
        public void HostageCommandReportsTheVillaAvailabilityFailure()
        {
            _world.Criminals.Add("notable_1");
            var result = _contracts.StartDirect("loa:village_hostage", 3, "town_a");
            Assert.False(result.Ok);
            Assert.Contains("StoryMode villa controller", result.Error);
        }

        [Fact]
        public void PirateBountiesRequireWarSailsAndAnOwnedShip()
        {
            _world.Pirates.Add("pirate_1");
            _world.Lords["town_a"] = "lord_1";
            Assert.False(_contracts.StartDirect("loa:pirate_bounty", 3, "town_a").Ok);
            _world.NavalContractsAvailable = true;
            Assert.False(_contracts.StartDirect("loa:pirate_bounty", 3, "town_a").Ok);
            _world.HasBoat = true;
            var result = _contracts.StartDirect("loa:pirate_bounty", 3, "town_a");
            Assert.True(result.Ok, result.Error);
            Assert.Equal("pirate_1", result.Contract!.TargetId);
            _contracts.OnPirateDefeated("wrong_crew");
            Assert.Single(_state.Active);
            _contracts.OnPirateDefeated("pirate_1");
            Assert.Empty(_state.Active);
            Assert.True(_world.Gold > 0);
        }

        [Fact]
        public void APartyBountyNamesAPartyAlreadyOnTheMapAndPaysWhenItIsDefeated()
        {
            _world.Lords["town_a"] = "lord_1";
            Assert.False(_contracts.StartDirect("loa:party_bounty", 1, "town_a").Ok);

            _world.BountyParties.Add("deserters_1");
            var result = _contracts.StartDirect("loa:party_bounty", 1, "town_a");
            Assert.True(result.Ok, result.Error);
            Assert.Equal("deserters_1", result.Contract!.TargetId);
            Assert.Empty(result.Contract.PartyIds); // nothing is spawned: the party was already on the map

            _contracts.OnPirateDefeated("someone_else");
            Assert.Single(_state.Active);
            _contracts.OnPirateDefeated("deserters_1");
            Assert.Empty(_state.Active);
            Assert.True(_world.Gold > 0);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void VillageRescueNeedsItsClueAndResolvesFromTheVilla(bool won)
        {
            _world.Criminals.Add("notable_1");
            _world.VillaTutorialAvailable = true;
            var result = _contracts.StartDirect("loa:village_hostage", 3, "town_a");
            Assert.True(result.Ok, result.Error);
            var active = result.Contract!;
            Assert.Null(_contracts.VillageRescueAt(active.TargetId));
            _world.PlayerSettlementId = active.TargetId;
            var clue = Assert.IsType<PendingEvent>(_events.NextDue(active.TargetId));
            Assert.True(_events.BeginDisplay(clue, active.TargetId));
            Assert.NotNull(_events.Resolve(clue, "ready"));
            Assert.Same(active, _contracts.VillageRescueAt(active.TargetId));
            var roundTrip = new ContractState();
            Assert.Equal(0, roundTrip.Load(_state.Save()));
            Assert.Equal(active.TargetId, Assert.Single(roundTrip.Active).FieldObjective);
            _contracts.CompleteVilla(active.Id, won);
            Assert.Empty(_state.Active);
            Assert.Equal(won, _world.Gold > 0);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void KeepContractOnlyPaysForItsNamedPrisonersBreakout(bool escapedWithPlayer)
        {
            _world.Criminals.Add("notable_1");
            _world.Captives.Add(("keep", "hostage"));
            _world.Positions.Add("keep", new MapPoint(3, 5));
            var result = _contracts.StartDirect("loa:keep_prison_break", 4, "town_a");
            Assert.True(result.Ok, result.Error);
            Assert.Equal("hostage", result.Contract!.FieldObjective);
            _contracts.OnBreakoutReleased("other", nativeEscape: true);
            Assert.Single(_state.Active);
            _contracts.OnBreakoutReleased("hostage", nativeEscape: escapedWithPlayer);
            Assert.Empty(_state.Active);
            Assert.Equal(escapedWithPlayer, _world.Gold > 0);
        }

        [Theory]
        [InlineData("loa:keep_prison_break")]
        [InlineData("loa:pirate_bounty")]
        public void NewContractTiersRaiseArtifactAndRarityOdds(string id)
        {
            var template = _contracts.Template(id)!;
            Assert.Equal(new[] { 3, 4, 5 }, template.Tiers.Select(t => t.Level));
            var first = template.Tiers[0];
            Assert.True(first.ArtifactChance > 0f);
            foreach (var next in template.Tiers.Skip(1))
            {
                Assert.True(next.ArtifactChance > first.ArtifactChance);
                Assert.True(next.FamedChance > first.FamedChance);
                Assert.True(next.MasterworkChance > first.MasterworkChance);
                first = next;
            }
        }

        [Fact]
        public void SeaTravelHasFifteenDilemmas()
        {
            Assert.Equal(15, Shipped.Value.Events.Entries.Count(e => e.Value.Trigger == EventTriggers.SeaTravel));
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
