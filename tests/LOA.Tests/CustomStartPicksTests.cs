using System;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Starts;
using Xunit;

namespace LOA.Tests
{
    /// <summary>A custom start's points as Character Creator's LOA panel spends them (C20).</summary>
    public class CustomStartPicksTests
    {
        private static readonly Lazy<ContentSet> Shipped = new Lazy<ContentSet>(() =>
            new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) }));

        private static CustomStartPicks Picks(string culture = "sturgia")
        {
            Assert.True(Shipped.Value.ErrorCount == 0, string.Join(Environment.NewLine, Shipped.Value.Issues));
            var service = new StartService(Shipped.Value);
            var template = service.Find("loa:custom_adventurer") ?? throw new InvalidOperationException("no custom start");
            return new CustomStartPicks(service, template, culture);
        }

        private static string Key(CustomStartPicks picks, string id) => CustomStartPicks.Key(picks.Offers.Single(o => o.Id == id));

        [Fact]
        public void StartingFundsSpendTheSamePointsAsStatsAndCarryIntoTheStart()
        {
            var picks = Picks();
            var purpose = picks.Offers.First(o => o.Kind == StartOfferKind.Purpose && o.Cost == 0);
            Assert.True(picks.Toggle(CustomStartPicks.Key(purpose)));
            var baseFunds = picks.StartingFunds;
            picks.SetStatSpend(3);
            Assert.False(picks.SetFundsSpend(picks.Remaining + 1));
            Assert.True(picks.SetFundsSpend(2));
            Assert.Equal(baseFunds + 10000, picks.StartingFunds);
            Assert.Equal(picks.Points - 5, picks.Remaining);
            Assert.True(picks.TryFinish(out var choice, out var reason), reason);
            Assert.Equal(baseFunds + 10000, choice!.Gold);
            Assert.True(picks.SetFundsSpend(0));
            Assert.Equal(picks.Points - 3, picks.Remaining);
        }

        [Fact]
        public void NothingIsPickedAtFirstAndTheStartCantFinishWithoutAPurpose()
        {
            var picks = Picks();

            Assert.Empty(picks.Picks);
            Assert.Equal(picks.Template.Points, picks.Remaining);
            Assert.False(picks.TryFinish(out var choice, out var reason));
            Assert.Null(choice);
            Assert.Contains("purpose", reason);
        }

        [Fact]
        public void TheShippedStartOffersFourPowerLevelsAndStatRates()
        {
            var picks = Picks();

            Assert.Equal(new[] { "humble", "seasoned", "veteran", "legendary" }, picks.Template.PowerLevels.Select(p => p.Id).ToArray());
            Assert.Equal(new[] { 10, 15, 20, 30 }, picks.Template.PowerLevels.Select(p => p.Points).ToArray());
            Assert.Equal("humble", picks.PowerLevel!.Id);
            Assert.Equal(10, picks.Points);
            Assert.Equal(10, picks.Template.DefaultPoints);
            var rates = picks.Template.StatRates;
            Assert.Equal((1, 2, 10, 1), (rates.FocusCost, rates.AttributeCost, rates.SkillStep, rates.SkillStepCost));
        }

        [Fact]
        public void AHigherPowerLevelGivesMorePointsAndStatsSpendWhatThePicksLeave()
        {
            var picks = Picks();
            picks.Toggle(Key(picks, "loa:mercenary"));
            picks.Toggle(Key(picks, "loa:sturgian_soldier"));

            Assert.True(picks.SetPowerLevel("legendary"));
            Assert.False(picks.SetPowerLevel("legendary"));
            Assert.False(picks.SetPowerLevel("no_such_level"));
            Assert.Equal(30, picks.Points);
            Assert.Equal(26, picks.StatBudget);

            picks.SetStatSpend(25);
            Assert.Equal(1, picks.Remaining);
            Assert.Equal(26, picks.StatBudget);

            // Points the stats use can't also buy bands.
            Assert.False(picks.CanPick(picks.Offers.Single(o => o.Id == "loa:sturgian_warrior")));
            Assert.True(picks.TryFinish(out _, out var reason), reason);
        }

        [Fact]
        public void DroppingToALowerPowerLevelLeavesThePicksOverThePointsUntilSomethingComesOff()
        {
            var picks = Picks();
            picks.SetPowerLevel("veteran");
            picks.SetStatSpend(5);
            picks.Toggle(Key(picks, "loa:legitimist"));
            foreach (var id in new[] { "loa:sturgian_soldier", "loa:sturgian_warrior", "loa:sturgian_woodsman" })
            {
                Assert.True(picks.Toggle(Key(picks, id)), id);
            }

            picks.SetPowerLevel("humble");

            Assert.True(picks.Remaining < 0);
            Assert.False(picks.TryFinish(out _, out var reason));
            Assert.Contains("points", reason);

            picks.Toggle(Key(picks, "loa:sturgian_soldier"));
            Assert.True(picks.TryFinish(out _, out reason), reason);
        }

        [Fact]
        public void LeveledTraitsCostAPointEachAndGoWithTheStart()
        {
            // The creator offers every leveled trait, the mystery ones too.
            var traits = Shipped.Value.LeveledTraits.Entries.Select(e => e.Value).ToList();
            var service = new StartService(Shipped.Value);
            var picks = new CustomStartPicks(service, service.Find("loa:custom_adventurer")!, "sturgia", traits);
            Assert.Contains(picks.TraitOffers, t => t.Id == "loa:roadwise");
            Assert.Contains(picks.TraitOffers, t => t.Id == "loa:gallowsbait" && t.Mystery);
            picks.Toggle(Key(picks, "loa:mercenary"));
            var before = picks.Remaining;

            Assert.True(picks.ToggleTrait("loa:roadwise"));
            Assert.True(picks.ToggleTrait("loa:arms_veteran"));
            Assert.False(picks.ToggleTrait("loa:no_such_trait"));
            Assert.Equal(2 * CustomStartPicks.TraitCost, picks.TraitSpend);
            Assert.Equal(before - 2, picks.Remaining);
            Assert.Equal(picks.Points - picks.Spent, picks.StatBudget);
            Assert.True(picks.TryFinish(out var choice, out var reason), reason);
            Assert.Equal(new[] { "loa:roadwise", "loa:arms_veteran" }, choice!.LeveledTraits.ToArray());

            // Taking one off frees its point.
            Assert.True(picks.ToggleTrait("loa:roadwise"));
            Assert.Equal(before - 1, picks.Remaining);

            // With every point on stats, no new trait fits, but a picked one can still come off.
            picks.SetStatSpend(picks.StatBudget);
            Assert.Equal(0, picks.Remaining);
            Assert.False(picks.CanPickTrait("loa:silver_tongue"));
            Assert.False(picks.ToggleTrait("loa:silver_tongue"));
            Assert.True(picks.CanPickTrait("loa:arms_veteran"));
            Assert.True(picks.TryFinish(out choice, out reason), reason);
            Assert.Equal(new[] { "loa:arms_veteran" }, choice!.LeveledTraits.ToArray());

            picks.Clear();
            Assert.Empty(picks.Traits);
        }

        [Fact]
        public void ATraitCantBePickedWithTheTraitThatBlocksIt()
        {
            LeveledTraitTemplate Trait(string id, string? blockedBy = null) => new LeveledTraitTemplate(id, id, id, null, null,
                Array.Empty<ContractType>(), 1, 0, new[] { new LeveledTraitLevel(30, Array.Empty<CampModifier>()) }, blockedBy: blockedBy);
            var service = new StartService(Shipped.Value);
            var traits = new[] { Trait("x:outlaw"), Trait("x:knight", blockedBy: "x:outlaw"), Trait("x:scout") };
            var picks = new CustomStartPicks(service, service.Find("loa:custom_adventurer")!, "sturgia", traits);
            picks.Toggle(Key(picks, "loa:mercenary"));

            // Either way round: the blocker picked first rules out the blocked trait, and the other way too.
            Assert.True(picks.ToggleTrait("x:outlaw"));
            Assert.Equal("x:outlaw", picks.BlockingPick("x:knight")?.Id);
            Assert.False(picks.CanPickTrait("x:knight"));
            Assert.False(picks.ToggleTrait("x:knight"));
            Assert.True(picks.ToggleTrait("x:scout"));

            Assert.True(picks.ToggleTrait("x:outlaw"));
            Assert.True(picks.ToggleTrait("x:knight"));
            Assert.Equal("x:knight", picks.BlockingPick("x:outlaw")?.Id);
            Assert.False(picks.ToggleTrait("x:outlaw"));
            Assert.Null(picks.BlockingPick("x:scout"));
        }

        [Fact]
        public void WithTraitsOffNoneAreOfferedOrPicked()
        {
            var picks = Picks();
            picks.Toggle(Key(picks, "loa:mercenary"));

            Assert.Empty(picks.TraitOffers);
            Assert.False(picks.ToggleTrait("loa:roadwise"));
            Assert.True(picks.TryFinish(out var choice, out var reason), reason);
            Assert.Empty(choice!.LeveledTraits);
        }

        [Fact]
        public void ClearingForgetsThePicksTheStatsAndThePowerLevel()
        {
            var picks = Picks();
            picks.SetPowerLevel("veteran");
            picks.SetStatSpend(4);
            picks.Toggle(Key(picks, "loa:mercenary"));

            picks.Clear();

            Assert.Empty(picks.Picks);
            Assert.Equal(0, picks.StatSpend);
            Assert.Equal("humble", picks.PowerLevel!.Id);
        }

        [Fact]
        public void BandsFollowTheirTroopsCultureWhenTheGameCanTellIt()
        {
            // The shipped bands name no culture, so the troop's culture decides.
            var service = new StartService(Shipped.Value, troop => troop.Contains("imperial") ? "empire" : troop.Contains("sturgian") ? "sturgia" : "vlandia");
            var template = service.Find("loa:custom_adventurer")!;

            var sturgian = new CustomStartPicks(service, template, "sturgia").Offers.Where(o => o.Kind == StartOfferKind.Band).Select(o => o.Id).ToList();
            var imperial = new CustomStartPicks(service, template, "empire").Offers.Where(o => o.Kind == StartOfferKind.Band).Select(o => o.Id).ToList();

            Assert.NotEmpty(sturgian);
            Assert.All(sturgian, id => Assert.Contains("sturgian", id));
            Assert.NotEmpty(imperial);
            Assert.All(imperial, id => Assert.Contains("imperial", id));
        }

        [Fact]
        public void APurposeReplacesTheLastOneAndClickingItAgainKeepsIt()
        {
            var picks = Picks();

            Assert.True(picks.Toggle(Key(picks, "loa:legitimist")));
            Assert.True(picks.Toggle(Key(picks, "loa:mercenary")));
            Assert.False(picks.Toggle(Key(picks, "loa:mercenary")));

            Assert.Equal("loa:mercenary", picks.Purpose!.Id);
            Assert.Single(picks.Picks, p => p.Kind == StartOfferKind.Purpose);
        }

        [Fact]
        public void BandsAndArtifactsToggleWithinThePoints()
        {
            var picks = Picks();
            picks.Toggle(Key(picks, "loa:legitimist"));
            foreach (var id in new[] { "loa:sturgian_soldier", "loa:sturgian_warrior", "loa:blade_common" })
            {
                Assert.True(picks.Toggle(Key(picks, id)), id);
            }

            Assert.Equal(0, picks.Remaining);
            var helm = picks.Offers.Single(o => o.Id == "loa:helm_common");
            Assert.False(picks.CanPick(helm));
            Assert.False(picks.Toggle(CustomStartPicks.Key(helm)));

            Assert.True(picks.Toggle(Key(picks, "loa:blade_common")));
            Assert.DoesNotContain(picks.Picks, p => p.Id == "loa:blade_common");
            Assert.True(picks.Remaining > 0);
            Assert.False(picks.Toggle("Band:loa:nothing:1"));
        }

        [Fact]
        public void TheFinishedPicksAreTheSameStartThePopupsWouldMake()
        {
            var picks = Picks();
            picks.Toggle(Key(picks, "loa:legitimist"));
            picks.Toggle(Key(picks, "loa:sturgian_soldier"));
            picks.Toggle(Key(picks, "loa:blade_common"));

            Assert.True(picks.TryFinish(out var choice, out var reason), reason);
            Assert.Equal("loa:custom_adventurer", choice!.StartId);
            Assert.Equal("loa:legitimist", choice.Purpose);
            Assert.Equal(new[] { "loa:sturgian_soldier" }, choice.Bands.Select(b => b.TemplateId).ToArray());
            Assert.Equal(new[] { "loa:blade_common" }, choice.Artifacts.ToArray());
            Assert.False(choice.SkipsCreation);
        }

        /// <summary>A pack on top of LOA's content with a band only Sturgian heroes get and a custom start that offers it.</summary>
        private static readonly Lazy<ContentSet> WithNorthBand = new Lazy<ContentSet>(() =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "loa_custom_picks_" + Guid.NewGuid().ToString("N"), "Test", "ModuleData", "LOA");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, PackManifest.FileName), "<LoaPack id=\"test\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(dir, "bands.xml"),
                "<Bands><Band id=\"test:north\" troop=\"troop:sturgian_warrior\" size=\"11\" cultures=\"sturgia\" /></Bands>");
            File.WriteAllText(Path.Combine(dir, "starts.xml"),
                "<Starts><Start id=\"test:custom\" art=\"LOA/LoaArt/start/custom\" type=\"custom\" storyLevel=\"low\" order=\"30\" points=\"10\""
                + " name=\"{=loa_test_custom_name}Test\" text=\"{=loa_test_custom_text}Test\">"
                + "<Offer purpose=\"loa:mercenary\" cost=\"0\" /><Offer band=\"test:north\" cost=\"2\" /><Offer band=\"loa:imperial_archer\" cost=\"2\" />"
                + "</Start></Starts>");
            return new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", ShippedContent.LoaPack), new PackSource("Test", dir) });
        });

        [Fact]
        public void ChangingCultureDropsTheBandsItCantHaveAndKeepsTheRest()
        {
            Assert.True(WithNorthBand.Value.ErrorCount == 0, string.Join(Environment.NewLine, WithNorthBand.Value.Issues));
            var service = new StartService(WithNorthBand.Value);
            var picks = new CustomStartPicks(service, service.Find("test:custom")!, "sturgia");
            picks.Toggle(Key(picks, "loa:mercenary"));
            picks.Toggle(Key(picks, "test:north"));
            picks.Toggle(Key(picks, "loa:imperial_archer"));

            picks.SetCulture("empire");

            Assert.Equal("empire", picks.CultureId);
            Assert.DoesNotContain(picks.Offers, o => o.Id == "test:north");
            Assert.Equal(new[] { "loa:mercenary", "loa:imperial_archer" }, picks.Picks.Select(p => p.Id).ToArray());
            Assert.Equal(8, picks.Remaining);
            Assert.True(picks.TryFinish(out _, out var reason), reason);

            picks.Clear();
            Assert.Empty(picks.Picks);
        }
    }
}
