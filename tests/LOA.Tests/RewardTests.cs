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
using LOA.Systems.Rewards;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The player's skills and points in memory, so reward picks run without the game.</summary>
    internal sealed class FakeRewardWorld : IRewardWorld
    {
        public List<string> Skills { get; } = new List<string> { "OneHanded", "Throwing", "Riding" };

        public Dictionary<string, int> Raised { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public int Attributes { get; private set; }

        public int Focus { get; private set; }

        /// <summary>When set, every grant fails, as if there were no player hero.</summary>
        public bool NoHero { get; set; }

        public IReadOnlyList<string> SkillIds() => Skills;

        public bool RaiseSkill(string skillId, int levels)
        {
            if (NoHero || !Skills.Contains(skillId))
            {
                return false;
            }

            Raised[skillId] = (Raised.TryGetValue(skillId, out var now) ? now : 0) + levels;
            return true;
        }

        public bool AddAttributePoints(int points)
        {
            if (NoHero)
            {
                return false;
            }

            Attributes += points;
            return true;
        }

        public bool AddFocusPoints(int points)
        {
            if (NoHero)
            {
                return false;
            }

            Focus += points;
            return true;
        }
    }

    /// <summary>Writes a one-pack folder with a rewards.xml (body on line 3), and optional contracts and spawns.</summary>
    internal sealed class RewardPack : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "loa_reward_tests_" + Guid.NewGuid().ToString("N"));

        public ContentSet Load(string rewards, string? contracts = null, string spawns = ContractPack.Raiders)
        {
            var source = new PackSource("ModA", Path.Combine(_root, "ModA", "ModuleData", "LOA"));
            Directory.CreateDirectory(source.Directory);
            File.WriteAllText(Path.Combine(source.Directory, PackManifest.FileName), "<LoaPack id=\"a\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(source.Directory, "rewards.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Rewards>\n" + rewards + "\n</Rewards>");
            if (contracts != null)
            {
                File.WriteAllText(Path.Combine(source.Directory, "spawns.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Spawns>\n" + spawns + "\n</Spawns>");
                File.WriteAllText(Path.Combine(source.Directory, "contracts.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Contracts>\n" + contracts + "\n</Contracts>");
            }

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

    /// <summary>C11: reward tables, the pick of three, what each choice gives, saving and the contract hookup.</summary>
    public class RewardTests : IDisposable
    {
        private const string Everything = "<RewardTable id=\"a:all\">"
            + "<Reward kind=\"gold\" min=\"500\" max=\"1000\"/>"
            + "<Reward kind=\"prestige\" min=\"100\"/>"
            + "<Reward kind=\"band\" band=\"test:band\"/>"
            + "<Reward kind=\"bonus\" stat=\"party_speed\" value=\"10%\" days=\"30\"/>"
            + "<Reward kind=\"skill\" skill=\"Throwing\" min=\"10\"/>"
            + "<Reward kind=\"attribute\" min=\"1\"/>"
            + "<Reward kind=\"focus\" min=\"2\"/>"
            + "</RewardTable>";

        private readonly RewardPack _pack = new RewardPack();
        private readonly BandTestKit _kit = new BandTestKit();
        private readonly FakeRewardWorld _world = new FakeRewardWorld();
        private readonly RewardState _state = new RewardState();
        private readonly PrestigeStore _prestige = new PrestigeStore();
        private ContentSet _set = null!;
        private bool _bands = true;
        private int _seed = 3;

        public RewardTests()
        {
            _kit.Troops.Troop("troop_a", 2, "sturgia");
            _kit.Add(BandTestKit.Template("test:band", "troop_a", 10));
        }

        public void Dispose() => _pack.Dispose();

        private void Use(string rewards)
        {
            _set = _pack.Load(rewards);
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
        }

        private RewardService Service(int? seed = null) => new RewardService(_state, _set.RewardTables, _kit.Content.Bands, _world, _kit.World,
            _bands ? _kit.Bands : null, _prestige, _kit.Modifiers, new SeededRandom(seed ?? _seed++), _kit.Clock);

        private RewardService GearService(IRewardWorld world)
        {
            var shipped = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });
            return new RewardService(_state, shipped.RewardTables, _kit.Content.Bands, world, _kit.World, null, _prestige, _kit.Modifiers,
                new SeededRandom(5), _kit.Clock);
        }

        /// <summary>Offers a pick from a table holding only this entry, and chooses it.</summary>
        private RewardGrant Take(string entry)
        {
            Use("<RewardTable id=\"a:one\">" + entry + "</RewardTable>");
            var pick = Service().Offer("a:one", "a:source", "{=!}The source");
            Assert.NotNull(pick);
            var grant = Service().Choose(pick!.Id, 0);
            Assert.NotNull(grant);
            return grant!;
        }

        // Loading

        [Fact]
        public void ATableLoadsWithItsEntries()
        {
            Use(Everything);

            var table = _set.RewardTables.Find("a:all")!;
            Assert.Equal(7, table.Entries.Count);
            var gold = table.Entries[0];
            Assert.Equal(RewardKind.Gold, gold.Kind);
            Assert.Equal((500, 1000, 1), (gold.Min, gold.Max, gold.Weight));
            Assert.Equal(100, table.Entries[1].Max);
            var bonus = table.Entries[3];
            Assert.Equal(("party_speed", 0.1f, true, 30f), (bonus.Id, bonus.Value, bonus.Percent, bonus.Days));
            Assert.Equal("Throwing", table.Entries[4].Id);
        }

        [Theory]
        [InlineData("<Reward min=\"5\"/>")]
        [InlineData("<Reward kind=\"armour\" min=\"5\"/>")]
        [InlineData("<Reward kind=\"gold\"/>")]
        [InlineData("<Reward kind=\"gold\" min=\"0\"/>")]
        [InlineData("<Reward kind=\"gold\" min=\"500\" max=\"100\"/>")]
        [InlineData("<Reward kind=\"gold\" min=\"500\" weight=\"0\"/>")]
        [InlineData("<Reward kind=\"prestige\" min=\"20000\"/>")]
        [InlineData("<Reward kind=\"band\"/>")]
        [InlineData("<Reward kind=\"band\" band=\"NoNamespace\"/>")]
        [InlineData("<Reward kind=\"bonus\" stat=\"party_speed\" value=\"10%\"/>")]
        [InlineData("<Reward kind=\"bonus\" stat=\"party_speed\" value=\"0\" days=\"30\"/>")]
        [InlineData("<Reward kind=\"bonus\" stat=\"party_speed\" value=\"fast\" days=\"30\"/>")]
        [InlineData("<Reward kind=\"bonus\" value=\"10%\" days=\"30\"/>")]
        [InlineData("<Reward kind=\"bonus\" stat=\"party_speed\" value=\"10%\" days=\"400\"/>")]
        [InlineData("<Reward kind=\"skill\" min=\"10\"/>")]
        [InlineData("<Reward kind=\"focus\" min=\"9\"/>")]
        [InlineData("<Reward kind=\"gold\" min=\"5\" colour=\"red\"/>")]
        [InlineData("<Prize kind=\"gold\" min=\"5\"/>")]
        [InlineData("")]
        public void ABadTableIsAnErrorAndIsSkipped(string entry)
        {
            var set = _pack.Load("<RewardTable id=\"a:bad\">" + entry + "</RewardTable>");

            Assert.True(set.ErrorCount > 0);
            Assert.Null(set.RewardTables.Find("a:bad"));
            Assert.All(set.Issues.Where(i => !i.IsWarning), i => Assert.True(i.Line > 0));
        }

        [Theory]
        [InlineData("<RewardTable><Reward kind=\"gold\" min=\"5\"/></RewardTable>")]
        [InlineData("<RewardTable id=\"Bad Id\"><Reward kind=\"gold\" min=\"5\"/></RewardTable>")]
        [InlineData("<RewardTable id=\"a:t\" mode=\"swap\"><Reward kind=\"gold\" min=\"5\"/></RewardTable>")]
        [InlineData("<RewardTable id=\"a:t\" size=\"3\"><Reward kind=\"gold\" min=\"5\"/></RewardTable>")]
        [InlineData("<Table id=\"a:t\"><Reward kind=\"gold\" min=\"5\"/></Table>")]
        public void ABadTableElementIsAnError(string table)
        {
            var set = _pack.Load(table);

            Assert.True(set.ErrorCount > 0);
            Assert.Empty(set.RewardTables.Entries);
        }

        [Fact]
        public void AnAttributeTheKindDoesNotTakeIsAWarning()
        {
            var set = _pack.Load("<RewardTable id=\"a:t\"><Reward kind=\"gold\" min=\"5\" band=\"test:band\"/><Reward kind=\"band\" band=\"test:band\" min=\"3\"/></RewardTable>");

            Assert.Equal(0, set.ErrorCount);
            Assert.Equal(2, set.Issues.Count(i => i.IsWarning));
            Assert.Equal(2, set.RewardTables.Find("a:t")!.Entries.Count);
        }

        [Fact]
        public void MergeAddsEntriesAndRemoveDropsATable()
        {
            Use("<RewardTable id=\"a:t\"><Reward kind=\"gold\" min=\"5\"/></RewardTable>\n"
                + "<RewardTable id=\"a:t\" mode=\"merge\"><Reward kind=\"focus\" min=\"1\"/></RewardTable>\n"
                + "<RewardTable id=\"a:gone\"><Reward kind=\"gold\" min=\"5\"/></RewardTable>\n"
                + "<RewardTable id=\"a:gone\" mode=\"remove\"/>");

            Assert.Equal(new[] { RewardKind.Gold, RewardKind.Focus }, _set.RewardTables.Find("a:t")!.Entries.Select(e => e.Kind));
            Assert.Null(_set.RewardTables.Find("a:gone"));
        }

        [Fact]
        public void AContractTierNamesItsTableAndABadIdIsAnError()
        {
            var good = _pack.Load("<RewardTable id=\"a:t\"><Reward kind=\"gold\" min=\"5\"/></RewardTable>",
                "<Contract id=\"a:c\" type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"1\" rewards=\"a:t\"/></Contract>");
            Assert.True(good.ErrorCount == 0, string.Join(Environment.NewLine, good.Issues));
            Assert.Equal("a:t", good.Contracts.Find("a:c")!.Tier(1)!.RewardTableId);

            var bad = _pack.Load("<RewardTable id=\"a:t\"><Reward kind=\"gold\" min=\"5\"/></RewardTable>",
                "<Contract id=\"a:c\" type=\"beat_parties\" spawn=\"a:raiders\" title=\"{=a_t}T\" description=\"{=a_d}D\"><Tier level=\"1\" gold=\"1\" parties=\"1\" rewards=\"Small\"/></Contract>");
            Assert.True(bad.ErrorCount > 0);
        }

        // Drawing

        [Fact]
        public void APickOffersThreeDifferentEntries()
        {
            Use(Everything);

            for (var i = 0; i < 200; i++)
            {
                var options = Service().Draw("a:all");
                Assert.Equal(RewardService.OptionCount, options.Count);
                Assert.Equal(3, options.Select(o => o.Kind).Distinct().Count());
            }
        }

        [Fact]
        public void AmountsAreRolledInsideTheRange()
        {
            Use("<RewardTable id=\"a:t\"><Reward kind=\"gold\" min=\"500\" max=\"1000\"/></RewardTable>");

            var amounts = Enumerable.Range(0, 300).Select(_ => Assert.Single(Service().Draw("a:t")).Amount).ToList();

            Assert.All(amounts, a => Assert.InRange(a, 500, 1000));
            Assert.Contains(amounts, a => a < 600);
            Assert.Contains(amounts, a => a > 900);
        }

        [Fact]
        public void HeavierEntriesAreDrawnMoreOften()
        {
            Use("<RewardTable id=\"a:t\">"
                + "<Reward kind=\"gold\" min=\"1\" weight=\"10\"/><Reward kind=\"prestige\" min=\"1\" weight=\"10\"/>"
                + "<Reward kind=\"attribute\" min=\"1\" weight=\"10\"/><Reward kind=\"focus\" min=\"1\" weight=\"70\"/></RewardTable>");
            var service = Service(42);

            const int Rolls = 2000;
            var focusFirst = Enumerable.Range(0, Rolls).Count(_ => service.Draw("a:t")[0].Kind == RewardKind.Focus);

            Assert.InRange(focusFirst / (double)Rolls, 0.62, 0.78);
        }

        [Fact]
        public void AnySkillRollsDifferentSkills()
        {
            Use("<RewardTable id=\"a:t\">" + string.Concat(Enumerable.Repeat("<Reward kind=\"skill\" skill=\"any\" min=\"10\"/>", 8)) + "</RewardTable>");

            for (var i = 0; i < 100; i++)
            {
                var options = Service().Draw("a:t");
                Assert.Equal(3, options.Count);
                Assert.Equal(3, options.Select(o => o.Id).Distinct().Count());
                Assert.All(options, o => Assert.Contains(o.Id, _world.Skills));
            }
        }

        [Fact]
        public void ASkillIdMatchesWhateverItsCase()
        {
            Use("<RewardTable id=\"a:t\"><Reward kind=\"skill\" skill=\"throwing\" min=\"10\"/></RewardTable>");

            Assert.Equal("Throwing", Assert.Single(Service().Draw("a:t")).Id);
        }

        [Fact]
        public void EntriesTheGameCannotGiveAreLeftOut()
        {
            Use("<RewardTable id=\"a:t\">"
                + "<Reward kind=\"band\" band=\"test:band\"/><Reward kind=\"band\" band=\"a:missing\"/>"
                + "<Reward kind=\"bonus\" stat=\"not_a_stat\" value=\"5\" days=\"10\"/>"
                + "<Reward kind=\"skill\" skill=\"Juggling\" min=\"10\"/>"
                + "<Reward kind=\"gold\" min=\"5\"/></RewardTable>");

            for (var i = 0; i < 50; i++)
            {
                var options = Service().Draw("a:t");
                Assert.Equal(new[] { RewardKind.Gold, RewardKind.Band }, options.Select(o => o.Kind).OrderBy(k => k));
                Assert.Equal("test:band", options.Single(o => o.Kind == RewardKind.Band).Id);
            }
        }

        [Fact]
        public void BandsAreNeverDrawnWhileBandsAreOff()
        {
            _bands = false;
            Use("<RewardTable id=\"a:t\"><Reward kind=\"band\" band=\"test:band\" weight=\"100\"/><Reward kind=\"gold\" min=\"5\"/></RewardTable>");

            for (var i = 0; i < 50; i++)
            {
                Assert.Equal(RewardKind.Gold, Assert.Single(Service().Draw("a:t")).Kind);
            }
        }

        [Fact]
        public void PrestigeIsRaisedByPrestigeGainWhenDrawn()
        {
            _kit.AddModifier(StatKeys.PrestigeGain, 0.5f, ModifierKind.Percent);
            Use("<RewardTable id=\"a:t\"><Reward kind=\"prestige\" min=\"100\"/></RewardTable>");

            var option = Assert.Single(Service().Draw("a:t"));
            Assert.Equal(150, option.Amount);

            var pick = Service().Offer("a:t", "a:source", "{=!}S")!;
            Service().Choose(pick.Id, 0);
            Assert.Equal(150f, _prestige.Amount, 3);
        }

        [Fact]
        public void NoPickIsOfferedFromAMissingOrEmptyTable()
        {
            _bands = false;
            Use("<RewardTable id=\"a:t\"><Reward kind=\"band\" band=\"test:band\"/></RewardTable>");

            Assert.Null(Service().Offer("a:t", "a:source", "{=!}S"));
            Assert.Null(Service().Offer("a:nope", "a:source", "{=!}S"));
            Assert.Empty(_state.Pending);
        }

        // Choosing

        [Fact]
        public void GoldGoesToThePlayer()
        {
            var grant = Take("<Reward kind=\"gold\" min=\"700\"/>");

            Assert.True(grant.Given);
            Assert.Equal(700, _kit.Gold);
            Assert.Empty(_state.Pending);
        }

        [Fact]
        public void ABandJoinsTheParty()
        {
            var grant = Take("<Reward kind=\"band\" band=\"test:band\"/>");

            Assert.True(grant.Given, grant.Message);
            var band = Assert.Single(_kit.Ledger.Bands);
            Assert.Equal("test:band", band.TemplateId);
            Assert.Equal(10, _kit.Troops.GetPartyCount("troop_a"));
        }

        [Fact]
        public void ABonusIsATimedModifierNamedForTheSource()
        {
            var grant = Take("<Reward kind=\"bonus\" stat=\"party_speed\" value=\"10%\" days=\"30\"/>");

            Assert.True(grant.Given);
            var modifier = Assert.Single(_kit.Modifiers.GetActive());
            Assert.Equal(StatKeys.PartySpeed, modifier.Stat);
            Assert.Equal(ModifierKind.Percent, modifier.Kind);
            Assert.Equal(0.1f, modifier.Value, 3);
            Assert.Equal(RewardService.BonusSourcePrefix + grant.Pick.Id, modifier.SourceId);
            Assert.Equal("{=!}The source", modifier.SourceName);
            Assert.Equal(_kit.Clock.Now + 30, modifier.EndDay);
            Assert.Contains(_kit.Modifiers.Calculate(StatKeys.PartySpeed).Modifiers, m => m.SourceName == "{=!}The source");
        }

        [Fact]
        public void SkillAttributeAndFocusGoToTheHero()
        {
            Assert.True(Take("<Reward kind=\"skill\" skill=\"Riding\" min=\"15\"/>").Given);
            Assert.True(Take("<Reward kind=\"attribute\" min=\"2\"/>").Given);
            Assert.True(Take("<Reward kind=\"focus\" min=\"3\"/>").Given);

            Assert.Equal(15, _world.Raised["Riding"]);
            Assert.Equal(2, _world.Attributes);
            Assert.Equal(3, _world.Focus);
        }

        [Fact]
        public void ARewardThatCanNoLongerBeGivenIsReportedAndThePickIsSpent()
        {
            _world.NoHero = true;

            var grant = Take("<Reward kind=\"focus\" min=\"1\"/>");

            Assert.False(grant.Given);
            Assert.Empty(_state.Pending);
        }

        [Fact]
        public void AWrongPickOrIndexGivesNothingAndKeepsThePick()
        {
            Use(Everything);
            var pick = Service().Offer("a:all", "a:source", "{=!}S")!;

            Assert.Null(Service().Choose(pick.Id, 3));
            Assert.Null(Service().Choose(pick.Id, -1));
            Assert.Null(Service().Choose("reward_99", 0));
            Assert.Same(pick, Assert.Single(_state.Pending));
        }

        [Fact]
        public void DiscardDropsAPickWithoutGivingAnything()
        {
            Use("<RewardTable id=\"a:t\"><Reward kind=\"gold\" min=\"700\"/></RewardTable>");
            var pick = Service().Offer("a:t", "a:source", "{=!}S")!;

            Assert.True(Service().Discard(pick.Id));
            Assert.False(Service().Discard(pick.Id));
            Assert.Empty(_state.Pending);
            Assert.Equal(0, _kit.Gold);
        }

        // Saving

        [Fact]
        public void WaitingPicksSaveAndLoad()
        {
            Use(Everything);
            var first = Service().Offer("a:all", "a:source", "{=!}Clear the road | twice")!;
            var second = Service().Offer("a:all", "a:other", "{=!}Other")!;

            var loaded = new RewardState();
            loaded.Load(_state.Save());

            Assert.Equal(new[] { first.Id, second.Id }, loaded.Pending.Select(p => p.Id));
            var back = loaded.Find(first.Id)!;
            Assert.Equal(("a:source", "a:all", "{=!}Clear the road | twice"), (back.SourceId, back.TableId, back.SourceName));
            Assert.Equal(first.Options.Select(o => o.ToString()), back.Options.Select(o => o.ToString()));
            Assert.Equal(first.Options.Select(o => (o.Kind, o.Id, o.Amount, o.Value, o.Percent, o.Days)), back.Options.Select(o => (o.Kind, o.Id, o.Amount, o.Value, o.Percent, o.Days)));

            // Ids carry on from the save, so a new pick never takes an old one's id.
            Assert.DoesNotContain(loaded.NewId(), new[] { first.Id, second.Id });
        }

        [Fact]
        public void AnOldSaveOrABadLineLoadsCleanly()
        {
            var state = new RewardState();
            state.Load(null);
            Assert.Empty(state.Pending);

            state.Load(new List<string> { "N|4", "P|reward_1|a:s|a:t|Gold~~5~0~0~0|Name", "P|broken", "P|reward_2|a:s|a:t|Nonsense~x|Name", null! });
            Assert.Equal("reward_1", Assert.Single(state.Pending).Id);
            Assert.Equal("reward_4", state.NewId());
        }

        // Contracts

        private const string Contract = "<Contract id=\"a:c\" type=\"clear_the_road\" spawn=\"a:raiders\" days=\"10\" title=\"{=a_t}Clear\" description=\"{=a_d}Go\">"
            + "<Tier level=\"1\" gold=\"500\" parties=\"1\" rewards=\"a:t\"/><Tier level=\"2\" gold=\"500\" parties=\"1\"/></Contract>";

        private (ContractService Service, List<ContractEnd> Ends) Contracts(bool withRewards)
        {
            _set = _pack.Load("<RewardTable id=\"a:t\"><Reward kind=\"gold\" min=\"700\"/></RewardTable>", Contract);
            Assert.True(_set.ErrorCount == 0, string.Join(Environment.NewLine, _set.Issues));
            var contracts = new ContractState();
            var ends = new List<ContractEnd>();
            contracts.Ended += e => ends.Add(e);
            var clock = _kit.Clock;
            var parties = new FakePartyWorld();
            parties.CultureTroops["town_a"] = new List<SpawnTroop> { new SpawnTroop("bandit_chief", 1) };
            var spawner = new PartySpawner(new SpawnRegistry(), _set.Spawns, parties, new SeededRandom(11), clock);
            var service = new ContractService(contracts, _set.Contracts, new FakeContractWorld(), new FakeContractJournal(), spawner, _prestige,
                _kit.Modifiers, new SeededRandom(5), clock, null, null, withRewards ? Service() : null);
            return (service, ends);
        }

        [Fact]
        public void ASucceededContractOffersItsTiersPick()
        {
            var (service, ends) = Contracts(withRewards: true);
            var contract = service.StartDirect("a:c", 1, "town_a").Contract!;

            Assert.True(service.End(contract.Id, ContractOutcome.Succeeded));

            var pick = Assert.Single(_state.Pending);
            Assert.Same(pick, Assert.Single(ends).Pick);
            Assert.Equal(("a:c", "a:t"), (pick.SourceId, pick.TableId));
            Assert.Equal("{=!}Title of " + contract.Id, pick.SourceName);
        }

        [Fact]
        public void NoPickWhenTheTierNamesNoTableTheContractFailsOrPicksAreOff()
        {
            var (service, ends) = Contracts(withRewards: true);
            service.End(service.StartDirect("a:c", 2, "town_a").Contract!.Id, ContractOutcome.Succeeded);
            service.End(service.StartDirect("a:c", 1, "town_a").Contract!.Id, ContractOutcome.Failed);
            Assert.Empty(_state.Pending);
            Assert.All(ends, e => Assert.Null(e.Pick));

            var (off, offEnds) = Contracts(withRewards: false);
            off.End(off.StartDirect("a:c", 1, "town_a").Contract!.Id, ContractOutcome.Succeeded);
            Assert.Empty(_state.Pending);
            Assert.Null(Assert.Single(offEnds).Pick);
        }

        // Gear

        [Fact]
        public void AGearPickNamesThreeDifferentPiecesAndGivesTheChosenOne()
        {
            var world = new FakeGearWorld();
            var rewards = GearService(world);

            var pick = rewards.Offer("loa:gear_2", "loa:clear_the_road", "Clear the road")!;

            Assert.Equal(3, pick.Options.Select(o => o.Id).Distinct().Count());
            Assert.All(pick.Options, o => Assert.True(o.Kind == RewardKind.Gear && o.Amount == 3, o.ToString()));
            Assert.True(rewards.Choose(pick.Id, 0)!.Given);
            Assert.Equal(pick.Options[0].Id, Assert.Single(world.Given));
        }

        // Shipped content

        [Fact]
        public void ShippedContractsOnlyNameGearTablesAndTheTablesOnlyNameRealThings()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });
            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));

            var tables = set.RewardTables.Entries.Select(e => e.Value).ToList();
            Assert.Equal(new[] { "loa:contract_large", "loa:contract_medium", "loa:contract_small", "loa:gear_1", "loa:gear_2", "loa:gear_3", "loa:gear_4", "loa:gear_5" },
                tables.Select(t => t.Id).OrderBy(id => id, StringComparer.Ordinal));

            foreach (var contract in set.Contracts.Entries.Select(e => e.Value))
            {
                // Batch 2 note 10: a contract pays only what its board shows. The board states a gear pick and its tier,
                // so those are the only tables LOA's own contracts name.
                Assert.All(contract.Tiers, tier => Assert.True(tier.RewardTableId == null || tier.RewardTableId.StartsWith("loa:gear_", StringComparison.Ordinal),
                    $"{contract.Id} tier {tier.Level}"));
            }

            var modifiers = new ModifierService(new FakeClock());
            foreach (var entry in tables.SelectMany(t => t.Entries))
            {
                switch (entry.Kind)
                {
                    case RewardKind.Band:
                        Assert.True(set.Bands.Contains(entry.Id!), entry.Id);
                        break;
                    case RewardKind.Bonus:
                        Assert.True(modifiers.GetDefinition(entry.Id!) != null, entry.Id);
                        break;
                }
            }

            // Each shipped table can always fill a pick of three, even with bands off.
            Assert.All(tables, t => Assert.True(t.Entries.Count(e => e.Kind != RewardKind.Band) >= RewardService.OptionCount, t.Id));
        }
    }

    /// <summary>Game items in memory: one of every slot at every tier.</summary>
    internal sealed class FakeGearWorld : IRewardWorld, IGearWorld
    {
        public List<string> Given { get; } = new List<string>();

        public IReadOnlyList<string> GearIds(string slot, int tier) =>
            GearSlots.All.Where(own => own != "any" && own != "armour" && own != "weapon" && GearSlots.Fits(slot, own))
                .Select(own => own + "_" + tier).ToList();

        public string? ItemName(string itemId) => itemId;

        public bool GiveItem(string itemId, int count)
        {
            Given.Add(itemId);
            return true;
        }

        public IReadOnlyList<string> SkillIds() => new string[0];
        public bool RaiseSkill(string skillId, int levels) => false;
        public bool AddAttributePoints(int points) => false;
        public bool AddFocusPoints(int points) => false;
    }

    internal static class ShippedContent
    {
        public static string LoaPack => Path.Combine(RepoRoot(), "src", "LOA.Content", "ModuleData", "LOA");

        private static string RepoRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "LOA.sln")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Could not find LOA.sln above " + AppContext.BaseDirectory);
        }
    }
}
