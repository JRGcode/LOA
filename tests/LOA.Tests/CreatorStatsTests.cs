using System.Linq;
using CharacterCreator.Api;
using CharacterCreator.Creation;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The creator's stat plan: the age's free points first, then a panel's points at its rates.</summary>
    public class CreatorStatsTests
    {
        private const int Room = 10;

        [Fact]
        public void FreePointsAreSpentFirstAndCostNothing()
        {
            var stats = new CreatorStats();
            stats.SetFree(focus: 2, attributes: 1);

            Assert.True(stats.TryAdd(CreatorStatKind.Focus, "OneHanded", Room, budget: 0));
            Assert.True(stats.TryAdd(CreatorStatKind.Focus, "Bow", Room, budget: 0));
            Assert.True(stats.TryAdd(CreatorStatKind.Attribute, "Vigor", Room, budget: 0));
            Assert.Equal(0, stats.Cost);

            // The free points are gone, so the next of each costs.
            Assert.False(stats.TryAdd(CreatorStatKind.Focus, "OneHanded", Room, budget: 0));
            Assert.Equal(1, stats.NextCost(CreatorStatKind.Focus));
            Assert.Equal(2, stats.NextCost(CreatorStatKind.Attribute));
        }

        [Fact]
        public void PanelPointsBuyFocusAttributesAndSkillStepsAtTheDefaultRates()
        {
            var stats = new CreatorStats();
            stats.SetFree(0, 0);

            Assert.True(stats.TryAdd(CreatorStatKind.Focus, "OneHanded", Room, budget: 5));
            Assert.True(stats.TryAdd(CreatorStatKind.Attribute, "Vigor", Room, budget: 5));
            Assert.True(stats.TryAdd(CreatorStatKind.Skill, "OneHanded", Room, budget: 5));
            Assert.Equal(4, stats.Cost);
            Assert.Equal(10, stats.AddedLevels("OneHanded"));

            // A second attribute point would cost 2 and only 1 is left.
            Assert.False(stats.CanAdd(CreatorStatKind.Attribute, "Vigor", Room, budget: 5));
            Assert.True(stats.CanAdd(CreatorStatKind.Focus, "Bow", Room, budget: 5));
        }

        [Fact]
        public void TheCapStopsAddingWhateverTheBudget()
        {
            var stats = new CreatorStats();
            Assert.False(stats.CanAdd(CreatorStatKind.Focus, "OneHanded", room: 0, budget: 100));
            Assert.False(stats.CanAdd(CreatorStatKind.Focus, string.Empty, Room, budget: 100));
        }

        [Fact]
        public void RemovingGivesThePointsBackAndFreePointsCoverTheRestFirst()
        {
            var stats = new CreatorStats();
            stats.SetFree(focus: 1, attributes: 0);
            stats.TryAdd(CreatorStatKind.Focus, "OneHanded", Room, budget: 3);
            stats.TryAdd(CreatorStatKind.Focus, "OneHanded", Room, budget: 3);
            Assert.Equal(1, stats.Cost);
            Assert.Equal(2, stats.Added(CreatorStatKind.Focus, "OneHanded"));

            Assert.True(stats.TryRemove(CreatorStatKind.Focus, "OneHanded"));
            Assert.Equal(0, stats.Cost);
            Assert.True(stats.TryRemove(CreatorStatKind.Focus, "OneHanded"));
            Assert.False(stats.TryRemove(CreatorStatKind.Focus, "OneHanded"));
            Assert.Equal(1, stats.UnusedFocus);
        }

        [Fact]
        public void TheAgesFreeSkillLevelsAreSpentFirstThenAPanelsPoints()
        {
            var stats = new CreatorStats();
            stats.SetFree(focus: 0, attributes: 0, skillLevels: 30);

            Assert.Equal(3, stats.FreeSteps);
            Assert.Equal(30, stats.UnusedSkillLevels);
            Assert.True(stats.TryAdd(CreatorStatKind.Skill, "Bow", Room, budget: 0));
            Assert.True(stats.TryAdd(CreatorStatKind.Skill, "Bow", Room, budget: 0));
            Assert.True(stats.TryAdd(CreatorStatKind.Skill, "Riding", Room, budget: 0));
            Assert.Equal(0, stats.Cost);
            Assert.Equal(0, stats.UnusedSkillLevels);
            Assert.Equal(20, stats.AddedLevels("Bow"));

            // The free levels are gone, so the next step costs the panel's rate.
            Assert.False(stats.CanAdd(CreatorStatKind.Skill, "Bow", Room, budget: 0));
            Assert.Equal(1, stats.NextCost(CreatorStatKind.Skill));
            Assert.True(stats.TryAdd(CreatorStatKind.Skill, "Bow", Room, budget: 1));
            Assert.Equal(1, stats.Cost);

            Assert.True(stats.TryRemove(CreatorStatKind.Skill, "Riding"));
            Assert.Equal(0, stats.Cost);
        }

        [Fact]
        public void FreeSkillLevelsWorkWithoutAPanelThatSellsThem()
        {
            var stats = new CreatorStats();
            stats.SetRates(new CreatorStatRates(focusCost: 1, attributeCost: 2, skillStep: 10, skillStepCost: 0));
            stats.SetFree(focus: 0, attributes: 0, skillLevels: 20);

            Assert.False(stats.CanBuySkills);
            Assert.True(stats.HasSkillLevels);
            Assert.True(stats.TryAdd(CreatorStatKind.Skill, "Bow", Room, budget: 100));
            Assert.True(stats.TryAdd(CreatorStatKind.Skill, "Riding", Room, budget: 100));
            Assert.False(stats.CanAdd(CreatorStatKind.Skill, "Bow", Room, budget: 100));

            // A younger age gives fewer free levels: the newest step goes.
            stats.SetFree(focus: 0, attributes: 0, skillLevels: 10);
            Assert.Equal(10, stats.AddedLevels("Bow"));
            Assert.Equal(0, stats.AddedLevels("Riding"));
            Assert.Equal(0, stats.Cost);
        }

        [Fact]
        public void OlderAgesGiveMoreFreeSkillLevels()
        {
            var levels = CreatorRules.Ages.Select(a => a.SkillLevels).ToArray();
            Assert.Equal(new[] { 100, 120, 140, 160 }, levels);
        }

        [Fact]
        public void ASkillStepCostOfZeroTurnsSkillLevelsOffAndDropsTheBoughtOnes()
        {
            var stats = new CreatorStats();
            stats.TryAdd(CreatorStatKind.Skill, "Bow", Room, budget: 5);
            Assert.Equal(1, stats.Added(CreatorStatKind.Skill, "Bow"));

            stats.SetRates(new CreatorStatRates(focusCost: 1, attributeCost: 3, skillStep: 5, skillStepCost: 0));

            Assert.False(stats.CanBuySkills);
            Assert.Equal(0, stats.Added(CreatorStatKind.Skill, "Bow"));
            Assert.False(stats.CanAdd(CreatorStatKind.Skill, "Bow", Room, budget: 5));
            Assert.Equal(3, stats.NextCost(CreatorStatKind.Attribute));
        }
    }
}
