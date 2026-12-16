using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 4 note 4: the easy artifact format, &lt;EasyArtifacts&gt;.</summary>
    public class EasyArtifactTests : IDisposable
    {
        private const string Types =
            "<ArtifactType id=\"a:charm\" slot=\"trinket\" name=\"{=a_charm}Charm\"><Roll stat=\"party_morale\" min=\"2\" max=\"4\" kind=\"flat\"/></ArtifactType>";

        private readonly XmlPack _pack = new XmlPack();

        public void Dispose() => _pack.Dispose();

        private static ArtifactTemplate? Read(string xml, List<ContentIssue> issues, out string id) =>
            EasyArtifactDefinitions.Read(XElement.Parse(xml, LoadOptions.SetLineInfo), "mypack", "f.xml", 1, issues, out id);

        [Fact]
        public void AnEasyArtifactBecomesAUniqueWithItsIdAndTextIdsMadeForIt()
        {
            var issues = new List<ContentIssue>();
            var template = Read("<Artifact name=\"The Silver Horn\" slot=\"trinket\" description=\"A horn.\" story=\"{=my_story}Old.\">"
                + "<Bonus stat=\"party_morale\" value=\"+8\"/><Bonus stat=\"party_speed\" value=\"+4%\"/><Bonus stat=\"battle_deaths\" value=\"-6%\"/></Artifact>",
                issues, out var id)!;

            Assert.Empty(issues);
            Assert.Equal("mypack:silver_horn", id);
            Assert.Equal("mypack:silver_horn", template.Id);
            Assert.Equal("loa:charm", template.TypeId);
            Assert.Equal(ArtifactRarity.Famed, template.Rarity);
            Assert.True(template.IsUnique);
            Assert.Equal("{=mypack_artifact_silver_horn_name}The Silver Horn", template.Name);
            Assert.Equal("{=mypack_artifact_silver_horn_description}A horn.", template.Description);
            Assert.Equal("{=my_story}Old.", template.Story);

            Assert.Equal(3, template.Bonuses.Count);
            Assert.Equal(("party_morale", 8f, ModifierKind.Flat), (template.Bonuses[0].Stat, template.Bonuses[0].Value, template.Bonuses[0].Kind));
            Assert.Equal(ModifierKind.Percent, template.Bonuses[1].Kind);
            Assert.Equal(0.04f, template.Bonuses[1].Value, 5);
            Assert.Equal(-0.06f, template.Bonuses[2].Value, 5);
        }

        [Theory]
        [InlineData("helmet", "loa:helm")]
        [InlineData("Helm", "loa:helm")]
        [InlineData("armor", "loa:armour")]
        [InlineData("weapon", "loa:blade")]
        [InlineData("regalia", "loa:circlet")]
        [InlineData("banner", "loa:standard")]
        [InlineData("war_table", "loa:war_table")]
        [InlineData("reliquary", "loa:reliquary")]
        [InlineData("trophy_rack", "loa:trophy_rack")]
        public void EachSlotWordPicksLoasTypeForThatSlot(string slot, string type)
        {
            var issues = new List<ContentIssue>();
            var template = Read($"<Artifact name=\"X\" slot=\"{slot}\" rarity=\"Masterwork\"/>", issues, out _)!;
            Assert.Empty(issues);
            Assert.Equal(type, template.TypeId);
            Assert.Equal(ArtifactRarity.Masterwork, template.Rarity);
        }

        [Fact]
        public void EverySlotHasAWord()
        {
            Assert.All(ArtifactSlots.All, slot => Assert.True(EasyArtifactDefinitions.SlotTypes.ContainsKey(slot), slot));
        }

        [Theory]
        [InlineData("The Silver Horn", "silver_horn")]
        [InlineData("Tyal's Due", "tyal_s_due")]
        [InlineData("  Bow -- of the   Steppe! ", "bow_of_the_steppe")]
        [InlineData("{=x_name}The Oak Standard", "oak_standard")]
        [InlineData("Thermal Helm", "thermal_helm")]
        public void TheIdIsMadeFromTheName(string name, string slug) => Assert.Equal(slug, EasyArtifactDefinitions.Slug(name));

        [Theory]
        [InlineData("+8", 8f, ModifierKind.Flat)]
        [InlineData("8", 8f, ModifierKind.Flat)]
        [InlineData("-2.5", -2.5f, ModifierKind.Flat)]
        [InlineData("+4%", 0.04f, ModifierKind.Percent)]
        [InlineData("-6 %", -0.06f, ModifierKind.Percent)]
        public void BonusValuesAreFlatOrPercent(string text, float value, ModifierKind kind)
        {
            Assert.True(EasyArtifactDefinitions.TryParseValue(text, out var parsed, out var parsedKind));
            Assert.Equal(value, parsed, 5);
            Assert.Equal(kind, parsedKind);
        }

        [Theory]
        [InlineData("<Artifact slot=\"trinket\"/>")]
        [InlineData("<Artifact name=\"X\"/>")]
        [InlineData("<Artifact name=\"X\" slot=\"boots\"/>")]
        [InlineData("<Artifact name=\"X\" slot=\"trinket\" rarity=\"legendary\"/>")]
        [InlineData("<Artifact name=\"X\" slot=\"trinket\" colour=\"red\"/>")]
        [InlineData("<Artifact name=\"X\" slot=\"trinket\"><Bonus stat=\"party_speed\" value=\"fast\"/></Artifact>")]
        [InlineData("<Artifact name=\"X\" slot=\"trinket\"><Bonus value=\"+4%\"/></Artifact>")]
        [InlineData("<Artifact name=\"X\" slot=\"trinket\"><Modifier stat=\"party_speed\" value=\"0.1\"/></Artifact>")]
        [InlineData("<Artifact name=\"!!!\" slot=\"trinket\"/>")]
        [InlineData("<Artifact name=\"X\" id=\"NoNamespace\" slot=\"trinket\"/>")]
        public void BadEntriesAreErrors(string xml)
        {
            var issues = new List<ContentIssue>();
            Read(xml, issues, out _);
            Assert.Contains(issues, i => !i.IsWarning);
        }

        [Fact]
        public void AFileLoadsIntoTheArtifactsBesideFullArtifactFiles()
        {
            var set = _pack.Load(("Artifacts", Types),
                ("EasyArtifacts", "<Artifact name=\"The Silver Horn\" type=\"a:charm\" rarity=\"illustrious\"><Bonus stat=\"party_morale\" value=\"+8\"/></Artifact>\n"
                    + "<Artifact name=\"Second\" id=\"a:second\" type=\"a:charm\"/>"));

            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            var horn = set.Artifacts.Find("a:silver_horn")!;
            Assert.Equal(ArtifactRarity.Illustrious, horn.Rarity);
            Assert.Single(horn.Bonuses);
            Assert.NotNull(set.Artifacts.Find("a:second"));
        }

        [Fact]
        public void AnotherPacksNamespaceOrAMissingTypeIsReportedWithItsLine()
        {
            var set = _pack.Load(("EasyArtifacts", "<Artifact name=\"Horn\" type=\"a:nothing\"/>\n<Artifact name=\"Theirs\" id=\"other:theirs\" slot=\"trinket\"/>"));

            Assert.Null(set.Artifacts.Find("a:horn"));
            Assert.Null(set.Artifacts.Find("other:theirs"));
            Assert.Contains(set.Issues, i => i.Message.Contains("a:nothing") && i.Line == 3);
            Assert.Contains(set.Issues, i => i.Message.Contains("other:theirs") && i.Line == 4);
        }

        [Fact]
        public void LoasEasyArtifactsFileLoadsCleanly()
        {
            var repo = AppContext.BaseDirectory;
            while (repo != null && !File.Exists(Path.Combine(repo, "LOA.sln")))
            {
                repo = Path.GetDirectoryName(repo);
            }

            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", Path.Combine(repo!, "src", "LOA.Content", "ModuleData", "LOA")) });
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));

            var lantern = set.Artifacts.Find("loa:ferryman_lantern")!;
            Assert.Equal("loa:charm", lantern.TypeId);
            Assert.StartsWith("{=loa_artifact_ferryman_lantern_name}", lantern.Name);
            Assert.StartsWith("{=loa_artifact_ferryman_lantern_story}", lantern.Story);
            var ring = set.Artifacts.Find("loa:one_ring_of_many")!;
            Assert.Equal("loa:charm", ring.TypeId);
            Assert.Equal(3, ring.Bonuses.Count);
            Assert.NotNull(set.Artifacts.Find("loa:shield_wall_drum"));
            Assert.NotNull(set.Artifacts.Find("loa:moneylender_ledger"));

            // The illustrious homages: all there, four bonuses each, no warnings, and all can be found.
            Assert.DoesNotContain(set.Issues, issue => issue.ToString()!.Contains("homages.xml"));
            var rewards = File.ReadAllText(Path.Combine(repo!, "src", "LOA.Content", "ModuleData", "LOA", "rewards", "rewards.xml"));
            foreach (var id in new[]
            {
                "late_riser", "hollow_lance", "longpaw", "six_fingered_apology", "merely_a_scratch", "split_arrow",
                "stick_that_booms", "retired_kneecaps", "tip_jar", "round_table", "sun_bucket", "haystack_bracer", "do_over_dagger", "also_my_axe", "understudy_hammer", "big_sisters_sling", "wololo_stick", "boys_dads_axe", "cunning_plan", "destiny_furs", "blue_faced_standard", "plainest_cup", "half_heart_tooth", "restless_farmer",
            })
            {
                var artifact = set.Artifacts.Find("loa:" + id);
                Assert.NotNull(artifact);
                Assert.Equal(4, artifact!.Bonuses.Count);
                Assert.Contains($"artifact=\"loa:{id}\"", rewards);
            }
        }
    }
}
