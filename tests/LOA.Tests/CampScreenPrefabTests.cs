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
    /// U01: the camp screen's prefab and its view models must agree. Gauntlet drops a binding to a missing property
    /// or command without a word, so a typo would only show as a blank label or a dead button in game. The view
    /// models derive from game types the tests can't load, so this reads their source instead of reflecting.
    /// </summary>
    public class CampScreenPrefabTests
    {
        private const string RootVm = "CampScreenVM";

        /// <summary>Which view model each list or child DataSource binds to. Game view models are checked by name only.</summary>
        private static readonly Dictionary<string, string> Scopes = new Dictionary<string, string>
        {
            ["Bands"] = "CampBandVM",
            ["Recruits"] = "CampRecruitVM",
            ["Central"] = "CampBuildingVM",
            ["Slots"] = "CampSlotVM",
            ["Building"] = "CampBuildingVM",
            ["Detail"] = "CampDetailVM",
            ["Tiers"] = "CampTierVM",
            ["LevelLines"] = "CampLineVM",
            ["PickerOptions"] = "CampAttachmentOptionVM",
            ["ClosePickerHint"] = "HintViewModel",
            ["Options"] = "CampOptionVM",
            ["Purposes"] = "CampPurposeVM",
            ["PurposeDetail"] = "CampPurposeVM",
            ["Bonuses"] = "CampBonusVM",
            ["Image"] = "ImageIdentifierVM",
            ["RefillAllHint"] = "HintViewModel",
            ["RefillGoldHint"] = "HintViewModel",
            ["RefillProvisionsHint"] = "HintViewModel",
            ["RecruitHint"] = "HintViewModel",
            ["BuildHint"] = "HintViewModel",
            ["ChooseHint"] = "HintViewModel",
            ["ItemHint"] = "HintViewModel",
            ["SlotsHint"] = "HintViewModel",
            ["PrestigeHint"] = "HintViewModel",
            ["GoldHint"] = "HintViewModel",
            ["CampTabHint"] = "HintViewModel",
            ["BandsTabHint"] = "HintViewModel",
            ["PurposeTabHint"] = "HintViewModel",
            ["CloseHint"] = "HintViewModel",
            ["CancelHint"] = "HintViewModel",
            ["DisbandHint"] = "HintViewModel",
            ["GrowHint"] = "HintViewModel",
            ["ShrinkHint"] = "HintViewModel",
            ["TroopTreeHint"] = "HintViewModel",
            ["BandsHint"] = "HintViewModel",
            ["ProvisionsHint"] = "HintViewModel",
            ["RenameHint"] = "HintViewModel",
            ["Attachments"] = "CampAttachmentVM",
            ["Posts"] = "CampPostVM",
            ["ClosedPosts"] = "CampPostVM",
            ["PostDetail"] = "CampPostDetailVM",
            ["Candidates"] = "CampCandidateVM",
            ["OfficersTabHint"] = "HintViewModel",
            ["AttachmentsHint"] = "HintViewModel",
            ["AttBuildHint"] = "HintViewModel",
            ["AttTakeDownHint"] = "HintViewModel",
            ["AttCancelHint"] = "HintViewModel",
            ["RemoveHint"] = "HintViewModel",
            ["MessageHint"] = "HintViewModel",
            ["AssignHint"] = "HintViewModel",
            ["PersonalSlots"] = "CampArtifactSlotVM",
            ["CampSlots"] = "CampArtifactSlotVM",
            ["OwnedArtifacts"] = "CampArtifactVM",
            ["CommissionRequests"] = "CampCommissionRequestVM",
            ["FundHint"] = "HintViewModel",
            ["ArtifactDetail"] = "CampArtifactDetailVM",
            ["ArtifactsTabHint"] = "HintViewModel",
            ["EquipHint"] = "HintViewModel",
            ["UnequipHint"] = "HintViewModel",
            ["RepairHint"] = "HintViewModel",
            ["RepairAllHint"] = "HintViewModel",
            ["SellHint"] = "HintViewModel",
            ["ImproveHint"] = "HintViewModel",
            ["MajorDecisions"] = "CampDecisionVM",
            ["MinorDecisions"] = "CampDecisionVM",
            ["CultureDecisions"] = "CampDecisionSectionVM",
            ["Rows"] = "CampDecisionVM",
            ["DecisionDetail"] = "CampDecisionVM",
            ["Requirements"] = "CampRequirementVM",
            ["Costs"] = "CampDecisionCostVM",
            ["ResourceHint"] = "HintViewModel",
            ["TraitsTabHint"] = "HintViewModel",
            ["LeveledTraits"] = "CampTraitVM",
            ["TraitDetail"] = "CampTraitVM",
            ["Stars"] = "CampTraitStarVM",
            ["RankHint"] = "HintViewModel",
            ["Stories"] = "CampStoryVM",
            ["DecisionsTabHint"] = "HintViewModel",
            ["StoriesTabHint"] = "HintViewModel",
            ["TakeHint"] = "HintViewModel",
            ["IntrigueTabHint"] = "HintViewModel",
            ["Secrets"] = "CampSecretVM",
            ["Favours"] = "CampFavourVM",
            ["ExposeHint"] = "HintViewModel",
            ["HoldHint"] = "HintViewModel",
            ["RowHint"] = "HintViewModel",
        };

        /// <summary>The members of the game's own view models that the prefab uses (refs/1.5.7 TaleWorlds.Core.ViewModelCollection).</summary>
        private static readonly Dictionary<string, HashSet<string>> GameMembers = new Dictionary<string, HashSet<string>>
        {
            ["ImageIdentifierVM"] = new HashSet<string> { "Id", "AdditionalArgs", "TextureProviderName", "IsEmpty", "IsValid" },
            ["HintViewModel"] = new HashSet<string> { "ExecuteBeginHint", "ExecuteEndHint" },
        };

        [Fact]
        public void EveryBindingNamesAMemberOfItsViewModel()
        {
            var members = ReadViewModelMembers();
            var prefab = XDocument.Load(Path.Combine(RepoRoot(), "src", "LOA.Core", "_Module", "GUI", "Prefabs", "LoaCampScreen.xml"));
            var problems = new List<string>();
            Walk(prefab.Root!, RootVm, members, problems);
            Assert.Empty(problems);
        }

        [Fact]
        public void EveryListAndChildScopeIsKnown()
        {
            var prefab = XDocument.Load(Path.Combine(RepoRoot(), "src", "LOA.Core", "_Module", "GUI", "Prefabs", "LoaCampScreen.xml"));
            var scopes = prefab.Descendants()
                .Select(e => (string?)e.Attribute("DataSource"))
                .Where(s => s != null)
                .Select(s => s!.Trim('{', '}'))
                .Distinct()
                .ToList();
            Assert.NotEmpty(scopes);
            Assert.All(scopes, s => Assert.True(Scopes.ContainsKey(s), $"DataSource {{{s}}} has no known view model"));
        }

        [Fact]
        public void EveryLoaBrushThePrefabUsesIsDefined()
        {
            var root = RepoRoot();
            var prefab = XDocument.Load(Path.Combine(root, "src", "LOA.Core", "_Module", "GUI", "Prefabs", "LoaCampScreen.xml"));
            var brushes = XDocument.Load(Path.Combine(root, "src", "LOA.Core", "_Module", "GUI", "Brushes", "LoaCamp.xml"));
            Assert.Equal("Brushes", brushes.Root!.Name.LocalName);
            var defined = new HashSet<string>(brushes.Root.Elements("Brush").Select(b => (string)b.Attribute("Name")!));
            var used = prefab.Descendants().Select(e => (string?)e.Attribute("Brush")).Where(b => b != null && b.StartsWith("Loa.", StringComparison.Ordinal)).Distinct().ToList();
            Assert.NotEmpty(used);
            Assert.All(used, b => Assert.True(defined.Contains(b!), $"Brush {b} is not in LoaCamp.xml"));
        }

        [Fact]
        public void NoWidgetBindsBothIsHiddenAndIsVisible()
        {
            // They are one property in Gauntlet, so the later binding silently wins.
            var prefab = XDocument.Load(Path.Combine(RepoRoot(), "src", "LOA.Core", "_Module", "GUI", "Prefabs", "LoaCampScreen.xml"));
            var both = prefab.Descendants().Where(e => e.Attribute("IsHidden") != null && e.Attribute("IsVisible") != null).ToList();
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

        /// <summary>Every CampScreenVM*.cs file, as the screen's view model is split into partial files (C14).</summary>
        private static string ReadViewModelSource()
        {
            var files = Directory.GetFiles(Path.Combine(RepoRoot(), "src", "LOA.Core", "UI", "Camp"), "CampScreenVM*.cs").OrderBy(f => f, StringComparer.Ordinal).ToList();
            Assert.NotEmpty(files);
            return string.Join("\n", files.Select(File.ReadAllText));
        }

        /// <summary>Public properties and public void methods of each class in the CampScreenVM files, including the shared base. A partial class's parts are merged.</summary>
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

                var name = classes[i].Groups[1].Value;
                if (result.TryGetValue(name, out var earlier))
                {
                    earlier.UnionWith(names);
                }
                else
                {
                    result[name] = names;
                }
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
