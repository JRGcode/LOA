using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace LOA.Tests
{
    /// <summary>
    /// Checks the contract board window's prefab against its view models (the notes batch after C25), as
    /// EventScreenPrefabTests does for the event window: a binding to a missing property fails silently in Gauntlet.
    /// </summary>
    public sealed class ContractBoardPrefabTests
    {
        private const string RootVm = "ContractBoardVM";

        private static readonly Dictionary<string, string> Scopes = new Dictionary<string, string>
        {
            ["Offers"] = "ContractOfferVM",
            ["Stars"] = "ContractStarVM",
            ["Image"] = "ImageIdentifierVM",
            ["GiverImage"] = "ImageIdentifierVM",
            ["CloseHint"] = "HintViewModel",
            ["TakeHint"] = "HintViewModel",
            ["GoldHint"] = "HintViewModel",
            ["PrestigeHint"] = "HintViewModel",
        };

        /// <summary>Game view models the prefab binds, checked by hand against refs/1.5.7 (ImageIdentifierVM, HintViewModel).</summary>
        private static readonly Dictionary<string, HashSet<string>> GameMembers = new Dictionary<string, HashSet<string>>
        {
            ["ImageIdentifierVM"] = new HashSet<string> { "Id", "AdditionalArgs", "TextureProviderName", "IsEmpty", "IsValid" },
            ["HintViewModel"] = new HashSet<string> { "ExecuteBeginHint", "ExecuteEndHint" },
        };

        private static XDocument Prefab() =>
            XDocument.Load(Path.Combine(RepoRoot(), "src", "LOA.Core", "_Module", "GUI", "Prefabs", "LoaContractBoard.xml"));

        [Fact]
        public void EveryBindingNamesAMemberOfItsViewModel()
        {
            var members = ReadViewModelMembers();
            var problems = new List<string>();
            Walk(Prefab().Root!, RootVm, members, problems);
            Assert.Empty(problems);
        }

        [Fact]
        public void EveryListAndChildScopeIsKnown()
        {
            var scopes = Prefab().Descendants()
                .Select(e => (string?)e.Attribute("DataSource"))
                .Where(s => s != null)
                .Select(s => s!.Trim('{', '}'))
                .Distinct()
                .ToList();
            Assert.NotEmpty(scopes);
            Assert.All(scopes, s => Assert.True(Scopes.ContainsKey(s), $"DataSource {{{s}}} has no known view model"));
        }

        [Fact]
        public void CriminalOfferRowsHaveBothAHighlightAndATextLabel()
        {
            var markers = Prefab().Descendants().Where(e => (string?)e.Attribute("IsVisible") == "@IsCriminal").ToArray();
            Assert.Contains(markers, e => (string?)e.Attribute("Color") == "#EF7575FF");
            Assert.Contains(markers, e => (string?)e.Attribute("Text") == "@CriminalText");
            Assert.Contains("IsCriminal = entry.Quote.AddsCrime", ReadViewModelSource());
        }

        [Fact]
        public void EveryLoaBrushThePrefabUsesIsDefined()
        {
            var root = RepoRoot();
            var defined = new HashSet<string>();
            foreach (var file in new[] { "LoaEvent.xml", "LoaCamp.xml" })
            {
                var brushes = XDocument.Load(Path.Combine(root, "src", "LOA.Core", "_Module", "GUI", "Brushes", file));
                Assert.Equal("Brushes", brushes.Root!.Name.LocalName);
                defined.UnionWith(brushes.Root.Elements("Brush").Select(b => (string)b.Attribute("Name")!));
            }

            var used = Prefab().Descendants().Select(e => (string?)e.Attribute("Brush")).Where(b => b != null && b.StartsWith("Loa.", StringComparison.Ordinal)).Distinct().ToList();
            Assert.NotEmpty(used);
            Assert.All(used, b => Assert.True(defined.Contains(b!), $"Brush {b} is not in LoaEvent.xml or LoaCamp.xml"));
        }

        [Fact]
        public void NoWidgetBindsBothIsHiddenAndIsVisible()
        {
            var both = Prefab().Descendants().Where(e => e.Attribute("IsHidden") != null && e.Attribute("IsVisible") != null).ToList();
            Assert.Empty(both);
        }

        [Fact]
        public void EveryViewModelTextUsesALocalizationId()
        {
            var source = ReadViewModelSource();
            var texts = Regex.Matches(source, "new TextObject\\(\"([^\"]*)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.NotEmpty(texts);
            Assert.All(texts, t => Assert.True(t.StartsWith("{=loa_", StringComparison.Ordinal) || t == "{=!}", $"Text without a loa_ id: {t}"));
        }

        private static void Walk(XElement element, string vm, Dictionary<string, HashSet<string>> members, List<string> problems)
        {
            var scope = vm;
            var dataSource = (string?)element.Attribute("DataSource");
            if (dataSource != null)
            {
                var name = dataSource.Trim('{', '}');
                Check(vm, name, members, problems, "DataSource");
                if (!Scopes.TryGetValue(name, out scope))
                {
                    problems.Add($"DataSource {dataSource} has no known view model");
                    return;
                }
            }

            foreach (var attribute in element.Attributes())
            {
                var value = attribute.Value;
                if (value.StartsWith("@", StringComparison.Ordinal))
                {
                    Check(scope, value.Substring(1), members, problems, attribute.Name.LocalName);
                }
                else if (attribute.Name.LocalName.StartsWith("Command.", StringComparison.Ordinal))
                {
                    Check(scope, value, members, problems, attribute.Name.LocalName);
                }
            }

            foreach (var child in element.Elements())
            {
                Walk(child, scope, members, problems);
            }
        }

        private static void Check(string vm, string member, Dictionary<string, HashSet<string>> members, List<string> problems, string where)
        {
            if (!members.TryGetValue(vm, out var known) && !GameMembers.TryGetValue(vm, out known))
            {
                problems.Add($"{where}=\"{member}\": no view model {vm}");
            }
            else if (!known.Contains(member))
            {
                problems.Add($"{where}=\"{member}\": {vm} has no such property or command");
            }
        }

        private static string ReadViewModelSource() =>
            File.ReadAllText(Path.Combine(RepoRoot(), "src", "LOA.Core", "UI", "Contracts", "ContractBoardVM.cs"));

        private static Dictionary<string, HashSet<string>> ReadViewModelMembers()
        {
            var source = ReadViewModelSource();
            var result = new Dictionary<string, HashSet<string>>();
            var classes = Regex.Matches(source, @"public (?:sealed |abstract )?(?:partial )?class (\w+)").Cast<Match>().ToList();
            for (var i = 0; i < classes.Count; i++)
            {
                var start = classes[i].Index;
                var end = i + 1 < classes.Count ? classes[i + 1].Index : source.Length;
                var body = source.Substring(start, end - start);
                var names = new HashSet<string>();
                foreach (Match m in Regex.Matches(body, @"\[DataSourceProperty\]\s*public [\w<>?]+ (\w+)"))
                {
                    names.Add(m.Groups[1].Value);
                }

                foreach (Match m in Regex.Matches(body, @"public void (Execute\w+)\("))
                {
                    names.Add(m.Groups[1].Value);
                }

                result[classes[i].Groups[1].Value] = names;
            }

            return result;
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "LOA.sln")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new InvalidOperationException("Could not find LOA.sln above the test folder");
        }
    }
}
