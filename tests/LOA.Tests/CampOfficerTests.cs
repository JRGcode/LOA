using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Camp;
using LOA.Systems.Provisions;
using Xunit;

namespace LOA.Tests
{
    /// <summary>A party of heroes for officer tests: skills, traits and who is free to serve.</summary>
    internal sealed class FakePartyHeroes : IPartyHeroes
    {
        public Dictionary<string, string> Names { get; } = new Dictionary<string, string>();

        public Dictionary<string, Dictionary<string, int>> Skills { get; } = new Dictionary<string, Dictionary<string, int>>();

        public Dictionary<string, Dictionary<string, int>> Traits { get; } = new Dictionary<string, Dictionary<string, int>>();

        public HashSet<string> Away { get; } = new HashSet<string>();

        public FakePartyHeroes Add(string id, string name, params (string Skill, int Level)[] skills)
        {
            Names[id] = name;
            Skills[id] = skills.ToDictionary(s => s.Skill, s => s.Level);
            Traits[id] = new Dictionary<string, int>();
            return this;
        }

        public IReadOnlyList<string> HeroIds() => Names.Keys.ToList();

        public bool IsAvailable(string heroId) => Names.ContainsKey(heroId) && !Away.Contains(heroId);

        public string NameOf(string heroId) => Names.TryGetValue(heroId, out var name) ? name : heroId;

        public int SkillOf(string heroId, string skillId) =>
            Skills.TryGetValue(heroId, out var skills) && skills.TryGetValue(skillId, out var level) ? level : 0;

        public int TraitOf(string heroId, string traitId) =>
            Traits.TryGetValue(heroId, out var traits) && traits.TryGetValue(traitId, out var level) ? level : 0;

        public string SkillName(string skillId) => skillId;

        public string TraitName(string traitId) => traitId;

        public HashSet<string> NoSuchSkills { get; } = new HashSet<string>();

        public bool HasSkill(string skillId) => skillId.Length > 0 && !NoSuchSkills.Contains(skillId);

        public List<string> Trained { get; } = new List<string>();

        public bool TrainSkill(string heroId, string skillId, int xp)
        {
            Trained.Add($"{heroId} {skillId} {xp}");
            return true;
        }

        public string SourceName(string postName, string heroId) => postName + ": " + NameOf(heroId);
    }

    public class CampOfficerTests : IDisposable
    {
        private const string Content =
            "<Upgrade id=\"a:wagons\" order=\"10\" name=\"{=a_w}Wagons\">\n"
            + "  <Tier gold=\"0\" days=\"0\"><Modifier stat=\"provisions_capacity\" value=\"0.25\"/></Tier>\n"
            + "  <Tier gold=\"0\" days=\"0\"><Modifier stat=\"provisions_capacity\" value=\"0.5\"/></Tier>\n"
            + "  <Attachment id=\"a:axles\" gold=\"600\" days=\"2\" name=\"{=a_ax}Axles\"><Modifier stat=\"party_speed\" value=\"0.02\"/></Attachment>\n"
            + "  <Attachment id=\"a:stores\" gold=\"900\" days=\"0\" officer=\"a:forager\" name=\"{=a_st}Stores\"><Modifier stat=\"provisions_capacity\" value=\"0.15\"/></Attachment>\n"
            + "  <Attachment id=\"a:cages\" gold=\"1200\" days=\"0\" purpose=\"a:brigand\" officer=\"a:haggler\" name=\"{=a_ca}Cages\"><Modifier stat=\"provisions_price\" value=\"-0.1\"/></Attachment>\n"
            + "</Upgrade>\n"
            + "<Upgrade id=\"a:command\" order=\"20\" name=\"{=a_c}Command tent\">\n"
            + "  <Tier gold=\"0\" days=\"0\"><Modifier stat=\"map_sight\" value=\"1\" kind=\"flat\"/></Tier>\n"
            + "  <Tier gold=\"0\" days=\"0\"><Modifier stat=\"map_sight\" value=\"2\" kind=\"flat\"/></Tier>\n"
            + "</Upgrade>\n"
            + "<Purpose id=\"a:brigand\" order=\"1\" name=\"{=a_b}Brigand\"><Modifier stat=\"party_speed\" value=\"0.01\"/></Purpose>\n"
            + "<Purpose id=\"a:explorer\" order=\"2\" name=\"{=a_e}Explorer\"><Modifier stat=\"party_speed\" value=\"0.01\"/></Purpose>\n"
            + "<Officer id=\"a:paymaster\" order=\"10\" xp=\"30\" second_xp=\"15\" drill_skill=\"Polearm\" drill_xp=\"5\" skill=\"Trade\" second_skill=\"Steward\" traits=\"Calculating,-Generosity\" name=\"{=a_pm}Paymaster\">\n"
            + "  <Modifier stat=\"contract_gold\" min=\"0.02\" max=\"0.12\"/>\n"
            + "</Officer>\n"
            + "<Officer id=\"a:forager\" order=\"20\" skill=\"Steward\" second_skill=\"Scouting\" traits=\"Generosity\" name=\"{=a_fo}Forager\">\n"
            + "  <Modifier stat=\"provisions_use\" min=\"-0.02\" max=\"-0.20\"/>\n"
            + "</Officer>\n"
            + "<Officer id=\"a:haggler\" order=\"30\" skill=\"Roguery\" name=\"{=a_ha}Haggler\">\n"
            + "  <Modifier stat=\"ransom_value\" min=\"0.05\" max=\"0.40\"/>\n"
            + "</Officer>\n"
            + "<Officer id=\"a:chronicler\" order=\"40\" skill=\"Charm\" upgrade=\"a:command\" tier=\"2\" name=\"{=a_ch}Chronicler\">\n"
            + "  <Modifier stat=\"contract_prestige\" min=\"0.02\" max=\"0.25\"/>\n"
            + "</Officer>"
            + "<Officer id=\"a:messenger\" skill=\"Charm\" order=\"100\" messenger=\"true\" upgrade=\"a:command\" tier=\"1\" name=\"{=a_msg}Messenger\"/>";

