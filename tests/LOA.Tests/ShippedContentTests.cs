using System;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.State;
using LOA.Systems.Artifacts;
using LOA.Systems.Chains;
using LOA.Systems.Events;
using Xunit;

namespace LOA.Tests
{
    /// <summary>LOA's own content, and the test pack, must always validate and load cleanly.</summary>
    public class ShippedContentTests
    {
        private static readonly string Repo = FindRepoRoot();
        private static readonly string LoaContent = Path.Combine(Repo, "src", "LOA.Content", "ModuleData");
        private static readonly string TestPack = Path.Combine(Repo, "tests", "LOA.TestPack", "ModuleData");

        [Fact]
        public void AllContentInLoaContentValidates() => AssertValidates(LoaContent);

        [Fact]
        public void TheTestPackValidates() => AssertValidates(TestPack);

        [Fact]
        public void LoaContentLoadsWithNoIssues()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal("loa", Assert.Single(set.Packs).Id);
            Assert.True(set.ScriptedConditions.Contains("loa:is_adventurer"));
        }

        [Fact]
        public void LoaShipsABonusForEveryTraitLevel()
        {
            // C23: each of the five traits has all four levels, and every shipped event keeps an option open to everyone.
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            foreach (var trait in LOA.Services.Scripting.TraitNames.All)
            {
                var template = set.TraitBonuses.Find("loa:" + trait);
                Assert.True(template != null, trait);
                Assert.Equal(trait, template!.Trait);
                foreach (var level in new[] { -2, -1, 1, 2 })
                {
                    Assert.True(template.At(level).Count > 0, $"{trait} {level}");
                }
            }

            foreach (var entry in set.Events.Entries)
            {
                Assert.Contains(entry.Value.Options, o => LOA.Systems.Events.TraitGate.Find(o.ShowIf) == null);
            }

            Assert.True(set.Events.Entries.Count(e => e.Value.Options.Any(o => LOA.Systems.Events.TraitGate.Find(o.ShowIf) != null)) >= 8);
        }

