using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Artifacts;
using LOA.Systems.Events;
using Xunit;

namespace LOA.Tests
{
    public sealed class ArtifactCommissionTests
    {
        [Fact]
        public void QuoteAndOutcomesChangeTheExpeditionProspects()
        {
            var profile = Load().ArtifactCommissions.Find("loa:commission_blade")!;
            Assert.Equal(50000, ArtifactExpedition.Quote(profile, 200));
            Assert.Equal(40000, ArtifactExpedition.Quote(profile, 0));
            var trip = Trip(profile);
            var initial = Enumerable.Range(0, 100).Count(roll => trip.RarityAt(roll) >= ArtifactRarity.Masterwork);
            Assert.True(initial > 50);
            trip.Outcomes.AddRange(new[] { -2, -2, -1 });
            var setbacks = Enumerable.Range(0, 100).Count(roll => trip.RarityAt(roll) >= ArtifactRarity.Masterwork);
            Assert.InRange(setbacks, 0, 10);
            var badRoll = trip.RollRarity(new SeededRandom(17));

            trip.Outcomes.Clear();
            trip.Outcomes.AddRange(new[] { 1, 2, 1 });
            Assert.Equal(100, Enumerable.Range(0, 100).Count(roll => trip.RarityAt(roll) >= ArtifactRarity.Masterwork));
            Assert.True(trip.RollRarity(new SeededRandom(17)) > badRoll);
        }

        [Fact]
        public void SaveRestoresTravelerDilemmaAndTimeThroughAPause()
        {
            var profile = Load().ArtifactCommissions.Find("loa:commission_blade")!;
            var state = new ArtifactCommissionState { NextOfferDay = 135, Active = Trip(profile) };
            state.Active.TravelerAway = true;
            state.Active.Tick(107, false);
            Assert.True(state.Active.AwaitingDilemma);
            state.Active.Outcomes.Add(-2);
            state.Active.Tick(116, false);

            var loaded = new ArtifactCommissionState();
            Assert.True(loaded.Load(state.Save()));
            Assert.Equal(state.Save(), loaded.Save());
            var trip = loaded.Active!;
            Assert.Equal("traveler", trip.HeroId);
            Assert.True(trip.TravelerAway);
            Assert.True(trip.AwaitingDilemma);
            Assert.Equal(14, trip.Remaining(116));
            trip.Tick(116, true);
            trip.Tick(121, true);
            Assert.Equal(14, trip.Remaining(121));
            trip.Tick(121, false);
            trip.Tick(135, false);
            Assert.False(trip.ReadyToReturn);
            trip.Outcomes.AddRange(new[] { 1, 2 });
            Assert.True(trip.ReadyToReturn);
            Assert.True(loaded.Load(null));
            Assert.Null(loaded.Active);
        }

        [Fact]
        public void LegacyCommissionSaveDoesNotClaimOwnershipOfTheTravelersLocation()
        {
            var profile = Load().ArtifactCommissions.Find("loa:commission_blade")!;
            var lines = new ArtifactCommissionState { Active = Trip(profile) }.Save();
            lines[1] = string.Join("|", lines[1].Split('|').Take(11));

            var loaded = new ArtifactCommissionState();
            Assert.True(loaded.Load(lines));
            Assert.Equal("traveler", loaded.Active!.HeroId);
            Assert.False(loaded.Active.TravelerAway);
            Assert.Null(loaded.Active.ReturnTownId);
            Assert.Equal(profile.Dilemmas.Count, loaded.Active.Dilemmas.Count);
        }

        [Fact]
        public void TavernRequestsExpireAtTheSavedDeadlineAndTripsRememberTheirReturnTown()
        {
            var profile = Load().ArtifactCommissions.Find("loa:commission_blade")!;
            var state = new ArtifactCommissionState { Active = Trip(profile) };
            state.Active.ReturnTownId = "town_return";
            state.Active.TravelerAway = true;
            state.Requests.Add(new ArtifactCommissionRequest(profile.Id, "tavern_wanderer", "town_request", 180, 107.25));
            var loaded = new ArtifactCommissionState();

            Assert.True(loaded.Load(state.Save()));
            loaded.LoadRequests(state.SaveRequests());
            Assert.Equal("town_return", loaded.Active!.ReturnTownId);
            Assert.True(loaded.Active.TravelerAway);
            loaded.ExpireRequests(107);
            var request = Assert.Single(loaded.Requests);
            Assert.Equal("town_request", request.TavernTownId);
            Assert.Equal(180, request.Skill);
            loaded.ExpireRequests(107.25);
            Assert.Empty(loaded.Requests);
        }

