using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    /// <summary>
    /// Switching off a setting (disableSettings="calradia" in a pack's manifest, or the Calradia content switch):
    /// tagged content goes, so does what depends on it, and LOA's own content still loads cleanly without it.
    /// </summary>
    public class SettingFilterTests : IDisposable
    {
        private static readonly string Repo = FindRepoRoot();
        private static readonly string LoaContent = Path.Combine(Repo, "src", "LOA.Content", "ModuleData", "LOA");

        private readonly string _root = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N"));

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

        private static string Event(string id, string attributes = "", string effects = "") =>
            $"<Event id=\"{id}\" title=\"{{=a_t}}Title\" text=\"{{=a_x}}Text\" trigger=\"followup\" {attributes}>"
            + $"<Option id=\"go\" text=\"{{=a_go}}Go\"><Effects>{effects}</Effects></Option></Event>";

        private static string StartEvent(string id) => $"<Effect type=\"start_event\" event=\"{id}\"/>";

        [Fact]
        public void NothingIsDroppedUnlessASettingIsSwitchedOff()
        {
            var a = Pack("ModA", "a");
            Write(a, "bands.xml", "<Bands><Band id=\"a:legion\" troop=\"troop:imperial_legionary\" size=\"8\" setting=\"calradia\"/></Bands>");

            var set = Load(a);

            Assert.True(set.Bands.Contains("a:legion"));
            Assert.Empty(set.DisabledSettings);
            Assert.Empty(set.SettingDrops);
        }

        [Fact]
        public void ALaterPacksManifestDropsAnEarlierPacksTaggedContent()
        {
            var a = Pack("ModA", "a");
            Write(a, "bands.xml", "<Bands><Band id=\"a:legion\" troop=\"troop:imperial_legionary\" size=\"8\" setting=\"calradia\"/>"
                + "<Band id=\"a:any\" troop=\"troop:imperial_archer\" size=\"8\"/></Bands>");
            Write(a, "events.xml", $"<Events>{Event("a:tyal", "setting=\"calradia\"")}{Event("a:anywhere")}</Events>");
            var lotr = Pack("Lotr", "lotr", "disableSettings=\"calradia\"");

            var set = Load(a, lotr);

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal(new[] { "calradia" }, set.DisabledSettings);
            Assert.False(set.Bands.Contains("a:legion"));
            Assert.True(set.Bands.Contains("a:any"));
            Assert.False(set.Events.Contains("a:tyal"));
            Assert.True(set.Events.Contains("a:anywhere"));
            Assert.Contains("band a:legion", set.SettingDrops);
            Assert.Contains("event a:tyal", set.SettingDrops);
        }

        [Fact]
        public void TheLoaderCanSwitchASettingOffWithoutAPack()
        {
            var a = Pack("ModA", "a");
            Write(a, "bands.xml", "<Bands><Band id=\"a:legion\" troop=\"troop:imperial_legionary\" size=\"8\" setting=\"Calradia\"/></Bands>");

            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { a }, new[] { "calradia" });

            Assert.False(set.Bands.Contains("a:legion"));
            Assert.Equal(new[] { "calradia" }, set.DisabledSettings);
        }

        [Fact]
        public void AnOverhaulCanKeepAnIdByReplacingItWithItsOwnVersion()
        {
            var a = Pack("ModA", "a");
            Write(a, "events.xml", $"<Events>{Event("a:raiders", "setting=\"calradia\"")}{Event("a:ambush", effects: StartEvent("a:raiders"))}</Events>");
            var lotr = Pack("Lotr", "lotr", "disableSettings=\"calradia\"");
            Write(lotr, "events.xml", $"<Events>{Event("a:raiders", "setting=\"middle_earth\"")}</Events>");

            var set = Load(a, lotr);

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal("lotr", set.Events.Get("a:raiders")!.PackId);
            Assert.True(set.Events.Contains("a:ambush"));
            Assert.Empty(set.SettingDrops);
        }

        [Fact]
        public void WhatDependsOnDroppedContentIsDroppedTooAllTheWayDown()
        {
            var a = Pack("ModA", "a", "disableSettings=\"calradia\"");
            Write(a, "events.xml", "<Events>"
                + Event("a:tyal", "setting=\"calradia\"")
                + Event("a:to_tyal", effects: StartEvent("a:tyal"))
                + Event("a:to_to_tyal", effects: StartEvent("a:to_tyal"))
                + Event("a:elsewhere")
                + "</Events>");
            Write(a, "scripts.xml", $"<Scripts><ScriptedEffect id=\"a:go_tyal\">{StartEvent("a:tyal")}</ScriptedEffect>"
                + "<ScriptedEffect id=\"a:pay\"><Effect type=\"add_gold\" value=\"10\"/></ScriptedEffect></Scripts>");

            var set = Load(a);

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.False(set.Events.Contains("a:to_tyal"));
            Assert.False(set.Events.Contains("a:to_to_tyal"));
            Assert.False(set.ScriptedEffects.Contains("a:go_tyal"));
            Assert.True(set.Events.Contains("a:elsewhere"));
            Assert.True(set.ScriptedEffects.Contains("a:pay"));
            Assert.Equal(new[] { "event a:tyal", "scripted effect a:go_tyal", "event a:to_tyal", "event a:to_to_tyal" }, set.SettingDrops);
        }

        [Fact]
        public void AReferenceToSomethingThatNeverExistedIsStillAnError()
        {
            var a = Pack("ModA", "a", "disableSettings=\"calradia\"");
            Write(a, "events.xml", $"<Events>{Event("a:tyal", "setting=\"calradia\"")}{Event("a:typo", effects: StartEvent("a:tyall"))}</Events>");

            var set = Load(a);

            Assert.True(set.Events.Contains("a:typo"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("there is no event \"a:tyall\""));
        }

        [Fact]
        public void ABadSettingNameInTheManifestIsAWarning()
        {
            var a = Pack("ModA", "a", "disableSettings=\"calradia, Middle-Earth\"");

            var set = Load(a);

            Assert.Equal(new[] { "calradia" }, set.DisabledSettings);
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("\"middle-earth\" is not a setting name"));
        }

        [Fact]
        public void LoaContentLoadsCleanlyWithCalradiaSwitchedOff()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { new PackSource("LOA", LoaContent) }, new[] { "calradia" });

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.NotEmpty(set.SettingDrops);

            // LOA's systems keep content that works in any world.
            Assert.True(set.Events.Count > 0, "no events left");
            Assert.True(set.Decisions.Count > 0, "no decisions left");
            Assert.True(set.Contracts.Count > 0, "no contracts left");
            Assert.True(set.CampUpgrades.Count > 0, "no camp upgrades left");
            Assert.True(set.CampPurposes.Count > 0, "no camp purposes left");
            Assert.True(set.Starts.Count > 0, "no starts left");
            Assert.True(set.ScriptedConditions.Contains("loa:is_adventurer"));
        }

        [Fact]
        public void ChoicesLoseOnlyTheDroppedChoice()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { new PackSource("LOA", LoaContent) }, new[] { "calradia" });

            var custom = set.Starts.Find("loa:custom_adventurer")!;
            Assert.DoesNotContain(custom.Offers, o => o.Kind == StartOfferKind.Band);
            Assert.Contains(custom.Offers, o => o.Kind == StartOfferKind.Purpose);
            Assert.Contains(custom.Offers, o => o.Kind == StartOfferKind.Artifact && o.Id == "loa:blade_common");

            var small = set.RewardTables.Find("loa:contract_small")!;
            Assert.NotEmpty(small.Entries);
            Assert.DoesNotContain(small.Entries, e => e.Kind == RewardKind.Band);
            Assert.Contains(set.SettingDrops, d => d.StartsWith("reward table loa:contract_small: ", StringComparison.Ordinal));
        }

        /// <summary>
        /// Catches what the loader can't follow: an id in any attribute of a kept definition (a spawn_party effect,
        /// an unlock_band, a reward pick) that names content the switch dropped. Each one found needs tagging too.
        /// A spawn_party's fallbackSpawn is left out: when it's missing the effect just has no fallback.
        /// </summary>
        [Fact]
        public void NoKeptLoaContentNamesContentThatCalradiaTakesAway()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { new PackSource("LOA", LoaContent) }, new[] { "calradia" });
            var dropped = new HashSet<string>(set.SettingDrops.Select(d => d.Substring(d.LastIndexOf(' ') + 1)), StringComparer.Ordinal);

            var problems = new List<string>();
            foreach (var file in Directory.GetFiles(LoaContent, "*.xml", SearchOption.AllDirectories))
            {
                var root = XDocument.Load(file, LoadOptions.SetLineInfo).Root!;
                if (root.Name.LocalName == "Rewards")
                {
                    continue; // The filter drops just the entries that name dropped bands and artifacts.
                }

                foreach (var definition in root.Elements().Where(e => e.Attribute("id") != null))
                {
                    var id = (string)definition.Attribute("id")!;
                    if (dropped.Contains(id) || (string?)definition.Attribute("setting") == "calradia")
                    {
                        continue;
                    }

                    foreach (var attribute in definition.DescendantsAndSelf().SelectMany(e => e.Attributes()).Where(a => (a.Name.LocalName != "id" || a.Parent != definition) && a.Name.LocalName != "fallbackSpawn"
                        && !(root.Name.LocalName == "Starts" && (a.Parent!.Name.LocalName == "Offer" || a.Parent.Name.LocalName == "Culture"))))
                    {
                        foreach (var token in attribute.Value.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (dropped.Contains(token))
                            {
                                problems.Add($"{Path.GetFileName(file)}: {id} names {token} ({attribute.Name.LocalName}=\"{attribute.Value}\")");
                            }
                        }
                    }
                }
            }

            Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Distinct()));
        }

        private static ContentSet Load(params PackSource[] sources) => new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(sources);

        private PackSource Pack(string moduleId, string packId, string manifestAttributes = "")
        {
            var source = new PackSource(moduleId, Path.Combine(_root, moduleId, "ModuleData", "LOA"));
            Write(source, PackManifest.FileName, $"<LoaPack id=\"{packId}\" apiVersion=\"1\" {manifestAttributes}/>");
            return source;
        }

        private static void Write(PackSource source, string relativePath, string xml)
        {
            var path = Path.Combine(source.Directory, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, xml);
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "LOA.sln")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new InvalidOperationException("LOA.sln not found above " + AppContext.BaseDirectory);
        }
    }
}