        [Fact]
        public void EveryBaseAndNavalSkillHasAtLeastThreeDistinctDilemmasWithFixedChecks()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var skills = new[]
            {
                "OneHanded", "TwoHanded", "Polearm", "Bow", "Crossbow", "Throwing",
                "Riding", "Athletics", "Crafting", "Scouting", "Tactics", "Roguery", "Charm",
                "Leadership", "Trade", "Steward", "Medicine", "Engineering", "Mariner", "Boatswain", "Shipmaster",
            };
            foreach (var skill in skills)
            {
                var count = set.Events.Entries.Count(entry => entry.Value.Options.Any(option =>
                    option.Check is EventCheckTemplate check && check.Opponent == null && string.Equals(check.Skill, skill, StringComparison.OrdinalIgnoreCase)));
                Assert.True(count >= 3, $"{skill} has {count} distinct dilemmas with fixed checks.");
            }
        }

        [Theory]
        [InlineData(true, "loa:perfume_masterwork", 81600)]
        [InlineData(false, "loa:perfume_soft", 96150)]
        public void PerfumeChainUsesAllFourIngredientChoices(bool allPremium, string reward, int remainingGold)
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            kit.World.Gold["main_hero"] = 100000;
            var flags = new FlagStore();
            var random = new LOA.Services.SeededRandom(9);
            var artifacts = new ArtifactService(new ArtifactState(), set.ArtifactTypes, set.Artifacts, set.ArtifactNames,
                kit.World, null, kit.Modifiers, null, random, kit.Clock, null, true, LOA.Services.LoaServices.DefaultDaysInYear);
            EventService events = null!;
            ChainService chains = null!;
            ScriptContext Context(string source) => new ScriptContext(kit.World, kit.Modifiers, kit.Adventurers, kit.Clock, source)
            {
                Flags = flags,
                Artifacts = artifacts,
                Events = events,
                Chains = chains,
            };
            events = new EventService(set.Events, set.EventCategories, new EventState(), random, kit.Clock, Context, 1f);
            chains = new ChainService(set.Chains, new ChainState(), random, kit.Clock, Context, events, enabled: true);

            var start = events.PrepareById("loa:scent_of_the_road", "town", null, null, null, force: true, out var reason);
            Assert.True(start != null, reason);
            var opening = events.Resolve(start!, "premium");
            Assert.NotNull(opening);
            chains.OnEventResolved(opening!);
            foreach (var id in new[] { "loa:perfume_oil", "loa:perfume_heart", "loa:perfume_fixative" })
            {
                kit.Clock.Now += 2;
                var scene = events.NextDue("town");
                Assert.NotNull(scene);
                Assert.Equal(id, scene!.Template.Id);
                var answer = events.Resolve(scene, allPremium ? "premium" : "ordinary");
                Assert.NotNull(answer);
                chains.OnEventResolved(answer!);
            }

            Assert.Equal(remainingGold, kit.World.GetGold("main_hero"));
            var bottle = Assert.Single(artifacts.Owned);
            Assert.Equal(reward, bottle.TemplateId);
            Assert.Equal(ArtifactSlots.Trinket, bottle.Slot);
            Assert.Contains("LOA/LoaArt/artifact/perfume_bottle", artifacts.ArtOf(bottle));
            Assert.Empty(flags.Active(kit.Clock.Now));
            Assert.Equal("bottled", chains.EndedWith("loa:captains_perfume"));
        }

        [Fact]
        public void TheTestPackLoadsAfterLoaAndOverridesIt()
        {
            var set = Load(
                new PackSource("LOA", Path.Combine(LoaContent, "LOA")),
                new PackSource("LOA.TestPack", Path.Combine(TestPack, "LOA")));

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Equal(new[] { "loa", "loa_testpack" }, set.Packs.Select(p => p.Id).ToArray());
            Assert.Equal(3, set.Overrides.Count);
            Assert.Equal("loa_testpack", set.ScriptedConditions.Get("loa:is_adventurer")!.PackId);
            Assert.Equal(2, set.FindEffect("loa_testpack:reward")!.Count);
            Assert.Null(set.FindEffect("loa_testpack:to_remove"));

            var kit = new ScriptTestKit();
            kit.World.Gold["main_hero"] = 1200;
            var context = kit.Context("loa:console_script", set);
            Assert.False(set.FindCondition("loa_testpack:rich_adventurer")!.Evaluate(context).Passed);
            kit.World.Gold["main_hero"] = 6000;
            Assert.True(set.FindCondition("loa_testpack:rich_adventurer")!.Evaluate(context).Passed);

            EffectRunner.Run(set.FindEffect("loa_testpack:reward")!, context, "Test");
            Assert.Equal(6250, kit.World.Gold["main_hero"]);
            Assert.Single(kit.Modifiers.GetActive());
        }

        [Fact]
        public void TheScriptsSchemaRejectsABadId()
        {
            var file = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N") + ".xml");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "<Scripts><ScriptedCondition id=\"NoNamespace\"><Condition type=\"gold_at_least\" value=\"1\"/><Bogus/></ScriptedCondition></Scripts>");
            try
            {
                var issues = new ContentValidator(Path.Combine(Repo, "schemas")).ValidateFile(file);

                Assert.Contains(issues, i => i.Message.Contains("NoNamespace"));
                Assert.Contains(issues, i => i.Message.Contains("Bogus"));
            }
            finally
            {
                File.Delete(file);
            }
        }

        private static ContentSet Load(params PackSource[] sources) =>
            new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(sources);

        private static void AssertValidates(string directory)
        {
            var issues = new ContentValidator(Path.Combine(Repo, "schemas")).ValidateDirectory(directory, out var count);

            Assert.True(count > 0, "No content found in " + directory);
            Assert.True(issues.Count == 0, string.Join(Environment.NewLine, issues.Select(i => i.ToString())));
        }

        private static string FindRepoRoot()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "LOA.sln")))
                {
                    return dir.FullName;
                }
            }

            throw new InvalidOperationException("Could not find LOA.sln above " + AppContext.BaseDirectory);
        }
    }
}
