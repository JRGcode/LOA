using System;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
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
