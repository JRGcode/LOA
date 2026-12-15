using System;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.State;
using LOA.Systems.Artifacts;
using LOA.Systems.Chains;
using LOA.Systems.Events;
using LOA.Systems.NpcAdventurers;
using LOA.Systems.Prestige;
using LOA.Systems.Traits;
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
        public void CampaignTraitsUseDistinctSavedDeedsAndEveryCommanderBonus()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            var state = new LeveledTraitState();
            var service = new LeveledTraitService(set.LeveledTraits, state, kit.Modifiers, "main_hero", true);
            Assert.Equal(24, service.Templates.Count(t => t.Mystery));
            Assert.Equal(9, service.Templates.Count(t => t.Commander));
            Assert.DoesNotContain(set.Decisions.Entries, d => d.Id.StartsWith("loa:command_", StringComparison.Ordinal));

            Assert.True(service.RecordDeed("attack_victory", "enemy_a", 1));
            Assert.False(service.RecordDeed("attack_victory", "enemy_a", 2));
            Assert.True(service.RecordDeed("attack_victory", "enemy_b", 2));
            Assert.Equal(0, service.LevelOf("loa:aggressive_attacker"));

            var loaded = new LeveledTraitState();
            // A save from when one commander trait was active has a C line; it loads without complaint.
            Assert.Equal(0, loaded.Load(state.Save().Concat(new[] { "C|main_hero|loa:defender|4" })));
            service = new LeveledTraitService(set.LeveledTraits, loaded, kit.Modifiers, "main_hero", true);
            Assert.True(service.RecordDeed("attack_victory", "enemy_c", 3));
            Assert.Equal(1, service.LevelOf("loa:aggressive_attacker"));
            Assert.Equal(.04f, kit.Modifiers.Calculate(StatKeys.AttackFatalities).PercentTotal);

            service.RecordDeed("defend_victory", "enemy_d", 4);
            service.RecordDeed("defend_victory", "enemy_e", 4);
            service.RecordDeed("settlement_defence", "town_a", 4);
            service.RecordDeed("outnumbered_defence", "enemy_e", 4);
            Assert.Equal(1, service.LevelOf("loa:defender"));

            // Both commander traits apply at once.
            Assert.Equal(.04f, kit.Modifiers.Calculate(StatKeys.AttackFatalities).PercentTotal);
            Assert.Equal(-.04f, kit.Modifiers.Calculate(StatKeys.DefenceFatalities).PercentTotal);
            Assert.DoesNotContain(loaded.Save(), line => line.StartsWith("C|", StringComparison.Ordinal));
        }

        [Fact]
        public void TheNavalOfficerPostsGiveSeaStatsAndCutDamageTaken()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var marine = set.CampOfficers.Find("loa:marine_captain")!;
            var master = set.CampOfficers.Find("loa:sailing_master")!;

            Assert.Equal("Boatswain", marine.Skill);
            Assert.Equal("Shipmaster", master.Skill);
            Assert.Equal(new[] { "naval_troop_damage", "naval_troop_damage_taken" }, marine.Modifiers.Select(m => m.Stat).ToArray());
            Assert.Equal(new[] { "sea_speed", "ship_damage_taken" }, master.Modifiers.Select(m => m.Stat).ToArray());
            Assert.All(new[] { marine, master }.SelectMany(p => p.Modifiers).Where(m => m.Stat.EndsWith("taken")), m => Assert.True(m.Max < m.Min && m.Max < 0f));
            Assert.All(marine.Modifiers.Take(1).Concat(master.Modifiers.Take(1)), m => Assert.True(m.Max > m.Min && m.Min > 0f));
            Assert.All(StatCatalog.Defaults.Where(s => s.Key is "naval_troop_damage" or "naval_troop_damage_taken" or "ship_damage_taken"), s => Assert.Null(s.PercentCap));
            Assert.Equal(3, StatCatalog.Defaults.Count(s => s.Key is "naval_troop_damage" or "naval_troop_damage_taken" or "ship_damage_taken"));
        }

        [Fact]
        public void GallowsbaitRequiresEightSuccessfulCriminalContractsPerRank()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            var state = new LeveledTraitState();
            var service = new LeveledTraitService(set.LeveledTraits, state, kit.Modifiers, "main_hero", true);
            for (var i = 0; i < 7; i++)
            {
                service.RecordContract(ContractType.Transport, criminal: true);
                service.RecordContract(ContractType.Transport, criminal: false);
            }

            Assert.Equal(0, service.LevelOf("loa:gallowsbait"));
            var loaded = new LeveledTraitState();
            Assert.Equal(0, loaded.Load(state.Save()));
            service = new LeveledTraitService(set.LeveledTraits, loaded, kit.Modifiers, "main_hero", true);
            service.RecordContract(ContractType.Vip, criminal: true);
            Assert.Equal(1, service.LevelOf("loa:gallowsbait"));
            Assert.Equal(.08f, kit.Modifiers.Calculate(StatKeys.CriminalContractGold).PercentTotal);
            Assert.Equal(5f, kit.Modifiers.Calculate(StatKeys.RogueryCheck).FlatTotal);
            for (var i = 0; i < 16; i++)
            {
                service.RecordContract(ContractType.BeatParties, criminal: true);
            }

            Assert.Equal(3, service.LevelOf("loa:gallowsbait"));
            Assert.Equal(.24f, kit.Modifiers.Calculate(StatKeys.CriminalContractGold).PercentTotal);
            Assert.Equal(.15f, kit.Modifiers.Calculate(StatKeys.CriminalContractPrestige).PercentTotal);
            Assert.Equal(-.15f, kit.Modifiers.Calculate(StatKeys.LawfulContractPrestige).PercentTotal);
            Assert.True(service.Renounce("loa:gallowsbait"));
            Assert.Equal(0, service.LevelOf("loa:gallowsbait"));
            Assert.Equal(0f, kit.Modifiers.Calculate(StatKeys.CriminalContractGold).PercentTotal);
        }

        [Fact]
        public void AllCampaignTracksCanRevealAndReachMasteryThroughTheirConfiguredDeeds()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            var state = new LeveledTraitState();
            var service = new LeveledTraitService(set.LeveledTraits, state, kit.Modifiers, "main_hero", true);
            foreach (var template in service.Templates.Where(t => t.Proofs.Count != 0))
            {
                foreach (var proof in template.Proofs)
                {
                    for (var i = 0; i < proof.Value; i++)
                    {
                        service.RecordDeed(proof.Key, template.Id + "_discovery_" + i, 1);
                    }
                }

                Assert.True(service.LevelOf(template.Id) >= 1, template.Id);
                var mastery = Assert.IsType<string>(template.MasteryDeed);
                for (var i = 0; i < Math.Max(12, template.MasteryCount); i++)
                {
                    service.RecordDeed(mastery, template.Id + "_mastery_" + i, 2);
                }

                Assert.Equal(3, service.LevelOf(template.Id));
            }
        }

        [Fact]
        public void MysteryTraitsHaveTheirOwnSquareRgbaIcon()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var tracks = set.LeveledTraits.Entries.Select(entry => entry.Value).Where(t => t.Mystery).ToArray();
            Assert.Equal(24, tracks.Select(t => t.Art).Distinct().Count());
            foreach (var track in tracks)
            {
                var art = Assert.IsType<string>(track.Art);
                Assert.StartsWith("LOA/LoaArt/trait/", art);
                var filename = Path.GetFileName(art) + ".png";
                var path = Path.Combine(Repo, "src", "LOA.Core", "_Module", "LoaArt", "trait", filename);
                Assert.True(File.Exists(path), $"{track.Id} is missing {filename}.");
                var header = File.ReadAllBytes(path);
                Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, header.Take(8));
                Assert.Equal(new byte[] { 0, 0, 0, 128, 0, 0, 0, 128, 8, 6 }, header.Skip(16).Take(10));
            }
        }

        [Fact]
        public void ATrackCannotReachItsFinalRankWithoutTheMasteryDeed()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            var service = new LeveledTraitService(set.LeveledTraits, new LeveledTraitState(), kit.Modifiers, "main_hero", true);
            service.RecordDeed("tournament_victory", "town_a", 1);
            service.RecordDeed("tournament_victory", "town_b", 2);
            service.RecordDeed("sword_hero", "enemy_a", 3);
            for (var i = 0; i < 12; i++)
            {
                service.RecordDeed("tournament_victory", "other_town_" + i, 4);
            }

            var track = service.Progress.Single(p => p.Template.Id == "loa:blademaster");
            Assert.Equal(55, track.Xp);
            Assert.Equal(2, track.Level);
            service.RecordDeed("sword_hero", "enemy_b", 5);
            service.RecordDeed("sword_hero", "enemy_c", 6);
            service.RecordDeed("sword_hero", "enemy_d", 7);
            Assert.Equal(3, service.LevelOf("loa:blademaster"));
        }

        [Fact]
        public void LivingFamilyDilemmasRequireTheirOwnRelative()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            var family = new FakeHeroWorld();
            var service = LifeEvents(set, kit, family, new EventState());
            var events = service.All.Where(t => t.Category == "loa:family").ToArray();
            var picks = new[] { "mother", "father", "brother", "sister", "daughter", "son", "grandson", "granddaughter" };
            foreach (var pick in picks)
            {
                var matching = events.Where(t => t.Scopes.Single().Pick == pick).ToArray();
                Assert.Equal(2, matching.Length);
                foreach (var template in matching)
                {
                    Assert.Null(service.PrepareById(template.Id, null, null, null, null, false, out _));
                }

                family.Picks[pick] = new System.Collections.Generic.List<string> { pick + "_hero" };
                kit.World.Heroes.Add(pick + "_hero");
                foreach (var template in matching)
                {
                    var pending = Assert.IsType<PendingEvent>(service.PrepareById(template.Id, null, null, null, null, false, out _));
                    Assert.Equal(pick + "_hero", pending.Context.HeroScopes["kin"]);
                    Assert.Contains(service.Options(pending), option => option.Enabled);
                }
            }

            Assert.Equal(16, events.Length);
        }

        [Fact]
        public void AgeDilemmasCoverOnlyThePlayersCurrentDecade()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            var heroes = new FakeHeroWorld();
            var service = LifeEvents(set, kit, heroes, new EventState());
            var events = service.All.Where(t => t.Category == "loa:age").ToArray();
            Assert.All(events, e => Assert.Equal(EventTriggers.Daily, e.Trigger));
            string[] Available() => events.Where(e => service.PrepareById(e.Id, null, null, null, null, false, out _) != null)
                .Select(e => e.Id).ToArray();

            Assert.Empty(Available());
            heroes.Ages["main_hero"] = 9;
            Assert.Empty(Available());
            for (var decade = 10; decade <= 80; decade += 10)
            {
                heroes.Ages["main_hero"] = decade;
                var first = Available();
                Assert.Equal(2, first.Length);
                heroes.Ages["main_hero"] = decade + 9;
                Assert.Equal(first, Available());
                heroes.Ages["main_hero"] = decade + 10;
                Assert.Empty(first.Intersect(Available()));
            }

            Assert.Empty(Available());
            Assert.Equal(16, events.Length);
        }

        [Theory]
        [InlineData(false, true, 100, "loa:death_an_empty_place")]
        [InlineData(false, false, 100, "loa:death_the_empty_road")]
        [InlineData(false, true, 99, null)]
        [InlineData(false, false, -100, null)]
        [InlineData(true, true, -100, "loa:execution_the_witnesses_account")]
        [InlineData(true, false, 75, "loa:execution_the_last_petition")]
        [InlineData(true, false, 74, null)]
        [InlineData(true, false, -99, null)]
        [InlineData(true, false, -100, "loa:execution_the_invoice_you_kept")]
        public void DeathMemoriesUseTheVictimsRelationBeforeDeath(bool execution, bool family, int relation, string? eventId)
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            kit.World.Heroes.Add("victim");
            var heroes = new FakeHeroWorld();
            if (family)
            {
                heroes.Family.Add("victim");
            }

            heroes.Relations["victim"] = relation;
            var state = new EventState();
            var service = LifeEvents(set, kit, heroes, state);
            Assert.Equal(eventId != null, service.QueueDeathMemory("main_hero", "victim", execution));
            if (eventId == null)
            {
                Assert.Empty(state.Queue);
                return;
            }

            Assert.False(service.QueueDeathMemory("main_hero", "victim", execution));
            Assert.Null(service.NextDue(null));
            var restored = new EventState();
            Assert.Equal(0, restored.Load(state.Save()));
            heroes.Family.Clear();
            heroes.Relations.Clear();
            kit.Clock.Now++;
            var enabled = false;
            service = LifeEvents(set, kit, heroes, restored, () => enabled);
            Assert.Null(service.NextDue(null));
            Assert.Single(restored.Queue);
            enabled = true;
            var pending = Assert.IsType<PendingEvent>(service.NextDue(null));
            Assert.Equal(eventId, pending.Template.Id);
            Assert.Equal("victim", pending.Context.HeroScopes[EventService.DeceasedScope]);
            Assert.Single(restored.Queue);
            Assert.True(service.BeginDisplay(pending, null));
            Assert.Null(service.NextDue(null));
            Assert.NotNull(service.Resolve(pending, "first"));
            if (execution)
            {
                Assert.Contains(TraitNames.All, trait => Math.Abs(heroes.GetTraitLevel("main_hero", trait)) == 1);
            }
        }

        [Fact]
        public void AQueuedDeathMemoryDoesNotPassToTheHeir()
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            kit.World.Heroes.UnionWith(new[] { "victim", "heir" });
            var heroes = new FakeHeroWorld();
            heroes.Relations["victim"] = 100;
            var state = new EventState();
            var service = LifeEvents(set, kit, heroes, state);
            Assert.True(service.QueueDeathMemory("main_hero", "victim", execution: false));
            kit.Clock.Now++;
            var pending = Assert.IsType<PendingEvent>(service.NextDue(null));
            kit.World.MainHeroId = "heir";
            Assert.False(service.BeginDisplay(pending, null));
            Assert.Null(service.NextDue(null));
            Assert.Empty(state.Queue);
        }

        private static EventService LifeEvents(ContentSet set, ScriptTestKit kit, FakeHeroWorld heroes, EventState state,
            Func<bool>? enabled = null) =>
            new EventService(set.Events, set.EventCategories, state, new ScriptedRandom(), kit.Clock, id =>
            {
                var context = kit.Context(id, set);
                context.Heroes = heroes;
                context.EventsEnabled = enabled?.Invoke() ?? true;
                return context;
            });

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
        [InlineData(EventTriggers.ProvisionsLow, 5)]
        [InlineData(EventTriggers.BattleLost, 5)]
        [InlineData(EventTriggers.BattleWon, 14)]
        public void EachHardshipAndBattleTriggerHasItsDilemmas(string trigger, int count)
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var pool = set.Events.Entries.Select(e => e.Value).Where(e => e.Trigger == trigger).ToArray();

            Assert.Equal(count, pool.Length);
            Assert.All(pool, e =>
            {
                Assert.True(e.Weight > 0 && e.CooldownDays > 0, e.Id);
                Assert.Contains(e.Options, o => o.ShowIf == null && o.ValidIf == null);
            });
        }

        [Theory]
        [InlineData("loa:last_ladle")]
        [InlineData("loa:miller_terms")]
        [InlineData("loa:hidden_seam")]
        [InlineData("loa:broken_pay_tally")]
        [InlineData("loa:one_sound_cart")]
        [InlineData("loa:contested_share")]
        public void MandatoryCostDilemmasHaveAVisiblePenaltyOnEveryPath(string eventId)
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            var template = Assert.IsType<EventTemplate>(set.Events.Find(eventId));
            var context = kit.Context(eventId, set);

            Assert.All(template.Options, option =>
            {
                Assert.Contains(ScriptDescriber.Effects(option.Effects, context), line => !line.IsGood);
                if (option.Check != null)
                {
                    Assert.Contains(ScriptDescriber.Effects(option.OnFailure, context), line => !line.IsGood);
                }
            });
        }

        [Theory]
        [InlineData("aserai")]
        [InlineData("battania")]
        [InlineData("empire")]
        [InlineData("khuzait")]
        [InlineData("nord")]
        [InlineData("sturgia")]
        [InlineData("vlandia")]
        public void EachTownCultureHasThreeDilemmasForEachVisitTriggerAndSharedArt(string culture)
        {
            var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
            var kit = new ScriptTestKit();
            var settlements = new FakeSettlementWorld();
            settlements.TownCultures["town_a"] = culture;
            var service = new EventService(set.Events, set.EventCategories, new EventState(), new SeededRandom(7), kit.Clock,
                id =>
                {
                    var context = kit.Context(id, set);
                    context.Settlements = settlements;
                    return context;
                });
            var art = "LOA/LoaArt/event/town_" + culture;
            var townEvents = service.All.Where(t => t.Category == "loa:town_life").ToArray();
            var eligible = townEvents.Where(t =>
                service.PrepareById(t.Id, "town_a", null, null, null, force: false, out _) != null).ToArray();

            Assert.True(eligible.Count(t => t.Trigger == EventTriggers.SettlementEntered) >= 3);
            Assert.True(eligible.Count(t => t.Trigger == EventTriggers.TownWait) >= 3);
            // A dilemma set somewhere particular, such as a tournament, may have its own picture if the culture's shared one is its fallback.
            Assert.All(eligible, t => Assert.Equal(art, t.Art == art ? t.Art : t.FallbackArt));
            Assert.All(townEvents, t =>
                Assert.Null(service.PrepareById(t.Id, "village_1", null, null, null, force: false, out _)));
            Assert.Equal(art, service.TryTrigger(EventTriggers.TownWait, "town_a", skipRoll: true)?.Template.Art);
            Assert.True(File.Exists(Path.Combine(Repo, "src", "LOA.Core", "_Module", "LoaArt", "event", $"town_{culture}.png")));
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
        public void RoadSwordOfferNeeds150SmithingAndDecliningEndsItWithoutACharge()
        {
            var run = new RoadSwordRun();
            run.Kit.World.Skills["Crafting"] = 149;
            Assert.Null(run.Offer());
            run.Kit.World.Skills["Crafting"] = 150;
            var offer = Assert.IsType<PendingEvent>(run.Offer());
            Assert.Equal(EventTriggers.TownWait, offer.Template.Trigger);
            Assert.Equal("town_a", offer.Context.SettlementScopes["town"]);
            run.Answer(offer, "decline");
            Assert.Null(run.Offer());
            Assert.False(run.Chains.IsRunning("loa:road_sword"));
            Assert.Equal(100000, run.Gold);
        }

        [Fact]
        public void RoadSwordDepositLeavesAUsableBasicOptionAtEveryBench()
        {
            var run = new RoadSwordRun();
            run.Kit.World.Gold["main_hero"] = 9999;
            var offer = Assert.IsType<PendingEvent>(run.Offer());
            Assert.False(Assert.Single(run.Events.Options(offer), o => o.Option.Id == "accept").Enabled);
            run.Kit.World.Gold["main_hero"] = 10000;
            run.Answer(offer, "accept");

            foreach (var slot in new[] { "blade", "guard", "grip", "pommel" })
            {
                var scene = run.Next(slot);
                var basic = Assert.Single(run.Events.Options(scene), o => o.Enabled);
                run.Answer(scene, basic.Option.Id);
            }

            Assert.Equal(0, run.Gold);
            run.Answer(run.Next("appraisal"), "sell_high");
            Assert.Equal(20000, run.Gold);
        }

        [Theory]
        [InlineData(false, 4, ArtifactRarity.Illustrious, "keep", 90000)]
        [InlineData(false, 2, ArtifactRarity.Masterwork, "keep", 90000)]
        [InlineData(true, 2, ArtifactRarity.Famed, "keep", 60000)]
        [InlineData(true, 1, ArtifactRarity.Masterwork, "rejected", 60000)]
        [InlineData(true, 0, ArtifactRarity.Common, "rejected", 60000)]
        public void RoadSwordQualityTracksChecksAndExpensiveStock(bool finest, int passed, ArtifactRarity rarity, string option, int gold)
        {
            var run = new RoadSwordRun();
            var appraisal = run.Forge(passed, finest);
            var options = run.Events.Options(appraisal);
            Assert.Equal(passed >= 2, options.Any(o => o.Option.Id.StartsWith("sell_", StringComparison.Ordinal)));
            run.Answer(appraisal, option);

            var sword = Assert.Single(run.Artifacts.Owned);
            Assert.Equal(rarity, sword.Rarity);
            Assert.Equal(ArtifactSlots.Weapon, sword.Slot);
            Assert.Equal(gold, run.Gold);
            Assert.Empty(run.Npcs.State.Companies);
            Assert.Empty(run.Flags.Active(run.Kit.Clock.Now));
            Assert.Equal(option == "keep" ? -10 : 20, run.Prestige.Whole); // keeping the sword costs 30, taking Prestige below zero
            Assert.Equal(option == "keep", run.Kit.Modifiers.GetActive().Any(m => m.Stat == "party_morale"));
        }

        [Theory]
        [InlineData(true, 4, "sell_high", 110000)]
        [InlineData(false, 2, "sell_fair", 100000)]
        public void RoadSwordSalePaysTheActualBillAndSpawnsTheTownsCompany(bool finest, int passed, string option, int gold)
        {
            var run = new RoadSwordRun();
            // A named adventurer is available in the shipped pool. The merchant's son must be generated separately.
            var appraisal = run.Forge(passed, finest);
            run.Answer(appraisal, option);

            var company = Assert.Single(run.Npcs.State.Companies);
            Assert.Equal("vlandia", company.CultureId);
            Assert.Equal(string.Empty, company.DefinitionId);
            Assert.Equal("town_a", run.NpcWorld.LastSpec!.NearSettlementId);
            Assert.True(run.NpcWorld.LastSpec.MaleLeader);
            Assert.Equal(gold, run.Gold);
            Assert.Empty(run.Artifacts.Owned);
            Assert.Empty(run.Flags.Active(run.Kit.Clock.Now));
            Assert.Equal("sold", run.Chains.EndedWith("loa:road_sword"));
        }

        [Fact]
        public void RoadSwordFailedCompanyCreationReturnsTheSwordWithoutPayingForIt()
        {
            var run = new RoadSwordRun();
            var appraisal = run.Forge(4, finest: true);
            run.NpcWorld.CreateFails = "no reachable gate";
            run.Answer(appraisal, "sell_high");
            Assert.Equal(60000, run.Gold);
            Assert.Empty(run.Artifacts.Owned);

            run.Kit.Clock.Now += 2;
            run.Chains.Tick();
            Assert.Equal("sale_failed", run.Chains.EndedWith("loa:road_sword"));
            Assert.Equal(ArtifactRarity.Illustrious, Assert.Single(run.Artifacts.Owned).Rarity);
            Assert.Equal(60000, run.Gold);
            Assert.Empty(run.Npcs.State.Companies);
            Assert.Empty(run.Flags.Active(run.Kit.Clock.Now));
        }

        [Fact]
        public void RoadSwordResumesInItsOriginalTownAfterSavingBetweenScenes()
        {
            var run = new RoadSwordRun();
            run.Answer(Assert.IsType<PendingEvent>(run.Offer()), "accept");
            var blade = run.Next("blade");
            run.Answer(blade, "tapered");
            var queuedGuard = run.Next("guard", beginDisplay: false);
            Assert.False(run.Events.BeginDisplay(queuedGuard, "town_b"));
            Assert.Null(run.Events.NextDue("town_b"));

            run.ReloadStory();
            Assert.Null(run.Events.NextDue("town_b"));
            var guard = run.Next("guard");
            Assert.Equal("town_a", guard.Context.SettlementScopes["town"]);
            Assert.True(run.Flags.Has("loa:road_sword_blade_passed", run.Kit.Clock.Now));
            Assert.Equal(82500, run.Gold);
            Assert.False(run.Events.BeginDisplay(guard, "town_a"));
        }

        private sealed class RoadSwordRun
        {
            private readonly ScriptedRandom _random = new ScriptedRandom();
            private readonly ChainState _chainState = new ChainState();
            private readonly EventState _eventState = new EventState();
            public ScriptTestKit Kit { get; } = new ScriptTestKit();
            public FlagStore Flags { get; } = new FlagStore();
            public PrestigeStore Prestige { get; } = new PrestigeStore { Amount = 20 };
            public FakeNpcWorld NpcWorld { get; } = new FakeNpcWorld();
            public EventService Events { get; }
            public ChainService Chains { get; }
            public ArtifactService Artifacts { get; }
            public NpcAdventurerService Npcs { get; }
            public int Gold => Kit.World.GetGold("main_hero");

            public RoadSwordRun()
            {
                var set = Load(new PackSource("LOA", Path.Combine(LoaContent, "LOA")));
                Kit.World.Gold["main_hero"] = 100000;
                Kit.World.Skills["Crafting"] = 200;
                Kit.World.Cultures["main_hero"] = "empire";
                var settlements = new FakeSettlementWorld();
                settlements.TownCultures["town_a"] = "vlandia";
                Npcs = new NpcAdventurerService(new NpcAdventurerState(), set, NpcWorld, null, _random, Kit.Clock, enabled: true, cap: 10);
                Artifacts = new ArtifactService(new ArtifactState(), set.ArtifactTypes, set.Artifacts, set.ArtifactNames,
                    Kit.World, null, Kit.Modifiers, null, _random, Kit.Clock, null, true, LoaServices.DefaultDaysInYear);
                ScriptContext Context(string source)
                {
                    var context = Kit.Context(source, set);
                    context.Flags = Flags;
                    context.Artifacts = Artifacts;
                    context.Events = Events;
                    context.Chains = Chains;
                    context.NpcAdventurers = Npcs;
                    context.Settlements = settlements;
                    context.Prestige = Prestige;
                    context.PlayerParty = new FakePlayerParty { SettlementKind = "town", SettlementId = "town_a" };
                    return context;
                }

                Events = new EventService(set.Events, set.EventCategories, _eventState, _random, Kit.Clock, Context);
                Chains = new ChainService(set.Chains, _chainState, _random, Kit.Clock, Context, Events, enabled: true);
            }

            public PendingEvent? Offer() =>
                Events.PrepareById("loa:road_sword_offer", "town_a", null, null, null, force: false, out _);

            public void Answer(PendingEvent scene, string option)
            {
                var answer = Assert.IsType<EventOutcome>(Events.Resolve(scene, option));
                Chains.OnEventResolved(answer);
            }

            public PendingEvent Next(string name, bool beginDisplay = true)
            {
                var scene = Assert.IsType<PendingEvent>(Events.NextDue("town_a"));
                Assert.Equal("loa:road_sword_" + name, scene.Template.Id);
                if (beginDisplay)
                {
                    Assert.True(Events.BeginDisplay(scene, "town_a"));
                }

                return scene;
            }

            public PendingEvent Forge(int passed, bool finest)
            {
                Answer(Assert.IsType<PendingEvent>(Offer()), "accept");
                Assert.Equal(90000, Gold);
                var slots = new[] { "blade", "guard", "grip", "pommel" };
                var choices = finest ? new[] { "tapered", "swept", "wire", "faceted" } : new[] { "arming", "cross", "leather", "disc" };
                for (var i = 0; i < slots.Length; i++)
                {
                    _random.Ints(i < passed ? 0 : 99);
                    Answer(Next(slots[i]), choices[i]);
                }

                return Next("appraisal");
            }

            public void ReloadStory()
            {
                Assert.Equal(0, _eventState.Load(_eventState.Save()));
                Assert.Equal(0, _chainState.Load(_chainState.Save()));
                Assert.Equal(0, Flags.Load(Flags.Save()));
            }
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