        private const double Year = 84;

        private readonly CampPack _pack = new CampPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly CampState _state = new CampState();
        private readonly FakePartyHeroes _heroes = new FakePartyHeroes();
        private readonly ContentSet _set;
        private readonly CampService _camp;

        public CampOfficerTests()
        {
            _set = _pack.Load(Content);
            Assert.True(_set.Issues.Count == 0, string.Join(Environment.NewLine, _set.Issues));
            _heroes.Add("ulric", "Ulric", ("Trade", 200), ("Steward", 100))
                .Add("ira", "Ira", ("Steward", 150), ("Scouting", 100), ("Roguery", 300))
                .Add("bo", "Bo");
            _heroes.Traits["ira"]["Generosity"] = 2;
            _camp = Service(officersEnabled: true);
            _kit.World.Gold["main_hero"] = 10000;
        }

        public void Dispose() => _pack.Dispose();

        private CampService Service(bool officersEnabled, IPartyHeroes? heroes = null) =>
            new CampService(_state, _set.CampUpgrades, _set.CampPurposes, _kit.World, _kit.Modifiers, _kit.Clock, Year,
                _set.CampOfficers, heroes ?? _heroes, officersEnabled);

        [Fact]
        public void OpenPostsTeachTheirHolder()
        {
            _camp.AssignOfficer("a:paymaster", "ulric");
            _camp.AssignOfficer("a:haggler", "ira");

            _camp.TrainOfficers(2);

            // The haggler's post is closed until its attachment is built.
            Assert.Equal(new[] { "ulric Trade 60", "ulric Steward 30", "ulric Polearm 10" }, _heroes.Trained);
        }

        [Fact]
        public void NoTrainingWhenSwitchedOffOrAway()
        {
            _camp.AssignOfficer("a:paymaster", "ulric");

            Assert.Empty(Service(officersEnabled: false).TrainOfficers());
            _heroes.Away.Add("ulric");
            Assert.Empty(_camp.TrainOfficers());
            Assert.Empty(_heroes.Trained);
        }

        [Fact]
        public void SkillsTheGameLacksAreNotTaught()
        {
            _heroes.NoSuchSkills.Add("Trade");
            _camp.AssignOfficer("a:paymaster", "ulric");

            _camp.TrainOfficers();

            Assert.Equal(new[] { "ulric Steward 15", "ulric Polearm 5" }, _heroes.Trained);
        }

