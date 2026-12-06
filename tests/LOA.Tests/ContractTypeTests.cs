using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>C10: the escort and missive types, ambushes and scout reports.</summary>
    public class ContractTypeTests : IDisposable
    {
        private const string Spawns = ContractPack.Raiders + "\n"
            + "<Spawn id=\"a:caravan\" allegiance=\"faction\" behaviour=\"travel\" strength=\"0.3\" min=\"5\" max=\"20\" lifetime=\"10\" name=\"{=a_c}Caravan\"/>\n"
            + "<Spawn id=\"a:ambush\" behaviour=\"hunt\" template=\"looters_template\" strength=\"0.5\" min=\"5\" max=\"20\" lifetime=\"3\" tracked=\"true\" name=\"{=a_a}Ambush\"/>";

        private const string Escort = "<Contract id=\"a:escort\" type=\"escort\" spawn=\"a:caravan\" days=\"8\" title=\"{=a_t}To {TARGET}\" description=\"{=a_d}D\">"
            + "<Tier level=\"1\" gold=\"500\" prestige=\"40\" relation=\"5\" failRelation=\"-5\"/></Contract>";

        private const string Missive = "<Contract id=\"a:missive\" type=\"missive\" days=\"10\" reportDays=\"3\" title=\"{=a_t}For {LORD}\" description=\"{=a_d}D\">"
            + "<Ambush spawn=\"a:ambush\" chance=\"1\"/>"
            + "<Tier level=\"1\" gold=\"400\" prestige=\"60\" relation=\"6\" failRelation=\"-6\"/></Contract>";

        private const string Bounty = "<Contract id=\"a:bounty\" type=\"beat_parties\" spawn=\"a:raiders\" target=\"town\" reportDays=\"2\" days=\"10\" title=\"{=a_t}T\" description=\"{=a_d}D\">"
            + "<Ambush spawn=\"a:ambush\" chance=\"1\"/>"
            + "<Tier level=\"1\" gold=\"900\" parties=\"1\"/></Contract>";

        private readonly ContractPack _pack = new ContractPack();
        private readonly FakePartyWorld _parties = new FakePartyWorld();
        private readonly FakeContractWorld _world = new FakeContractWorld();
        private readonly FakeContractJournal _journal = new FakeContractJournal();
        private readonly FakeClock _clock = new FakeClock();
        private readonly SpawnRegistry _registry = new SpawnRegistry();
        private readonly ContractState _state = new ContractState();
        private readonly PrestigeStore _prestige = new PrestigeStore();
        private readonly ModifierService _modifiers;
        private readonly List<ContractEnd> _ends = new List<ContractEnd>();
        private ContentSet _set = null!;
        private int _seed = 5;
        private bool _counting = true;

        public ContractTypeTests()
        {
            _modifiers = new ModifierService(_clock);
            _state.Ended += e => _ends.Add(e);
            _registry.Ended += (r, reason) =>
            {
                if (_counting)
                {
                    Service().OnSpawnEnded(r, reason);
                }
            };

            // Three towns: town_b is near town_a, town_c far away.
            _world.Notables["town_b"] = new List<string> { "notable_b" };
            _world.Notables["town_c"] = new List<string> { "notable_c" };
            _world.Positions["town_b"] = new MapPoint(20, 0);
            _world.Positions["town_c"] = new MapPoint(400, 0);
            _parties.Settlements["town_b"] = new MapPoint(20, 0);
            _parties.Settlements["town_c"] = new MapPoint(400, 0);
            _parties.CultureTroops["town_a"] = new List<SpawnTroop> { new SpawnTroop("looter", 1) };
        }

        public void Dispose() => _pack.Dispose();

        private void Use(string body)
        {
            _set = _pack.Load(body, Spawns);
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
        }

        private PartySpawner Spawner() => new PartySpawner(_registry, _set.Spawns, _parties, new SeededRandom(11), _clock);

        private ContractService Service() =>
            new ContractService(_state, _set.Contracts, _world, _journal, Spawner(), _prestige, _modifiers, new SeededRandom(_seed++), _clock, null);

        private ActiveContract Start(string id)
        {
            var result = Service().StartDirect(id, 1, "town_a");
            Assert.True(result.Ok, result.Error);
            return result.Contract!;
        }

        private void Lords()
        {
            _world.Recipients.AddRange(new[] { "lord_near", "lord_far" });
            _world.HeroPositions["lord_near"] = new MapPoint(10, 10);
            _world.HeroPositions["lord_far"] = new MapPoint(-390, 0);
        }

        // Loading

        [Fact]
        public void TheNewTypesAndOptionsLoad()
        {
            Use(Escort + "\n" + Missive + "\n" + Bounty);

            var escort = _set.Contracts.Find("a:escort")!;
            Assert.Equal(ContractType.Escort, escort.Type);
            Assert.Equal(ContractTarget.OtherTown, escort.Target);
            Assert.True(escort.SpawnsParties);
            Assert.False(escort.BeatsParties);
            Assert.Null(escort.AmbushSpawnId);
            Assert.Equal(1, escort.Tier(1)!.MinParties);

            var missive = _set.Contracts.Find("a:missive")!;
            Assert.Equal(ContractType.Missive, missive.Type);
            Assert.Equal(ContractTarget.Lord, missive.Target);
            Assert.True(string.IsNullOrEmpty(missive.SpawnId));
            Assert.False(missive.SpawnsParties);
            Assert.Equal("a:ambush", missive.AmbushSpawnId);
            Assert.Equal(1f, missive.AmbushChance);
            Assert.Equal(3, missive.ReportDays);

            var bounty = _set.Contracts.Find("a:bounty")!;
            Assert.Equal(2, bounty.ReportDays);
            Assert.True(bounty.BeatsParties);
        }

        [Fact]
        public void AnAmbushDefaultsToAQuarterChance()
        {
            Use("<Contract id=\"a:e\" type=\"escort\" spawn=\"a:caravan\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Ambush spawn=\"a:ambush\"/><Tier level=\"1\" gold=\"1\"/></Contract>");

            Assert.Equal(ContractDefinitions.DefaultAmbushChance, _set.Contracts.Find("a:e")!.AmbushChance);
        }

        [Theory]
        [InlineData("type=\"escort\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"escort\" spawn=\"a:caravan\" target=\"town\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"escort\" spawn=\"a:caravan\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/>")]
        [InlineData("type=\"escort\" spawn=\"a:caravan\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" amount=\"2\"/>")]
        [InlineData("type=\"missive\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"missive\" item=\"item:grain\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"missive\" target=\"village\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"missive\" reportDays=\"31\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"missive\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Ambush/><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"missive\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Ambush spawn=\"a:ambush\" chance=\"0\"/><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"missive\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Ambush spawn=\"a:ambush\" odds=\"1\"/><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"missive\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Ambush spawn=\"a:ambush\"/><Ambush spawn=\"a:ambush\"/><Tier level=\"1\" gold=\"1\"/>")]
        [InlineData("type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Ambush spawn=\"a:raiders\"/><Tier level=\"1\" gold=\"1\" parties=\"1\"/>")]
        public void BadC10ContractsAreSkipped(string rest)
        {
            var set = _pack.Load("<Contract id=\"a:bad\" " + rest + "</Contract>", Spawns);

            Assert.Empty(set.Contracts.Entries);
            Assert.True(set.ErrorCount > 0);
        }

        // Escort

        [Fact]
        public void AnEscortGoesToANearbyTownThatIsntHostile()
        {
            Use(Escort);

            for (var i = 0; i < 20; i++)
            {
                var offer = Assert.Single(Service().Refresh("town_a"));
                Assert.NotEqual("town_a", offer.TargetId);
                Assert.Contains(offer.TargetId, new[] { "town_b", "town_c" });
                _state.ClearOffers();
            }

            _world.Hostile.Add("town_b");
            _world.Hostile.Add("town_c");
            Assert.Empty(Service().Refresh("town_a"));

            _world.Hostile.Clear();
            var held = Assert.Single(Service().Refresh("town_a"));
            _world.Hostile.Add(held.TargetId);
            Assert.Empty(Service().Board("town_a")); // the offer goes once its target turns hostile

            _world.Hostile.Clear();
            _world.Hostile.Add("town_a");
            Assert.Empty(Service().Refresh("town_a"));
        }

        [Fact]
        public void LongEscortsUseReachableTownsBeyondTheLocalPoolAndGetMoreTime()
        {
            Use(Escort.Replace("days=\"8\"", "days=\"8\" longRoutes=\"true\""));
            for (var i = 1; i <= 3; i++)
            {
                var name = "town_local_" + i;
                _world.Notables[name] = new List<string> { "notable_" + name };
                _world.Positions[name] = new MapPoint(25 + i * 10, 0);
                _parties.Settlements[name] = _world.Positions[name];
            }

            var targets = new HashSet<string>();
            for (var i = 0; i < 50; i++)
            {
                var offer = Assert.Single(Service().Refresh("town_a"));
                targets.Add(offer.TargetId);
                if (offer.TargetId == "town_c")
                {
                    var result = Service().Accept(offer.Id);
                    Assert.True(result.Ok, result.Error);
                    Assert.Equal(22d, result.Contract!.DueDay - result.Contract.StartDay);
                    var caravan = _registry.Find(Assert.Single(result.Contract.PartyIds))!;
                    Assert.Equal(result.Contract.DueDay + ContractService.PartyExtraDays, caravan.ExpiresDay);
                    break;
                }

                _state.ClearOffers();
            }

            Assert.Contains("town_c", targets);
            _world.BlockedRoutes.Add(("town_a", "town_c"));
            for (var i = 0; i < 20; i++)
            {
                _state.ClearOffers();
                Assert.NotEqual("town_c", Assert.Single(Service().Refresh("town_a")).TargetId);
            }
        }

        [Fact]
        public void AnEscortSpawnsOneCaravanTravellingToTheTarget()
        {
            Use(Escort);

            var contract = Start("a:escort");

            var record = _registry.Find(Assert.Single(contract.PartyIds))!;
            Assert.Equal("a:caravan", record.TemplateId);
            Assert.Equal(SpawnBehaviour.Travel, record.Behaviour);
            Assert.Equal(contract.TargetId, record.TargetSettlementId);
            Assert.Equal("town_a", Assert.Single(_parties.FactionCreated).Key);
            Assert.Equal(1, contract.Parties);
        }

        [Fact]
        public void AnEscortSucceedsWhenTheCaravanArrivesWithThePlayer()
        {
            Use(Escort);
            var contract = Start("a:escort");
            _world.PlayerPos = _world.Positions[contract.TargetId];

            Assert.True(Spawner().OnSettlementEntered(contract.PartyIds[0], contract.TargetId));

            var end = Assert.Single(_ends);
            Assert.Equal(ContractOutcome.Succeeded, end.Outcome);
            // Arrived at once: an exceptional success, 500 × 1.5.
            Assert.Equal(750, end.Gold);
        }

        [Fact]
        public void AnEscortFailsWhenTheCaravanArrivesAlone()
        {
            Use(Escort);
            var contract = Start("a:escort");
            _world.PlayerPos = new MapPoint(-300, -300);

            Spawner().OnSettlementEntered(contract.PartyIds[0], contract.TargetId);

            Assert.Equal(ContractOutcome.Failed, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void AnEscortFailsWhenTheCaravanIsDestroyed()
        {
            Use(Escort);
            var contract = Start("a:escort");

            Spawner().OnPartyDestroyed(contract.PartyIds[0]);

            Assert.Equal(ContractOutcome.Failed, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void TheEscortQuoteHasNoEnemyWithoutAnAmbush()
        {
            Use(Escort);
            var offer = Assert.Single(Service().Refresh("town_a"));

            Assert.Equal(0, Service().Quote(offer)!.EnemyMen);
        }

        // Ambushes

        [Fact]
        public void CaravanEscortUsesCaravanTroopsAndItsRaiderPursuesTheCaravanAfterLoad()
        {
            Use(Escort.Replace("<Tier", "<Ambush spawn=\"a:ambush\" chance=\"1\"/><Tier"));
            _parties.CaravanTroops["town_a"] = new List<SpawnTroop> { new SpawnTroop("caravan_guard", 1) };
            var contract = Start("a:escort");
            var caravan = Assert.Single(contract.PartyIds);
            var order = Assert.Single(_parties.FactionCreated).Value;
            Assert.Equal("caravan_guard", Assert.Single(order.Troops).Key);
            _parties.PlayerPosition = new MapPoint(200, 200);

            Service().DailyTick();

            var raider = contract.PartyIds.Single(id => id != caravan);
            Assert.Contains($"engage:{raider}:{caravan}", _parties.Orders);
            Assert.DoesNotContain($"engage:{raider}", _parties.Orders);
            Assert.True(_parties.Parties[raider].DistanceTo(_parties.Parties[caravan]) < 30);

            var saved = _registry.Save();
            Assert.Equal(0, _registry.Load(saved));
            Assert.Equal(caravan, _registry.Find(raider)!.TargetPartyId);
        }


        [Fact]
        public void AnAmbushSpawnsOnceAtATimeAndNeverCounts()
        {
            Use(Bounty);
            var contract = Start("a:bounty");
            var main = Assert.Single(contract.PartyIds);

            Service().DailyTick();
            Assert.Equal(2, contract.PartyIds.Count);
            var ambusher = contract.PartyIds.Single(id => id != main);
            Assert.Equal("a:ambush", _registry.Find(ambusher)!.TemplateId);

            // Only one ambusher at a time.
            Service().DailyTick();
            Assert.Equal(2, contract.PartyIds.Count);

            // Beating the ambusher doesn't count, and a new one may come.
            Spawner().OnPartyDestroyed(ambusher);
            Assert.Equal(0, contract.Defeated);
            Assert.Empty(_ends);
            Assert.Single(contract.PartyIds);
            Service().DailyTick();
            Assert.Equal(2, contract.PartyIds.Count);

            // Beating the main party wins and takes the ambusher off.
            Spawner().OnPartyDestroyed(main);
            Assert.Equal(ContractOutcome.Succeeded, Assert.Single(_ends).Outcome);
            Assert.Equal(0, _registry.OwnedBy(contract.SpawnOwner).Count(r => !r.Releasing));
        }

        [Fact]
        public void AnAmbushRollsItsChance()
        {
            Use("<Contract id=\"a:e\" type=\"escort\" spawn=\"a:caravan\" days=\"100\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Ambush spawn=\"a:ambush\" chance=\"0.2\"/><Tier level=\"1\" gold=\"1\"/></Contract>");
            var contract = Start("a:e");
            var caravan = contract.PartyIds[0];

            var hits = 0;
            for (var i = 0; i < 1000; i++)
            {
                Service().DailyTick();
                var ambusher = contract.PartyIds.FirstOrDefault(id => id != caravan);
                if (ambusher != null)
                {
                    hits++;
                    _counting = false;
                    _registry.End(ambusher, SpawnEndReason.Released);
                    contract.PartyIds.Remove(ambusher);
                    _counting = true;
                }
            }

            Assert.InRange(hits / 1000.0, 0.15, 0.25);
        }

        [Fact]
        public void ReconcileIgnoresAmbushers()
        {
            Use(Bounty);
            var contract = Start("a:bounty");
            var main = contract.PartyIds[0];
            Service().DailyTick();
            Assert.Equal(2, contract.PartyIds.Count);

            var (cancelled, _, _) = Service().Reconcile();
            Assert.Equal(0, cancelled);

            // The main party went missing in the save: only the ambusher is left, so the contract can't be won.
            _counting = false;
            _registry.End(main, SpawnEndReason.Released);
            _counting = true;

            (cancelled, _, _) = Service().Reconcile();
            Assert.Equal(1, cancelled);
        }

        // Scout reports

        [Theory]
        [InlineData(0, 2, false)]
        [InlineData(1, 2, false)]
        [InlineData(2, 2, true)]
        [InlineData(3, 2, false)]
        [InlineData(4, 2, true)]
        [InlineData(1, 1, true)]
        [InlineData(5, 0, false)]
        [InlineData(2.5, 2, true)] // ticks may fall mid-day: one report in each window
        [InlineData(3.5, 2, false)]
        public void ReportsComeEveryNDays(double elapsed, int every, bool due)
        {
            Assert.Equal(due, ContractService.ReportDue(10, 10 + elapsed, every));
        }

        [Fact]
        public void ScoutsReportWhereTheQuarryWasSeen()
        {
            Use(Bounty);
            var contract = Start("a:bounty");
            _world.PartyPositions[contract.PartyIds[0]] = new MapPoint(19, 1);

            // One report at the start (the party had no position yet), then every two days.
            Assert.DoesNotContain(_journal.Calls, c => c.StartsWith("sighted:", StringComparison.Ordinal));
            _clock.Now += 1;
            Service().DailyTick();
            Assert.DoesNotContain(_journal.Calls, c => c.StartsWith("sighted:", StringComparison.Ordinal));
            _clock.Now += 1;
            Service().DailyTick();
            Assert.Contains($"sighted:{contract.Id}:town_b", _journal.Calls);
            Assert.Null(_journal.SightedDirections.Last()); // right by the town: "near"
        }

        [Fact]
        public void ScoutsGiveTheDirectionFromTheTownWhenTheQuarryIsFarFromIt()
        {
            Use(Bounty);
            var contract = Start("a:bounty");
            _world.PartyPositions[contract.PartyIds[0]] = new MapPoint(14, 6);

            _clock.Now += 2;
            Service().DailyTick();

            Assert.Contains($"sighted:{contract.Id}:town_b", _journal.Calls);
            Assert.Equal(MapDirection.NorthWest, _journal.SightedDirections.Last());
        }

        [Theory]
        [InlineData(0, 10, MapDirection.North)]
        [InlineData(10, 10, MapDirection.NorthEast)]
        [InlineData(10, 0, MapDirection.East)]
        [InlineData(10, -10, MapDirection.SouthEast)]
        [InlineData(0, -10, MapDirection.South)]
        [InlineData(-10, -10, MapDirection.SouthWest)]
        [InlineData(-10, 0, MapDirection.West)]
        [InlineData(-10, 10, MapDirection.NorthWest)]
        [InlineData(-2, 10, MapDirection.North)] // within 22.5 degrees of north
        [InlineData(6, 10, MapDirection.NorthEast)]
        public void DirectionsFollowTheMapAxes(float dx, float dy, MapDirection expected)
        {
            Assert.Equal(expected, MapDirections.From(new MapPoint(100, 100), new MapPoint(100 + dx, 100 + dy)));
        }

        [Fact]
        public void APointCloseToTheTownHasNoDirection()
        {
            Assert.Null(MapDirections.From(new MapPoint(0, 0), new MapPoint(2, 2)));
            Assert.NotNull(MapDirections.From(new MapPoint(0, 0), new MapPoint(0, MapDirections.NearDistance)));
        }

        // Missive

        [Fact]
        public void AMissiveGoesToANearbyLordNotTheTownsOwn()
        {
            Use(Missive);
            Assert.Empty(Service().Refresh("town_a")); // no lords

            Lords();
            _world.Recipients.Add("lord_own");
            _world.HeroPositions["lord_own"] = new MapPoint(1, 1);
            _world.Lords["town_a"] = "lord_own";
            for (var i = 0; i < 20; i++)
            {
                var offer = Assert.Single(Service().Refresh("town_a"));
                Assert.NotEqual("lord_own", offer.TargetId);
                Assert.Contains(offer.TargetId, new[] { "lord_near", "lord_far" });
                _state.ClearOffers();
            }
        }

        [Fact]
        public void AMissiveSpawnsNothingAndReportsTheLordAtTheStart()
        {
            Use(Missive);
            Lords();
            _world.Recipients.Remove("lord_far");

            var contract = Start("a:missive");

            Assert.Equal("lord_near", contract.TargetId);
            Assert.Empty(contract.PartyIds);
            Assert.Equal(0, _registry.Count);
            Assert.Contains($"sighted:{contract.Id}:town_a", _journal.Calls);
        }

        [Fact]
        public void HandingOverTheMissiveSucceeds()
        {
            Use(Missive);
            Lords();
            var contract = Start("a:missive");

            var service = Service();
            Assert.Empty(service.MissivesFor("someone_else"));
            Assert.Equal(contract.Id, Assert.Single(service.MissivesFor(contract.TargetId)).Id);
            Assert.Null(service.HandOverMissive(contract.Id));

            var end = Assert.Single(_ends);
            Assert.Equal(ContractOutcome.Succeeded, end.Outcome);
            // Handed over at once: an exceptional success, 400 × 1.5.
            Assert.Equal(600, end.Gold);
            Assert.Empty(Service().MissivesFor(contract.TargetId));
            Assert.NotNull(Service().HandOverMissive(contract.Id));
        }

        [Fact]
        public void OnlyAMissiveCanBeHandedOver()
        {
            Use(Escort);
            var contract = Start("a:escort");

            Assert.NotNull(Service().HandOverMissive(contract.Id));
            Assert.Empty(_ends);
        }

        [Fact]
        public void AMissiveIsCancelledIfTheLordDies()
        {
            Use(Missive);
            Lords();
            var contract = Start("a:missive");
            _world.Dead.Add(contract.TargetId);

            Service().DailyTick();

            Assert.Equal(ContractOutcome.Cancelled, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void AMissiveIsNotCancelledByReconcile()
        {
            Use(Missive);
            Lords();
            Start("a:missive");

            var (cancelled, _, _) = Service().Reconcile();

            Assert.Equal(0, cancelled);
        }

        [Fact]
        public void AnAmbushOnAMissiveHuntsThePlayer()
        {
            Use(Missive);
            Lords();
            var contract = Start("a:missive");

            Service().DailyTick();

            var record = _registry.Find(Assert.Single(contract.PartyIds))!;
            Assert.Equal(SpawnBehaviour.Hunt, record.Behaviour);
            Assert.Empty(_ends);

            Spawner().OnPartyDestroyed(record.PartyId);
            Assert.Empty(_ends);
        }
    }
}
