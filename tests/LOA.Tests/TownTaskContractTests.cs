using System;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using LOA.Systems.Events;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    public sealed class TownTaskContractTests
    {
        private static readonly Lazy<ContentSet> Shipped = new Lazy<ContentSet>(() =>
            new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) }));

        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeContractWorld _world = new FakeContractWorld();
        private readonly FakeHeroWorld _heroes = new FakeHeroWorld();
        private readonly FakeSettlementWorld _settlements = new FakeSettlementWorld();
        private readonly FakePartyWorld _parties = new FakePartyWorld();
        private readonly ContractState _contracts = new ContractState();
        private readonly EventState _queue = new EventState();
        private readonly FakeContractJournal _journal = new FakeContractJournal();
        private readonly ScriptedRandom _eventRandom = new ScriptedRandom();
        private readonly PrestigeStore _prestige = new PrestigeStore();
        private readonly ContractService _service;
        private readonly EventService _events;
        private bool _eventsEnabled = true;

        public TownTaskContractTests()
        {
            var set = Shipped.Value;
            var spawner = new PartySpawner(new SpawnRegistry(), set.Spawns, _parties, new SeededRandom(17), _kit.Clock);
            _events = new EventService(set.Events, set.EventCategories, _queue, _eventRandom, _kit.Clock, Context);
            _service = new ContractService(_contracts, set.Contracts, _world, _journal, spawner, _prestige, _kit.Modifiers,
                new SeededRandom(23), _kit.Clock, "loa:legitimist", Context);
            _contracts.Ended += end => _queue.RemoveOwnedBy(end.Contract.SpawnOwner);
            _kit.World.Heroes.Add("notable_1");
            _kit.World.Skills["Charm"] = 80;
            _kit.World.Skills["Roguery"] = 80;
            _world.Criminals.Add("notable_1");
        }

        private ScriptContext Context(string source)
        {
            var context = _kit.Context(source);
            context.Events = _events;
            context.EventsEnabled = _eventsEnabled;
            context.Heroes = _heroes;
            context.Settlements = _settlements;
            context.EndContract = (id, outcome) => _service.End(id, outcome);
            return context;
        }

        [Theory]
        [InlineData("where_the_river_went", "Scouting", "loa:explorer")]
        [InlineData("fire_bell", "Tactics", "loa:mercenary")]
        [InlineData("missing_cut", "Roguery", "loa:brigand")]
        [InlineData("locked_granary", "Charm", "loa:legitimist")]
        [InlineData("unpaid_watch", "Leadership", "loa:mercenary")]
        [InlineData("fair_weight", "Trade", "loa:freebooter")]
        [InlineData("winter_ledger", "Steward", "loa:legitimist")]
        [InlineData("fever_ward", "Medicine", "loa:scholar")]
        [InlineData("cracked_sluice", "Engineering", "loa:scholar")]
        public void ShippedTownJobsCoverEachSkillAndCarryPurposeWeights(string id, string skill, string purpose)
        {
            var contract = Assert.IsType<ContractTemplate>(Shipped.Value.Contracts.Find("loa:town_" + id));
            Assert.Equal(ContractType.Task, contract.Type);
            Assert.Equal(ContractTarget.Town, contract.Target);
            Assert.Contains(purpose, contract.Purposes);
            var start = Assert.IsType<StartEventEffect>(Assert.Single(contract.OnAccept));
            var dilemma = Assert.IsType<EventTemplate>(Shipped.Value.Events.Find(start.EventId));
            Assert.Equal("town", dilemma.WaitForSettlement);
            Assert.Equal(EventTriggers.Followup, dilemma.Trigger);
            Assert.Equal(2, dilemma.Options.Count(option => option.Check?.Skill == skill));
            Assert.Single(dilemma.Options, option =>
                option.Id == "decline" && option.Check == null && option.ShowIf == null && option.ValidIf == null);
        }

        [Theory]
        [InlineData(0, ContractOutcome.Succeeded)]
        [InlineData(99, ContractOutcome.Failed)]
        public void TheTownCheckResolvesTheQuestOnceAtTheQuotedPay(int roll, ContractOutcome expected)
        {
            _kit.Modifiers.Add(new Modifier(StatKeys.ContractGoldBeatParties, 0.5f, ModifierKind.Percent, "test:combat", "Combat"));
            var opened = _service.StartDirect("loa:town_locked_granary", 1, "town_a");
            Assert.True(opened.Ok, opened.Error);
            var contract = opened.Contract!;
            Assert.Equal("town_a", contract.TargetId);
            Assert.Empty(contract.PartyIds);
            Assert.Empty(_parties.Parties);
            Assert.Contains(contract.Id, _journal.Open);
            Assert.Null(_events.NextDue(null));
            Assert.Null(_events.NextDue("another_town"));

            var pending = Assert.IsType<PendingEvent>(_events.NextDue("town_a"));
            Assert.Equal(contract.GiverId, pending.ActorHeroId);
            pending.KeepQueuedUntilResolved = true;
            Assert.True(_events.BeginDisplay(pending, "town_a"));
            Assert.Single(_queue.Queue);

            _eventRandom.Ints(roll);
            Assert.NotNull(_events.Resolve(pending, "pledge"));
            Assert.Null(_events.Resolve(pending, "pledge"));
            Assert.Empty(_queue.Queue);
            Assert.Empty(_contracts.Active);
            Assert.Empty(_journal.Open);
            Assert.Contains($"close:{contract.Id}:{expected}", _journal.Calls);
            Assert.Equal(expected == ContractOutcome.Succeeded ? contract.Gold : 0, _world.Gold);
            Assert.Equal(440, contract.Gold);
            Assert.Equal(expected == ContractOutcome.Succeeded ? contract.Relation : contract.FailRelation,
                _world.RelationWithPlayer(contract.GiverId));
            if (expected == ContractOutcome.Succeeded)
            {
                Assert.Equal(450, _kit.World.SkillXp[("main_hero", "Charm")]);
                Assert.Equal(12, _heroes.PlayerTraitXp["honor"]);
            }
            else
            {
                Assert.Empty(_kit.World.SkillXp);
                Assert.Empty(_heroes.PlayerTraitXp);
            }
        }

        [Fact]
        public void AQueuedTownMeetingSurvivesLoadingAndDecliningAJobCostsNothing()
        {
            var opened = _service.StartDirect("loa:town_missing_cut", 1, "town_a");
            Assert.True(opened.Ok, opened.Error);
            var contractId = opened.Contract!.Id;
            var first = Assert.IsType<PendingEvent>(_events.NextDue("town_a"));
            first.KeepQueuedUntilResolved = true;
            Assert.True(_events.BeginDisplay(first, "town_a"));

            _queue.Load(_queue.Save());
            _contracts.Load(_contracts.Save());
            Assert.Null(_events.NextDue("town_b"));
            var restored = Assert.IsType<PendingEvent>(_events.NextDue("town_a"));
            restored.KeepQueuedUntilResolved = true;
            Assert.True(_events.BeginDisplay(restored, "town_a"));
            Assert.NotNull(_events.Resolve(restored, "decline"));
            Assert.Empty(_contracts.Active);
            Assert.Empty(_queue.Queue);
            Assert.Empty(_world.CrimeChanges);
            Assert.Empty(_world.Relations);
            Assert.Equal(0, _world.Gold);
            Assert.Contains($"close:{contractId}:Cancelled", _journal.Calls);
        }

        [Theory]
        [InlineData("loa:castle_gate_counterweight", "castle_a", ContractTarget.Castle, 250)]
        [InlineData("loa:village_spoiled_seed", "village_1", ContractTarget.Village, 190)]
        public void FieldDilemmaWaitsForItsDestinationAndCanBeFunded(string templateId, string target, ContractTarget kind, int cost)
        {
            _world.Lords["town_a"] = "lord_a";
            _world.Villages["town_a"].Remove("village_2");
            _world.Castles["town_a"] = new System.Collections.Generic.List<string> { "castle_a" };
            _world.Positions["castle_a"] = new MapPoint(10, 10);
            var opened = _service.StartDirect(templateId, 1, "town_a");
            Assert.True(opened.Ok, opened.Error);
            Assert.Equal(target, opened.Contract!.TargetId);
            Assert.Equal(kind, Shipped.Value.Contracts.Find(templateId)!.Target);
            Assert.Null(_events.NextDue("town_a"));
            Assert.Null(_events.NextDue(null));

            var pending = Assert.IsType<PendingEvent>(_events.NextDue(target));
            pending.KeepQueuedUntilResolved = true;
            Assert.True(_events.BeginDisplay(pending, target));
            _kit.World.Gold["main_hero"] = cost;
            Assert.NotNull(_events.Resolve(pending, "fund"));
            Assert.Equal(0, _kit.World.GetGold("main_hero"));
            Assert.Equal(opened.Contract.Gold, _world.Gold);
            Assert.Empty(_contracts.Active);
            Assert.Empty(_queue.Queue);
        }

        [Fact]
        public void HighStarSmugglingTakesALongerRouteAndAddsMoreCrime()
        {
            for (var i = 1; i <= 12; i++)
            {
                _world.Notables["route_" + i] = new System.Collections.Generic.List<string>();
                _world.Positions["route_" + i] = new MapPoint(i * 10, 0);
            }

            _world.Kin["town_a"] = new System.Collections.Generic.List<string> { "route_1" };
            var low = _service.StartDirect("loa:smuggle_goods", 1, "town_a");
            var high = _service.StartDirect("loa:smuggle_goods", 3, "town_a");
            Assert.True(low.Ok, low.Error);
            Assert.True(high.Ok, high.Error);
            var lowDistance = _world.LandRouteDistance("town_a", low.Contract!.TargetId);
            var highDistance = _world.LandRouteDistance("town_a", high.Contract!.TargetId);
            Assert.True(highDistance > lowDistance);
            Assert.True(high.Contract.DueDay > low.Contract.DueDay);
            Assert.Equal(new[] { ("town_a", 5f), ("town_a", 15f) }, _world.CrimeChanges);
        }

        [Fact]
        public void DisablingDilemmasClosesAnOpenTaskAndPreventsAcceptance()
        {
            var opened = _service.StartDirect("loa:town_locked_granary", 1, "town_a");
            Assert.True(opened.Ok, opened.Error);
            _eventsEnabled = false;
            Assert.False(_service.StartDirect("loa:town_fire_bell", 1, "town_a").Ok);
            _service.DailyTick();
            Assert.Empty(_contracts.Active);
            Assert.Empty(_queue.Queue);
            Assert.Contains($"close:{opened.Contract!.Id}:Cancelled", _journal.Calls);
        }
    }
}