        private float Percent(string stat) => _kit.Modifiers.Calculate(stat).PercentTotal;

        private CampOfficerTemplate Post(string id) => _camp.FindOfficer(id)!;

        [Fact]
        public void MessagingRequiresAnOpenPostAndAnAssignedAvailableOfficer()
        {
            var post = Post("a:messenger");
            Assert.True(post.SendsMessages);
            Assert.Empty(post.Modifiers);
            Assert.False(_camp.CanSendMessages(post));

            _camp.SetTier("a:command", 1);
            Assert.False(_camp.CanSendMessages(post));
            Assert.True(_camp.AssignOfficer(post.Id, "ulric").Ok);
            Assert.True(_camp.CanSendMessages(post));
            Assert.False(Service(officersEnabled: false).CanSendMessages(post));

            _heroes.Away.Add("ulric");
            Assert.False(_camp.CanSendMessages(post));
        }

        // ---- Aptitude ----

        [Fact]
        public void AptitudeAddsTheMainSkillTheSecondSkillAndTraits()
        {
            // Steward 150 / 5 = 30, Scouting 100 / 10 = 10, Generosity 2 x 5 = 10.
            var aptitude = _camp.Aptitude(Post("a:forager"), "ira");

            Assert.Equal(30, aptitude.Main);
            Assert.Equal(10, aptitude.Second);
            Assert.Equal(10, aptitude.Traits);
            Assert.Equal(50, aptitude.Total);
            Assert.Equal(AptitudeStep.Average, aptitude.Step);
        }

        [Fact]
        public void EachPartOfAptitudeIsCappedAndAReversedTraitCountsAgainst()
        {
            _heroes.Skills["ulric"]["Trade"] = 900;
            _heroes.Skills["ulric"]["Steward"] = 900;
            _heroes.Traits["ulric"]["Calculating"] = 2;
            _heroes.Traits["ulric"]["Generosity"] = 2;

            var aptitude = _camp.Aptitude(Post("a:paymaster"), "ulric");

            Assert.Equal(OfficerAptitude.MainMax, aptitude.Main);
            Assert.Equal(OfficerAptitude.SecondMax, aptitude.Second);
            Assert.Equal(0, aptitude.Traits);
            Assert.Equal(80, aptitude.Total);

            _heroes.Traits["ulric"]["Calculating"] = -2;
            Assert.Equal(-OfficerAptitude.TraitMax, _camp.Aptitude(Post("a:paymaster"), "ulric").Traits);
        }

        [Fact]
        public void AHeroWithNoSkillHasNoAptitude()
        {
            var aptitude = _camp.Aptitude(Post("a:paymaster"), "bo");

            Assert.Equal(0, aptitude.Total);
            Assert.Equal(AptitudeStep.Terrible, aptitude.Step);
        }

        [Theory]
        [InlineData(0, AptitudeStep.Terrible)]
        [InlineData(19, AptitudeStep.Terrible)]
        [InlineData(20, AptitudeStep.Poor)]
        [InlineData(39, AptitudeStep.Poor)]
        [InlineData(40, AptitudeStep.Average)]
        [InlineData(60, AptitudeStep.Good)]
        [InlineData(79, AptitudeStep.Good)]
        [InlineData(80, AptitudeStep.Excellent)]
        [InlineData(100, AptitudeStep.Excellent)]
        public void AptitudeStepsAreEveryTwentyPoints(int aptitude, AptitudeStep step) =>
            Assert.Equal(step, OfficerAptitude.StepOf(aptitude));

        [Fact]
        public void APostsBonusRunsFromMinToMaxWithAptitude()
        {
            var bonus = Post("a:forager").Modifiers[0];

            Assert.Equal(-0.02f, bonus.At(0), 4);
            Assert.Equal(-0.11f, bonus.At(50), 4);
            Assert.Equal(-0.20f, bonus.At(100), 4);
            Assert.Equal(-0.20f, bonus.At(150), 4);
            Assert.Equal(-0.02f, bonus.At(-10), 4);
        }

        // ---- Attachments ----

