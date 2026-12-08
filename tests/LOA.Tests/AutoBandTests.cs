using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    /// <summary>&lt;AutoBands&gt; rules: bands made for game troops no &lt;Band&gt; names.</summary>
    public class AutoBandTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N"));

        /// <summary>A game whose troops can be listed, as CampaignTroops does in game.</summary>
        private sealed class FakeListing : ITroopCatalog, ITroopListing
        {
            private readonly List<ListedTroop> _troops;

            public FakeListing(params ListedTroop[] troops)
            {
                _troops = troops.ToList();
            }

            public bool TroopExists(string troopId) => _troops.Any(t => t.Id == troopId);

            public IEnumerable<ListedTroop> AllTroops() => _troops;
        }

        private static readonly FakeListing Game = new FakeListing(
            new ListedTroop("imperial_legionary", 5, "empire", "Soldier"),
            new ListedTroop("overhaul_pikeman", 3, "vlandia", "Soldier"),
            new ListedTroop("overhaul_raider", 2, "looters", "Bandit"),
            new ListedTroop("overhaul_sellsword", 6, null, "Mercenary"),
            new ListedTroop("overhaul_peasant", 0, "vlandia", "Soldier"),
            new ListedTroop("tavern_keeper", 2, "vlandia", "Tavernkeeper"),
            new ListedTroop("mp_light_cavalry", 3, "empire", "Soldier"));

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

        [Fact]
        public void ARuleMakesBandsForUnlistedFightingTroops()
        {
            var set = Load(Game, Pack("ModA", "a",
                "<Band id=\"a:legion\" troop=\"imperial_legionary\" size=\"8\"/>"
                + "<AutoBands id=\"a:every_troop\" exclude=\"mp_*\"/>"));

            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.False(set.Bands.Contains("a:auto_imperial_legionary"));
            Assert.Equal(8, set.Bands.Find("a:legion")!.Size);

            var pikemen = set.Bands.Find("a:auto_overhaul_pikeman")!;
            Assert.Equal("overhaul_pikeman", pikemen.TroopId);
            Assert.Equal(9, pikemen.Size);
            Assert.True(pikemen.Recruitable);
            Assert.Empty(pikemen.Cultures);
            Assert.False(pikemen.Bandit);
            Assert.Equal("a:every_troop", pikemen.AutoRule);

            Assert.True(set.Bands.Find("a:auto_overhaul_raider")!.Bandit);
            Assert.Equal(4, set.Bands.Find("a:auto_overhaul_sellsword")!.Size);
            Assert.False(set.Bands.Contains("a:auto_overhaul_peasant"), "tier 0 is below the default minTier");
            Assert.False(set.Bands.Contains("a:auto_tavern_keeper"), "not a fighting occupation");
            Assert.False(set.Bands.Contains("a:auto_mp_light_cavalry"), "excluded by pattern");
        }

        [Fact]
        public void RuleFiltersAndSizesAreRead()
        {
            var set = Load(Game, Pack("ModA", "a",
                "<AutoBands id=\"a:vlandians\" recruitable=\"false\" minTier=\"0\" maxTier=\"3\" sizes=\"20 18\" cultures=\"culture:vlandia\" occupations=\"soldier\"/>"));

            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal(new[] { "a:auto_overhaul_pikeman", "a:auto_overhaul_peasant" }.OrderBy(x => x),
                set.Bands.Entries.Select(e => e.Id).OrderBy(x => x));
            Assert.Equal(20, set.Bands.Find("a:auto_overhaul_peasant")!.Size);
            Assert.Equal(18, set.Bands.Find("a:auto_overhaul_pikeman")!.Size);
            Assert.False(set.Bands.Find("a:auto_overhaul_pikeman")!.Recruitable);
        }

        [Fact]
        public void ALaterPackCanRemoveARule()
        {
            var set = Load(Game,
                Pack("ModA", "a", "<AutoBands id=\"a:every_troop\"/>"),
                Pack("ModB", "b", "<AutoBands id=\"a:every_troop\" mode=\"remove\"/>"));

            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal(0, set.Bands.Count);
        }

        [Fact]
        public void WithoutATroopListNoBandsAreMade()
        {
            var set = Load(null, Pack("ModA", "a", "<AutoBands id=\"a:every_troop\"/>"));

            Assert.Equal(1, set.AutoBandRules.Count);
            Assert.Equal(0, set.Bands.Count);
        }

        [Fact]
        public void ARuleTaggedWithASwitchedOffSettingMakesNothing()
        {
            var source = Pack("ModA", "a", "<AutoBands id=\"a:every_troop\" setting=\"calradia\"/>");
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), Game).Load(new[] { source }, new[] { SettingFilter.Calradia });

            Assert.Equal(0, set.AutoBandRules.Count);
            Assert.Equal(0, set.Bands.Count);
        }

        [Theory]
        [InlineData("<AutoBands/>", "needs an id")]
        [InlineData("<AutoBands id=\"a:x\" minTier=\"low\"/>", "minTier=\"low\"")]
        [InlineData("<AutoBands id=\"a:x\" maxTier=\"11\"/>", "maxTier=\"11\"")]
        [InlineData("<AutoBands id=\"a:x\" minTier=\"5\" maxTier=\"2\"/>", "is above maxTier")]
        [InlineData("<AutoBands id=\"a:x\" sizes=\"10 0\"/>", "sizes has \"0\"")]
        [InlineData("<AutoBands id=\"a:x\" recruitable=\"yes\"/>", "recruitable=\"yes\"")]
        [InlineData("<AutoBands id=\"a:x\" mode=\"merge\"/>", "mode=\"merge\"")]
        [InlineData("<AutoBands id=\"a:x\" troop=\"t\"/>", "unknown attribute troop")]
        public void BadRulesAreReported(string body, string message)
        {
            var set = Load(Game, Pack("ModA", "a", body));

            Assert.Contains(set.Issues, i => i.Message.Contains(message));
            Assert.Equal(0, set.Bands.Count);
        }

        [Theory]
        [InlineData("mp_*", "mp_light_cavalry", true)]
        [InlineData("mp_*", "imp_light", false)]
        [InlineData("*_contender*", "bold_contender_easy", true)]
        [InlineData("*_contender*", "contender", false)]
        [InlineData("mercenary_?", "mercenary_7", true)]
        [InlineData("mercenary_?", "mercenary_10", false)]
        [InlineData("poacher", "poacher", true)]
        [InlineData("poacher", "poacher_2", false)]
        [InlineData("*", "anything", true)]
        public void ExcludePatternsMatchIds(string pattern, string id, bool matches)
        {
            Assert.Equal(matches, AutoBandRule.Matches(pattern, id));
        }

        [Fact]
        public void TheShippedRuleLeavesOutVanillaSpecialTroops()
        {
            var root = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "LOA.sln")))
            {
                root = root.Parent;
            }

            var shipped = new PackSource("LOA", Path.Combine(root!.FullName, "src", "LOA.Content", "ModuleData", "LOA"));
            var directory = Path.Combine(shipped.Directory, "bands");
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), new FakeListing(
                new ListedTroop("mp_heavy_cavalry_empire_troop", 5, "empire", "Soldier"),
                new ListedTroop("bold_contender_hard", 3, "sturgia", "Soldier"),
                new ListedTroop("conspiracy_knight", 5, "vlandia", "Soldier"),
                new ListedTroop("guard_vlandia", 1, "vlandia", "Soldier"),
                new ListedTroop("mercenary_4", 4, "neutral_culture", "Mercenary"),
                new ListedTroop("overhaul_huscarl", 4, "sturgia", "Soldier"))).Load(new[] { shipped });

            Assert.True(Directory.Exists(directory));
            Assert.True(set.AutoBandRules.Contains("loa:every_troop"));
            var auto = set.Bands.Entries.Where(e => e.Value.AutoRule != null).Select(e => e.Value.TroopId).ToList();
            Assert.Equal(new[] { "overhaul_huscarl" }, auto);
        }

        private static ContentSet Load(ITroopCatalog? troops, params PackSource[] sources) =>
            new ContentLoader(ScriptTypeRegistry.CreateDefault(), troops).Load(sources);

        /// <summary>Writes a pack with one bands.xml. The body starts on line 3.</summary>
        private PackSource Pack(string moduleId, string packId, string body)
        {
            var source = new PackSource(moduleId, Path.Combine(_root, moduleId, "ModuleData", "LOA"));
            Directory.CreateDirectory(source.Directory);
            File.WriteAllText(Path.Combine(source.Directory, PackManifest.FileName), $"<LoaPack id=\"{packId}\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(source.Directory, "bands.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Bands>\n" + body + "\n</Bands>");
            return source;
        }
    }
}
