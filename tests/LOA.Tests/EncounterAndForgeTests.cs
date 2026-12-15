using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.State;
using LOA.Systems.Artifacts;
using LOA.Systems.Decisions;
using LOA.Systems.Events;
using Xunit;

namespace LOA.Tests
{
    public sealed class EncounterAndForgeTests : IDisposable
    {
        private readonly XmlPack _pack = new XmlPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();

        public void Dispose() => _pack.Dispose();

        [Fact]
        public void DuelUsesOpponentsBestWeaponAndSameDifficultyOnEveryPreview()
        {
            var context = _kit.Context();
            _kit.World.Heroes.Add("rival");
            _kit.World.Skills["rival:OneHanded"] = 82;
            _kit.World.Skills["rival:Bow"] = 115;
            _kit.World.Skills["main_hero:Bow"] = 101;
            context.SetScope("challenger", "rival");
            var check = new EventCheckTemplate("OneHanded", 55, null, 0)
            {
                Opponent = "challenger",
                Skills = new[] { "OneHanded", "Bow" },
            };

            var first = EventService.CheckOdds(check, Array.Empty<TraitTag>(), context)!;
            var second = EventService.CheckOdds(check, Array.Empty<TraitTag>(), context)!;
            Assert.Equal("Bow", first.Skill);
            Assert.Equal(115, first.Difficulty);
            Assert.Equal(101, first.SkillValue);
            Assert.Equal(43, first.Chance);
            Assert.Equal(first.Chance, second.Chance);
        }

        [Fact]
        public void CharmCheckCountsCharmAndPersuasionBonusesButOtherSkillsDoNot()
        {
            var context = _kit.Context();
            _kit.World.Skills["main_hero:Charm"] = 100;
            _kit.World.Skills["main_hero:Roguery"] = 100;
            _kit.Modifiers.Add(new LOA.Services.Modifiers.Modifier(LOA.Services.Modifiers.StatKeys.HeroSkillCharm, 30, LOA.Services.Modifiers.ModifierKind.Flat, "artifact_1", "Ring"));
            _kit.Modifiers.Add(new LOA.Services.Modifiers.Modifier(LOA.Services.Modifiers.StatKeys.PersuasionChance, 0.25f, LOA.Services.Modifiers.ModifierKind.Percent, "artifact_1", "Ring"));

            var charm = EventService.CheckOdds(new EventCheckTemplate("Charm", 100, null, 0), Array.Empty<TraitTag>(), context)!;
            Assert.Equal(130, charm.SkillValue);
            // 50% plus half of the 30 points is 65%, then a quarter more of that is 81%.
            Assert.Equal(81, charm.Chance);

            var roguery = EventService.CheckOdds(new EventCheckTemplate("Roguery", 100, null, 0), Array.Empty<TraitTag>(), context)!;
            Assert.Equal(100, roguery.SkillValue);
            Assert.Equal(50, roguery.Chance);
        }

        [Fact]
        public void ArtifactFlagsSelectRewardByCountAndIgnoreExpiredIngredients()
        {
            var context = _kit.Context();
            context.Flags = new FlagStore();
            var effect = _kit.Effect("<Effect type=\"give_artifact_by_flags\" flags=\"a:oil a:glass\" artifacts=\"a:plain a:scent a:attar\" />");
            Assert.Empty(_kit.Issues);
            var describe = (LOA.Services.Scripting.IDescribedScript)effect!;
            Assert.Equal("@artifact:a:plain", describe.Describe(context)!.Variables["ARTIFACT"]);
            context.Flags.Set("a:glass", _kit.Clock.Now, 2);
            Assert.Equal("@artifact:a:scent", describe.Describe(context)!.Variables["ARTIFACT"]);
            context.Flags.Set("a:oil", _kit.Clock.Now);
            Assert.Equal("@artifact:a:attar", describe.Describe(context)!.Variables["ARTIFACT"]);
            _kit.Clock.Now += 2;
            Assert.Equal("@artifact:a:scent", describe.Describe(context)!.Variables["ARTIFACT"]);
        }