        [Fact]
        public void ABuildingHoldsAsManyAttachmentsAsItsTier()
        {
            var axles = _camp.FindAttachment("a:axles")!;
            Assert.Equal(CampFailure.NotBuilt, _camp.WhyNotAttachment(axles));

            _camp.SetTier("a:wagons", 1);
            Assert.Equal(1, _camp.AttachmentSlots("a:wagons"));
            Assert.True(_camp.SetAttachment("a:axles", true).Ok);
            Assert.Equal(CampFailure.NoAttachmentSlot, _camp.WhyNotAttachment(_camp.FindAttachment("a:stores")!));

            _camp.SetTier("a:wagons", 2);
            Assert.Equal(2, _camp.AttachmentSlots("a:wagons"));
            Assert.Equal(CampFailure.None, _camp.WhyNotAttachment(_camp.FindAttachment("a:stores")!));
            Assert.Equal(CampFailure.AlreadyBuilt, _camp.WhyNotAttachment(axles));
        }

        [Fact]
        public void AnAttachmentPaysUpFrontAndGoesInTheBuildQueue()
        {
            _camp.SetTier("a:wagons", 2);

            var result = _camp.StartAttachment("a:axles");

            Assert.True(result.Ok);
            Assert.True(result.Attachment);
            Assert.False(result.Finished);
            Assert.Equal(9400, _kit.World.Gold["main_hero"]);
            Assert.False(_camp.IsAttachmentBuilt("a:axles"));
            Assert.Equal(1, _camp.UsedAttachmentSlots("a:wagons"));
            Assert.Equal(CampFailure.BuildInProgress, _camp.WhyNotAttachment(_camp.FindAttachment("a:axles")!));
            Assert.Equal(CampFailure.BuildInProgress, _camp.WhyNotAttachment(_camp.FindAttachment("a:stores")!));

            Assert.Null(_camp.AdvanceDay());
            var done = _camp.AdvanceDay();

            Assert.NotNull(done);
            Assert.True(done!.Attachment);
            Assert.True(_camp.IsAttachmentBuilt("a:axles"));
            Assert.Equal(0.02f, Percent(StatKeys.PartySpeed), 4);
            var modifier = Assert.Single(_kit.Modifiers.Calculate(StatKeys.PartySpeed).Modifiers);
            Assert.Equal("{=a_ax}Axles", modifier.SourceName);
            Assert.Equal(CampService.AttachmentSource("a:axles"), modifier.SourceId);
        }

        [Fact]
        public void AZeroDayAttachmentIsBuiltAtOnceAndGoldIsChecked()
        {
            _camp.SetTier("a:wagons", 1);
            _kit.World.Gold["main_hero"] = 800;
            Assert.Equal(CampFailure.NotEnoughGold, _camp.StartAttachment("a:stores").Failure);

            _kit.World.Gold["main_hero"] = 900;
            var result = _camp.StartAttachment("a:stores");

            Assert.True(result.Finished);
            Assert.True(_camp.IsAttachmentBuilt("a:stores"));
            Assert.Equal(0, _kit.World.Gold["main_hero"]);
            Assert.Null(_state.Build);
            Assert.Equal(CampFailure.NotFound, _camp.StartAttachment("a:nothing").Failure);
        }

        [Fact]
        public void TakingDownGivesHalfThePriceBackAndFreesTheSlot()
        {
            _camp.SetTier("a:wagons", 1);
            _camp.SetAttachment("a:axles", true);

            var result = _camp.TakeDownAttachment("a:axles");

            Assert.True(result.Ok);
            Assert.Equal(300, result.Gold);
            Assert.Equal(10300, _kit.World.Gold["main_hero"]);
            Assert.False(_camp.IsAttachmentBuilt("a:axles"));
            Assert.Equal(0f, Percent(StatKeys.PartySpeed));
            Assert.Equal(CampFailure.None, _camp.WhyNotAttachment(_camp.FindAttachment("a:stores")!));
            Assert.Equal(CampFailure.NotBuilt, _camp.TakeDownAttachment("a:axles").Failure);
        }

