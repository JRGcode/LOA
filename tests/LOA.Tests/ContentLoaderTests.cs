using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The content-pack loader, run on pack folders written to a temp directory.</summary>
    public class ContentLoaderTests : IDisposable
    {
        private const string Rich = "<Condition type=\"gold_at_least\" value=\"1000\"/>";
        private const string Gold = "<Effect type=\"add_gold\" value=\"10\"/>";

        private readonly string _root = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N"));
        private readonly ScriptTestKit _kit = new ScriptTestKit();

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
        public void APackLoadsItsDefinitions()
        {
            var a = Pack("ModA", "a");
            Scripts(a, "s.xml", $"<ScriptedCondition id=\"a:rich\">{Rich}</ScriptedCondition><ScriptedEffect id=\"a:pay\">{Gold}</ScriptedEffect>");

            var set = Load(a);

            Assert.Empty(set.Issues);
            var pack = Assert.Single(set.Packs);
            Assert.Equal("a", pack.Id);
            Assert.Equal(1, pack.FileCount);
            Assert.Equal(2, pack.DefinitionCount);
            Assert.NotNull(set.FindCondition("a:rich"));
            Assert.Single(set.FindEffect("a:pay")!);
        }

        [Fact]
        public void ALaterPackReplacesAnEarlierOnesIdAndItIsLogged()
        {
            var a = Pack("ModA", "a");
            Scripts(a, "s.xml", $"<ScriptedCondition id=\"a:rich\">{Rich}</ScriptedCondition>");
            var b = Pack("ModB", "b");
            Scripts(b, "s.xml", "<ScriptedCondition id=\"a:rich\"><Condition type=\"gold_at_least\" value=\"5\"/></ScriptedCondition>");

            var set = Load(a, b);

            Assert.Empty(set.Issues);
            Assert.Equal("b", set.ScriptedConditions.Get("a:rich")!.PackId);
            var line = Assert.Single(set.Overrides);
            Assert.Contains("a:rich (from a) replaced by b", line);

            _kit.World.Gold["main_hero"] = 10;
            Assert.True(set.FindCondition("a:rich")!.Evaluate(_kit.Context()).Passed);

            // Launcher order decides: the other way round, a's definition wins.
            Assert.Equal("a", Load(b, a).ScriptedConditions.Get("a:rich")!.PackId);
        }

        [Fact]
        public void MergeAppendsAcrossPacks()
        {
            var a = Pack("ModA", "a");
            Scripts(a, "s.xml", $"<ScriptedEffect id=\"a:pay\">{Gold}</ScriptedEffect><ScriptedCondition id=\"a:ok\"><Condition type=\"gold_at_least\" value=\"1\"/></ScriptedCondition>");
            var b = Pack("ModB", "b");
            Scripts(b, "s.xml", $"<ScriptedEffect id=\"a:pay\" mode=\"merge\">{Gold.Replace("10", "5")}</ScriptedEffect><ScriptedCondition id=\"a:ok\" mode=\"merge\">{Rich}</ScriptedCondition>");

            var set = Load(a, b);

            Assert.Empty(set.Issues);
            Assert.Equal(2, set.FindEffect("a:pay")!.Count);
            Assert.Equal(2, set.Overrides.Count);
            Assert.Contains(set.Overrides, o => o.Contains("a:pay (from a) merged by b"));

            _kit.World.Gold["main_hero"] = 0;
            EffectRunner.Run(set.FindEffect("a:pay")!, _kit.Context(), "Test");
            Assert.Equal(15, _kit.World.Gold["main_hero"]);
            Assert.False(set.FindCondition("a:ok")!.Evaluate(_kit.Context()).Passed);
        }

        [Fact]
        public void RemoveDeletesAnotherPacksIdAndItIsLogged()
        {
            var a = Pack("ModA", "a");
            Scripts(a, "s.xml", $"<ScriptedEffect id=\"a:pay\">{Gold}</ScriptedEffect>");
            var b = Pack("ModB", "b");
            Scripts(b, "s.xml", "<ScriptedEffect id=\"a:pay\" mode=\"remove\"/>");

            var set = Load(a, b);

            Assert.Empty(set.Issues);
            Assert.Null(set.FindEffect("a:pay"));
            Assert.Contains("a:pay (from a) removed by b", Assert.Single(set.Overrides));
        }

        [Fact]
        public void MergingOrRemovingAnUnknownIdIsReported()
        {
            var a = Pack("ModA", "a");
            var file = Scripts(a, "s.xml", $"<ScriptedEffect id=\"a:none\" mode=\"merge\">{Gold}</ScriptedEffect>\n<ScriptedEffect id=\"a:gone\" mode=\"remove\"/>");

            var set = Load(a);

            Assert.Contains(set.Issues, i => !i.IsWarning && i.Line == 3 && i.File == file && i.Message.Contains("can't be merged"));
            Assert.Contains(set.Issues, i => i.IsWarning && i.Line == 4 && i.Message.Contains("can't be removed"));
        }

        [Fact]
        public void APackCanAddOnlyItsOwnNamespace()
        {
            var a = Pack("ModA", "a");
            var file = Scripts(a, "s.xml", $"<ScriptedCondition id=\"b:rich\">{Rich}</ScriptedCondition>\n<ScriptedCondition id=\"a:rich\">{Rich}</ScriptedCondition>");

            var set = Load(a);

            var issue = Assert.Single(set.Issues);
            Assert.Equal(file, issue.File);
            Assert.Equal(3, issue.Line);
            Assert.Contains("can only add ids that start with \"a:\"", issue.Message);
            Assert.Null(set.FindCondition("b:rich"));
            Assert.NotNull(set.FindCondition("a:rich"));
        }

        [Fact]
        public void FilesLoadInPathOrderAndADuplicateInOnePackWarns()
        {
            var a = Pack("ModA", "a");
            Scripts(a, Path.Combine("z", "late.xml"), "<ScriptedCondition id=\"a:x\"><Condition type=\"gold_at_least\" value=\"3\"/></ScriptedCondition>");
            Scripts(a, "b.xml", "<ScriptedCondition id=\"a:x\"><Condition type=\"gold_at_least\" value=\"2\"/></ScriptedCondition>");
            Scripts(a, "a.xml", "<ScriptedCondition id=\"a:x\"><Condition type=\"gold_at_least\" value=\"1\"/></ScriptedCondition>");

            var set = Load(a);

            Assert.EndsWith("late.xml", set.ScriptedConditions.Get("a:x")!.File);
            Assert.Equal(2, set.Issues.Count(i => i.IsWarning && i.Message.Contains("defined twice")));
            Assert.Equal(0, set.ErrorCount);
        }

        [Fact]
        public void UnknownRootsAndBadXmlAreSkippedAndTheRestLoads()
        {
            var a = Pack("ModA", "a");
            Write(a, "weather.xml", "<Weather/>");
            Write(a, "broken.xml", "<Scripts>\n<ScriptedCondition id=\"a:x\">\n</Scripts>");
            Scripts(a, "good.xml", $"<ScriptedCondition id=\"a:rich\">{Rich}</ScriptedCondition>");

            var set = Load(a);

            Assert.Contains(set.Issues, i => i.IsWarning && i.File.EndsWith("weather.xml") && i.Message.Contains("<Weather>"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.File.EndsWith("broken.xml") && i.Line == 3);
            Assert.NotNull(set.FindCondition("a:rich"));
        }

        [Fact]
        public void ABadDefinitionIsSkippedWithItsLine()
        {
            var a = Pack("ModA", "a");
            var file = Scripts(a, "s.xml",
                "<ScriptedCondition id=\"a:bad\"><Condition type=\"nope\"/></ScriptedCondition>\n"
                + "<ScriptedCondition id=\"Bad Id\">" + Rich + "</ScriptedCondition>\n"
                + "<ScriptedCondition>" + Rich + "</ScriptedCondition>\n"
                + "<ScriptedCondition id=\"a:m\" mode=\"mix\">" + Rich + "</ScriptedCondition>\n"
                + "<ScriptedCondition id=\"a:n\" colour=\"red\">" + Rich + "</ScriptedCondition>\n"
                + "<Something/>\n"
                + "<ScriptedCondition id=\"a:good\">" + Rich + "</ScriptedCondition>");

            var set = Load(a);

            Assert.Equal(new[] { 3, 4, 5, 6, 7, 8 }, set.Issues.Select(i => i.Line).ToArray());
            Assert.All(set.Issues, i => Assert.Equal(file, i.File));
            Assert.Equal(new[] { "a:good" }, set.ScriptedConditions.Entries.Select(e => e.Id).ToArray());
        }

        [Fact]
        public void ReferencesAreCheckedAfterEveryPackLoads()
        {
            var a = Pack("ModA", "a");
            var file = Scripts(a, "s.xml",
                "<ScriptedCondition id=\"a:uses_b\"><Condition type=\"scripted\" id=\"b:rich\"/></ScriptedCondition>\n"
                + "<ScriptedCondition id=\"a:broken\"><Condition type=\"scripted\" id=\"b:missing\"/></ScriptedCondition>\n"
                + "<ScriptedEffect id=\"a:pay\"><Effect type=\"scripted\" id=\"b:missing\"/></ScriptedEffect>");
            var b = Pack("ModB", "b");
            Scripts(b, "s.xml", $"<ScriptedCondition id=\"b:rich\">{Rich}</ScriptedCondition>");

            var set = Load(a, b);

            Assert.Equal(2, set.ErrorCount);
            Assert.Contains(set.Issues, i => i.File == file && i.Line == 4 && i.Message.Contains("no scripted condition \"b:missing\""));
            Assert.Contains(set.Issues, i => i.File == file && i.Line == 5 && i.Message.Contains("no scripted effect \"b:missing\""));

            _kit.World.Gold["main_hero"] = 5000;
            Assert.True(set.FindCondition("a:uses_b")!.Evaluate(_kit.Context(library: set)).Passed);
        }

        [Fact]
        public void ARemovedIdBreaksReferencesToIt()
        {
            var a = Pack("ModA", "a");
            Scripts(a, "s.xml", $"<ScriptedCondition id=\"a:rich\">{Rich}</ScriptedCondition><ScriptedCondition id=\"a:uses\"><Condition type=\"scripted\" id=\"a:rich\"/></ScriptedCondition>");
            var b = Pack("ModB", "b");
            Scripts(b, "s.xml", "<ScriptedCondition id=\"a:rich\" mode=\"remove\"/>");

            Assert.Contains(Load(a, b).Issues, i => !i.IsWarning && i.Message.Contains("\"a:rich\""));
        }

        [Fact]
        public void LoopsAreReported()
        {
            var a = Pack("ModA", "a");
            Scripts(a, "s.xml",
                "<ScriptedCondition id=\"a:one\"><Condition type=\"scripted\" id=\"a:two\"/></ScriptedCondition>"
                + "<ScriptedCondition id=\"a:two\"><Condition type=\"scripted\" id=\"a:one\"/></ScriptedCondition>");

            var set = Load(a);

            Assert.Contains("a:one -> a:two -> a:one", Assert.Single(set.Issues).Message);
            Assert.Contains("loop", set.FindCondition("a:one")!.Evaluate(_kit.Context(library: set)).Reason);
        }

        [Fact]
        public void PlayerTextInAPackNeedsATextId()
        {
            var a = Pack("ModA", "a");
            Scripts(a, "s.xml", "<ScriptedEffect id=\"a:x\"><Effect type=\"add_modifier\" stat=\"party_speed\" value=\"1\" source=\"Plain\"/></ScriptedEffect>");

            Assert.Contains("text id", Assert.Single(Load(a).Issues).Message);
        }

        [Fact]
        public void ContentWithoutAManifestIsSkippedWithAWarning()
        {
            var a = Folder("ModA");
            Scripts(a, "s.xml", $"<ScriptedCondition id=\"a:rich\">{Rich}</ScriptedCondition>");
            var empty = Folder("ModEmpty");

            var set = Load(a, empty, new PackSource("NoFolder", Path.Combine(_root, "missing")));

            Assert.Empty(set.Packs);
            var issue = Assert.Single(set.Issues);
            Assert.True(issue.IsWarning);
            Assert.Contains("no pack.xml", issue.Message);
        }

        [Theory]
        [InlineData("<LoaPack apiVersion=\"1\"/>", "needs an id")]
        [InlineData("<LoaPack id=\"My Pack\" apiVersion=\"1\"/>", "lower case")]
        [InlineData("<LoaPack id=\"a\"/>", "apiVersion")]
        [InlineData("<LoaPack id=\"a\" apiVersion=\"one\"/>", "not a version")]
        [InlineData("<Pack id=\"a\" apiVersion=\"1\"/>", "root must be <LoaPack>")]
        [InlineData("<LoaPack id=\"a\" apiVersion=\"1\">", "pack was skipped")]
        public void ABadManifestSkipsThePack(string manifest, string message)
        {
            var a = Folder("ModA");
            Write(a, PackManifest.FileName, manifest);
            Scripts(a, "s.xml", $"<ScriptedCondition id=\"a:rich\">{Rich}</ScriptedCondition>");

            var set = Load(a);

            Assert.Empty(set.Packs);
            var issue = Assert.Single(set.Issues);
            Assert.False(issue.IsWarning);
            Assert.Contains(message, issue.Message);
        }

        [Fact]
        public void ANewerApiVersionLoadsWithAWarning()
        {
            var a = Folder("ModA");
            Write(a, PackManifest.FileName, "<LoaPack id=\"a\" apiVersion=\"2\"/>");

            var set = Load(a);

            Assert.Single(set.Packs);
            Assert.True(Assert.Single(set.Issues).IsWarning);
        }

        [Fact]
        public void TwoPacksCannotShareAnId()
        {
            var a = Pack("ModA", "a");
            var b = Pack("ModB", "a");

            var set = Load(a, b);

            Assert.Equal("ModA", Assert.Single(set.Packs).Source.ModuleId);
            Assert.Contains("already used by module ModA", Assert.Single(set.Issues).Message);
        }

        [Fact]
        public void TheSettingsSwitchKeepsOnlyLoasOwnPack()
        {
            var sources = new[] { new PackSource("Native", "n"), new PackSource("LOA", "l"), new PackSource("ModA", "a") };

            Assert.Equal(new[] { "LOA" }, PackSource.Select(sources, false).Select(s => s.ModuleId).ToArray());
            Assert.Equal(new[] { "Native", "LOA", "ModA" }, PackSource.Select(sources, true).Select(s => s.ModuleId).ToArray());
        }

        private ContentSet Load(params PackSource[] sources) => new ContentLoader(_kit.Types).Load(sources);

        private PackSource Folder(string moduleId) => new PackSource(moduleId, Path.Combine(_root, moduleId, "ModuleData", "LOA"));

        private PackSource Pack(string moduleId, string packId)
        {
            var source = Folder(moduleId);
            Write(source, PackManifest.FileName, $"<LoaPack id=\"{packId}\" apiVersion=\"1\"/>");
            return source;
        }

        /// <summary>Writes a Scripts file. The body starts on line 3, after the declaration and the root.</summary>
        private string Scripts(PackSource source, string relativePath, string body) =>
            Write(source, relativePath, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Scripts>\n" + body + "\n</Scripts>");

        private string Write(PackSource source, string relativePath, string xml)
        {
            var path = Path.GetFullPath(Path.Combine(source.Directory, relativePath));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, xml);
            return path;
        }
    }
}