        [Fact]
        public void ForgingChargesOnceAndDeliversOnlyAfterTimeInTheOriginalTown()
        {
            var set = _pack.Load(("Artifacts",
                "<ArtifactType id=\"a:blade\" slot=\"weapon\" forgeItems=\"plain fine famed royal\"><Roll stat=\"party_morale\" min=\"1\" max=\"2\" kind=\"flat\" /></ArtifactType>"
                + "<Artifact id=\"a:blade\" type=\"a:blade\" rarity=\"illustrious\" />"));
            Assert.Equal(0, set.ErrorCount);
            var artifacts = new ArtifactService(new ArtifactState(), set.ArtifactTypes, set.Artifacts, set.ArtifactNames,
                _kit.World, null, _kit.Modifiers, null, new SeededRandom(7), _kit.Clock, null, true, LoaServices.DefaultDaysInYear);
            var artifact = artifacts.Grant("a:blade", "test").Artifact!;
            _kit.World.Gold["main_hero"] = 100000;
            var state = new ArtifactForgeState();
            var workshop = new FakeForge();
            var forge = new ArtifactForgeService(state, artifacts, workshop, _kit.World, _kit.Clock);
            var quote = Assert.Single(forge.Quotes());
            Assert.Equal("royal", quote.ItemId);
            Assert.Equal(90000, quote.Cost);
            Assert.Equal(28, quote.Days);
            Assert.False(forge.Place(artifact.Id, "wrong_town", quote.Cost));
            Assert.True(forge.Place(artifact.Id, "town", quote.Cost));
            Assert.False(forge.Place(artifact.Id, "town", quote.Cost));
            Assert.Equal(10000, forge.Gold);
            Assert.Empty(workshop.Inventory);
            Assert.False(forge.Collect());

            var loaded = new ArtifactForgeState();
            Assert.Equal(0, loaded.Load(state.Save()));
            forge = new ArtifactForgeService(loaded, artifacts, workshop, _kit.World, _kit.Clock);
            _kit.Clock.Now += 28;
            workshop.ForgeTownId = "elsewhere";
            Assert.False(forge.Collect());
            workshop.ForgeTownId = "town";
            workshop.AcceptDelivery = false;
            Assert.False(forge.Collect());
            Assert.NotNull(forge.Pending);
            workshop.AcceptDelivery = true;
            Assert.True(forge.Collect());
            Assert.False(forge.Collect());
            Assert.Equal("royal", Assert.Single(workshop.Inventory));
            Assert.Same(artifact, Assert.Single(artifacts.Owned));
            Assert.Empty(forge.Quotes());
            Assert.Equal(0, state.Load(loaded.Save()));
            Assert.True(state.Used(artifact.Id));
        }

        [Fact]
        public void ShortlistCreatesThreeDistinctRolesAndOnlyTheChosenProspectIsHired()
        {
            var roles = new[] { "engineer", "scout", "medic", "steward" }.Select(role =>
                $"<Archetype id=\"a:{role}\" name=\"{{=loa_test_{role}}}{role}\"><Skill id=\"OneHanded\" min=\"80\" max=\"100\" />"
                + "<Skill id=\"Riding\" min=\"40\" max=\"60\" /></Archetype>");
            var set = _pack.Load(("CompanionArchetypes", string.Concat(roles)));
            Assert.Equal(0, set.ErrorCount);
            var world = new FakeSearch();
            var state = new CompanionSearchState();
            var service = new CompanionSearchService(state, set.CompanionArchetypes, world, _kit.Clock, new SeededRandom(11));
            Assert.True(service.Invite());
            Assert.Equal(3, world.Roles.Distinct().Count());
            Assert.Equal(3, world.Wanderers.Count);
            Assert.False(service.Invite());
            var restored = new CompanionSearchState();
            Assert.True(restored.Load(state.Save()));
            service = new CompanionSearchService(restored, set.CompanionArchetypes, world, _kit.Clock, new SeededRandom(11));
            Assert.True(service.Review());
            var chosen = restored.Candidates[1];
            world.SearchTownId = "different_town";
            Assert.False(world.Hire!(chosen));
            Assert.True(service.HasShortlist);
            world.SearchTownId = "town";
            Assert.True(world.Hire!(chosen));
            Assert.False(service.HasShortlist);
            Assert.Equal(2, world.Wanderers.Count);
            Assert.DoesNotContain(chosen, world.Wanderers);
        }

