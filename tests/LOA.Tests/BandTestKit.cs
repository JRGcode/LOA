using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.State;
using LOA.Systems.Bands;
using LOA.Systems.Provisions;

namespace LOA.Tests
{
    /// <summary>Troops and a party roster in memory, so the band and camp logic runs without the game.</summary>
    internal sealed class FakeTroopWorld : ITroopWorld
    {
        public Dictionary<string, TroopInfo> Troops { get; } = new Dictionary<string, TroopInfo>(StringComparer.Ordinal);

        public Dictionary<string, int> Party { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public Dictionary<string, int> RecruitCost { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>When set, AddToParty adds nothing, as if the roster refused the men.</summary>
        public bool RefuseMen { get; set; }

        /// <summary>Heroes in the party, counted in PartyMenCount but never in PartyTroops.</summary>
        public int Heroes { get; set; } = 1;

        public FakeTroopWorld Troop(string id, int tier, string culture, int cost = 100, bool mounted = false)
        {
            Troops[id] = new TroopInfo(id, id + " name", tier, culture, mounted);
            RecruitCost[id] = cost;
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

        public Dictionary<string, int> Xp { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public Dictionary<string, string[]> Upgrades { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal);

        public int XpCost { get; set; } = 100;

        public int GetPartyXp(string troopId) => Xp.TryGetValue(troopId, out var xp) ? xp : 0;

        public void SetPartyXp(string troopId, int xp)
        {
            if (GetPartyCount(troopId) > 0)
            {
                Xp[troopId] = Math.Max(0, xp);
            }
        }

        public IReadOnlyList<string> UpgradeTargets(string troopId) => Upgrades.TryGetValue(troopId, out var targets) ? targets : new string[0];

        public int GetUpgradeXpCost(string troopId, string targetId) => XpCost;

        public int GetRecruitCost(string troopId) => RecruitCost.TryGetValue(troopId, out var cost) ? cost : 0;

        public int PartyMenCount => Heroes + Party.Values.Sum();

        public IReadOnlyList<KeyValuePair<string, int>> PartyTroops() => Party.Where(p => p.Value > 0).ToList();
    }

    /// <summary>One test's troops, gold, culture, modifiers, ledger, unlocks and band templates.</summary>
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

        public BandUnlocks Unlocks { get; } = new BandUnlocks();

        public ContentSet Content { get; } = new ContentSet();

        public ProvisionStore Store { get; } = new ProvisionStore();

        public BandService Bands => new BandService(Ledger, Troops, World, Modifiers, Clock, Store);

        public ProvisionService Provisions => new ProvisionService(Store, Troops, Modifiers);

        public CampRecruitment Recruitment => new CampRecruitment(Bands, Troops, World, Modifiers, Unlocks, Content.Bands, access: Access);

        /// <summary>The clan tier, purposes and local culture the recruitment sees.</summary>
        public RecruitmentAccess Access { get; } = new RecruitmentAccess();

        /// <summary>The player's clan tier (0 until a test sets it).</summary>
        public int ClanTier
        {
            get => Access.ClanTier?.Invoke() ?? 0;
            set => Access.ClanTier = () => value;
        }

        /// <summary>A full Barracks and clan tier 2, so every tier from 1 to 6 can be recruited.</summary>
        public BandTestKit OpenAllTiers()
        {
            AddModifier(StatKeys.BandMaxTier, CampRecruitment.MaxTier - CampRecruitment.BaseMaxTier, source: "test:barracks");
            ClanTier = CampRecruitment.TopTierClanTier;
            return this;
        }

        /// <summary>The player hero's culture id.</summary>
        public string? Culture
        {
            get => World.GetCultureId("main_hero");
            set
            {
                if (value == null)
                {
                    World.Cultures.Remove("main_hero");
                }
                else
                {
                    World.Cultures["main_hero"] = value;
                }
            }
        }

        public int Gold
        {
            get => World.GetGold("main_hero");
            set => World.Gold["main_hero"] = value;
        }

        public static BandTemplate Template(string id, string troop, int size = 10, bool recruitable = true, params string[] cultures)
            => new BandTemplate(id, troop, size, recruitable, cultures, null, null, "test.xml", 1);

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
