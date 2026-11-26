using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Settlements with numbers, bandits, raids and notables' power, all in memory.</summary>
    internal sealed class FakeSettlementWorld : ISettlementWorld
    {
        public Dictionary<string, Dictionary<SettlementStat, float>> Stats { get; } = new Dictionary<string, Dictionary<SettlementStat, float>>
        {
            ["town_a"] = new Dictionary<SettlementStat, float>
            {
                [SettlementStat.Security] = 30,
                [SettlementStat.Loyalty] = 60,
                [SettlementStat.Food] = 20,
                [SettlementStat.Prosperity] = 4000,
                [SettlementStat.Militia] = 100,
            },
            ["village_1"] = new Dictionary<SettlementStat, float> { [SettlementStat.Hearth] = 300, [SettlementStat.Militia] = 20 },
            ["village_2"] = new Dictionary<SettlementStat, float> { [SettlementStat.Hearth] = 500, [SettlementStat.Militia] = 20 },
        };

        public Dictionary<string, int> Bandits { get; } = new Dictionary<string, int>();

        public Dictionary<string, int> Raided { get; } = new Dictionary<string, int>();

        public HashSet<string> AtWarSettlements { get; } = new HashSet<string>();

        public Dictionary<string, float> Power { get; } = new Dictionary<string, float>();

        /// <summary>The distance the last bandits_near asked about.</summary>
        public float LastDistance { get; private set; }

        public bool SettlementExists(string settlementId) => Stats.ContainsKey(settlementId);

        public bool TryGetStat(string settlementId, SettlementStat stat, out float value)
        {
            value = 0;
            return Stats.TryGetValue(settlementId, out var stats) && stats.TryGetValue(stat, out value);
        }

        public bool ChangeStat(string settlementId, SettlementStat stat, float amount, out float after)
        {
            if (!TryGetStat(settlementId, stat, out var value))
            {
                after = 0;
                return false;
            }

            after = Math.Max(0, value + amount);
            if (stat == SettlementStat.Security || stat == SettlementStat.Loyalty)
            {
                after = Math.Min(100, after);
            }

            Stats[settlementId][stat] = after;
            return true;
        }

        public int BanditPartiesNear(string settlementId, float distance)
        {
            LastDistance = distance;
            return Bandits.TryGetValue(settlementId, out var n) ? n : 0;
        }

        public int RaidedVillages(string settlementId) => Raided.TryGetValue(settlementId, out var n) ? n : 0;

        public bool AtWar(string settlementId) => AtWarSettlements.Contains(settlementId);

        public float HeroPower(string heroId) => Power.TryGetValue(heroId, out var p) ? p : 0;

        public bool ChangeHeroPower(string heroId, float amount)
        {
            if (!Power.ContainsKey(heroId))
            {
                return false;
            }

            Power[heroId] = Math.Max(0, Power[heroId] + amount);
            return true;
        }
    }

    public class SettlementScriptTests
    {
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeSettlementWorld _settlements = new FakeSettlementWorld();

        private ScriptContext Context(string town = "town_a")
        {
            var context = _kit.Context();
            context.Settlements = _settlements;
            context.SetSettlementScope("town", town);
            context.SetSettlementScope("target", "village_1");
            return context;
        }

        private bool Passes(string xml) => _kit.Check(xml, Context()).Passed;

        [Fact]
        public void SettlementStatComparesBelowOrAtLeast()
        {
            Assert.True(Passes("<Condition type=\"settlement_stat\" stat=\"security\" below=\"40\"/>"));
            Assert.False(Passes("<Condition type=\"settlement_stat\" stat=\"security\" below=\"30\"/>"));
            Assert.True(Passes("<Condition type=\"settlement_stat\" stat=\"loyalty\" at_least=\"60\"/>"));
            Assert.True(Passes("<Condition type=\"settlement_stat\" stat=\"hearth\" below=\"400\" settlement=\"scope:target\"/>"));
            Assert.False(Passes("<Condition type=\"settlement_stat\" stat=\"hearth\" below=\"400\"/>")); // a town has no hearths
        }

        [Theory]
        [InlineData("<Condition type=\"settlement_stat\" stat=\"security\"/>", "one of below or at_least")]
        [InlineData("<Condition type=\"settlement_stat\" stat=\"security\" below=\"1\" at_least=\"2\"/>", "one of below or at_least")]
        [InlineData("<Condition type=\"settlement_stat\" stat=\"wealth\" below=\"1\"/>", "must be security")]
        [InlineData("<Condition type=\"bandits_near\" at_least=\"0\"/>", "at_least must be 1")]
        [InlineData("<Condition type=\"villages_raided\" at_least=\"0\"/>", "at_least must be 1")]
        [InlineData("<Effect type=\"change_settlement\" stat=\"food\" value=\"0\"/>", "does nothing")]
        [InlineData("<Effect type=\"change_power\" value=\"0\" scope=\"giver\"/>", "does nothing")]
        [InlineData("<Effect type=\"spawn_patrol\" spawn=\"a:patrol\" days=\"0\"/>", "days must be more than 0")]
        [InlineData("<Effect type=\"spawn_patrol\"/>", "needs a spawn")]
        public void BadSettlementScriptsAreRejected(string xml, string message)
        {
            var parsed = xml.StartsWith("<Condition", StringComparison.Ordinal) ? (object?)_kit.Condition(xml) : _kit.Effect(xml);

            Assert.Null(parsed);
            Assert.Contains(_kit.Issues, i => i.Message.Contains(message));
        }

        [Fact]
        public void BanditsRaidsAndWarAreCounted()
        {
            _settlements.Bandits["town_a"] = 2;
            _settlements.Raided["town_a"] = 1;

            Assert.True(Passes("<Condition type=\"bandits_near\" at_least=\"2\" distance=\"8\"/>"));
            Assert.Equal(8, _settlements.LastDistance);
            Assert.False(Passes("<Condition type=\"bandits_near\" at_least=\"3\"/>"));
            Assert.Equal(Services.Scripting.Builtins.BanditsNearCondition.DefaultDistance, _settlements.LastDistance);
            Assert.True(Passes("<Condition type=\"villages_raided\"/>"));
            Assert.False(Passes("<Condition type=\"villages_raided\" at_least=\"2\"/>"));
            Assert.False(Passes("<Condition type=\"settlement_at_war\"/>"));
            _settlements.AtWarSettlements.Add("town_a");
            Assert.True(Passes("<Condition type=\"settlement_at_war\"/>"));
        }

        [Fact]
        public void SettlementScriptsFailWithoutTheirScopeOrSettlements()
        {
            Assert.False(_kit.Check("<Condition type=\"settlement_stat\" stat=\"security\" below=\"40\"/>", _kit.Context()).Passed);
            Assert.False(_kit.Check("<Condition type=\"bandits_near\" settlement=\"elsewhere\"/>", Context()).Passed);
            var gone = Context("town_gone");
            Assert.Contains("doesn't exist", _kit.Check("<Condition type=\"settlement_at_war\"/>", gone).Reason);
        }

        [Fact]
        public void ChangeSettlementMovesTheStatWithinItsLimits()
        {
            var context = Context();

            Assert.True(_kit.Effect("<Effect type=\"change_settlement\" stat=\"security\" value=\"15\"/>")!.Apply(context).Applied);
            Assert.Equal(45, _settlements.Stats["town_a"][SettlementStat.Security]);
            _kit.Effect("<Effect type=\"change_settlement\" stat=\"loyalty\" value=\"80\"/>")!.Apply(context);
            Assert.Equal(100, _settlements.Stats["town_a"][SettlementStat.Loyalty]);
            _kit.Effect("<Effect type=\"change_settlement\" stat=\"hearth\" value=\"25.5\" settlement=\"target\"/>")!.Apply(context);
            Assert.Equal(325.5f, _settlements.Stats["village_1"][SettlementStat.Hearth]);
            Assert.False(_kit.Effect("<Effect type=\"change_settlement\" stat=\"hearth\" value=\"5\"/>")!.Apply(context).Applied);
        }

        [Fact]
        public void ChangePowerOnlyMovesANotablesPower()
        {
            _kit.World.Heroes.Add("notable_1");
            _kit.World.Heroes.Add("lord_1");
            _settlements.Power["notable_1"] = 100;
            var context = Context();
            context.SetScope("giver", "notable_1");

            Assert.True(_kit.Effect("<Effect type=\"change_power\" value=\"20\" scope=\"giver\"/>")!.Apply(context).Applied);
            Assert.Equal(120, _settlements.Power["notable_1"]);

            context.SetScope("giver", "lord_1");
            Assert.False(_kit.Effect("<Effect type=\"change_power\" value=\"20\" scope=\"giver\"/>")!.Apply(context).Applied);
        }
    }

    public class FactionPatrolTests : IDisposable
    {
        private const string Patrol = "<Spawn id=\"a:patrol\" allegiance=\"faction\" behaviour=\"patrol\" min=\"10\" max=\"30\" lifetime=\"4\" name=\"{=a_p}Patrol\"/>";

        private readonly SpawnPack _pack = new SpawnPack();
        private readonly FakePartyWorld _parties = new FakePartyWorld();
        private readonly SpawnRegistry _registry = new SpawnRegistry();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private PartySpawner _spawner = null!;

        public FactionPatrolTests()
        {
            _parties.CultureTroops["town_a"] = new List<SpawnTroop> { new SpawnTroop("recruit", 3), new SpawnTroop("footman", 1) };
        }

        public void Dispose() => _pack.Dispose();

        private void Use(string body)
        {
            var set = _pack.Load(body);
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            _spawner = new PartySpawner(_registry, set.Spawns, _parties, new SeededRandom(3), _kit.Clock);
        }

        private ScriptContext Context()
        {
            var context = _kit.Context();
            context.Settlements = new FakeSettlementWorld();
            context.Spawner = _spawner;
            context.SetSettlementScope("town", "town_a");
            return context;
        }

        [Fact]
        public void SpawnPatrolSendsAFactionPartyOfTheTownsCultureFromItsGate()
        {
            Use(Patrol);

            var result = _kit.Effect("<Effect type=\"spawn_patrol\" spawn=\"a:patrol\" days=\"6\"/>")!.Apply(Context());

            Assert.True(result.Applied, result.Message);
            var made = Assert.Single(_parties.FactionCreated);
            Assert.Equal("town_a", made.Key);
            Assert.Empty(_parties.Created); // no bandit party
            Assert.All(made.Value.Troops, t => Assert.Contains(t.Key, new[] { "recruit", "footman" }));
            Assert.True(made.Value.Position.DistanceTo(new MapPoint(10, 0)) < 5);
            var record = Assert.Single(_registry.OwnedBy(SpawnPatrolEffect.OwnerPrefix + "town_a"));
            Assert.Equal(_kit.Clock.Now + 6, record.ExpiresDay, 3);
        }

        [Fact]
        public void APatrolNeedsAFactionSpawnAnOwnedTownAndTheSpawner()
        {
            Use(Patrol + "\n" + ContractPack.Raiders);
            var effect = _kit.Effect("<Effect type=\"spawn_patrol\" spawn=\"a:patrol\"/>")!;

            Assert.Contains("isn't a faction party", _kit.Effect("<Effect type=\"spawn_patrol\" spawn=\"a:raiders\"/>")!.Apply(Context()).Message);
            Assert.Contains("no spawn template", _kit.Effect("<Effect type=\"spawn_patrol\" spawn=\"a:nothing\"/>")!.Apply(Context()).Message);
            _parties.Unowned.Add("town_a");
            Assert.False(effect.Apply(Context()).Applied);
            var bare = Context();
            bare.Spawner = null;
            Assert.False(effect.Apply(bare).Applied);
            Assert.Equal(0, _registry.Count);
        }

        [Fact]
        public void AFactionSpawnNeedsItsSettlementAndTakesNoClan()
        {
            Use(Patrol);
            Assert.Contains("needs the settlement", _spawner.Spawn(new SpawnRequest("a:patrol", "console")).Error);

            var set = _pack.Load("<Spawn id=\"a:bad\" allegiance=\"faction\" clan=\"clan:looters\" behaviour=\"patrol\" min=\"1\" max=\"2\"/>");
            Assert.Contains(set.Issues, i => i.Message.Contains("takes no clan"));
            set = _pack.Load("<Spawn id=\"a:bad\" allegiance=\"friendly\" behaviour=\"patrol\" min=\"1\" max=\"2\"/>");
            Assert.Contains(set.Issues, i => i.Message.Contains("must be bandit or faction"));
        }
    }
}
