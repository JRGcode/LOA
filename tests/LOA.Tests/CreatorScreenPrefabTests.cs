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
    /// Character Creator's screen prefab and its view models must agree, as for the camp screen: Gauntlet drops a
    /// binding to a missing property or command without a word. The view models derive from game types the tests
    /// can't load, so this reads their source.
    /// </summary>
    public class CreatorScreenPrefabTests
    {
        private const string RootVm = "CreatorVM";

        private static readonly Dictionary<string, string> Scopes = new Dictionary<string, string>
        {
            ["Banner"] = "ImageIdentifierVM",
            ["StartBanner"] = "ImageIdentifierVM",
            ["Portrait"] = "ImageIdentifierVM",
            ["Hero"] = "HeroViewModel",
            ["Panels"] = "CreatorPanelVM",
            ["Sections"] = "CreatorSectionVM",
            ["Tiles"] = "CreatorOptionVM",
            ["Options"] = "CreatorOptionVM",
            ["CultureLines"] = "CreatorLineVM",
            ["Lines"] = "CreatorLineVM",
            ["SummaryLines"] = "CreatorLineVM",
            ["TraitOptions"] = "CreatorOptionVM",
            ["PickedTraits"] = "CreatorOptionVM",
            ["AddTraitHint"] = "HintViewModel",
            ["Attributes"] = "CreatorAttributeVM",
            ["Skills"] = "CreatorSkillVM",
            ["Towns"] = "CreatorTownVM",
            ["Hint"] = "HintViewModel",
            ["CultureHint"] = "HintViewModel",
            ["AgeHint"] = "HintViewModel",
            ["OutfitHint"] = "HintViewModel",
            ["StartHint"] = "HintViewModel",
            ["AppearanceHint"] = "HintViewModel",
            ["BannerHint"] = "HintViewModel",
            ["RandomNameHint"] = "HintViewModel",
            ["RandomClanHint"] = "HintViewModel",
            ["RandomBannerHint"] = "HintViewModel",
            ["AddHint"] = "HintViewModel",
            ["RemoveHint"] = "HintViewModel",
            ["AddFocusHint"] = "HintViewModel",
            ["RemoveFocusHint"] = "HintViewModel",
            ["AddLevelsHint"] = "HintViewModel",
            ["RemoveLevelsHint"] = "HintViewModel",
        };

        /// <summary>Members of the game's view models the prefab binds (refs/1.5.7 TaleWorlds.Core.ViewModelCollection).</summary>
        private static readonly Dictionary<string, HashSet<string>> GameMembers = new Dictionary<string, HashSet<string>>
        {
            ["ImageIdentifierVM"] = new HashSet<string> { "Id", "AdditionalArgs", "TextureProviderName", "IsEmpty", "IsValid" },
            ["HintViewModel"] = new HashSet<string> { "ExecuteBeginHint", "ExecuteEndHint" },
            ["HeroViewModel"] = new HashSet<string>
            {
                "BannerCodeText", "BodyProperties", "CharStringId", "EquipmentCode", "IsFemale", "MountCreationKey", "StanceIndex",
                "ArmorColor1", "ArmorColor2", "Race", "IdleAction", "IdleFaceAnim",
            },
        };

        [Fact]
        public void EveryBindingNamesAMemberOfItsViewModel()
        {
            var members = ReadViewModelMembers();
            var problems = new List<string>();
            Walk(Prefab().Root!, RootVm, members, problems);
            Assert.Empty(problems);
        }

        [Fact]
        public void EveryDropdownSelectorIsASectionProperty()
        {
            var members = ReadViewModelMembers();
            var selectors = Prefab().Descendants()
                .Select(e => (string?)e.Attribute("Parameter.SelectorDataSource"))
                .Where(s => s != null)
                .Select(s => s!.Trim('{', '}'))
                .ToList();
            Assert.NotEmpty(selectors);
            Assert.All(selectors, s => Assert.Contains(s, members["CreatorSectionVM"]));
        }

        [Fact]
        public void EveryCreatorBrushThePrefabUsesIsDefined()
        {
            var brushes = XDocument.Load(Path.Combine(RepoRoot(), "src", "CharacterCreator", "_Module", "GUI", "Brushes", "CharacterCreator.xml"));
            var defined = new HashSet<string>(brushes.Root!.Elements("Brush").Select(b => (string)b.Attribute("Name")!));
            var used = Prefab().Descendants().Select(e => (string?)e.Attribute("Brush")).Where(b => b != null && b.StartsWith("CC.", StringComparison.Ordinal)).Distinct().ToList();
            Assert.NotEmpty(used);
            Assert.All(used, b => Assert.True(defined.Contains(b!), $"Brush {b} is not in CharacterCreator.xml"));
        }

        [Fact]
        public void EveryButtonHasABrush()
        {
            // A ButtonWidget or BrushWidget draws only its brush, and with none it draws a plain white box.
            var bare = Prefab().Descendants().Where(e => (e.Name.LocalName == "ButtonWidget" || e.Name.LocalName == "BrushWidget") && e.Attribute("Brush") == null)
                .Select(e => e.ToString().Split('\n')[0]).ToList();
            Assert.Empty(bare);
        }

        [Fact]
        public void TheStatButtonsAreTheClearGoldOnesAndPassTheirStateOn()
        {
            var steps = Prefab().Descendants("ButtonWidget").Where(e => (string?)e.Attribute("Brush") == "CC.Step").ToList();
            // Six stat buttons, three dice (name, clan name, banner) and the trait blade's "+" and close.
            Assert.Equal(11, steps.Count);
            Assert.Equal(new[] { "ExecuteToggleTraitBlade", "ExecuteCloseTraitBlade" },
                steps.Select(b => (string?)b.Attribute("Command.Click")).Where(c => c != null && c.Contains("TraitBlade")));
            Assert.Equal(new[] { "ExecuteRandomName", "ExecuteRandomClanName", "ExecuteRandomBanner" },
                steps.Select(b => (string?)b.Attribute("Command.Click")).Where(c => c != null && c.StartsWith("ExecuteRandom", StringComparison.Ordinal)));
            Assert.All(steps, b => Assert.Equal("true", (string?)b.Attribute("UpdateChildrenStates")));
            Assert.DoesNotContain(Prefab().Descendants(), e => ((string?)e.Attribute("Brush"))?.StartsWith("Inventory.Tuple.Extension", StringComparison.Ordinal) == true);
        }

        [Fact]
        public void TheNameBoxesAndSearchAreTyped()
        {
            var typed = Prefab().Descendants("EditableTextWidget").Select(e => (string?)e.Attribute("Text")).ToList();
            Assert.Contains("@NameText", typed);
            Assert.Contains("@ClanNameText", typed);
            Assert.Contains("@TownSearchText", typed);
        }

        [Fact]
        public void NoWidgetBindsBothIsHiddenAndIsVisible()
        {
            var both = Prefab().Descendants().Where(e => e.Attribute("IsHidden") != null && e.Attribute("IsVisible") != null).ToList();
            Assert.Empty(both);
        }

        private static XDocument Prefab() =>
            XDocument.Load(Path.Combine(RepoRoot(), "src", "CharacterCreator", "_Module", "GUI", "Prefabs", "CharacterCreatorScreen.xml"));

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

        /// <summary>Data source properties and public void Execute methods of each creator view model, with its base class's.</summary>
        private static Dictionary<string, HashSet<string>> ReadViewModelMembers()
        {
            var folder = Path.Combine(RepoRoot(), "src", "CharacterCreator", "UI");
            var source = string.Join("\n", new[] { "CreatorVM.cs", "CreatorItemVMs.cs" }.Select(f => File.ReadAllText(Path.Combine(folder, f))));
            var result = new Dictionary<string, HashSet<string>>();
            var bases = new Dictionary<string, string>();
            var classes = Regex.Matches(source, @"public (?:sealed |abstract )?(?:partial )?class (\w+)\s*:\s*(\w+)").Cast<Match>().ToList();
            for (var i = 0; i < classes.Count; i++)
            {
                var start = classes[i].Index;
                var end = i + 1 < classes.Count ? classes[i + 1].Index : source.Length;
                var body = source.Substring(start, end - start);
                var names = new HashSet<string>();
                foreach (Match m in Regex.Matches(body, @"\[DataSourceProperty\]\s*public (?:abstract |override |virtual )?[\w<>?]+ (\w+)"))
                {
                    names.Add(m.Groups[1].Value);
                }

                foreach (Match m in Regex.Matches(body, @"public (?:override )?void (Execute\w+)\("))
                {
                    names.Add(m.Groups[1].Value);
                }

                result[classes[i].Groups[1].Value] = names;
                bases[classes[i].Groups[1].Value] = classes[i].Groups[2].Value;
            }

            foreach (var name in result.Keys.ToList())
            {
                var parent = bases[name];
                while (result.TryGetValue(parent, out var inherited))
                {
                    result[name].UnionWith(inherited);
                    parent = bases[parent];
                }
            }

            Assert.Contains(RootVm, result.Keys);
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