        private sealed class FakeForge : IArtifactForgeWorld
        {
            public string? ForgeTownId { get; set; } = "town";
            public bool AcceptDelivery { get; set; } = true;
            public List<string> Inventory { get; } = new List<string>();
            public string TownName(string townId) => townId;
            public string? ForgedItemName(string itemId, ArtifactRarity rarity) => itemId;
            public bool PickForge(IReadOnlyList<ArtifactForgeQuote> quotes, ArtifactService artifacts, int gold, Func<ArtifactForgeQuote, bool> place) => false;

            public bool GiveForgedItem(string itemId, ArtifactRarity rarity)
            {
                if (!AcceptDelivery) return false;
                Inventory.Add(itemId);
                return true;
            }
        }

        private sealed class FakeSearch : ICompanionSearchWorld
        {
            public string? SearchTownId { get; set; } = "town";
            public bool HasCompanionSlot => true;
            public List<string> Roles { get; } = new List<string>();
            public HashSet<string> Wanderers { get; } = new HashSet<string>(StringComparer.Ordinal);
            public Func<string, bool>? Hire { get; private set; }
            public IReadOnlyList<string> UnusedWandererTemplates() => new[] { "t1", "t2", "t3", "t4" };
            public bool ProspectHere(string heroId) => Wanderers.Contains(heroId);
            public bool RecruitWanderer(string heroId, bool paid) => paid && Wanderers.Remove(heroId);

            public string CreateProspect(string templateId, string archetypeName, IReadOnlyDictionary<string, int> skills, int age)
            {
                Assert.InRange(skills["OneHanded"], 80, 100);
                Assert.InRange(skills["Riding"], 40, 60);
                Roles.Add(archetypeName);
                Assert.True(Wanderers.Add(templateId));
                return templateId;
            }

            public bool PickProspect(IReadOnlyList<string> candidates, Func<string, bool> hire)
            {
                Assert.Equal(3, candidates.Count);
                Hire = hire;
                return true;
            }
        }
    }
}

namespace LOA.Tests
{
    public sealed class ContractCheckScalingTests
    {
        [Theory]
        [InlineData(1, 60)]
        [InlineData(3, 50)]
        [InlineData(5, 40)]
        public void AContractEventsChecksGetHarderWithTheContractsLevel(int tier, int expectedChance)
        {
            var kit = new ScriptTestKit();
            var context = kit.Context();
            kit.World.Skills["main_hero:Scouting"] = 70;
            var state = new LOA.Systems.Contracts.ContractState();
            state.Add(new LOA.Systems.Contracts.ActiveContract("loa_contract_7", "a:c", tier, "lord", "town", "target", 1, 0, 10, 0, 0, 0, 0));
            context.ContractProgress = state;
            context.SpawnOwner = LOA.Systems.Contracts.ContractService.SpawnOwnerPrefix + "loa_contract_7";

            // Scouting 70 against a written difficulty of 70 is 50%; the difficulty moves 20 points (the chance 10) at one star and at five.
            var odds = EventService.CheckOdds(new EventCheckTemplate("Scouting", 70, null, 0), Array.Empty<TraitTag>(), context)!;
            Assert.Equal(expectedChance, odds.Chance);
        }

        [Fact]
        public void EventsNoContractOwnsKeepTheirWrittenDifficulty()
        {
            var kit = new ScriptTestKit();
            var context = kit.Context();
            kit.World.Skills["main_hero:Scouting"] = 70;
            context.ContractProgress = new LOA.Systems.Contracts.ContractState();
            context.SpawnOwner = "event:loa:something";

            Assert.Equal(0, EventService.ContractDifficultyShift(context));
            Assert.Equal(50, EventService.CheckOdds(new EventCheckTemplate("Scouting", 70, null, 0), Array.Empty<TraitTag>(), context)!.Chance);
        }
    }
}