        [Fact]
        public void DilemmaBindsTravelerAndGatesGoldAndRepeatedChoices()
        {
            var set = Load();
            var kit = new ScriptTestKit();
            kit.World.Heroes.Add("traveler");
            kit.World.Skills["traveler:Scouting"] = 125;
            kit.World.Skills["main_hero:Scouting"] = 5;
            var service = new EventService(set.Events, set.EventCategories, new EventState(), new SeededRandom(7), kit.Clock, id => kit.Context(id));
            var heroes = new Dictionary<string, string> { ["traveler"] = "traveler" };
            var pending = service.PrepareById("loa:commission_pass", null, "artifact_commission", heroes, null, true, out var reason);
            Assert.True(pending != null, reason);
            var options = service.Options(pending!);
            Assert.Equal("traveler", pending!.ActorHeroId);
            Assert.Equal(70, options.Single(o => o.Option.Id == "skill").Odds!.Chance);
            Assert.False(options.Single(o => o.Option.Id == "fund").Enabled);
            Assert.True(options.Single(o => o.Option.Id == "decline").Enabled);

            var resolved = false;
            pending.StillAvailable = () => !resolved;
            pending.AfterResolve = _ => resolved = true;
            kit.World.Gold["main_hero"] = 8000;
            Assert.NotNull(service.Resolve(pending, "fund"));
            Assert.Equal(5000, kit.World.GetGold("main_hero"));
            Assert.Null(service.Resolve(pending, "fund"));
            Assert.Equal(5000, kit.World.GetGold("main_hero"));
        }

        [Theory]
        [InlineData("loa:commission_pass", "Scouting", 0, true)]
        [InlineData("loa:commission_pass", "Scouting", 99, false)]
        [InlineData("loa:commission_cache", "Leadership", 0, true)]
        [InlineData("loa:commission_cache", "Leadership", 99, false)]
        public void SuccessfulFieldChecksAwardSkillXpToTheTraveler(string eventId, string skillId, int roll, bool passed)
        {
            var content = Load();
            var kit = new ScriptTestKit();
            kit.World.Heroes.Add("traveling_companion");
            kit.World.Skills["traveling_companion:" + skillId] = 100;
            kit.World.Skills["main_hero:" + skillId] = 100;
            var service = new EventService(content.Events, content.EventCategories, new EventState(),
                new ScriptedRandom().Ints(roll), kit.Clock, id => kit.Context(id));
            var heroes = new Dictionary<string, string> { ["traveler"] = "traveling_companion" };
            var pending = service.PrepareById(eventId, null, "artifact_commission", heroes, null, true, out var reason);
            Assert.True(pending != null, reason);

            var result = service.Resolve(pending!, "skill")!;
            Assert.Equal(passed, result.Success);
            Assert.DoesNotContain(("main_hero", skillId), kit.World.SkillXp.Keys);
            if (passed)
            {
                Assert.Equal(1500, kit.World.SkillXp[("traveling_companion", skillId)]);
                Assert.Single(result.Lines);
            }
            else
            {
                Assert.Empty(kit.World.SkillXp);
                Assert.Empty(result.Lines);
            }
        }

