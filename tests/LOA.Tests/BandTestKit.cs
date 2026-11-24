using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Bands;

namespace LOA.Tests
{
    /// <summary>Troops, a party roster and towns in memory, so the band and market logic runs without the game.</summary>
    internal sealed class FakeTroopWorld : ITroopWorld
    {
        public Dictionary<string, TroopInfo> Troops { get; } = new Dictionary<string, TroopInfo>(StringComparer.Ordinal);

        public Dictionary<string, int> Party { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public Dictionary<string, int> RecruitCost { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public Dictionary<string, TownInfo> Towns { get; } = new Dictionary<string, TownInfo>(StringComparer.Ordinal);

        /// <summary>When set, AddToParty adds nothing, as if the roster refused the men.</summary>
        public bool RefuseMen { get; set; }

        public string? CurrentTownId { get; set; }

        public FakeTroopWorld Troop(string id, int tier, string culture, int cost = 100)
        {
            Troops[id] = new TroopInfo(id, id + " name", tier, culture);
            RecruitCost[id] = cost;
            return this;
        }

        public FakeTroopWorld Town(string id, string culture, float prosperity = 2000f, int relation = 0)
        {
            Towns[id] = new TownInfo(id, id + " name", culture, prosperity, relation, "Owner");
            return this;
        }

        public bool TroopExists(string troopId) => Troops.ContainsKey(troopId);

        public TroopInfo? GetTroop(string troopId) => Troops.TryGetValue(troopId, out var troop) ? troop : null;

        public int GetPartyCount(string troopId) => Party.TryGetValue(troopId, out var count) ? count : 0;

        public int AddToParty(string troopId, int count)
        {
            if (RefuseMen || !Troops.ContainsKey(troopId) || count <= 0)
            {
                return 0;
            }

            Party[troopId] = GetPartyCount(troopId) + count;
            return count;
        }

        public int RemoveFromParty(string troopId, int count)
        {
            var removed = Math.Min(Math.Max(0, count), GetPartyCount(troopId));
            Party[troopId] = GetPartyCount(troopId) - removed;
            return removed;
        }

        public int GetRecruitCost(string troopId) => RecruitCost.TryGetValue(troopId, out var cost) ? cost : 0;

        public TownInfo? GetTown(string townId) => Towns.TryGetValue(townId, out var town) ? town : null;
    }

    /// <summary>One test's troops, gold, modifiers, ledger, board and band templates.</summary>
    internal sealed class BandTestKit
    {
        public BandTestKit(int seed = 1)
        {
            Modifiers = new ModifierService(Clock);
            Random = new SeededRandom(seed);
            World.Gold["main_hero"] = 0;
        }

        public FakeTroopWorld Troops { get; } = new FakeTroopWorld();

        public FakeWorld World { get; } = new FakeWorld();

        public FakeClock Clock { get; } = new FakeClock();

        public ModifierService Modifiers { get; }

        public IRandom Random { get; }

        public BandLedger Ledger { get; } = new BandLedger();

        public MarketBoard Board { get; } = new MarketBoard();

        public ContentSet Content { get; } = new ContentSet();

        public BandService Bands => new BandService(Ledger, Troops, World, Modifiers, Clock);

        public MarketService Market => new MarketService(Board, Bands, Troops, World, Modifiers, Clock, Random, Content.Bands);

        public int Gold
        {
            get => World.GetGold("main_hero");
            set => World.Gold["main_hero"] = value;
        }

        public static BandTemplate Template(string id, string troop, int size = 10, bool market = true, int weight = 10, params string[] cultures)
            => new BandTemplate(id, troop, size, market, weight, cultures, null, null, "test.xml", 1);

        /// <summary>Adds a template to the kit's registry, as a loaded pack would.</summary>
        public BandTemplate Add(BandTemplate template)
        {
            var pack = new LoadedPack("test", 1, new PackSource("Test", "."));
            if (!Content.Bands.Apply(Content, pack, template.Id, ContentMode.Replace, template, template.File, template.Line))
            {
                throw new InvalidOperationException("Could not add " + template.Id + ": " + string.Join("; ", Content.Issues));
            }

            return template;
        }

        public void AddModifier(string stat, float value, ModifierKind kind = ModifierKind.Flat, string source = "test:source")
            => Modifiers.Add(new Modifier(stat, value, kind, source, "{=loa_test}" + source));
    }
}