        [Fact]
        public void APurposeLockedAttachmentNeedsThePurposeAndIdlesWithoutIt()
        {
            _camp.SetTier("a:wagons", 1);
            var cages = _camp.FindAttachment("a:cages")!;
            Assert.Equal(CampFailure.WrongPurpose, _camp.WhyNotAttachment(cages));

            Assert.True(_camp.ChoosePurpose("a:brigand").Ok);
            Assert.True(_camp.StartAttachment("a:cages").Ok);
            Assert.True(_camp.IsAttachmentActive(cages));
            Assert.Equal(-0.1f, Percent(StatKeys.ProvisionsPrice), 4);

            _camp.ResetPurposeCooldown();
            Assert.True(_camp.ChoosePurpose("a:explorer").Ok);

            Assert.True(_camp.IsAttachmentBuilt("a:cages"));
            Assert.False(_camp.IsAttachmentActive(cages));
            Assert.Equal(0f, Percent(StatKeys.ProvisionsPrice));
        }

        // ---- Posts ----

        [Fact]
        public void APostWithNothingToOpenItIsAlwaysOpen()
        {
            Assert.True(_camp.IsPostOpen(Post("a:paymaster")));
            Assert.False(_camp.IsPostOpen(Post("a:forager")));
            Assert.False(_camp.IsPostOpen(Post("a:chronicler")));
            Assert.Equal(new[] { "a:paymaster", "a:forager", "a:haggler", "a:chronicler", "a:messenger" }, _camp.Officers.Select(o => o.Id).ToArray());
        }

        [Fact]
        public void AnAttachmentOpensItsPost()
        {
            Assert.Equal(CampFailure.PostClosed, _camp.AssignOfficer("a:forager", "ira").Failure);

            _camp.SetTier("a:wagons", 1);
            _camp.SetAttachment("a:stores", true);

            Assert.True(_camp.IsPostOpen(Post("a:forager")));
            Assert.Equal(new[] { "a:stores" }, _camp.OpenersOf(Post("a:forager")).Select(a => a.Id).ToArray());
            Assert.True(_camp.AssignOfficer("a:forager", "ira").Ok);
            Assert.Equal(-0.11f, Percent(StatKeys.ProvisionsUse), 4);
        }

        [Fact]
        public void ABuildingTierOpensItsPost()
        {
            _camp.SetTier("a:command", 1);
            Assert.False(_camp.IsPostOpen(Post("a:chronicler")));

            _camp.SetTier("a:command", 2);
            Assert.True(_camp.IsPostOpen(Post("a:chronicler")));
        }

        [Fact]
        public void TakingDownTheOpenerEmptiesThePost()
        {
            _camp.SetTier("a:wagons", 1);
            _camp.SetAttachment("a:stores", true);
            _camp.AssignOfficer("a:forager", "ira");

            _camp.TakeDownAttachment("a:stores");

            Assert.Null(_camp.OfficerOf("a:forager"));
            Assert.Equal(0f, Percent(StatKeys.ProvisionsUse));
        }

        [Fact]
        public void APostWhoseOpenerIdlesKeepsItsHolderButLosesItsBonus()
        {
            _camp.SetTier("a:wagons", 1);
            _camp.ChoosePurpose("a:brigand");
            _camp.SetAttachment("a:cages", true);
            Assert.True(_camp.AssignOfficer("a:haggler", "ira").Ok);
            Assert.True(Percent(StatKeys.RansomValue) > 0f);

            _camp.ResetPurposeCooldown();
            _camp.ChoosePurpose("a:explorer");

            Assert.True(_camp.IsPostAvailable(Post("a:haggler")));
            Assert.False(_camp.IsPostOpen(Post("a:haggler")));
            Assert.Equal("ira", _camp.OfficerOf("a:haggler"));
            Assert.Equal(0f, Percent(StatKeys.RansomValue));
            Assert.Equal(CampFailure.PostClosed, _camp.WhyNotAssign("a:haggler", "ulric"));
        }

        // ---- Assignment ----

        [Fact]
        public void TheOfficersBonusShowsAsThePostAndTheHero()
        {
            Assert.True(_camp.AssignOfficer("a:paymaster", "ulric").Ok);

            // Trade 200 / 5 = 40, Steward 100 / 10 = 10, no traits: aptitude 50, so 0.02 + 0.10 x 0.5.
            var modifier = Assert.Single(_kit.Modifiers.Calculate(StatKeys.ContractGold).Modifiers);
            Assert.Equal(0.07f, modifier.Value, 4);
            Assert.Equal("{=a_pm}Paymaster: Ulric", modifier.SourceName);
            Assert.Equal(CampService.OfficerSource("a:paymaster"), modifier.SourceId);
        }