        [Fact]
        public void CommissionGrantUsesOrdinaryRarityRollsAndModifierSource()
        {
            var set = Load();
            var kit = new ScriptTestKit();
            var service = new ArtifactService(new ArtifactState(), set.ArtifactTypes, set.Artifacts, set.ArtifactNames,
                kit.World, null, kit.Modifiers, null, new SeededRandom(17), kit.Clock, null, true);
            var result = service.RollCommission("loa:blade", ArtifactRarity.Illustrious, "Expedition led by a companion");
            Assert.True(result.Ok);
            var artifact = result.Artifact!;
            Assert.Equal("loa:blade", artifact.TypeId);
            Assert.Equal(ArtifactRarity.Illustrious, artifact.Rarity);
            Assert.Equal(4, artifact.Bonuses.Count);
            Assert.Empty(service.Owned);
            Assert.True(service.KeepCommission(artifact).Ok);
            Assert.True(service.Equip(artifact.Id).Ok);
            var applied = kit.Modifiers.GetActive().Where(m => m.SourceId == ArtifactService.BonusSource(artifact.Id)).ToList();
            Assert.Equal(artifact.Bonuses.Count, applied.Count);
            Assert.All(applied, modifier => Assert.Equal(service.NameOf(artifact), modifier.SourceName));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ReturnedArtifactSurvivesReloadAndCanBeKeptOrSoldOnce(bool sell)
        {
            var content = Load();
            var kit = new ScriptTestKit();
            var inventory = new ArtifactState();
            var service = new ArtifactService(inventory, content.ArtifactTypes, content.Artifacts, content.ArtifactNames,
                kit.World, null, kit.Modifiers, null, new SeededRandom(17), kit.Clock, null, true);
            var trip = Trip(content.ArtifactCommissions.Find("loa:commission_blade")!);
            trip.Elapsed = trip.Days;
            trip.Outcomes.AddRange(new[] { 1, 2, 2 });
            var preview = service.RollCommission(trip.Type, ArtifactRarity.Illustrious, "Expedition led by a companion").Artifact!;
            var state = new ArtifactCommissionState { Active = trip, ReturnedArtifact = preview };

            var loaded = new ArtifactCommissionState();
            Assert.True(loaded.Load(state.Save()));
            var returned = loaded.ReturnedArtifact!;
            Assert.Equal(ArtifactState.SaveArtifact(preview), ArtifactState.SaveArtifact(returned));
            Assert.Empty(service.Owned);
            var price = service.SellPrice(returned);
            int? quote = sell ? price : (int?)null;

            Assert.True(loaded.ResolveReturn(service, returned, quote).Ok);
            Assert.False(loaded.ResolveReturn(service, returned, quote).Ok);
            Assert.Null(loaded.ReturnedArtifact);
            Assert.Equal(sell ? price : 0, kit.World.GetGold("main_hero"));
            Assert.Equal(sell ? 0 : 1, service.Owned.Count);
            if (!sell)
            {
                Assert.Same(returned, service.Owned[0]);
            }
        }

        [Fact]
        public void LastLeadHasNoPaidShortcutAndImperialDawnBladeHasSpecificLore()
        {
            var content = Load();
            var lastLead = content.Events.Find("loa:commission_cache")!;
            Assert.Equal(new[] { "skill", "decline" }, lastLead.Options.Select(o => o.Id));
            var kit = new ScriptTestKit();
            var service = new ArtifactService(new ArtifactState(), content.ArtifactTypes, content.Artifacts, content.ArtifactNames,
                kit.World, null, kit.Modifiers, null, new SeededRandom(17), kit.Clock, null, true);
            var blade = new ArtifactInstance("artifact_1", "loa:blade", ArtifactRarity.Illustrious, "loa:blade", "weapon")
            {
                Adjective = "{=loa_artifact_adjective_empire}Imperial",
                Word = "{=loa_artifact_word_any_dawn}Dawn",
            };
            Assert.Contains("first legionary", service.DescriptionOf(blade));
            blade.Word = "{=loa_artifact_word_any_ash}Ash";
            Assert.Contains("two hilts", service.DescriptionOf(blade));
            Assert.All(content.ArtifactTypes.Entries, entry => Assert.NotNull(entry.Value.IllustriousDescription(null, null)));
        }

        private static ArtifactExpedition Trip(ArtifactCommissionTemplate profile) =>
            new ArtifactExpedition(profile.Id, "traveler", profile.Type, profile.Target, profile.Days, 200, profile.Dilemmas, 100);

        private static ContentSet Load()
        {
            var root = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "LOA.sln")))
            {
                root = root.Parent;
            }

            Assert.NotNull(root);
            var source = new PackSource("LOA", Path.Combine(root!.FullName, "src", "LOA.Content", "ModuleData", "LOA"));
            var content = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { source });
            Assert.True(content.ErrorCount == 0, string.Join(Environment.NewLine, content.Issues));
            // Every type that can turn up by chance can be commissioned; hunting trophies (randomFinds="false") are only won.
            Assert.Equal(content.ArtifactTypes.Entries.Where(e => e.Value.RandomFinds && e.Value.Slot != ArtifactSlots.Figurehead).Select(e => e.Id).OrderBy(id => id),
                content.ArtifactCommissions.Entries.Select(e => e.Value.Type).Distinct().OrderBy(id => id));
            return content;
        }
    }
}
