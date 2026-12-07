using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Starts;
using Xunit;

namespace LOA.Tests
{
    /// <summary>LOA's starts (C19, C20): loading, featured and random choices, custom picks and applying a start.</summary>
    public class StartTests
    {
        private static readonly Lazy<ContentSet> Shipped = new Lazy<ContentSet>(() =>
            new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) }));

        /// <summary>
        /// LOA ships no random start any more, but the type is still open to packs. This pack adds one on top of LOA's
        /// content, so its bands and artifacts resolve.
        /// </summary>
        private static readonly Lazy<ContentSet> WithRandom = new Lazy<ContentSet>(() =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "loa_random_start_" + Guid.NewGuid().ToString("N"), "Test", "ModuleData", "LOA");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, PackManifest.FileName), "<LoaPack id=\"test\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(dir, "starts.xml"), "<Starts>" + RandomStart + "</Starts>");
            return new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", ShippedContent.LoaPack), new PackSource("Test", dir) });
        });

        private const string RandomStart = @"  <Start id=""test:random_adventurer"" art=""LOA/LoaArt/start/random"" type=""random"" storyLevel=""low"" order=""20""
         name=""{=loa_start_random_name}A Random Adventurer""
         text=""{=loa_start_random_text}A sellsword with a name nobody knows yet, a few skills learned the hard way and a band that followed for the pay. Where you come from and what you are good at is left to chance. Roll again until the story suits you."">
    <Culture id=""sturgia"" equipment=""sturgian_soldier"" bands=""loa:sturgian_warrior loa:sturgian_woodsman loa:sturgian_soldier"" />
    <Culture id=""empire"" equipment=""imperial_trained_infantryman"" bands=""loa:imperial_infantryman loa:imperial_archer loa:imperial_trained_infantryman"" />
    <Culture id=""vlandia"" equipment=""vlandian_spearman"" bands=""loa:vlandian_footman loa:vlandian_levy_crossbowman loa:vlandian_spearman"" />
    <Culture id=""battania"" equipment=""battanian_trained_warrior"" bands=""loa:battanian_clanwarrior loa:battanian_woodrunner loa:battanian_trained_warrior"" />
    <Culture id=""khuzait"" equipment=""khuzait_spearman"" bands=""loa:khuzait_footman loa:khuzait_tribal_warrior loa:khuzait_hunter"" />
    <Culture id=""aserai"" equipment=""aserai_footman"" bands=""loa:aserai_tribesman loa:aserai_footman loa:aserai_skirmisher"" />
    <Roll skills=""3"" skillMin=""30"" skillMax=""80"" focus=""2"" traits=""1"" artifactRarity=""common"" />
    <Gold value=""1000"" />
  </Start>";

        private static StartService Service() => new StartService(Shipped.Value);

        private static StartTemplate RandomTemplate()
        {
            Assert.True(WithRandom.Value.ErrorCount == 0, string.Join(Environment.NewLine, WithRandom.Value.Issues));
            return new StartService(WithRandom.Value).Find("test:random_adventurer") ?? throw new InvalidOperationException("no random start");
        }

        private static StartTemplate Start(string id) => Service().Find(id) ?? throw new InvalidOperationException("no start " + id);

        [Fact]
        public void LoaShipsMakeYourOwnFirstThenTheNarrativeCampaigns()
        {
            Assert.True(Shipped.Value.ErrorCount == 0, string.Join(Environment.NewLine, Shipped.Value.Issues));
            var all = Service().All();
            Assert.Equal(new[] { "loa:custom_adventurer", "loa:varek" }, all.Select(s => s.Id).ToArray());
            Assert.Equal(new[] { StartTypes.Custom, StartTypes.Featured }, all.Select(s => s.Type).ToArray());
        }

        [Fact]
        public void ShippedContentWithDedicatedArtUsesItsOwnAssetPath()
        {
            static string Short(string id) => id.Substring(id.IndexOf(':') + 1);
            var content = Shipped.Value;

            Assert.All(content.Events.Entries.Where(e => e.Value.Category != "loa:town_life"),
                e => Assert.Equal("LOA/LoaArt/event/" + Short(e.Id), e.Value.Art));
            var sharedPetArt = new[] { "loa:adopt_pet", "loa:pet_cat", "loa:pet_dog" };
            Assert.All(content.Decisions.Entries, d => Assert.Equal(sharedPetArt.Contains(d.Id)
                ? "LOA/LoaArt/event/pets" : "LOA/LoaArt/decision/" + Short(d.Id), d.Value.Art));
            Assert.All(content.Artifacts.Entries.Where(a => a.Value.IsUnique),
                a => Assert.Equal("LOA/LoaArt/artifact/unique/" + Short(a.Id), a.Value.Art));
            Assert.Equal(
                new[] { "LOA/LoaArt/start/custom", "LOA/LoaArt/start/varek" },
                Service().All().Select(s => s.Art).ToArray());
        }

        [Fact]
        public void VareksStartIsTheDesignsExile()
        {
            var varek = Start("loa:varek");
            var choice = Service().Featured(varek);

            Assert.Equal("sturgia", choice.CultureId);
            Assert.True(choice.SkipsCreation);
            Assert.Equal("town:town_S5", varek.SuggestedTown);
            Assert.Equal(2000, choice.Gold);
            Assert.Equal(34, choice.Age);
            Assert.False(choice.Female);
            Assert.Equal("sturgian_veteran_warrior", choice.Equipment);
            Assert.Contains(choice.Skills, s => s.Id == "TwoHanded" && s.Value == 120 && s.Focus == 3);
            Assert.Equal(7, choice.FocusPoints);
            Assert.Equal(7, choice.AttributePoints);
            Assert.Contains(choice.Traits, t => t.Id == "valor" && t.Value == 2);
            Assert.Contains(choice.Traits, t => t.Id == "honor" && t.Value == -1);
            Assert.Equal(new[] { "loa:sturgian_veteran_warrior", "loa:sturgian_spearman" }, choice.Bands.Select(b => b.TemplateId).ToArray());
            Assert.Equal(new[] { "loa:varek_axe" }, choice.Artifacts.ToArray());
            Assert.Equal("loa:legitimist", choice.Purpose);
            Assert.Equal("loa:varek_intro", varek.IntroEvent);
            Assert.Equal(1, varek.IntroDelayDays);
            Assert.Empty(varek.Chains);
            var companion = Assert.Single(varek.Companions);
            Assert.Equal("sworn", companion.Scope);
            Assert.Equal("{=loa_start_varek_companion}Ingrith", companion.Name);
            Assert.True(companion.Female);
            Assert.Equal(29, companion.Age);
            Assert.Null(companion.Culture);
            Assert.Equal("sturgian_veteran_bowman", companion.Equipment);
            Assert.Contains(companion.Skills, s => s.Id == "Scouting" && s.Value == 90 && s.Focus == 2);
            Assert.Contains(companion.Traits, t => t.Id == "mercy" && t.Value == 1);
            Assert.True(Shipped.Value.Events.Contains("loa:varek_intro"));
            Assert.True(Shipped.Value.Chains.Contains("loa:varek_reclaims_tyal"));
        }

        [Fact]
        public void TheSameSeedRollsTheSameAdventurer()
        {
            var random = RandomTemplate();
            var service = new StartService(WithRandom.Value);
            var a = service.Roll(random, new SeededRandom(42));
            var b = service.Roll(random, new SeededRandom(42));

            Assert.Equal(a.CultureId, b.CultureId);
            Assert.Equal(a.Equipment, b.Equipment);
            Assert.Equal(a.Bands.Select(x => x.TemplateId), b.Bands.Select(x => x.TemplateId));
            Assert.Equal(a.Skills.Select(s => s.Id + s.Value), b.Skills.Select(s => s.Id + s.Value));
            Assert.Equal(a.Artifacts, b.Artifacts);
            Assert.Equal(a.Purpose, b.Purpose);
        }

        [Fact]
        public void RandomAdventurersCoverEveryCultureWithItsOwnBandsAndStayInRange()
        {
            var template = RandomTemplate();
            var service = new StartService(WithRandom.Value);
            var random = new SeededRandom(7);
            var cultures = new HashSet<string>();
            for (var i = 0; i < 300; i++)
            {
                var choice = service.Roll(template, random);
                var option = template.Cultures.Single(c => c.CultureId == choice.CultureId);
                cultures.Add(choice.CultureId!);

                Assert.Equal(option.Equipment, choice.Equipment);
                Assert.Contains(Assert.Single(choice.Bands).TemplateId, option.Bands);
                Assert.Equal(3, choice.Skills.Count);
                Assert.All(choice.Skills, s => Assert.InRange(s.Value, 30, 80));
                Assert.Single(choice.Traits);
                Assert.InRange(choice.Age!.Value, 20, 35);
                Assert.NotNull(choice.Purpose);
                var artifact = Shipped.Value.Artifacts.Find(Assert.Single(choice.Artifacts))!;
                Assert.Equal(ArtifactRarity.Common, artifact.Rarity);
                Assert.False(artifact.IsUnique);
                Assert.Equal(1000, choice.Gold);
            }

            Assert.Equal(new[] { "aserai", "battania", "empire", "khuzait", "sturgia", "vlandia" }, cultures.OrderBy(c => c).ToArray());
        }

        [Fact]
        public void ACustomStartSpendsItsPointsOnOnePurposeAndWhatItCanAfford()
        {
            var template = Start("loa:custom_adventurer");
            var service = Service();
            var offers = service.Offers(template, "sturgia");
            StartOffer Offer(string id) => offers.Single(o => o.Id == id);

            Assert.Equal(10, template.Points);
            Assert.Equal(6, offers.Count(o => o.Kind == StartOfferKind.Purpose));

            var picks = new[] { Offer("loa:legitimist"), Offer("loa:sturgian_soldier"), Offer("loa:sturgian_warrior"), Offer("loa:blade_common") };
            Assert.Equal(10, StartService.Cost(picks));
            Assert.True(service.TryCustom(template, "sturgia", picks, out var choice, out var reason), reason);
            Assert.Equal("loa:legitimist", choice!.Purpose);
            Assert.Equal(new[] { "loa:sturgian_soldier", "loa:sturgian_warrior" }, choice.Bands.Select(b => b.TemplateId).ToArray());
            Assert.Equal(new[] { "loa:blade_common" }, choice.Artifacts.ToArray());
            Assert.Equal(1000, choice.Gold);
            Assert.False(choice.SkipsCreation);

            Assert.False(service.TryCustom(template, "sturgia", picks.Append(Offer("loa:helm_common")).ToList(), out _, out reason));
            Assert.Contains("points", reason);
            Assert.False(service.TryCustom(template, "sturgia", new[] { Offer("loa:sturgian_warrior") }, out _, out reason));
            Assert.Contains("purpose", reason);
            Assert.False(service.TryCustom(template, "sturgia", new[] { Offer("loa:mercenary"), Offer("loa:brigand") }, out _, out _));
            Assert.False(service.TryCustom(template, "sturgia",
                new[] { Offer("loa:mercenary"), new StartOffer(StartOfferKind.Artifact, "loa:varek_axe", 0, 1, 0) }, out _, out reason));
            Assert.Contains("not on offer", reason);
        }

        [Fact]
        public void ApplyingAStartGivesTheLeveledTraitsPickedInTheCreator()
        {
            var choice = Service().Featured(Start("loa:varek"));
            Assert.Empty(choice.LeveledTraits);
            choice.LeveledTraits = new[] { "loa:roadwise", "loa:silver_tongue" };
            var actions = new FakeStartActions();

            Assert.Empty(StartService.Apply(choice, new FakeStartWorld(), actions));
            Assert.Equal(new[] { "loa:roadwise", "loa:silver_tongue" }, actions.LeveledTraits.ToArray());
        }

        [Fact]
        public void ApplyingVareksStartSetsTheHeroAndGivesTheCompanyItsStory()
        {
            var choice = Service().Featured(Start("loa:varek"));
            var world = new FakeStartWorld();
            var actions = new FakeStartActions();

            var problems = StartService.Apply(choice, world, actions);

            Assert.Empty(problems);
            Assert.Equal(2000, world.Gold);
            Assert.Equal(34, world.Age);
            Assert.Equal("{=loa_start_varek_hero}Varek", world.Name);
            Assert.Equal("sturgian_veteran_warrior", world.Equipment);
            Assert.Equal(120, world.Skills["TwoHanded"]);
            Assert.Equal(3, world.Focus["TwoHanded"]);
            Assert.Equal(2, world.Traits["valor"]);
            Assert.Equal(-1, world.Traits["honor"]);
            Assert.Equal((7, 7), world.Unspent);
            Assert.Equal("loa:legitimist", actions.Purpose);
            Assert.Equal(new[] { "loa:sturgian_veteran_warrior", "loa:sturgian_spearman" }, actions.Bands.ToArray());
            Assert.Equal(new[] { "loa:varek_axe" }, actions.Artifacts.ToArray());
            Assert.Equal(("loa:varek_intro", 1), Assert.Single(actions.Events));
            Assert.Equal("loa:varek", actions.ChosenStart);
            Assert.Empty(actions.Chains);

            // Ingrith is made in Varek's culture, and the intro and his chain (started by its <Entry type="start">)
            // know her as "sworn".
            var (companion, culture) = Assert.Single(world.Companions);
            Assert.Equal("sworn", companion.Scope);
            Assert.Equal("sturgia", culture);
            Assert.Equal(2, actions.Heroes.Count);
            Assert.All(actions.Heroes, heroes => Assert.Equal("hero_sworn", heroes["sworn"]));
        }

        [Fact]
        public void AStartsListedChainsAreGivenItsCompanionsToo()
        {
            var set = LoadStarts(@"<Start id=""test:pair"" type=""featured"" name=""{=loa_test_pair}Pair"" text=""{=loa_test_pair_text}Two."" culture=""vlandia"">
    <Companion scope=""squire"" name=""{=loa_test_squire}Odo"" culture=""empire"" />
    <Companion scope=""cook"" name=""{=loa_test_cook}Bertha"" female=""true"" />
    <Chain id=""loa:varek_reclaims_tyal"" />
  </Start>");
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            var start = new StartService(set).Find("test:pair")!;
            var world = new FakeStartWorld();
            var actions = new FakeStartActions();

            Assert.Empty(StartService.Apply(new StartService(set).Featured(start), world, actions));

            Assert.Equal(new (string, string?)[] { ("squire", "empire"), ("cook", "vlandia") }, world.Companions.Select(c => (c.Companion.Scope, c.Culture)).ToArray());
            Assert.Equal(new[] { "loa:varek_reclaims_tyal" }, actions.Chains.ToArray());
            var heroes = actions.Heroes.Last();
            Assert.Equal("hero_squire", heroes["squire"]);
            Assert.Equal("hero_cook", heroes["cook"]);
        }

        [Fact]
        public void ACompanionThatCantBeMadeIsReportedAndTheStoryStillStarts()
        {
            var choice = Service().Featured(Start("loa:varek"));
            var world = new FakeStartWorld { FailCompanions = true };
            var actions = new FakeStartActions();

            var problems = StartService.Apply(choice, world, actions);

            Assert.Contains(problems, p => p.Contains("sworn") && p.Contains("no party"));
            Assert.Single(actions.Events);
            Assert.Equal("loa:varek", actions.ChosenStart);
            Assert.All(actions.Heroes, heroes => Assert.Empty(heroes));
        }

        [Theory]
        [InlineData(@"<Companion name=""{=loa_test_a}A"" />", "needs scope=")]
        [InlineData(@"<Companion scope=""Bad Name"" name=""{=loa_test_a}A"" />", "needs scope=")]
        [InlineData(@"<Companion scope=""a"" />", "name")]
        [InlineData(@"<Companion scope=""a"" name=""{=loa_test_a}A"" /><Companion scope=""a"" name=""{=loa_test_b}B"" />", "two companions with scope=\"a\"")]
        [InlineData(@"<Companion scope=""a"" name=""{=loa_test_a}A"" female=""maybe"" />", "female=")]
        [InlineData(@"<Companion scope=""a"" name=""{=loa_test_a}A""><Trait id=""greed"" value=""1"" /></Companion>", "needs id= one of")]
        public void BadCompanionsAreReported(string companion, string message)
        {
            var set = LoadStarts(@"<Start id=""test:bad"" type=""featured"" name=""{=loa_test_bad}Bad"" text=""{=loa_test_bad_text}Bad."" culture=""vlandia"">" + companion + "</Start>");

            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains(message));
        }

        [Fact]
        public void OnlyAFeaturedStartHasCompanions()
        {
            var set = LoadStarts(@"<Start id=""test:own"" type=""custom"" name=""{=loa_test_own}Own"" text=""{=loa_test_own_text}Own."">
    <Offer purpose=""loa:legitimist"" cost=""1"" /><Companion scope=""a"" name=""{=loa_test_a}A"" /></Start>");

            Assert.Contains(set.Issues, i => i.Message.Contains("<Companion> can't go in a custom <Start>"));
        }

        /// <summary>Loads LOA's content with a test pack holding these starts.</summary>
        private static ContentSet LoadStarts(string starts)
        {
            var dir = Path.Combine(Path.GetTempPath(), "loa_start_test_" + Guid.NewGuid().ToString("N"), "Test", "ModuleData", "LOA");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, PackManifest.FileName), "<LoaPack id=\"test\" apiVersion=\"1\"/>");
            File.WriteAllText(Path.Combine(dir, "starts.xml"), "<Starts>" + starts + "</Starts>");
            return new ContentLoader(ScriptTypeRegistry.CreateDefault(), null)
                .Load(new[] { new PackSource("LOA", ShippedContent.LoaPack), new PackSource("Test", dir) });
        }

        [Fact]
        public void ApplyingCarriesOnPastAProblemAndReportsIt()
        {
            var choice = Service().Featured(Start("loa:varek"));
            var world = new FakeStartWorld { KnownSkills = { "TwoHanded" } };
            var actions = new FakeStartActions { FailBands = true, RunningChains = { "loa:varek_reclaims_tyal" } };

            var problems = StartService.Apply(choice, world, actions);

            Assert.Contains(problems, p => p.Contains("Leadership"));
            Assert.Contains(problems, p => p.Contains("loa:sturgian_spearman"));
            Assert.Equal(new[] { "loa:varek_axe" }, actions.Artifacts.ToArray());
            Assert.Single(actions.Events);
            Assert.Empty(actions.Chains);
        }

        private sealed class FakeStartWorld : IStartWorld
        {
            public int? Gold { get; private set; }

            public int? Age { get; private set; }

            public string? Name { get; private set; }

            public string? Equipment { get; private set; }

            public Dictionary<string, int> Skills { get; } = new Dictionary<string, int>();

            public Dictionary<string, int> Focus { get; } = new Dictionary<string, int>();

            public Dictionary<string, int> Traits { get; } = new Dictionary<string, int>();

            public (int, int) Unspent { get; private set; }

            /// <summary>Skills the game knows; empty means every skill.</summary>
            public HashSet<string> KnownSkills { get; } = new HashSet<string>();

            public void SetGold(int gold) => Gold = gold;

            public bool SetSkill(string skillId, int value)
            {
                if (KnownSkills.Count > 0 && !KnownSkills.Contains(skillId))
                {
                    return false;
                }

                Skills[skillId] = value;
                return true;
            }

            public bool AddFocus(string skillId, int amount)
            {
                Focus[skillId] = Focus.TryGetValue(skillId, out var focus) ? focus + amount : amount;
                return true;
            }

            public bool SetTrait(string traitId, int value)
            {
                Traits[traitId] = value;
                return true;
            }

            public void AddUnspentPoints(int focus, int attributes) => Unspent = (focus, attributes);

            public void SetAge(int age) => Age = age;

            public void SetFirstName(string name) => Name = name;

            public bool CopyEquipment(string troopId)
            {
                Equipment = troopId;
                return true;
            }

            public bool FailCompanions { get; set; }

            /// <summary>The companions made, with the culture each was made in.</summary>
            public List<(StartCompanion Companion, string? Culture)> Companions { get; } = new List<(StartCompanion, string?)>();

            public string? AddCompanion(StartCompanion companion, string? cultureId, out string? reason)
            {
                if (FailCompanions)
                {
                    reason = "no party";
                    return null;
                }

                reason = null;
                Companions.Add((companion, cultureId));
                return "hero_" + companion.Scope;
            }
        }

        private sealed class FakeStartActions : IStartActions
        {
            public bool FailBands { get; set; }

            public HashSet<string> RunningChains { get; } = new HashSet<string>();

            public List<string> Bands { get; } = new List<string>();

            public List<string> Artifacts { get; } = new List<string>();

            public List<(string, int)> Events { get; } = new List<(string, int)>();

            /// <summary>The hero scopes the intro, the start's entry chains and its listed chains were given.</summary>
            public List<IReadOnlyDictionary<string, string>> Heroes { get; } = new List<IReadOnlyDictionary<string, string>>();

            public List<string> Chains { get; } = new List<string>();

            public string? Purpose { get; private set; }

            public string? ChosenStart { get; private set; }

            public string? GiveBand(string templateId, string source)
            {
                if (FailBands)
                {
                    return "no room for " + templateId;
                }

                Bands.Add(templateId);
                return null;
            }

            public string? GrantArtifact(string templateId, string source)
            {
                Artifacts.Add(templateId);
                return null;
            }

            public List<string> LeveledTraits { get; } = new List<string>();

            public string? GrantLeveledTrait(string traitId)
            {
                LeveledTraits.Add(traitId);
                return null;
            }

            public string? ChoosePurpose(string purposeId)
            {
                Purpose = purposeId;
                return null;
            }

            public string? ScheduleEvent(string eventId, int days, IReadOnlyDictionary<string, string> heroes)
            {
                Events.Add((eventId, days));
                Heroes.Add(heroes);
                return null;
            }

            public void OnStartChosen(string startId, IReadOnlyDictionary<string, string> heroes)
            {
                ChosenStart = startId;
                Heroes.Add(heroes);
            }

            public bool IsChainRunning(string chainId) => RunningChains.Contains(chainId);

            public string? StartChain(string chainId, IReadOnlyDictionary<string, string> heroes)
            {
                Chains.Add(chainId);
                Heroes.Add(heroes);
                return null;
            }
        }
    }
}