        [Fact]
        public void AHeroHoldsOnePostAndANewHolderReplacesTheOld()
        {
            _camp.SetTier("a:wagons", 1);
            _camp.SetAttachment("a:stores", true);
            _camp.AssignOfficer("a:paymaster", "ira");

            _camp.AssignOfficer("a:forager", "ira");
            Assert.Null(_camp.OfficerOf("a:paymaster"));
            Assert.Equal("ira", _camp.OfficerOf("a:forager"));
            Assert.Equal("a:forager", _camp.PostOf("ira"));

            _camp.AssignOfficer("a:forager", "ulric");
            Assert.Equal("ulric", _camp.OfficerOf("a:forager"));
            Assert.Null(_camp.PostOf("ira"));
            Assert.Single(_state.Officers);
        }

        [Fact]
        public void AnUnknownOrAwayHeroCantServe()
        {
            Assert.Equal(CampFailure.HeroUnavailable, _camp.AssignOfficer("a:paymaster", "nobody").Failure);
            _heroes.Away.Add("bo");
            Assert.Equal(CampFailure.HeroUnavailable, _camp.AssignOfficer("a:paymaster", "bo").Failure);
            Assert.Equal(CampFailure.NotFound, _camp.AssignOfficer("a:nothing", "ulric").Failure);
        }

        [Fact]
        public void RemovingEmptiesThePostAndItsBonus()
        {
            _camp.AssignOfficer("a:paymaster", "ulric");

            Assert.True(_camp.RemoveOfficer("a:paymaster").Ok);
            Assert.Null(_camp.OfficerOf("a:paymaster"));
            Assert.Equal(0f, Percent(StatKeys.ContractGold));
            Assert.Equal(CampFailure.NoOfficer, _camp.RemoveOfficer("a:paymaster").Failure);
        }

        [Fact]
        public void CandidatesComeBestFirstAndShowThePostTheyHold()
        {
            _camp.AssignOfficer("a:paymaster", "ira");
            _heroes.Away.Add("bo");

            var candidates = _camp.Candidates(Post("a:paymaster"));

            Assert.Equal(new[] { "ulric", "ira" }, candidates.Select(c => c.HeroId).ToArray());
            Assert.Null(candidates[0].PostHeld);
            Assert.Equal("a:paymaster", candidates[1].PostHeld);
            Assert.True(candidates[0].Aptitude.Total > candidates[1].Aptitude.Total);
        }

        [Fact]
        public void AHeroWhoLeavesThePartyLeavesTheirPost()
        {
            _camp.AssignOfficer("a:paymaster", "ulric");
            _heroes.Away.Add("ulric");

            var gone = _camp.DropMissingOfficers();

            var entry = Assert.Single(gone);
            Assert.Equal("a:paymaster", entry.Key);
            Assert.Equal("ulric", entry.Value);
            Assert.Null(_camp.OfficerOf("a:paymaster"));
            Assert.Equal(0f, Percent(StatKeys.ContractGold));
            Assert.Empty(_camp.DropMissingOfficers());
        }

        [Fact]
        public void WithTheOfficersSwitchOffPostsGiveNothing()
        {
            _camp.AssignOfficer("a:paymaster", "ulric");
            var off = Service(officersEnabled: false);

            off.ApplyModifiers();

            Assert.False(off.OfficersApply);
            Assert.Equal("ulric", off.OfficerOf("a:paymaster"));
            Assert.Equal(0f, Percent(StatKeys.ContractGold));
        }

        // ---- Saving ----

        [Fact]
        public void AttachmentsOfficersAndAnAttachmentBuildSurviveASave()
        {
            _camp.SetTier("a:wagons", 2);
            _camp.SetAttachment("a:stores", true);
            _camp.AssignOfficer("a:forager", "ira");
            _camp.AssignOfficer("a:paymaster", "ulric");
            _camp.StartAttachment("a:axles");

            var loaded = new CampState();
            var build = _state.Build!;
            var skipped = loaded.Load(_state.SaveTiers(), build.UpgradeId, build.Tier, build.DaysLeft, build.GoldPaid, _state.PurposeId, -1,
                _state.SaveAttachments(), build.AttachmentId, _state.SaveOfficers());

            Assert.Equal(0, skipped);
            Assert.True(loaded.HasAttachment("a:stores"));
            Assert.Equal("ira", loaded.OfficerOf("a:forager"));
            Assert.Equal("ulric", loaded.OfficerOf("a:paymaster"));
            Assert.Equal("a:axles", loaded.Build!.AttachmentId);
            Assert.True(loaded.Build.IsAttachment);
        }

