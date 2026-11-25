using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using LOA.Systems.Prestige;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Writes spawn and contract content to a temp pack and loads it.</summary>
    internal sealed class ContractPack : IDisposable
    {
        public const string Raiders = "<Spawn id=\"a:raiders\" behaviour=\"patrol\" template=\"looters_template\" strength=\"0.5\" min=\"5\" max=\"40\" lifetime=\"3\" tracked=\"true\" name=\"{=a_r}Raiders\"/>";

        private readonly string _root = Path.Combine(Path.GetTempPath(), "loa_contract_tests_" + Guid.NewGuid().ToString("N"));

        /// <summary>Loads a contracts.xml whose body starts on line 3, with <see cref="Raiders"/> as the only spawn.</summary>
        public ContentSet Load(string body, string spawns = Raiders)
        {
            var source = new PackSource("ModA", Path.Combine(_root, "ModA", "ModuleData", "LOA"));
            Directory.CreateDirectory(source.Directory);
            File.WriteAllText(Path.Combine(source.Directory, PackManifest.FileName), "<LoaPack id=\"a\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(source.Directory, "spawns.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Spawns>\n" + spawns + "\n</Spawns>");
            File.WriteAllText(Path.Combine(source.Directory, "contracts.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Contracts>\n" + body + "\n</Contracts>");
            return new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { source });
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_root, true);
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>Towns, their notables and villages, and what the contracts did to the player.</summary>
    internal sealed class FakeContractWorld : IContractWorld
    {
        public Dictionary<string, List<string>> Notables { get; } = new Dictionary<string, List<string>>
        {
            ["town_a"] = new List<string> { "notable_1", "notable_2", "notable_3", "notable_4" },
        };

        public Dictionary<string, List<string>> Villages { get; } = new Dictionary<string, List<string>>
        {
            ["town_a"] = new List<string> { "village_1", "village_2" },
        };

        public HashSet<string> Dead { get; } = new HashSet<string>();

        public Dictionary<string, int> Relations { get; } = new Dictionary<string, int>();

        public Dictionary<string, MapPoint> Positions { get; } = new Dictionary<string, MapPoint>
        {
            ["village_1"] = new MapPoint(50, 50),
            ["village_2"] = new MapPoint(-50, 50),
        };

        public float Renown { get; set; }

        public int Gold { get; private set; }

        public bool IsTown(string settlementId) => Notables.ContainsKey(settlementId);

        public IReadOnlyList<string> TownNotables(string townId) => Notables.TryGetValue(townId, out var n) ? n : new List<string>();

        public IReadOnlyList<string> TownVillages(string townId) => Villages.TryGetValue(townId, out var v) ? v : new List<string>();

        public bool HeroAlive(string heroId) => !Dead.Contains(heroId) && Notables.Values.Any(n => n.Contains(heroId));

        public int RelationWithPlayer(string heroId) => Relations.TryGetValue(heroId, out var r) ? r : 0;

        public void ChangeRelationWithPlayer(string heroId, int change) => Relations[heroId] = RelationWithPlayer(heroId) + change;

        public float PlayerRenown => Renown;

        public int PlayerPartySize { get; set; } = 20;

        public void GivePlayerGold(int amount) => Gold += amount;

        public MapPoint? SettlementPosition(string settlementId) => Positions.TryGetValue(settlementId, out var p) ? p : (MapPoint?)null;
    }

    /// <summary>A quest log that records what it was told.</summary>
    internal sealed class FakeContractJournal : IContractJournal
    {
        public HashSet<string> Open { get; } = new HashSet<string>();

        public List<string> Calls { get; } = new List<string>();

        void IContractJournal.Open(ActiveContract contract, ContractTemplate? template)
        {
            Open.Add(contract.Id);
            Calls.Add("open:" + contract.Id);
        }

        public void Progress(ActiveContract contract) => Calls.Add($"progress:{contract.Id}:{contract.Defeated}");

        public void Close(ActiveContract contract, ContractOutcome outcome)
        {
            Open.Remove(contract.Id);
            Calls.Add($"close:{contract.Id}:{outcome}");
        }

        public IReadOnlyList<string> OpenIds() => Open.ToList();

        public void CloseOrphan(string contractId)
        {
            Open.Remove(contractId);
            Calls.Add("orphan:" + contractId);
        }
    }

    public class ContractDefinitionTests : IDisposable
    {
        private readonly ContractPack _pack = new ContractPack();

        public void Dispose() => _pack.Dispose();

        [Fact]
        public void AContractLoadsWithItsTiersAndDefaults()
        {
            var set = _pack.Load("<Contract id=\"a:clear\" type=\"clear_the_road\" spawn=\"a:raiders\" purposes=\"loa:mercenary\" title=\"{=a_t}Clear {VILLAGE}\" description=\"{=a_d}Go\">\n"
                + "  <Tier level=\"1\" gold=\"500\" prestige=\"40\" relation=\"5\" failRelation=\"-5\" parties=\"2\"/>\n"
                + "  <Tier level=\"2\" renown=\"100\" gold=\"900\" parties=\"2-3\"/>\n"
                + "</Contract>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var contract = set.Contracts.Find("a:clear")!;
            Assert.Equal(ContractType.ClearTheRoad, contract.Type);
            Assert.Equal("a:raiders", contract.SpawnId);
            Assert.Equal(ContractTemplate.DefaultWeight, contract.Weight);
            Assert.Equal(ContractTemplate.DefaultDays, contract.Days);
            Assert.Contains("loa:mercenary", contract.Purposes);
            Assert.Equal(2, contract.Tiers.Count);
            var two = contract.Tier(2)!;
            Assert.Equal(100, two.Renown);
            Assert.Equal(2, two.MinParties);
            Assert.Equal(3, two.MaxParties);
            Assert.Equal(0, two.Prestige);
            Assert.Equal(-5, contract.Tier(1)!.FailRelation);
        }

        [Fact]
        public void BadContractsAreSkippedWithTheirFileAndLine()
        {
            var set = _pack.Load("<Contract id=\"a:no_type\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>\n"
                + "<Contract id=\"a:bad_type\" type=\"escort\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>\n"
                + "<Contract id=\"a:no_tiers\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"/>\n"
                + "<Contract id=\"a:bad_parties\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"3-2\"/></Contract>\n"
                + "<Contract id=\"a:too_many\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"9\"/></Contract>\n"
                + "<Contract id=\"a:bad_fail\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" failRelation=\"5\" parties=\"2\"/></Contract>\n"
                + "<Contract id=\"Bad Id\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");

            Assert.Empty(set.Contracts.Entries);
            Assert.True(set.ErrorCount >= 7, string.Join(Environment.NewLine, set.Issues));
            Assert.All(set.Issues.Where(i => !i.IsWarning), i => Assert.EndsWith("contracts.xml", i.File));
            Assert.Contains(set.Issues, i => i.Line == 3);
            Assert.Contains(set.Issues, i => i.Line == 9);
        }

        [Fact]
        public void TextWithoutATextIdOnlyWarns()
        {
            var set = _pack.Load("<Contract id=\"a:plain\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"Clear it\" description=\"Go\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");

            Assert.Equal(0, set.ErrorCount);
            Assert.Equal(2, set.Issues.Count(i => i.IsWarning));
            Assert.NotNull(set.Contracts.Find("a:plain"));
        }

        [Fact]
        public void ALaterPackCanRemoveAContract()
        {
            var set = _pack.Load("<Contract id=\"a:clear\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>\n"
                + "<Contract id=\"a:clear\" mode=\"remove\"/>");

            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Null(set.Contracts.Find("a:clear"));
        }
    }

    public class ContractServiceTests : IDisposable
    {
        private const string Clear = "<Contract id=\"a:clear\" type=\"clear_the_road\" spawn=\"a:raiders\" days=\"10\" purposes=\"loa:mercenary\" title=\"{=a_t}Clear\" description=\"{=a_d}Go\">\n"
            + "  <Tier level=\"1\" gold=\"500\" prestige=\"40\" relation=\"5\" failRelation=\"-6\" parties=\"2\"/>\n"
            + "  <Tier level=\"2\" renown=\"100\" gold=\"900\" prestige=\"80\" relation=\"8\" failRelation=\"-8\" parties=\"3\"/>\n"
            + "</Contract>";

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
        private string? _purpose;
        private int _seed = 5;
        private bool _counting = true;

        public ContractServiceTests()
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
        }

        public void Dispose() => _pack.Dispose();

        private void Use(string body = Clear)
        {
            _set = _pack.Load(body);
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
        }

        private PartySpawner Spawner() => new PartySpawner(_registry, _set.Spawns, _parties, new SeededRandom(11), _clock);

        // A new service each time, as LoaServices.Contracts makes one per call; the seed moves on so rolls differ.
        private ContractService Service() =>
            new ContractService(_state, _set.Contracts, _world, _journal, Spawner(), _prestige, _modifiers, new SeededRandom(_seed++), _clock, _purpose);

        private ActiveContract StartOk(int tier = 1)
        {
            var result = Service().StartDirect("a:clear", tier, "town_a");
            Assert.True(result.Ok, result.Error);
            return result.Contract!;
        }

        private void Beat(string partyId) => Spawner().OnPartyDestroyed(partyId);

        [Fact]
        public void ABoardPostsUpToThreeOffersFromDifferentNotables()
        {
            Use();

            var offers = Service().Board("town_a");

            Assert.Equal(ContractService.OffersPerBoard, offers.Count);
            Assert.Equal(offers.Count, offers.Select(o => o.GiverId).Distinct().Count());
            Assert.All(offers, o =>
            {
                Assert.Equal("a:clear", o.TemplateId);
                Assert.Equal(1, o.Tier); // renown 0 opens tier 1 only
                Assert.Equal(2, o.Parties);
                Assert.Contains(o.TargetId, _world.Villages["town_a"]);
            });
        }

        [Fact]
        public void TheBoardStaysForAWeekThenRefreshes()
        {
            Use();
            var first = Service().Board("town_a").Select(o => o.Id).ToList();

            _clock.Now += ContractService.BoardDays - 1;
            Assert.Equal(first, Service().Board("town_a").Select(o => o.Id));

            _clock.Now += 1;
            Assert.Empty(Service().Board("town_a").Select(o => o.Id).Intersect(first));
        }

        [Fact]
        public void OffersFromDeadGiversOrRaidedVillagesAreDropped()
        {
            Use();
            var offers = Service().Board("town_a");
            _world.Dead.Add(offers[0].GiverId);
            _world.Villages["town_a"].Remove(offers[1].TargetId);

            var left = Service().Board("town_a");

            Assert.DoesNotContain(left, o => o.GiverId == offers[0].GiverId);
            Assert.DoesNotContain(left, o => o.TargetId == offers[1].TargetId);
        }

        [Fact]
        public void NoBoardOutsideATownOrWithNoVillages()
        {
            Use();
            Assert.Empty(Service().Board("village_1"));
            _world.Villages["town_a"].Clear();
            Assert.Empty(Service().Board("town_a"));
        }

        [Fact]
        public void RenownOpensHigherTiersAndTheyComeUpMoreOften()
        {
            Use();
            _world.Renown = 100;
            var tiers = new List<int>();
            for (var i = 0; i < 200; i++)
            {
                tiers.AddRange(Service().Refresh("town_a").Select(o => o.Tier));
            }

            var twos = tiers.Count(t => t == 2);
            Assert.InRange(twos / (double)tiers.Count, 0.55, 0.78); // weights 1 and 2: about two in three
            _world.Renown = 99;
            Assert.All(Service().Refresh("town_a"), o => Assert.Equal(1, o.Tier));
        }

        [Fact]
        public void LikedNotablesAndFittingPurposesComeUpMoreOften()
        {
            Use(Clear + "\n<Contract id=\"a:other\" type=\"clear_the_road\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"2\"/></Contract>");
            _world.Notables["town_a"] = new List<string> { "friend", "stranger" };
            _world.Relations["friend"] = 60;
            _purpose = "loa:mercenary";
            var firstGivers = new List<string>();
            var templates = new List<string>();
            for (var i = 0; i < 400; i++)
            {
                var offers = Service().Refresh("town_a");
                firstGivers.Add(offers[0].GiverId);
                templates.AddRange(offers.Select(o => o.TemplateId));
            }

            // Weights 80 and 20 for the first pick; 30 and 10 for the purpose.
            Assert.InRange(firstGivers.Count(g => g == "friend") / 400.0, 0.72, 0.88);
            Assert.InRange(templates.Count(t => t == "a:clear") / (double)templates.Count, 0.67, 0.83);
        }

        [Fact]
        public void AQuoteRaisesPayAndRatesTheDanger()
        {
            Use();
            _modifiers.Add(new Modifier(StatKeys.ContractGold, 0.2f, ModifierKind.Percent, "test:gold", "Test"));
            _modifiers.Add(new Modifier(StatKeys.PrestigeGain, 0.5f, ModifierKind.Percent, "test:prestige", "Test"));
            var offer = Service().Board("town_a")[0];

            var quote = Service().Quote(offer)!;

            Assert.Equal(600, quote.Gold);
            Assert.Equal(60, quote.Prestige);
            Assert.Equal(Spawner().PreviewSize("a:raiders", 1) * 2, quote.EnemyMen);
            Assert.Equal(20, quote.PlayerMen);
            Assert.Equal(ContractService.DangerOf(quote.EnemyMen, 20), quote.Danger);
        }

        [Theory]
        [InlineData(10, 20, ContractDanger.Low)]
        [InlineData(15, 20, ContractDanger.Moderate)]
        [InlineData(25, 20, ContractDanger.High)]
        [InlineData(40, 20, ContractDanger.Deadly)]
        [InlineData(5, 0, ContractDanger.Deadly)]
        public void DangerFollowsTheRatioOfMen(int enemy, int player, ContractDanger expected) =>
            Assert.Equal(expected, ContractService.DangerOf(enemy, player));

        [Fact]
        public void AcceptingSpawnsThePartiesNearTheVillageAndOpensTheQuest()
        {
            Use();
            var offer = Service().Board("town_a")[0];

            var result = Service().Accept(offer.Id);

            Assert.True(result.Ok, result.Error);
            var contract = result.Contract!;
            Assert.Equal(2, contract.PartyIds.Count);
            Assert.All(_registry.OwnedBy(contract.SpawnOwner), r => Assert.Equal(_clock.Now + 10 + ContractService.PartyExtraDays, r.ExpiresDay, 3));
            Assert.All(_parties.Created, o => Assert.True(o.Position.DistanceTo(_world.Positions[offer.TargetId]) < 10));
            Assert.Equal(_clock.Now + 10, contract.DueDay);
            Assert.Equal(500, contract.Gold);
            Assert.Null(_state.FindOffer(offer.Id));
            Assert.Contains(contract.Id, _journal.Open);
        }

        [Fact]
        public void AFailedSpawnRemovesThePartiesAndKeepsTheOffer()
        {
            Use();
            var offer = Service().Board("town_a")[0];
            _parties.CreateFailure = "no room";

            var result = Service().Accept(offer.Id);

            Assert.False(result.Ok);
            Assert.Contains("no room", result.Error);
            Assert.Equal(0, _registry.Count);
            Assert.Empty(_state.Active);
            Assert.NotNull(_state.FindOffer(offer.Id));
            Assert.Empty(_journal.Open);
            Assert.Empty(_ends);
        }

        [Fact]
        public void NoMoreThanThreeContractsAtOnce()
        {
            Use();
            for (var i = 0; i < ContractService.MaxActive; i++)
            {
                StartOk();
            }

            Assert.Equal(AcceptBlock.TooMany, Service().CanAccept());
            Assert.False(Service().StartDirect("a:clear", 1, "town_a").Ok);
        }

        [Fact]
        public void BeatingEveryPartyPaysGoldPrestigeAndRelation()
        {
            Use();
            _modifiers.Add(new Modifier(StatKeys.PrestigeGain, 0.5f, ModifierKind.Percent, "test:prestige", "Test"));
            var contract = StartOk();
            // A bonus that ends after accepting doesn't change the pay.
            _modifiers.RemoveSource("test:prestige");

            Beat(contract.PartyIds[0]);
            Assert.Contains($"progress:{contract.Id}:1", _journal.Calls);
            Assert.Empty(_ends);

            Beat(contract.PartyIds[0]);

            var end = Assert.Single(_ends);
            Assert.Equal(ContractOutcome.Succeeded, end.Outcome);
            Assert.Equal(500, _world.Gold);
            Assert.Equal(60, _prestige.Whole);
            Assert.Equal(5, _world.RelationWithPlayer(contract.GiverId));
            Assert.Empty(_state.Active);
            Assert.Contains($"close:{contract.Id}:Succeeded", _journal.Calls);
        }

        [Fact]
        public void RunningOutOfTimeFailsAndCostsRelation()
        {
            Use();
            var contract = StartOk();
            Beat(contract.PartyIds[0]);

            _clock.Now += 9.9;
            Service().DailyTick();
            Assert.Single(_state.Active);

            _clock.Now += 0.1;
            Service().DailyTick();

            var end = Assert.Single(_ends);
            Assert.Equal(ContractOutcome.Failed, end.Outcome);
            Assert.Equal(-6, _world.RelationWithPlayer(contract.GiverId));
            Assert.Equal(0, _world.Gold);
            Assert.Equal(0, _registry.OwnedBy(contract.SpawnOwner).Count(r => !r.Releasing));
        }

        [Fact]
        public void APartyThatRunsOutOfTimeFailsTheContract()
        {
            Use();
            var contract = StartOk();

            _registry.End(contract.PartyIds[0], SpawnEndReason.Expired);

            Assert.Equal(ContractOutcome.Failed, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void APartyThatVanishesCancelsWithNoPenalty()
        {
            Use();
            var contract = StartOk();

            _registry.End(contract.PartyIds[0], SpawnEndReason.Missing);

            var end = Assert.Single(_ends);
            Assert.Equal(ContractOutcome.Cancelled, end.Outcome);
            Assert.Equal(0, _world.RelationWithPlayer(contract.GiverId));
        }

        [Fact]
        public void ADeadGiverCancelsTheContract()
        {
            Use();
            var contract = StartOk();
            _world.Dead.Add(contract.GiverId);

            Service().DailyTick();

            Assert.Equal(ContractOutcome.Cancelled, Assert.Single(_ends).Outcome);
        }

        [Fact]
        public void AbandoningCountsAsAFailure()
        {
            Use();
            var contract = StartOk();

            Assert.True(Service().Abandon(contract.Id));
            Assert.False(Service().Abandon(contract.Id));

            Assert.Equal(ContractOutcome.Failed, Assert.Single(_ends).Outcome);
            Assert.Equal(-6, _world.RelationWithPlayer(contract.GiverId));
        }

        [Fact]
        public void TheGameEndingTheQuestEndsTheContractOnce()
        {
            Use();
            var a = StartOk();
            var b = StartOk();

            Service().OnQuestEnded(a.Id, timedOut: true);
            Service().OnQuestEnded(a.Id, timedOut: true);
            Service().OnQuestEnded(b.Id, timedOut: false);

            Assert.Equal(new[] { ContractOutcome.Failed, ContractOutcome.Cancelled }, _ends.Select(e => e.Outcome));
        }

        [Fact]
        public void CancelAllEndsEveryContractAndClearsTheBoards()
        {
            Use();
            Service().Board("town_a");
            StartOk();
            StartOk();

            Assert.Equal(2, Service().CancelAll("switched off"));

            Assert.All(_ends, e => Assert.Equal(ContractOutcome.Cancelled, e.Outcome));
            Assert.Empty(_state.Offers);
            Assert.Empty(_journal.Open);
        }

        [Fact]
        public void TheConsoleCanEndAContractEitherWay()
        {
            Use();
            var a = StartOk();
            var b = StartOk();

            Assert.True(Service().End(a.Id, ContractOutcome.Succeeded));
            Assert.True(Service().End(b.Id, ContractOutcome.Cancelled));
            Assert.False(Service().End("nope", ContractOutcome.Failed));

            Assert.Equal(500, _world.Gold);
            Assert.Equal(new[] { ContractOutcome.Succeeded, ContractOutcome.Cancelled }, _ends.Select(e => e.Outcome));
        }

        [Fact]
        public void ReconcileCancelsContractsWithNoPartiesAndFixesTheQuestLog()
        {
            Use();
            var kept = StartOk();
            var lost = StartOk();
            // As if the save lost them: gone from the spawner without the contract hearing of it.
            _counting = false;
            foreach (var id in lost.PartyIds.ToList())
            {
                _registry.End(id, SpawnEndReason.Missing);
            }

            _counting = true;

            _journal.Open.Remove(kept.Id);
            _journal.Open.Add("loa_contract_999");

            var (cancelled, reopened, closed) = Service().Reconcile();

            Assert.Equal((1, 1, 1), (cancelled, reopened, closed));
            Assert.Equal(ContractOutcome.Cancelled, Assert.Single(_ends).Outcome);
            Assert.Contains(kept.Id, _journal.Open);
            Assert.Contains("orphan:loa_contract_999", _journal.Calls);
        }

        [Fact]
        public void StateSurvivesASaveAndLoad()
        {
            Use();
            Service().Board("town_a");
            var contract = StartOk(1);
            Beat(contract.PartyIds[0]);

            var lines = _state.Save();
            var loaded = new ContractState();
            Assert.Equal(0, loaded.Load(lines.Concat(new[] { "A|broken", "X|what" })) - 2);

            Assert.Equal(_state.NextId, loaded.NextId);
            Assert.Equal(_state.Offers.Select(o => o.Id), loaded.Offers.Select(o => o.Id));
            Assert.Equal(_state.BoardDay("town_a"), loaded.BoardDay("town_a"));
            var copy = loaded.Find(contract.Id)!;
            Assert.Equal(contract.Defeated, copy.Defeated);
            Assert.Equal(contract.PartyIds, copy.PartyIds);
            Assert.Equal(contract.DueDay, copy.DueDay);
            Assert.Equal(contract.Gold, copy.Gold);
            Assert.Equal(contract.Prestige, copy.Prestige);
            Assert.Equal(contract.FailRelation, copy.FailRelation);
        }

        [Fact]
        public void IdsThatCantBeSavedAreRefused()
        {
            Use();
            _world.Notables["town_a"] = new List<string> { "bad|id" };

            var result = Service().StartDirect("a:clear", 1, "town_a");

            Assert.False(result.Ok);
            Assert.Equal(0, _registry.Count);
        }
    }

    public class PrestigeTests
    {
        [Fact]
        public void GainIsRaisedByBonusesAndSpendingNeverGoesBelowZero()
        {
            var clock = new FakeClock();
            var modifiers = new ModifierService(clock);
            modifiers.Add(new Modifier(StatKeys.PrestigeGain, 0.25f, ModifierKind.Percent, "test", "Test"));
            var store = new PrestigeStore();

            Assert.Equal(50f, store.Gain(40, modifiers), 3);
            Assert.Equal(10f, store.Gain(10, null), 3);
            Assert.False(store.TrySpend(61));
            Assert.True(store.TrySpend(60));
            Assert.Equal(0, store.Whole);
        }

        [Fact]
        public void LoadingIgnoresBadValues()
        {
            var store = new PrestigeStore();
            store.Load(-5);
            Assert.Equal(0, store.Whole);
            store.Load(float.NaN);
            Assert.Equal(0, store.Whole);
            store.Load(12.5f);
            Assert.Equal(12, store.Whole);
            store.Load(null);
            Assert.Equal(0, store.Whole);
        }

        [Fact]
        public void TheEffectAndConditionUseThePlayersPrestige()
        {
            var kit = new ScriptTestKit();
            var context = kit.Context();
            context.Prestige = new PrestigeStore();

            Assert.False(kit.Check("<Condition type=\"prestige_at_least\" value=\"30\"/>", context).Passed);
            Assert.True(kit.Effect("<Effect type=\"add_prestige\" value=\"30\"/>")!.Apply(context).Applied);
            Assert.True(kit.Check("<Condition type=\"prestige_at_least\" value=\"30\"/>", context).Passed);
            kit.Effect("<Effect type=\"add_prestige\" value=\"-100\"/>")!.Apply(context);
            Assert.Equal(0, context.Prestige.Whole);
            Assert.Null(kit.Effect("<Effect type=\"add_prestige\" value=\"0\"/>"));
            Assert.False(kit.Effect("<Effect type=\"add_prestige\" value=\"5\"/>")!.Apply(kit.Context()).Applied);
        }
    }
}
