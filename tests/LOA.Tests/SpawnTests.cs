using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Writes spawn content to a temp pack and loads it.</summary>
    internal sealed class SpawnPack : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "loa_spawn_tests_" + Guid.NewGuid().ToString("N"));

        /// <summary>Loads one spawns.xml whose body starts on line 3.</summary>
        public ContentSet Load(string body)
        {
            var source = new PackSource("ModA", Path.Combine(_root, "ModA", "ModuleData", "LOA"));
            Directory.CreateDirectory(source.Directory);
            File.WriteAllText(Path.Combine(source.Directory, PackManifest.FileName), "<LoaPack id=\"a\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(source.Directory, "spawns.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Spawns>\n" + body + "\n</Spawns>");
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

    /// <summary>A map with one player, some towns and the parties the spawner made. Records every order.</summary>
    internal sealed class FakePartyWorld : IPartyWorld
    {
        private int _next;

        public MapPoint? PlayerPosition { get; set; } = new MapPoint(0, 0);

        public int PlayerPartySize { get; set; } = 20;
        public int PlayerLevel { get; set; } = 1;
        public (int Ready, int TypicalTier) PlayerFightingForce { get; set; } = (20, 2);
        public string? HostileTown { get; set; }

        public string? NearestHostileTown(MapPoint point) => HostileTown;

        public Dictionary<string, List<SpawnTroop>> Templates { get; } = new Dictionary<string, List<SpawnTroop>>
        {
            ["looters_template"] = new List<SpawnTroop> { new SpawnTroop("looter", 20) },
        };

        public HashSet<string> Troops { get; } = new HashSet<string> { "looter", "bandit_chief" };

        public HashSet<string> Clans { get; } = new HashSet<string> { "looters", "forest_bandits" };

        public Dictionary<string, MapPoint> Settlements { get; } = new Dictionary<string, MapPoint> { ["town_a"] = new MapPoint(10, 0) };

        public Dictionary<string, MapPoint> Parties { get; } = new Dictionary<string, MapPoint>();

        public HashSet<string> InBattle { get; } = new HashSet<string>();

        public List<PartyOrder> Created { get; } = new List<PartyOrder>();

        public List<string> Orders { get; } = new List<string>();

        public string? CreateFailure { get; set; }

        public IReadOnlyList<SpawnTroop>? PartyTemplateTroops(string templateId) => Templates.TryGetValue(templateId, out var t) ? t : null;

        public bool TroopExists(string troopId) => Troops.Contains(troopId);

        public Dictionary<string, int> TroopTiers { get; } = new Dictionary<string, int> { ["looter"] = 1, ["bandit_chief"] = 5 };

        public Dictionary<string, string[]> Upgrades { get; } = new Dictionary<string, string[]>();

        public int TroopTier(string troopId) => TroopTiers.TryGetValue(troopId, out var tier) ? tier : 0;

        public IReadOnlyList<string> TroopUpgrades(string troopId) => Upgrades.TryGetValue(troopId, out var troops) ? troops : Array.Empty<string>();

        public bool BanditClanExists(string clanId) => Clans.Contains(clanId);

        public MapPoint AccessiblePoint(MapPoint point) => point;

        /// <summary>Marks points as sea, to fake a coast. Null: all land.</summary>
        public Func<MapPoint, bool>? Sea { get; set; }

        public bool IsLand(MapPoint point) => Sea == null || !Sea(point);

        /// <summary>Replaces the settlement distance, to fake a crowded map.</summary>
        public Func<MapPoint, float>? Clearance { get; set; }

        public float DistanceToNearestSettlement(MapPoint point) =>
            Clearance?.Invoke(point) ?? (Settlements.Count == 0 ? float.MaxValue : Settlements.Values.Min(s => s.DistanceTo(point)));

        public string? NearestTown(MapPoint point) => Settlements.Count == 0 ? null : Settlements.OrderBy(s => s.Value.DistanceTo(point)).First().Key;

        public MapPoint? SettlementPosition(string settlementId) => Settlements.TryGetValue(settlementId, out var p) ? p : (MapPoint?)null;

        public string? CreateBanditParty(PartyOrder order, out string? error)
        {
            error = CreateFailure;
            if (CreateFailure != null)
            {
                return null;
            }

            var id = order.IdBase + "_" + _next++;
            Created.Add(order);
            Parties[id] = order.Position;
            return id;
        }

        /// <summary>Faction parties made, with the settlement each serves.</summary>
        public List<KeyValuePair<string, PartyOrder>> FactionCreated { get; } = new List<KeyValuePair<string, PartyOrder>>();

        /// <summary>Settlements with no owner clan, where a faction party can't be made.</summary>
        public HashSet<string> Unowned { get; } = new HashSet<string>();

        public Dictionary<string, List<SpawnTroop>> CultureTroops { get; } = new Dictionary<string, List<SpawnTroop>>();

        public string? CreateFactionParty(PartyOrder order, string settlementId, out string? error)
        {
            error = CreateFailure ?? (Unowned.Contains(settlementId) ? "no owner clan" : null);
            if (error != null)
            {
                return null;
            }

            var id = "quest_party_template_" + _next++;
            FactionCreated.Add(new KeyValuePair<string, PartyOrder>(settlementId, order));
            Parties[id] = order.Position;
            return id;
        }

        public IReadOnlyList<SpawnTroop>? SettlementCultureTroops(string settlementId) =>
            CultureTroops.TryGetValue(settlementId, out var troops) ? troops : null;

        public Dictionary<string, List<SpawnTroop>> CaravanTroops { get; } = new Dictionary<string, List<SpawnTroop>>();

        public IReadOnlyList<SpawnTroop>? SettlementCaravanTroops(string settlementId) =>
            CaravanTroops.TryGetValue(settlementId, out var troops) ? troops : null;

        public bool PartyExists(string partyId) => Parties.ContainsKey(partyId);

        public MapPoint? PartyPosition(string partyId) => Parties.TryGetValue(partyId, out var p) ? p : (MapPoint?)null;

        public bool IsInBattle(string partyId) => InBattle.Contains(partyId);

        public void Patrol(string partyId, MapPoint point) => Orders.Add("patrol:" + partyId);

        public void Hold(string partyId) => Orders.Add("hold:" + partyId);

        public void EngagePlayer(string partyId) => Orders.Add("engage:" + partyId);

        public bool AttackPlayerNow(string partyId)
        {
            Orders.Add("attack:" + partyId);
            return true;
        }

        public void EngageParty(string partyId, string targetPartyId) => Orders.Add($"engage:{partyId}:{targetPartyId}");

        public void GoTo(string partyId, MapPoint point) => Orders.Add($"goto:{partyId}:{point.X:0.#}:{point.Y:0.#}");

        public void GoToSettlement(string partyId, string settlementId) => Orders.Add($"settlement:{partyId}:{settlementId}");

        /// <summary>Called inside Destroy, as the game fires MobilePartyDestroyed before it removes the party.</summary>
        public Action<string>? OnDestroyed { get; set; }

        public void Destroy(string partyId)
        {
            Orders.Add("destroy:" + partyId);
            OnDestroyed?.Invoke(partyId);
            Parties.Remove(partyId);
        }

        public IReadOnlyList<string> PartiesWithPrefix(string prefix) => Parties.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList();
    }

    public class SpawnDefinitionTests : IDisposable
    {
        private readonly SpawnPack _pack = new SpawnPack();

        public void Dispose() => _pack.Dispose();

        [Fact]
        public void ASpawnLoadsWithDefaults()
        {
            var set = _pack.Load("<Spawn id=\"a:raiders\" behaviour=\"ambush\" template=\"party_template:looters_template\" min=\"5\" max=\"30\" name=\"{=a_r}Raiders\"/>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var spawn = set.Spawns.Find("a:raiders")!;
            Assert.Equal(SpawnBehaviour.Ambush, spawn.Behaviour);
            Assert.Equal("looters_template", spawn.PartyTemplateId);
            Assert.Equal(SpawnTemplate.DefaultClan, spawn.ClanId);
            Assert.Equal(SpawnTemplate.DefaultStrength, spawn.Strength);
            Assert.Equal(SpawnTemplate.DefaultRadius, spawn.Radius);
            Assert.Equal(SpawnTemplate.DefaultLifetimeDays, spawn.LifetimeDays);
            Assert.False(spawn.Tracked);
            Assert.Empty(spawn.Troops);
        }

        [Fact]
        public void TroopsClanAndNumbersAreRead()
        {
            var set = _pack.Load(
                "<Spawn id=\"a:thieves\" behaviour=\"flee\" clan=\"clan:forest_bandits\" strength=\"0.5\" min=\"2\" max=\"9\" radius=\"6\" distance=\"0\" lifetime=\"1.5\" tracked=\"true\">\n"
                + "  <Troop id=\"troop:looter\" weight=\"3\"/><Troop id=\"bandit_chief\"/>\n"
                + "</Spawn>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var spawn = set.Spawns.Find("a:thieves")!;
            Assert.Equal("forest_bandits", spawn.ClanId);
            Assert.Null(spawn.PartyTemplateId);
            Assert.Equal(new[] { "looter", "bandit_chief" }, spawn.Troops.Select(t => t.TroopId));
            Assert.Equal(new[] { 3, 1 }, spawn.Troops.Select(t => t.Weight));
            Assert.Equal(0.5f, spawn.Strength);
            Assert.Equal(1.5f, spawn.LifetimeDays);
            Assert.Equal(0f, spawn.Distance);
            Assert.True(spawn.Tracked);
        }

        [Theory]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"patrol\" min=\"5\" max=\"9\"/>", "needs a template")]
        [InlineData("<Spawn id=\"a:x\" template=\"t\" min=\"5\" max=\"9\"/>", "needs a behaviour")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"dance\" template=\"t\" min=\"5\" max=\"9\"/>", "must be patrol")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" max=\"9\"/>", "needs min")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" min=\"10\" max=\"9\"/>", "is more than max")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" min=\"0\" max=\"9\"/>", "must be a whole number")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" min=\"1\" max=\"9\" strength=\"0\"/>", "strength=")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" min=\"1\" max=\"9\" allegiance=\"friendly\"/>", "must be bandit")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" min=\"1\" max=\"9\" tracked=\"maybe\"/>", "true or false")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" min=\"1\" max=\"9\" colour=\"red\"/>", "unknown attribute colour")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" min=\"1\" max=\"9\"><Troop id=\"looter\" weight=\"0\"/></Spawn>", "weight=")]
        [InlineData("<Spawn id=\"a:x\" behaviour=\"hold\" min=\"1\" max=\"9\"><Leader id=\"x\"/></Spawn>", "can't go in <Spawn>")]
        [InlineData("<Spawn id=\"Bad\" behaviour=\"hold\" template=\"t\" min=\"1\" max=\"9\"/>", "namespace:name")]
        public void BadSpawnsAreReportedAndSkipped(string xml, string expected)
        {
            var set = _pack.Load(xml);

            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains(expected));
            Assert.Equal(0, set.Spawns.Count);
        }

        [Fact]
        public void ANameWithoutATextIdWarnsButLoads()
        {
            var set = _pack.Load("<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" min=\"1\" max=\"9\" name=\"Raiders\"/>");

            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("text id"));
            Assert.Equal(1, set.Spawns.Count);
        }

        [Fact]
        public void ALaterSpawnReplacesOrRemovesAnEarlierOne()
        {
            var set = _pack.Load(
                "<Spawn id=\"a:x\" behaviour=\"hold\" template=\"t\" min=\"1\" max=\"9\"/>\n"
                + "<Spawn id=\"a:x\" behaviour=\"hunt\" template=\"t\" min=\"1\" max=\"9\"/>\n"
                + "<Spawn id=\"a:y\" behaviour=\"hold\" template=\"t\" min=\"1\" max=\"9\"/>\n"
                + "<Spawn id=\"a:y\" mode=\"remove\"/>");

            Assert.Equal(SpawnBehaviour.Hunt, set.Spawns.Find("a:x")!.Behaviour);
            Assert.False(set.Spawns.Contains("a:y"));
        }
    }

    public class SpawnMathTests
    {
        [Theory]
        [InlineData(1f, 5, 50, 20, 1, 20)]
        [InlineData(0.5f, 5, 50, 20, 1, 10)]
        [InlineData(1f, 5, 50, 20, 3, 30)]
        [InlineData(1f, 5, 50, 2, 1, 5)]
        [InlineData(1f, 5, 50, 200, 1, 50)]
        [InlineData(1f, 5, 50, 20, 0, 20)]
        public void SizeScalesWithThePartyAndTierBetweenMinAndMax(float strength, int min, int max, int player, int tier, int expected)
        {
            Assert.Equal(expected, SpawnMath.Size(strength, min, max, player, tier));
        }

        [Fact]
        public void TroopRollsAddUpAndFollowTheWeights()
        {
            var pool = new[] { new SpawnTroop("a", 3), new SpawnTroop("b", 1) };
            var rolled = SpawnMath.RollTroops(pool, 4000, new SeededRandom(7));

            Assert.Equal(4000, rolled.Sum(r => r.Value));
            var a = rolled.Single(r => r.Key == "a").Value;
            Assert.InRange(a, 2850, 3150);
            Assert.Equal("a", rolled[0].Key);
        }

        [Fact]
        public void AnEmptyPoolOrSizeRollsNothing()
        {
            Assert.Empty(SpawnMath.RollTroops(Array.Empty<SpawnTroop>(), 10, new SeededRandom(1)));
            Assert.Empty(SpawnMath.RollTroops(new[] { new SpawnTroop("a", 1) }, 0, new SeededRandom(1)));
        }

        [Fact]
        public void PointAroundIsAtTheDistance()
        {
            var random = new SeededRandom(3);
            for (var i = 0; i < 50; i++)
            {
                var point = SpawnMath.PointAround(new MapPoint(5, 5), 3f, random);
                Assert.InRange(point.DistanceTo(new MapPoint(5, 5)), 2.999f, 3.001f);
            }

            Assert.Equal(new MapPoint(5, 5), SpawnMath.PointAround(new MapPoint(5, 5), 0f, random));
        }

        [Fact]
        public void FleePointIsStraightAwayFromTheThreat()
        {
            var point = SpawnMath.FleePoint(new MapPoint(2, 0), new MapPoint(0, 0), 8f);
            Assert.Equal(10f, point.X, 3);
            Assert.Equal(0f, point.Y, 3);

            var onTop = SpawnMath.FleePoint(new MapPoint(1, 1), new MapPoint(1, 1), 4f);
            Assert.Equal(4f, onTop.DistanceTo(new MapPoint(1, 1)), 3);
        }
    }

    public class SpawnRegistryTests
    {
        [Fact]
        public void TheRegistryAnnouncesNewPartiesButNotLoadedOnes()
        {
            var registry = new SpawnRegistry();
            var added = new List<string>();
            registry.Added += r => added.Add(r.PartyId);
            registry.Add(new SpawnRecord("loa_spawn_x_1", "a:x", "console", SpawnBehaviour.Hold, 1, 2, new MapPoint(0, 0), null, 1f));

            var loaded = new SpawnRegistry();
            loaded.Added += r => added.Add("loaded:" + r.PartyId);
            loaded.Load(registry.Save());

            Assert.Equal(new[] { "loa_spawn_x_1" }, added);
        }

        [Theory]
        [InlineData(true, true, false, SpawnedPartyColours.Friendly)]
        [InlineData(true, true, true, SpawnedPartyColours.Hostile)]
        public void SpawnedPartiesGetTheirOwnColour(bool enabled, bool spawned, bool hostile, uint expected)
        {
            Assert.Equal(expected, SpawnedPartyColours.Pick(enabled, spawned, hostile));
        }

        [Theory]
        [InlineData(false, true, true)]
        [InlineData(false, true, false)]
        [InlineData(true, false, true)]
        [InlineData(true, false, false)]
        public void OtherPartiesAndTheSwitchOffKeepTheGamesColour(bool enabled, bool spawned, bool hostile)
        {
            Assert.Null(SpawnedPartyColours.Pick(enabled, spawned, hostile));
        }

        [Fact]
        public void TheTwoColoursDifferFromEachOther()
        {
            Assert.NotEqual(SpawnedPartyColours.Friendly, SpawnedPartyColours.Hostile);
        }

        [Fact]
        public void RecordsSaveAndLoadWithEveryField()
        {
            var registry = new SpawnRegistry();
            registry.Add(new SpawnRecord("loa_spawn_x_1", "a:x", "contract:escort", SpawnBehaviour.Travel, 10.25, 15.5, new MapPoint(1.5f, -2.25f), "town_a", 4f)
            {
                Sprung = true,
                Releasing = true,
            });
            registry.Add(new SpawnRecord("loa_spawn_y_2", "a:y", "console", SpawnBehaviour.Patrol, 11, 12, new MapPoint(0, 0), null, 3f));

            var loaded = new SpawnRegistry();
            Assert.Equal(0, loaded.Load(registry.Save()));

            Assert.Equal(2, loaded.Count);
            var x = loaded.Find("loa_spawn_x_1")!;
            Assert.Equal("a:x", x.TemplateId);
            Assert.Equal("contract:escort", x.OwnerId);
            Assert.Equal(SpawnBehaviour.Travel, x.Behaviour);
            Assert.Equal(10.25, x.SpawnedDay);
            Assert.Equal(15.5, x.ExpiresDay);
            Assert.Equal(new MapPoint(1.5f, -2.25f), x.Anchor);
            Assert.Equal("town_a", x.TargetSettlementId);
            Assert.Equal(4f, x.Radius);
            Assert.True(x.Sprung);
            Assert.True(x.Releasing);
            Assert.Null(loaded.Find("loa_spawn_y_2")!.TargetSettlementId);
        }

        [Fact]
        public void DamagedLinesAreSkipped()
        {
            var good = new SpawnRegistry();
            good.Add(new SpawnRecord("p", "a:x", "console", SpawnBehaviour.Hold, 1, 2, new MapPoint(0, 0), null, 1f));
            var line = good.Save()[0];

            var loaded = new SpawnRegistry();
            var skipped = loaded.Load(new[] { line, line, "", "a|b", line.Replace("Hold", "Dance"), line.Replace("|1|2|", "|x|2|"), line.Replace("Hold", "99") });

            Assert.Equal(6, skipped);
            Assert.Equal(1, loaded.Count);
        }

        [Fact]
        public void NullLoadsEmpty()
        {
            var registry = new SpawnRegistry();
            registry.Add(new SpawnRecord("p", "a:x", "console", SpawnBehaviour.Hold, 1, 2, new MapPoint(0, 0), null, 1f));
            Assert.Equal(0, registry.Load(null));
            Assert.Equal(0, registry.Count);
        }

        [Fact]
        public void EndTellsTheOwnerOnceAndAFailingOwnerDoesntStopIt()
        {
            var registry = new SpawnRegistry();
            registry.Add(new SpawnRecord("p", "a:x", "console", SpawnBehaviour.Hold, 1, 2, new MapPoint(0, 0), null, 1f));
            var ends = new List<SpawnEndReason>();
            registry.Ended += (r, reason) => ends.Add(reason);
            registry.Ended += (r, reason) => throw new InvalidOperationException("owner bug");

            Assert.True(registry.End("p", SpawnEndReason.Defeated));
            Assert.False(registry.End("p", SpawnEndReason.Defeated));
            Assert.Equal(new[] { SpawnEndReason.Defeated }, ends);
        }
    }

    public class PartySpawnerTests : IDisposable
    {
        private readonly SpawnPack _pack = new SpawnPack();
        private readonly FakePartyWorld _world = new FakePartyWorld();
        private readonly FakeClock _clock = new FakeClock();
        private readonly SpawnRegistry _registry = new SpawnRegistry();
        private readonly List<(string Party, SpawnEndReason Reason)> _ends = new List<(string, SpawnEndReason)>();
        private PartySpawner _spawner = null!;

        public PartySpawnerTests()
        {
            _registry.Ended += (r, reason) => _ends.Add((r.PartyId, reason));
        }

        public void Dispose() => _pack.Dispose();

        private void Use(string body)
        {
            var set = _pack.Load(body);
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            _spawner = new PartySpawner(_registry, set.Spawns, _world, new SeededRandom(11), _clock);
        }

        private SpawnRecord SpawnOk(string id, string owner = "console", int tier = 1)
        {
            var result = _spawner.Spawn(new SpawnRequest(id, owner) { Tier = tier });
            Assert.True(result.Ok, result.Error);
            return result.Record!;
        }

        private const string Raiders = "<Spawn id=\"a:raiders\" behaviour=\"patrol\" template=\"looters_template\" min=\"5\" max=\"40\" lifetime=\"2\" tracked=\"true\" name=\"{=a_r}Raiders\"/>";

        [Fact]
        public void ASpawnedPartyCanFallOnThePlayerAtOnce()
        {
            Use(Raiders);
            var record = SpawnOk("a:raiders");

            Assert.True(_spawner.AttackPlayerNow(record.PartyId));
            Assert.Contains("attack:" + record.PartyId, _world.Orders);
            Assert.False(_spawner.AttackPlayerNow("not_ours"));
            Assert.DoesNotContain("attack:not_ours", _world.Orders);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void MatchedPatrolUsesReadyTroopsAndRequiresAHostileFaction(bool enemy)
        {
            Use("<Spawn id=\"a:patrol\" allegiance=\"faction\" behaviour=\"hunt\" min=\"1\" max=\"500\" />");
            _world.PlayerPartySize = 45;
            _world.PlayerFightingForce = (28, 4);
            _world.HostileTown = enemy ? "town_a" : null;
            _world.CultureTroops["town_a"] = new List<SpawnTroop> { new SpawnTroop("levy", 1) };
            _world.Troops.Add("levy");
            _world.TroopTiers["levy"] = 1;
            _world.Troops.Add("trained");
            _world.TroopTiers["trained"] = 4;
            _world.Upgrades["levy"] = new[] { "trained" };

            var result = _spawner.Spawn(new SpawnRequest("a:patrol", "event:test") { MatchPlayer = true });

            Assert.Equal(enemy, result.Ok);
            if (enemy)
            {
                Assert.Equal(28, result.Size);
                var patrol = Assert.Single(_world.FactionCreated);
                Assert.Equal(new KeyValuePair<string, int>("trained", 28), Assert.Single(patrol.Value.Troops));
            }
            else
            {
                Assert.Empty(_world.FactionCreated);
            }
        }

        [Fact]
        public void ASpawnCreatesALockedPartyNearThePlayerAndRegistersIt()
        {
            Use(Raiders);
            _world.PlayerPosition = new MapPoint(100, 100);

            var result = _spawner.Spawn(new SpawnRequest("a:raiders", "contract:test") { Tier = 2 });

            Assert.True(result.Ok, result.Error);
            Assert.Equal(25, result.Size);
            var order = Assert.Single(_world.Created);
            Assert.StartsWith(PartySpawner.PartyIdPrefix + "raiders", order.IdBase);
            Assert.Equal("looters", order.ClanId);
            Assert.Equal("{=a_r}Raiders", order.Name);
            Assert.True(order.Tracked);
            Assert.Equal(102, order.IgnoredUntilDay);
            Assert.Equal(25, order.Troops.Sum(t => t.Value));
            Assert.InRange(order.Position.DistanceTo(new MapPoint(100, 100)), 2.99f, 3.01f);

            var record = _registry.Find(result.Record!.PartyId)!;
            Assert.Equal("contract:test", record.OwnerId);
            Assert.Equal(102, record.ExpiresDay);
            Assert.Equal(new[] { "patrol:" + record.PartyId }, _world.Orders);
        }

        [Theory]
        [InlineData(2, "footman")]
        [InlineData(3, "swordsman")]
        [InlineData(4, "veteran")]
        public void CombatContractBanditsAreHalfGangAndHalfRegionalTroops(int tier, string trained)
        {
            Use(Raiders);
            _world.CultureTroops["town_a"] = new List<SpawnTroop> { new SpawnTroop("recruit", 1) };
            _world.TroopTiers["recruit"] = 1;
            _world.TroopTiers["footman"] = 2;
            _world.TroopTiers["swordsman"] = 3;
            _world.TroopTiers["veteran"] = 4;
            _world.Upgrades["recruit"] = new[] { "footman" };
            _world.Upgrades["footman"] = new[] { "swordsman" };
            _world.Upgrades["swordsman"] = new[] { "veteran" };
            var result = _spawner.Spawn(new SpawnRequest("a:raiders", "contract:test")
            {
                Tier = tier, ContractOpponent = true, FactionSettlementId = "town_a",
            });

            Assert.True(result.Ok, result.Error);
            var roster = Assert.Single(_world.Created).Troops;
            Assert.Equal(result.Size - (result.Size / 2), Assert.Single(roster, t => t.Key == "looter").Value);
            Assert.Equal(result.Size / 2, Assert.Single(roster, t => t.Key == trained).Value);
            Assert.Equal(result.Size, roster.Sum(t => t.Value));
        }

        [Fact]
        public void ACombatContractUsesTheEnemyTemplatesOwnUpgradeTreeFirst()
        {
            Use(Raiders);
            _world.Templates["looters_template"].Add(new SpawnTroop("bandit_trainee", 2));
            _world.TroopTiers["bandit_trainee"] = 2;
            _world.TroopTiers["bandit_veteran"] = 3;
            _world.Upgrades["bandit_trainee"] = new[] { "bandit_veteran" };
            _world.CultureTroops["town_a"] = new List<SpawnTroop> { new SpawnTroop("bandit_chief", 1) };
            var result = _spawner.Spawn(new SpawnRequest("a:raiders", "contract:test")
            {
                Tier = 3, ContractOpponent = true, FactionSettlementId = "town_a",
            });

            Assert.True(result.Ok, result.Error);
            var roster = Assert.Single(_world.Created).Troops;
            Assert.Equal(new[] { "bandit_chief", "bandit_veteran" }, roster.Select(t => t.Key).OrderBy(k => k, System.StringComparer.Ordinal));
        }

        [Fact]
        public void MissingContentClanOrTroopsFailWithAReason()
        {
            Use("<Spawn id=\"a:ghosts\" behaviour=\"hold\" template=\"ghost_template\" min=\"5\" max=\"9\"><Troop id=\"ghost\"/></Spawn>\n"
                + "<Spawn id=\"a:nobody\" behaviour=\"hold\" clan=\"clan:nobody\" template=\"looters_template\" min=\"5\" max=\"9\"/>\n"
                + "<Spawn id=\"a:mixed\" behaviour=\"hold\" template=\"ghost_template\" min=\"5\" max=\"9\"><Troop id=\"looter\"/></Spawn>");

            Assert.Contains("no spawn template", _spawner.Spawn(new SpawnRequest("a:none", "console")).Error);
            Assert.Contains("no bandit clan", _spawner.Spawn(new SpawnRequest("a:nobody", "console")).Error);
            var ghosts = _spawner.Spawn(new SpawnRequest("a:ghosts", "console"));
            Assert.Contains("no troops", ghosts.Error);
            Assert.Equal(2, ghosts.Warnings.Count);
            Assert.Contains("a bad|owner", _spawner.Spawn(new SpawnRequest("a:mixed", "a bad|owner")).Error);

            var mixed = _spawner.Spawn(new SpawnRequest("a:mixed", "console"));
            Assert.True(mixed.Ok);
            Assert.Single(mixed.Warnings);
            Assert.Equal(0, _registry.Count - 1);
        }

        [Fact]
        public void APartyIsNeverSpawnedInsideASettlement()
        {
            Use("<Spawn id=\"a:camp\" behaviour=\"hold\" template=\"looters_template\" min=\"5\" max=\"9\" distance=\"1\"/>");
            _world.Settlements["village_a"] = new MapPoint(0, 0);

            for (var i = 0; i < 20; i++)
            {
                var result = _spawner.Spawn(new SpawnRequest("a:camp", "console"));
                Assert.True(result.Ok, result.Error);
                Assert.Empty(result.Warnings);
                Assert.True(_world.DistanceToNearestSettlement(_world.Parties[result.Record!.PartyId]) >= PartySpawner.SettlementClearance);
            }
        }

        [Fact]
        public void APartyIsNeverSpawnedAtSea()
        {
            // Batch 3: near Vostrum bandits stood in the water, out of the player's reach. Everything south of the
            // centre is sea here.
            Use(Raiders);
            _world.Sea = p => p.Y < 0f;

            for (var i = 0; i < 40; i++)
            {
                var result = _spawner.Spawn(new SpawnRequest("a:raiders", "console"));
                Assert.True(result.Ok, result.Error);
                Assert.DoesNotContain(result.Warnings, w => w.Contains("on land"));
            }

            Assert.All(_world.Created, c => Assert.True(_world.IsLand(c.Position), $"spawned at sea at {c.Position}"));
        }

        [Fact]
        public void WithNoLandTheCentreIsUsedWithAWarning()
        {
            Use(Raiders);
            _world.Sea = p => p.DistanceTo(new MapPoint(0, 0)) > 0.01f;

            var result = _spawner.Spawn(new SpawnRequest("a:raiders", "console"));

            Assert.True(result.Ok, result.Error);
            Assert.Contains(result.Warnings, w => w.Contains("on land"));
            Assert.Equal(0f, _world.Created.Single().Position.DistanceTo(new MapPoint(0, 0)), 3);
        }

        [Fact]
        public void WithNoClearPointTheClearestIsUsedWithAWarning()
        {
            Use(Raiders);
            _world.Clearance = p => p.DistanceTo(new MapPoint(0, 0)) / 10f;

            var result = _spawner.Spawn(new SpawnRequest("a:raiders", "console"));

            Assert.True(result.Ok, result.Error);
            Assert.Contains(result.Warnings, w => w.Contains("clear of settlements"));
            var furthest = 3f + ((PartySpawner.SpawnPointTries - 1) * PartySpawner.SpawnPointStep);
            Assert.InRange(_world.Created.Single().Position.DistanceTo(new MapPoint(0, 0)), furthest - 0.01f, furthest + 0.01f);
        }

        [Fact]
        public void NoPlayerOrAFailedCreateRegistersNothing()
        {
            Use(Raiders);
            _world.PlayerPosition = null;
            Assert.False(_spawner.Spawn(new SpawnRequest("a:raiders", "console")).Ok);

            _world.PlayerPosition = new MapPoint(0, 0);
            _world.CreateFailure = "no hideout";
            Assert.Contains("no hideout", _spawner.Spawn(new SpawnRequest("a:raiders", "console")).Error);
            Assert.Equal(0, _registry.Count);
        }

        [Fact]
        public void ThePartyLeavesWhenItsLifetimeEndsButNotDuringABattle()
        {
            Use(Raiders);
            var record = SpawnOk("a:raiders");

            _clock.Now = 101.9;
            _spawner.Tick();
            Assert.Equal(1, _registry.Count);

            _clock.Now = 102;
            _world.InBattle.Add(record.PartyId);
            _spawner.Tick();
            Assert.Equal(1, _registry.Count);

            _world.InBattle.Clear();
            _spawner.Tick();
            Assert.Equal(0, _registry.Count);
            Assert.Contains("destroy:" + record.PartyId, _world.Orders);
            Assert.Equal((record.PartyId, SpawnEndReason.Expired), Assert.Single(_ends));
        }

        [Fact]
        public void ReleasingAnOwnerTakesOffOnlyItsPartiesAndWaitsForBattles()
        {
            Use(Raiders);
            var first = SpawnOk("a:raiders", "contract:one");
            var second = SpawnOk("a:raiders", "contract:one");
            var other = SpawnOk("a:raiders", "contract:two");
            _world.InBattle.Add(second.PartyId);

            Assert.Equal(2, _spawner.Release("contract:one"));

            Assert.False(_world.PartyExists(first.PartyId));
            Assert.True(_world.PartyExists(second.PartyId));
            Assert.True(_registry.Find(second.PartyId)!.Releasing);
            Assert.True(_world.PartyExists(other.PartyId));

            _world.InBattle.Clear();
            _spawner.Tick();
            Assert.False(_world.PartyExists(second.PartyId));
            Assert.Equal(new[] { SpawnEndReason.Released, SpawnEndReason.Released }, _ends.Select(e => e.Reason));
            Assert.Equal(1, _registry.Count);
        }

        [Fact]
        public void ADestroyedOrVanishedPartyEndsItsRecord()
        {
            Use(Raiders);
            var beaten = SpawnOk("a:raiders");
            var vanished = SpawnOk("a:raiders");

            Assert.True(_spawner.OnPartyDestroyed(beaten.PartyId));
            Assert.False(_spawner.OnPartyDestroyed("someone_else"));
            _world.Parties.Remove(vanished.PartyId);
            _spawner.Tick();

            Assert.Equal(new[] { (beaten.PartyId, SpawnEndReason.Defeated), (vanished.PartyId, SpawnEndReason.Missing) }, _ends);
            Assert.Equal(0, _registry.Count);
        }

        [Fact]
        public void AnAmbushHoldsThenSpringsWhenThePlayerComesNear()
        {
            Use("<Spawn id=\"a:ambush\" behaviour=\"ambush\" template=\"looters_template\" min=\"5\" max=\"9\" radius=\"4\" distance=\"10\"/>");
            var record = SpawnOk("a:ambush");
            Assert.Equal(new[] { "hold:" + record.PartyId }, _world.Orders);

            _spawner.Tick();
            Assert.Single(_world.Orders);

            _world.PlayerPosition = _world.Parties[record.PartyId];
            _spawner.Tick();
            Assert.True(record.Sprung);
            Assert.Equal("engage:" + record.PartyId, _world.Orders.Last());

            _world.PlayerPosition = new MapPoint(500, 500);
            _spawner.Tick();
            Assert.Equal(2, _world.Orders.Count(o => o.StartsWith("engage:", StringComparison.Ordinal)));
        }

        [Fact]
        public void AFleeingPartyRunsAwayFromThePlayer()
        {
            Use("<Spawn id=\"a:thieves\" behaviour=\"flee\" min=\"2\" max=\"9\" radius=\"5\" distance=\"20\"><Troop id=\"looter\"/></Spawn>");
            var record = SpawnOk("a:thieves");
            Assert.Equal("hold:" + record.PartyId, _world.Orders.Last());

            _world.Parties[record.PartyId] = new MapPoint(0, 0);
            _world.PlayerPosition = new MapPoint(3, 0);
            _spawner.Tick();

            Assert.Equal($"goto:{record.PartyId}:-10:0", _world.Orders.Last());
        }

        [Fact]
        public void ATravellingPartyHeadsForTheNearestTownAndLeavesWhenItArrives()
        {
            Use("<Spawn id=\"a:smugglers\" behaviour=\"travel\" template=\"looters_template\" min=\"5\" max=\"9\" distance=\"0\"/>");
            var record = SpawnOk("a:smugglers");
            Assert.Equal("town_a", record.TargetSettlementId);
            Assert.Equal($"settlement:{record.PartyId}:town_a", _world.Orders.Last());

            _world.Parties[record.PartyId] = new MapPoint(9, 0);
            _spawner.Tick();

            Assert.False(_world.PartyExists(record.PartyId));
            Assert.Equal((record.PartyId, SpawnEndReason.Arrived), Assert.Single(_ends));
        }

        [Fact]
        public void ATravellingPartyEnteringItsTargetArrives()
        {
            Use("<Spawn id=\"a:smugglers\" behaviour=\"travel\" template=\"looters_template\" min=\"5\" max=\"9\" distance=\"0\"/>");
            _world.Settlements["town_b"] = new MapPoint(-50, 0);
            var record = _spawner.Spawn(new SpawnRequest("a:smugglers", "console") { TargetSettlementId = "town_b" }).Record!;

            Assert.False(_spawner.OnSettlementEntered(record.PartyId, "town_a"));
            Assert.True(_spawner.OnSettlementEntered(record.PartyId, "town_b"));
            Assert.Equal(SpawnEndReason.Arrived, Assert.Single(_ends).Reason);
        }

        [Fact]
        public void AnArrivalIsNotTakenForADefeat()
        {
            // The game fires MobilePartyDestroyed when LOA removes an arrived party. An escort caravan that reached its
            // town used to end as Defeated, so its contract failed.
            Use("<Spawn id=\"a:smugglers\" behaviour=\"travel\" template=\"looters_template\" min=\"5\" max=\"9\" distance=\"0\"/>");
            _world.OnDestroyed = id => _spawner.OnPartyDestroyed(id);
            var entered = SpawnOk("a:smugglers");
            Assert.True(_spawner.OnSettlementEntered(entered.PartyId, "town_a"));

            var ticked = SpawnOk("a:smugglers");
            _world.Parties[ticked.PartyId] = new MapPoint(9, 0);
            _spawner.Tick();

            Assert.Equal(new[] { SpawnEndReason.Arrived, SpawnEndReason.Arrived }, _ends.Select(e => e.Reason).ToArray());
        }

        [Fact]
        public void TravelWithNowhereToGoFails()
        {
            Use("<Spawn id=\"a:smugglers\" behaviour=\"travel\" template=\"looters_template\" min=\"5\" max=\"9\"/>");
            _world.Settlements.Clear();

            Assert.Contains("no settlement", _spawner.Spawn(new SpawnRequest("a:smugglers", "console")).Error);
        }

        [Fact]
        public void HuntReordersEveryHourAndStandingOrdersAreGivenOnce()
        {
            Use("<Spawn id=\"a:riders\" behaviour=\"hunt\" template=\"looters_template\" min=\"5\" max=\"9\"/>\n" + Raiders);
            var riders = SpawnOk("a:riders");
            var raiders = SpawnOk("a:raiders");
            _spawner.Tick();
            _spawner.Tick();

            Assert.Equal(3, _world.Orders.Count(o => o == "engage:" + riders.PartyId));
            Assert.Equal(1, _world.Orders.Count(o => o == "patrol:" + raiders.PartyId));
        }

        [Fact]
        public void TheConsoleCanOverrideTheBehaviour()
        {
            Use(Raiders);
            var result = _spawner.Spawn(new SpawnRequest("a:raiders", "console") { Behaviour = SpawnBehaviour.Hold });

            Assert.Equal(SpawnBehaviour.Hold, result.Record!.Behaviour);
            Assert.Equal("hold:" + result.Record.PartyId, _world.Orders.Last());
        }

        [Fact]
        public void AfterALoadOrphansAreRemovedAndLostRecordsDropped()
        {
            Use(Raiders);
            var kept = SpawnOk("a:raiders");
            var lost = SpawnOk("a:raiders");
            _world.Parties.Remove(lost.PartyId);
            _world.Parties["loa_spawn_orphan_9"] = new MapPoint(0, 0);
            _world.Parties["loa_spawn_fighting_8"] = new MapPoint(0, 0);
            _world.InBattle.Add("loa_spawn_fighting_8");
            _world.Parties["vanilla_party"] = new MapPoint(0, 0);

            var loaded = new SpawnRegistry();
            loaded.Load(_registry.Save());
            var spawner = new PartySpawner(loaded, null, _world, new SeededRandom(1), _clock);
            var (missing, orphans) = spawner.Reconcile();

            Assert.Equal(1, missing);
            Assert.Equal(1, orphans);
            Assert.True(_world.PartyExists(kept.PartyId));
            Assert.False(_world.PartyExists("loa_spawn_orphan_9"));
            Assert.True(_world.PartyExists("loa_spawn_fighting_8"));
            Assert.True(_world.PartyExists("vanilla_party"));

            // Orders are given again after a load.
            spawner.Tick();
            Assert.Equal(2, _world.Orders.Count(o => o == "patrol:" + kept.PartyId));
        }

        [Fact]
        public void ReleaseEverythingEmptiesTheMap()
        {
            Use(Raiders);
            SpawnOk("a:raiders", "contract:one");
            SpawnOk("a:raiders", "console");

            Assert.Equal(2, _spawner.ReleaseEverything());
            Assert.Equal(0, _registry.Count);
            Assert.Empty(_world.Parties);
            Assert.False(_spawner.ReleaseParty("anything"));
        }
    }

    public class ShippedSpawnTests
    {
        [Fact]
        public void LoaShipsASpawnForEveryBehaviourAndEveryContract()
        {
            var repo = AppContext.BaseDirectory;
            while (repo != null && !File.Exists(Path.Combine(repo, "LOA.sln")))
            {
                repo = Path.GetDirectoryName(repo);
            }

            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(repo!, "src", "LOA.Content", "ModuleData", "LOA")) });

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var spawns = set.Spawns.Entries.Select(e => e.Value).ToList();
            Assert.Equal(Enum.GetValues(typeof(SpawnBehaviour)).Cast<SpawnBehaviour>().OrderBy(b => b), spawns.Select(s => s.Behaviour).Distinct().OrderBy(b => b));
            Assert.All(spawns, s => Assert.StartsWith("{=loa_spawn_", s.Name));

            // C07, C08, C10: every shipped contract spawns a party LOA ships (or is a kind that takes no spawn), its
            // ambush is a spawn LOA ships, it has an outcome text, and its first tier is in reach early on. War
            // contracts (the notes batch after C25) are kept for the higher tiers.
            var contracts = set.Contracts.Entries.Select(e => e.Value).ToList();
            Assert.NotEmpty(contracts);
            Assert.All(contracts, c =>
            {
                if (c.Type == ContractType.Deliver)
                {
                    Assert.NotNull(c.ItemId);
                }
                else if (!ContractTemplate.TakesNoSpawn(c.Type))
                {
                    Assert.NotNull(set.Spawns.Find(c.SpawnId));
                }

                if (c.AmbushSpawnId != null)
                {
                    Assert.NotNull(set.Spawns.Find(c.AmbushSpawnId));
                }

                Assert.StartsWith("{=loa_contract_", c.Title);
                Assert.StartsWith("{=loa_contract_", c.Description);
                Assert.StartsWith("{=loa_contract_", c.Outcome);
                // The villa rescue is a short, easy job, so it is only ever three stars.
                if (c.Type == ContractType.VillageRescue)
                {
                    Assert.Equal(new[] { 3 }, c.Tiers.Select(t => t.Level));
                }
                else if (c.Type is ContractType.PrisonBreak or ContractType.PirateBounty)
                {
                    Assert.Equal(new[] { 3, 4, 5 }, c.Tiers.Select(t => t.Level));
                }
                // Holding an alley is deliberately late work.
                else if (c.Type != ContractType.War && c.Type != ContractType.Task && c.Type != ContractType.TakeAlley)
                {
                    Assert.Contains(c.Tiers, t => t.Renown <= 50);
                }

                // C09: every map icon is a sprite name (placeholders must be in a sprite category vanilla always loads).
                Assert.Matches(@"^[A-Za-z0-9_@.\\-]{1,200}$", c.MapIcon);
            });
            Assert.Contains(contracts, c => c.Tiers.Any(t => t.Renown == 0));
            Assert.Contains(contracts, c => c.Type == ContractType.Deliver);
            Assert.Contains(contracts, c => c.Type == ContractType.Escort);
            Assert.Contains(contracts, c => c.Type == ContractType.Missive);
            Assert.Contains(contracts, c => c.ReportDays > 0);
            Assert.Contains(contracts, c => c.OnSuccess.Count > 0);
        }
    }
}

namespace LOA.Tests
{
    public sealed class ContractTroopScalingTests
    {
        [Theory]
        [InlineData(0, 1, 0)]
        [InlineData(499, 10, 0)]
        [InlineData(500, 1, 1)]
        [InlineData(0, 11, 1)]
        [InlineData(500, 11, 1)]
        [InlineData(1000, 21, 1)]
        [InlineData(9000, 60, 1)]
        [InlineData(-50, 0, 0)]
        public void PrestigeAndLevelAddTroopTiersOneTierAtMost(int prestige, int level, int expected) =>
            Assert.Equal(expected, LOA.Services.Spawning.SpawnMath.TierBonus(prestige, level));
    }
}