        [Fact]
        public void ASaveFromBeforeAttachmentsLoadsWithNone()
        {
            var loaded = new CampState();

            var skipped = loaded.Load(new[] { "a:wagons=1" }, null, 0, 0, 0, null, -1);

            Assert.Equal(0, skipped);
            Assert.Equal(1, loaded.TierOf("a:wagons"));
            Assert.Empty(loaded.Attachments);
            Assert.Empty(loaded.Officers);
        }

        [Fact]
        public void BadOfficerEntriesAreSkippedAndCounted()
        {
            var loaded = new CampState();

            var skipped = loaded.Load(null, null, 0, 0, 0, null, -1, new[] { "a:stores", "" }, null, new[] { "a:forager=ira", "=x", "a:paymaster=", "nonsense" });

            Assert.Equal(4, skipped);
            Assert.Equal("ira", loaded.OfficerOf("a:forager"));
            Assert.Single(loaded.Attachments);
        }
    }

    public class CampOfficerDefinitionTests : IDisposable
    {
        private const string Wagons = "<Upgrade id=\"a:wagons\" name=\"{=a_w}Wagons\"><Tier gold=\"0\" days=\"0\"><Modifier stat=\"party_speed\" value=\"0.01\"/></Tier>\n";

        private readonly CampPack _pack = new CampPack();

        public void Dispose() => _pack.Dispose();

        [Fact]
        public void AnAttachmentLoadsUnderItsBuilding()
        {
            var set = _pack.Load(Wagons
                + "<Attachment id=\"a:axles\" gold=\"600\" days=\"2\" purpose=\"a:merc\" officer=\"a:forager\" name=\"{=a_ax}Axles\"><Modifier stat=\"party_speed\" value=\"0.02\"/></Attachment></Upgrade>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var attachment = Assert.Single(set.CampUpgrades.Find("a:wagons")!.Attachments);
            Assert.Equal("a:axles", attachment.Id);
            Assert.Equal("a:wagons", attachment.UpgradeId);
            Assert.Equal(600, attachment.Gold);
            Assert.Equal(2, attachment.Days);
            Assert.Equal("a:merc", attachment.Purpose);
            Assert.Equal("a:forager", attachment.Officer);
        }

        [Fact]
        public void ABadAttachmentIsAnErrorAndAnEmptyOneAWarning()
        {
            var set = _pack.Load(Wagons
                + "<Attachment id=\"a:bad\" gold=\"0\" days=\"0\" purpose=\"Not An Id\" name=\"{=a_b}Bad\"><Modifier stat=\"party_speed\" value=\"0.02\"/></Attachment>\n"
                + "<Attachment id=\"a:empty\" gold=\"0\" days=\"0\" name=\"{=a_e}Empty\"/>\n"
                + "<Attachment id=\"a:axles\" gold=\"0\" days=\"0\" name=\"{=a_ax}Axles\"><Modifier stat=\"party_speed\" value=\"0.02\"/></Attachment>\n"
                + "<Attachment id=\"a:axles\" gold=\"0\" days=\"0\" name=\"{=a_ax}Axles\"><Modifier stat=\"party_speed\" value=\"0.02\"/></Attachment></Upgrade>");

            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("purpose=\"Not An Id\""));
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("a:empty") && i.Message.Contains("grants nothing"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("a second <Attachment id=\"a:axles\">"));
        }

