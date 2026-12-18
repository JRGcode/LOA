using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.State;
using LOA.Systems.Bands;
using LOA.Systems.Recruitment;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Band files read by the content loader, from a pack written to a temp directory.</summary>
    public class BandDefinitionTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N"));

        private sealed class FakeCatalog : ITroopCatalog
        {
            private readonly HashSet<string> _troops;

            public FakeCatalog(params string[] troops)
            {
                _troops = new HashSet<string>(troops);
            }

            public bool Throws { get; set; }

            public bool TroopExists(string troopId) => Throws ? throw new InvalidOperationException("not ready") : _troops.Contains(troopId);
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

        [Fact]
        public void ABandLoadsWithPrefixesStrippedAndDefaults()
        {
            var set = Load(Pack("ModA", "a", "<Band id=\"a:legion\" troop=\"troop:imperial_legionary\" size=\"8\" setting=\"calradia\"/>"
                + "<Band id=\"a:mixed\" troop=\"imperial_archer\" size=\"12\" recruitable=\"false\" cultures=\"culture:empire, vlandia\" name=\"{=a_band_mixed}Mixed\"/>"));

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var legion = set.Bands.Find("a:legion")!;
            Assert.Equal("imperial_legionary", legion.TroopId);
            Assert.Equal(8, legion.Size);
            Assert.True(legion.Recruitable);
            Assert.Empty(legion.Cultures);
            Assert.Equal("calradia", legion.Setting);
            Assert.Equal(3, legion.Line);

            var mixed = set.Bands.Find("a:mixed")!;
            Assert.False(mixed.Recruitable);
            Assert.Equal(new[] { "empire", "vlandia" }, mixed.Cultures.ToArray());
            Assert.Equal("{=a_band_mixed}Mixed", mixed.Name);
            Assert.Equal(2, set.Packs[0].DefinitionCount);
        }

        [Theory]
        [InlineData("<Band id=\"a:x\" size=\"8\"/>", "needs a troop")]
        [InlineData("<Band id=\"a:x\" troop=\"troop:\" size=\"8\"/>", "names no troop")]
        [InlineData("<Band id=\"a:x\" troop=\"t\"/>", "needs a size")]
        [InlineData("<Band id=\"a:x\" troop=\"t\" size=\"51\"/>", "size=\"51\"")]
        [InlineData("<Band id=\"a:x\" troop=\"t\" size=\"ten\"/>", "size=\"ten\"")]
        [InlineData("<Band id=\"a:x\" troop=\"t\" size=\"8\" recruitable=\"yes\"/>", "recruitable=\"yes\"")]
        [InlineData("<Band id=\"a:x\" troop=\"t\" size=\"8\" market=\"false\"/>", "unknown attribute market")]
        [InlineData("<Band id=\"a:x\" troop=\"t\" size=\"8\" weight=\"3\"/>", "unknown attribute weight")]
        [InlineData("<Band id=\"a:x\" troop=\"t\" size=\"8\" colour=\"red\"/>", "unknown attribute colour")]
        [InlineData("<Band id=\"a:x\" troop=\"t\" size=\"8\" mode=\"merge\"/>", "can't be merged")]
        [InlineData("<Band id=\"a:x\" troop=\"t\" size=\"8\" mode=\"add\"/>", "mode=\"add\"")]
        [InlineData("<Band id=\"Bad\" troop=\"t\" size=\"8\"/>", "namespace:name")]
        [InlineData("<Band troop=\"t\" size=\"8\"/>", "needs an id")]
        [InlineData("<Bandd id=\"a:x\"/>", "<Bandd> can't go in <Bands>")]
        public void ABadBandIsReportedWithItsLineAndSkipped(string xml, string message)
        {
            var set = Load(Pack("ModA", "a", xml));

            var issue = Assert.Single(set.Issues, i => !i.IsWarning);
            Assert.Contains(message, issue.Message);
            Assert.Equal(3, issue.Line);
            Assert.EndsWith("bands.xml", issue.File);
            Assert.Equal(0, set.Bands.Count);
        }

        [Theory]
        [InlineData("name=\"Plain\"", "text id")]
        [InlineData("cultures=\" , \"", "cultures is empty")]
        public void SomeMistakesAreOnlyWarnings(string attribute, string message)
        {
            var set = Load(Pack("ModA", "a", $"<Band id=\"a:x\" troop=\"t\" size=\"8\" {attribute}/>"));

            var issue = Assert.Single(set.Issues);
            Assert.True(issue.IsWarning);
            Assert.Contains(message, issue.Message);
            Assert.True(set.Bands.Contains("a:x"));
        }

        [Fact]
        public void ALaterPackReplacesOrRemovesABand()
        {
            var a = Pack("ModA", "a", "<Band id=\"a:x\" troop=\"t\" size=\"8\"/><Band id=\"a:y\" troop=\"t\" size=\"8\"/>");
            var b = Pack("ModB", "b", "<Band id=\"a:x\" troop=\"u\" size=\"5\"/><Band id=\"a:y\" mode=\"remove\"/>");

            var set = Load(a, b);

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal("u", set.Bands.Find("a:x")!.TroopId);
            Assert.Equal("b", set.Bands.Get("a:x")!.PackId);
            Assert.False(set.Bands.Contains("a:y"));
            Assert.Equal(2, set.Overrides.Count);
        }

        [Fact]
        public void WithATroopCatalogABandWithAMissingTroopIsDroppedAndReported()
        {
            var set = Load(new FakeCatalog("real"), Pack("ModA", "a", "<Band id=\"a:ok\" troop=\"real\" size=\"8\"/>\n<Band id=\"a:ghost\" troop=\"troop:ghost\" size=\"8\"/>"));

            Assert.True(set.Bands.Contains("a:ok"));
            Assert.False(set.Bands.Contains("a:ghost"));
            var issue = Assert.Single(set.Issues);
            Assert.False(issue.IsWarning);
            Assert.Contains("\"ghost\"", issue.Message);
            Assert.Equal(4, issue.Line);
        }

        [Fact]
        public void WithoutACatalogTroopsAreNotChecked()
        {
            var set = Load(Pack("ModA", "a", "<Band id=\"a:ghost\" troop=\"ghost\" size=\"8\"/>"));

            Assert.Empty(set.Issues);
            Assert.True(set.Bands.Contains("a:ghost"));
        }

        [Fact]
        public void DropMissingTroopsLaterRemovesBandsAndACatalogThatThrowsOnlyWarns()
        {
            var set = Load(Pack("ModA", "a", "<Band id=\"a:ghost\" troop=\"ghost\" size=\"8\"/>"));

            var warned = ContentLoader.DropMissingTroops(set, new FakeCatalog { Throws = true });
            Assert.True(Assert.Single(warned).IsWarning);
            Assert.True(set.Bands.Contains("a:ghost"));

            var dropped = ContentLoader.DropMissingTroops(set, new FakeCatalog());
            Assert.False(Assert.Single(dropped).IsWarning);
            Assert.False(set.Bands.Contains("a:ghost"));
        }

        [Fact]
        public void AnOptionalBandWithAMissingTroopIsSkippedWithNoIssue()
        {
            var set = Load(Pack("ModA", "a", "<Band id=\"a:dlc\" troop=\"dlc_troop\" size=\"8\" optional=\"true\"/>" +
                                       "<Band id=\"a:ghost\" troop=\"ghost\" size=\"8\"/>"));
            Assert.True(set.Bands.Find("a:dlc")!.Optional);
            Assert.False(set.Bands.Find("a:ghost")!.Optional);

            var skipped = new List<string>();
            var issues = ContentLoader.DropMissingTroops(set, new FakeCatalog(), skipped);

            Assert.Equal(new[] { "a:dlc" }, skipped);
            Assert.Contains("\"ghost\"", Assert.Single(issues).Message);
            Assert.False(set.Bands.Contains("a:dlc"));
            Assert.False(set.Bands.Contains("a:ghost"));
        }

        [Fact]
        public void AnOptionalBandWhoseTroopExistsStays()
        {
            var set = Load(new FakeCatalog("dlc_troop"), Pack("ModA", "a", "<Band id=\"a:dlc\" troop=\"dlc_troop\" size=\"8\" optional=\"true\"/>"));

            Assert.Empty(set.Issues);
            Assert.True(set.Bands.Contains("a:dlc"));
        }

        [Fact]
        public void AnOptionalValueThatIsNotABooleanIsAnError()
        {
            var set = Load(Pack("ModA", "a", "<Band id=\"a:dlc\" troop=\"dlc_troop\" size=\"8\" optional=\"maybe\"/>"));

            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("optional=\"maybe\""));
            Assert.False(set.Bands.Contains("a:dlc"));
        }

        private static ContentSet Load(params PackSource[] sources) => Load(null, sources);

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

    public class ShippedBandTests
    {
        private static readonly ContentSet Shipped = LoadShipped();

        [Fact]
        public void LoaShipsBandsForEveryCulture()
        {
            var troops = Shipped.Bands.Entries.Select(e => e.Value.TroopId).ToList();

            foreach (var culture in new[] { "imperial_", "sturgian_", "aserai_", "battanian_", "khuzait_", "vlandian_", "nord_" })
            {
                Assert.True(troops.Count(t => t.StartsWith(culture, StringComparison.Ordinal)) >= 9, culture);
            }
        }

        [Fact]
        public void EveryShippedBandIsTaggedCalradiaAndUnderLoasNamespace()
        {
            Assert.All(Shipped.Bands.Entries, e =>
            {
                Assert.StartsWith("loa:", e.Id);
                Assert.Equal("calradia", e.Value.Setting);
            });
        }

        [Fact]
        public void WarSailsBandsAreOptionalBecauseTheirTroopsComeWithTheDlc()
        {
            var warSails = Shipped.Bands.Entries.Where(e => IsWarSailsTroop(e.Value.TroopId)).ToList();

            Assert.Contains(warSails, e => e.Value.TroopId.StartsWith("nord_", StringComparison.Ordinal));
            Assert.Contains(warSails, e => e.Value.TroopId == "empire_marine_t5");
            Assert.All(warSails, e => Assert.True(e.Value.Optional, e.Id));
            Assert.All(Shipped.Bands.Entries.Where(e => !IsWarSailsTroop(e.Value.TroopId)), e => Assert.False(e.Value.Optional, e.Id));
        }

        [Theory]
        [InlineData("eastern_mercenary")]
        [InlineData("western_crossbow_t5")]
        [InlineData("looter")]
        [InlineData("steppe_bandits_boss")]
        [InlineData("gangster_3")]
        [InlineData("ghilman_tier_1")]
        [InlineData("forest_people_tier_3")]
        [InlineData("vlandian_squire")]
        [InlineData("khuzait_militia_veteran_archer")]
        [InlineData("caravan_guard_aserai")]
        [InlineData("naval_caravan_guard_empire")]
        [InlineData("southern_pirates_chief")]
        public void EveryOtherGameTroopHasALockedBand(string troopId)
        {
            var band = Assert.Single(Shipped.Bands.Entries, e => e.Value.TroopId == troopId).Value;

            Assert.False(band.Recruitable);
        }

        /// <summary>Troops that War Sails (NavalDLC) adds: the Nords, the marines, naval caravans, its pirates and the Sea Hounds.</summary>
        private static bool IsWarSailsTroop(string troopId) =>
            troopId.StartsWith("nord_", StringComparison.Ordinal)
            || troopId.StartsWith("naval_", StringComparison.Ordinal)
            || troopId.StartsWith("southern_pirates_", StringComparison.Ordinal)
            || troopId.StartsWith("sea_hounds", StringComparison.Ordinal)
            || troopId.EndsWith("_nord", StringComparison.Ordinal)
            || troopId.Contains("_marine_")
            || troopId == "vlandian_sea_trader"
            || troopId == "vlandian_fortune_seekers";

        [Theory]
        [InlineData("battanian_raider")]
        [InlineData("battanian_wildling")]
        [InlineData("battanian_marine_t4")]
        [InlineData("battanian_marine_t5")]
        [InlineData("imperial_elite_menavliaton")]
        [InlineData("aserai_mameluke_guard")]
        [InlineData("sturgian_ulfhednar")]
        [InlineData("sturgian_veteran_warrior")]
        [InlineData("vlandian_pikeman")]
        [InlineData("khuzait_heavy_lancer")]
        [InlineData("nord_hew-bearer")]
        public void RegularLineAndMarineTroopsAreRecruitable(string troopId)
        {
            Assert.Contains(Shipped.Bands.Entries, e => e.Value.TroopId == troopId && e.Value.Recruitable);
        }

        [Fact]
        public void EachCulturesTopLineRunsFromTierOneToTierSix()
        {
            var elites = new[] { "loa:battanian_fian_champion", "loa:imperial_elite_cataphract", "loa:aserai_vanguard_faris",
                "loa:khuzait_khans_guard", "loa:druzhinnik_champion", "loa:vlandian_banner_knight", "loa:nord_huscarl" };
            foreach (var id in elites)
            {
                var band = Shipped.Bands.Find(id)!;
                Assert.True(band.Recruitable, id);
                Assert.Equal(4, band.Size);
            }

            var recruits = new[] { "loa:imperial_recruit", "loa:aserai_recruit", "loa:battanian_volunteer" };
            Assert.All(recruits, id => Assert.True(Shipped.Bands.Find(id)!.Recruitable, id));
        }

        [Fact]
        public void LockedBandsCarryTheGroupsThePurposesOpen()
        {
            var groups = Shipped.Bands.Entries.Select(e => e.Value.Group).Where(g => g != null).Distinct().ToList();
            foreach (var group in new[] { "mercenary", "caravan", "militia", "noble", "sea", "regional_bandits" })
            {
                Assert.Contains(group, groups);
            }

            Assert.Equal("mercenary", Shipped.Bands.Entries.Single(e => e.Value.TroopId == "eastern_mercenary").Value.Group);
            Assert.Equal("caravan", Shipped.Bands.Entries.Single(e => e.Value.TroopId == "caravan_guard_aserai").Value.Group);
        }

        [Fact]
        public void EveryCalradianHomelandHasItsOwnBanditGangsForTheBrigand()
        {
            var gangs = Shipped.Bands.Entries.Select(e => e.Value).Where(b => b.Group == "regional_bandits").ToList();
            Assert.All(gangs, b => Assert.False(b.Recruitable, b.Id));
            Assert.All(gangs, b => Assert.True(b.Bandit, b.Id));
            foreach (var culture in new[] { "empire", "vlandia", "sturgia", "battania", "aserai", "khuzait", "nord" })
            {
                Assert.True(gangs.Count(b => b.IsForCulture(culture, null)) >= 4, culture);
            }

            Assert.Contains(gangs, b => b.Id == "loa:steppe_bandits_boss" && b.Cultures.SequenceEqual(new[] { "khuzait" }));
            Assert.Contains(gangs, b => b.Id == "loa:desert_bandits_bandit" && b.Cultures.SequenceEqual(new[] { "aserai" }));
        }

        [Fact]
        public void SwordSistersUseUnlockOnlyBandsAndBothDecisionsLoad()
        {
            var bands = Shipped.Bands.Entries.Select(e => e.Value).Where(b => b.TroopId.StartsWith("sword_sisters_", StringComparison.Ordinal)).ToList();
            Assert.Equal(4, bands.Count);
            Assert.All(bands, b => Assert.False(b.Recruitable));
            Assert.NotNull(Shipped.Decisions.Find("loa:sword_sisters_charter"));
            Assert.NotNull(Shipped.Decisions.Find("loa:sword_sisters_veterans"));
        }

        private static ContentSet LoadShipped()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "LOA.sln")))
                {
                    var source = new PackSource("LOA", Path.Combine(dir.FullName, "src", "LOA.Content", "ModuleData", "LOA"));
                    return new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { source });
                }
            }

            throw new InvalidOperationException("Could not find LOA.sln above " + AppContext.BaseDirectory);
        }
    }

    public class SavedBandTests
    {
        [Fact]
        public void ABandRoundTrips()
        {
            var original = new Band(4, "loa:imperial_legionary", "imperial_legionary", 8, 812.5, "camp");

            Assert.True(SavedBand.From(original).TryRestore(out var restored, out var error), error);

            Assert.Equal(original.ToString(), restored!.ToString());
            Assert.Equal(812.5, restored.AcquiredDay);
            Assert.Equal("camp", restored.Source);
        }

        [Fact]
        public void BadRecordsAreSkippedWithAReason()
        {
            var saved = new List<SavedBand?>
            {
                new SavedBand(1, "loa:a", "t", 8, 1, "x"),
                new SavedBand(0, "loa:b", "t", 8, 1, "x"),
                new SavedBand(2, null, "t", 8, 1, "x"),
                new SavedBand(3, "loa:c", " ", 8, 1, "x"),
                new SavedBand(4, "loa:d", "t", 0, 1, "x"),
                null,
                new SavedBand(5, "loa:e", "t", 8, double.NaN, null),
            };

            var bands = SavedBand.RestoreAll(saved, out var skipped);

            Assert.Equal(new[] { 1, 5 }, bands.Select(b => b.Number).ToArray());
            Assert.Equal(0d, bands[1].AcquiredDay);
            Assert.Equal(string.Empty, bands[1].Source);
            Assert.Equal(5, skipped.Count);
        }

        [Fact]
        public void NoSavedBandsIsAnEmptyList()
        {
            Assert.Empty(SavedBand.RestoreAll(null, out var skipped));
            Assert.Empty(skipped);
        }

        [Fact]
        public void TheRetiredOfferClassKeepsItsFiveSavedFields()
        {
            // C02 saves hold SavedMarketOffer records; the class must keep its saved fields for them to load.
            var names = typeof(SavedMarketOffer)
                .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Select(f => f.Name)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(new[] { "_slot", "_sold", "_templateId", "_townId", "_week" }, names);
        }
    }

    public class TavernLockdownTests
    {
        [Theory]
        [InlineData(true, true, true, true)]
        [InlineData(true, true, false, false)]
        [InlineData(true, false, true, false)]
        [InlineData(false, true, true, false)]
        public void TavernMercenariesCloseOnlyForAdventurersUnderLockdownWithBandsOn(bool lockdown, bool bands, bool adventurer, bool closed)
        {
            var settings = new DefaultLoaSettings { RecruitmentLockdown = lockdown, BandsEnabled = bands };

            Assert.Equal(closed, RecruitmentLockdown.ClosesTavernMercenaries(settings, adventurer));
        }

        [Fact]
        public void BandsAreOnByDefault() => Assert.True(new DefaultLoaSettings().BandsEnabled);
    }
}
