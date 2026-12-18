using System;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using LOA.Systems.Events;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The quiet contracts, on LOA's shipped content: trade profit runs, army scouting, disguised contacts, house jobs and silent hideouts.</summary>
    public sealed class QuietContractTests : IDisposable
    {
        private static readonly Lazy<ContentSet> Shipped = new Lazy<ContentSet>(() =>
            new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) }));

        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeContractWorld _world = new FakeContractWorld();
        private readonly FakePartyWorld _parties = new FakePartyWorld();
        private readonly ContractState _contracts = new ContractState();
        private readonly EventState _queue = new EventState();
        private readonly FakeContractJournal _journal = new FakeContractJournal();
        private readonly ContractPack _pack = new ContractPack();
        private readonly ContractService _service;
        private readonly EventService _events;
        private readonly System.Collections.Generic.List<ContractEnd> _ends = new System.Collections.Generic.List<ContractEnd>();

        public QuietContractTests()
        {
            var set = Shipped.Value;
            var spawner = new PartySpawner(new SpawnRegistry(), set.Spawns, _parties, new SeededRandom(17), _kit.Clock);
            _events = new EventService(set.Events, set.EventCategories, _queue, new ScriptedRandom(), _kit.Clock, Context);
            _service = new ContractService(_contracts, set.Contracts, _world, _journal, spawner, new PrestigeStore(), _kit.Modifiers,
                new SeededRandom(23), _kit.Clock, null, Context);
            _contracts.Ended += end => _ends.Add(end);
            _contracts.Ended += end => _queue.RemoveOwnedBy(end.Contract.SpawnOwner);
            _world.Lords["town_a"] = "lord_a";
            _world.Criminals.Add("notable_1");
            _world.Notables["town_b"] = new System.Collections.Generic.List<string> { "notable_b" };
            _world.Positions["town_b"] = new MapPoint(20, 0);
        }

        public void Dispose() => _pack.Dispose();

        private ScriptContext Context(string source)
        {
            var context = _kit.Context(source);
            context.Events = _events;
            context.EventsEnabled = true;
            context.EndContract = (id, outcome) => _service.End(id, outcome);
            return context;
        }

        private ActiveContract Start(string id)
        {
            var result = _service.StartDirect(id, 1, "town_a");
            Assert.True(result.Ok, result.Error);
            return result.Contract!;
        }

        // Loading

        [Fact]
        public void TheShippedQuietContractsLoadAsTheirTypes()
        {
            var set = Shipped.Value.Contracts;
            Assert.Equal(ContractType.TradeProfit, set.Find("loa:trade_backer")!.Type);
            Assert.Equal(ContractType.ScoutArmy, set.Find("loa:scout_army")!.Type);
            Assert.Equal(ContractTarget.Lord, set.Find("loa:scout_army")!.Target);
            Assert.Equal(ContractType.Disguise, set.Find("loa:disguise_contact")!.Type);
            Assert.Equal(ContractTarget.OtherTown, set.Find("loa:disguise_contact")!.Target);
            Assert.Equal(ContractType.HouseJob, set.Find("loa:house_ledger")!.Type);
            Assert.Equal("loa:house_ledger_scene", set.Find("loa:house_ledger")!.StopEventId);
            Assert.True(set.Find("loa:clear_hideout_quiet")!.Quiet);
            Assert.False(set.Find("loa:clear_hideout")!.Quiet);
        }

        [Theory]
        [InlineData("type=\"trade_profit\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"scout_army\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"house_job\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        public void AQuietContractWithoutItsAmountOrSceneIsSkipped(string rest)
        {
            var set = _pack.Load("<Contract id=\"a:bad\" " + rest + "</Contract>");

            Assert.True(set.ErrorCount > 0);
            Assert.Null(set.Contracts.Find("a:bad"));
        }

        // Trade profit

        [Fact]
        public void TradeProfitCountsUpAndSucceedsAtTheAmount()
        {
            var contract = Start("loa:trade_backer");
            Assert.Equal(1500, contract.Parties);

            _service.OnTradeProfit(1000);
            Assert.Equal(1000, contract.Defeated);
            Assert.Empty(_ends);

            _service.OnTradeProfit(800);
            Assert.Equal(1500, contract.Defeated);
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
            Assert.True(_world.Gold > 0);
        }

        // Army scouting

        [Fact]
        public void ScoutingIsOnlyOfferedWhileAnArmyIsOut()
        {
            Assert.False(_service.StartDirect("loa:scout_army", 1, "town_a").Ok);

            _world.Armies["town_a"] = new System.Collections.Generic.List<string> { "lord_x" };
            _world.Recipients.Add("lord_x");
            Assert.Equal("lord_x", Start("loa:scout_army").TargetId);
        }

        [Fact]
        public void ScoutingCountsOnlyHoursInSightAndSucceeds()
        {
            _world.Armies["town_a"] = new System.Collections.Generic.List<string> { "lord_x" };
            _world.Recipients.Add("lord_x");
            var contract = Start("loa:scout_army");

            _service.OnScoutHour();
            Assert.Equal(0, contract.Defeated);

            _world.Shadowed.Add("lord_x");
            for (var hour = 0; hour < contract.Parties; hour++)
            {
                _service.OnScoutHour();
            }

            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void FightingTheArmyFailsScoutingAndItsBreakingUpCancelsIt()
        {
            _world.Armies["town_a"] = new System.Collections.Generic.List<string> { "lord_x", "lord_y" };
            _world.Recipients.Add("lord_x");
            _world.Recipients.Add("lord_y");
            var first = Start("loa:scout_army");

            Assert.Equal(0, _service.OnFoughtLords(new[] { "someone_else" }));
            Assert.Equal(1, _service.OnFoughtLords(new[] { first.TargetId }));
            Assert.Equal(ContractOutcome.Failed, _ends.Last().Outcome);

            var second = Start("loa:scout_army");
            _world.Armies["town_a"].Remove(second.TargetId);
            _service.OnScoutHour();
            Assert.Equal(ContractOutcome.Cancelled, _ends.Last().Outcome);
        }

        // Disguised contacts

        [Fact]
        public void ADisguisedContactNeedsTheMissionAndSucceedsOnceTheContactIsSet()
        {
            Assert.False(_service.StartDirect("loa:disguise_contact", 1, "town_a").Ok);

            _world.Disguise = true;
            var contract = Start("loa:disguise_contact");
            Assert.Equal("town_b", contract.TargetId);
            Assert.Same(contract, _service.DisguiseAt("town_b"));
            Assert.Null(_service.DisguiseAt("town_a"));

            Assert.Equal(0, _service.OnDisguiseOver());
            _world.Contacts.Add("town_b");
            Assert.Equal(1, _service.OnDisguiseOver());
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void ATownWithAContactIsNotOfferedForADisguisedContact()
        {
            _world.Disguise = true;
            _world.Contacts.Add("town_b");

            Assert.False(_service.StartDirect("loa:disguise_contact", 1, "town_a").Ok);
        }

        // House jobs

        [Fact]
        public void AHouseJobReservesAHouseQueuesItsSceneOnTheVisitAndReleasesIt()
        {
            Assert.False(_service.StartDirect("loa:house_ledger", 1, "town_a").Ok);

            _world.FreeHouses = 1;
            var contract = Start("loa:house_ledger");
            Assert.Equal("house:house_1", contract.Extra);
            Assert.Equal(("town_a", "house_1"), Assert.Single(_world.ReservedHouses));
            Assert.Equal("house_1", Assert.Single(_service.HouseJobsIn("town_a")).House);
            Assert.Empty(_service.VipIds());

            Assert.Null(_service.HouseJobWaiting("town_a", "house_2"));
            Assert.Same(contract, _service.HouseJobWaiting("town_a", "house_1"));
            Assert.False(_service.OnHouseVisited("town_a", "house_2"));
            Assert.Null(_events.NextDue("town_a"));
            Assert.False(_service.CanShowScene(contract, "loa:house_ledger_scene", "town_a"));
            Assert.True(_service.OnHouseVisited("town_a", "house_1"));
            Assert.True(_service.CanShowScene(contract, "loa:house_ledger_scene", "town_a"));
            Assert.False(_service.CanShowScene(contract, "loa:house_ledger_scene", "town_b"));
            Assert.Null(_service.HouseJobWaiting("town_a", "house_1"));
            Assert.False(_service.OnHouseVisited("town_a", "house_1"));
            Assert.Same(contract, _service.HouseJobIn("town_a", "house_1"));
            var scene = Assert.IsType<PendingEvent>(_events.NextDue("town_a"));
            Assert.Equal("loa:house_ledger_scene", scene.Template.Id);

            // A counted visit whose scene left the queue without settling the job queues it again on the next visit.
            Assert.True(_events.BeginDisplay(scene, "town_a"));
            Assert.Null(_events.NextDue("town_a"));
            Assert.True(_service.OnHouseVisited("town_a", "house_1"));
            Assert.False(_service.OnHouseVisited("town_a", "house_1"));
            Assert.Equal("loa:house_ledger_scene", Assert.IsType<PendingEvent>(_events.NextDue("town_a")).Template.Id);

            Assert.True(_service.End(contract.Id, ContractOutcome.Failed));
            Assert.Empty(_world.ReservedHouses);
            Assert.Equal(1, _world.FreeHouses);
            Assert.Null(contract.Extra);
        }

        [Fact]
        public void AHouseJobSurvivesASaveWithItsHouse()
        {
            _world.FreeHouses = 1;
            var contract = Start("loa:house_debtor");

            var restored = new ContractState();
            Assert.Equal(0, restored.Load(_contracts.Save()));

            Assert.Equal("house:house_1", restored.Active.Single(c => c.Id == contract.Id).Extra);
        }

        // Silent hideouts

        [Theory]
        [InlineData(true, 1200)]
        [InlineData(false, 800)]
        public void AQuietHideoutPaysExtraOnlyForTheNightApproach(bool quiet, int gold)
        {
            _world.Hideouts.Add("hideout_near");
            _world.Positions["hideout_near"] = new MapPoint(30, 0);
            Start("loa:clear_hideout_quiet");

            _service.OnHideoutWon("hideout_near", quiet);

            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
            Assert.Equal(gold, _world.Gold);
        }
    }
}