        [Fact]
        public void AnOfficerLoadsWithSkillsTraitsAndARange()
        {
            var set = _pack.Load(
                "<Officer id=\"a:paymaster\" skill=\"Trade\" second_skill=\"Steward\" traits=\"Calculating, -Generosity\" upgrade=\"a:wagons\" tier=\"2\" name=\"{=a_p}Paymaster\">\n"
                + "  <Modifier stat=\"contract_gold\" min=\"0.02\" max=\"0.15\"/><Modifier stat=\"party_morale\" min=\"1\" max=\"10\" kind=\"flat\"/>\n"
                + "</Officer>");

            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var post = set.CampOfficers.Find("a:paymaster")!;
            Assert.Equal("Trade", post.Skill);
            Assert.Equal("Steward", post.SecondSkill);
            Assert.Equal(new[] { "Calculating", "Generosity" }, post.Traits.Select(t => t.Trait).ToArray());
            Assert.Equal(new[] { false, true }, post.Traits.Select(t => t.Reversed).ToArray());
            Assert.Equal("a:wagons", post.UpgradeId);
            Assert.Equal(2, post.Tier);
            Assert.Equal(0.15f, post.Modifiers[0].Max, 4);
            Assert.Equal(ModifierKind.Flat, post.Modifiers[1].Kind);
        }

        [Fact]
        public void AnOfficerNamingAnUpgradeOpensAtItsFirstTier()
        {
            var set = _pack.Load("<Officer id=\"a:p\" skill=\"Trade\" upgrade=\"a:wagons\" name=\"{=a_p}P\"><Modifier stat=\"contract_gold\" min=\"0\" max=\"0.1\"/></Officer>");

            Assert.Equal(1, set.CampOfficers.Find("a:p")!.Tier);
        }

        [Fact]
        public void ABadOfficerIsAnError()
        {
            var set = _pack.Load(
                "<Officer id=\"a:noskill\" name=\"{=a_1}A\"><Modifier stat=\"contract_gold\" min=\"0\" max=\"0.1\"/></Officer>\n"
                + "<Officer id=\"a:value\" skill=\"Trade\" name=\"{=a_2}B\"><Modifier stat=\"contract_gold\" value=\"0.1\"/></Officer>\n"
                + "<Officer id=\"a:tier\" skill=\"Trade\" tier=\"2\" name=\"{=a_3}C\"><Modifier stat=\"contract_gold\" min=\"0\" max=\"0.1\"/></Officer>\n"
                + "<Officer id=\"a:kind\" skill=\"Trade\" name=\"{=a_4}D\"><Modifier stat=\"contract_gold\" min=\"0\" max=\"0.1\" kind=\"lots\"/></Officer>");

            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("a:noskill") && i.Message.Contains("needs a skill"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("a:value") && i.Message.Contains("unknown attribute value"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("a:tier") && i.Message.Contains("tier needs an upgrade"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("a:kind") && i.Message.Contains("percent or flat"));
            Assert.Null(set.CampOfficers.Find("a:noskill"));
            Assert.Null(set.CampOfficers.Find("a:value"));
        }

        [Fact]
        public void AnUnknownSkillOrTraitIsAWarning()
        {
            var set = _pack.Load("<Officer id=\"a:p\" skill=\"Juggling\" traits=\"Grumpy\" name=\"{=a_p}P\"><Modifier stat=\"contract_gold\" min=\"0\" max=\"0.1\"/></Officer>");

            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("Juggling"));
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("Grumpy"));
            Assert.NotNull(set.CampOfficers.Find("a:p"));
        }
    }

    public class ProvisionTownPriceTests
    {
        [Fact]
        public void TheTownPriceIsHalfAgainTheGrainPriceAndNeverDropsBelowTheFloor()
        {
            Assert.Equal(15, ProvisionRules.TownPrice(10, null));
            Assert.Equal(3, ProvisionRules.TownPrice(2, null));
            Assert.Equal(ProvisionRules.MinTownPrice, ProvisionRules.TownPrice(1, null));
        }

        [Fact]
        public void APriceModifierCutsTheTownPrice()
        {
            var kit = new ScriptTestKit();
            kit.Modifiers.Add(new Modifier(StatKeys.ProvisionsPrice, -0.1f, ModifierKind.Percent, "test", "Test"));

            // 20 grain is 30 a provision, less 10%.
            Assert.Equal(27, ProvisionRules.TownPrice(20, kit.Modifiers.Calculate(StatKeys.ProvisionsPrice)));

            kit.Modifiers.Add(new Modifier(StatKeys.ProvisionsPrice, -0.89f, ModifierKind.Percent, "test2", "Test"));
            Assert.Equal(ProvisionRules.MinTownPrice, ProvisionRules.TownPrice(10, kit.Modifiers.Calculate(StatKeys.ProvisionsPrice)));
        }
    }
}
