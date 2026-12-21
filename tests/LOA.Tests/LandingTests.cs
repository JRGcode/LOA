using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Bands;
using LOA.Systems.Landing;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The player's clan and kingdom in memory, so landing runs without the game.</summary>
    internal sealed class FakeRealm : IRealmWorld
    {
        public string? PlayerClanId { get; set; } = "player_clan";

        public int FiefCount { get; set; }

        public int ClanTier { get; set; } = 3;

        public RealmStanding Standing { get; set; } = RealmStanding.Independent;

        public string? RealmName { get; set; }

        public bool InEncounter { get; set; }

        public bool IsPrisoner { get; set; }

        public bool HasPendingRealmDecisions { get; set; }

        /// <summary>When set, FoundRealm and LeaveRealm fail with this reason.</summary>
        public string? FailWith { get; set; }

        public int Founded { get; private set; }

        public int NameAsked { get; private set; }

        public int Left { get; private set; }

        public bool FoundRealm(out string realmName, out string reason)
        {
            realmName = string.Empty;
            if (FailWith != null)
            {
                reason = FailWith;
                return false;
            }

            Founded++;
            Standing = RealmStanding.Ruler;
            RealmName = realmName = "Realm of Test";
            reason = string.Empty;
            return true;
        }

        public void AskRealmName() => NameAsked++;

        public string? KingdomId { get; set; }

        public List<KingdomOption> KingdomList { get; } = new List<KingdomOption>();

        public IReadOnlyList<KingdomOption> Kingdoms => KingdomList;

        public string? SwornTo { get; private set; }

        public bool SwearFealty(string rulerId, out string realmName, out string reason)
        {
            realmName = string.Empty;
            if (FailWith != null)
            {
                reason = FailWith;
                return false;
            }

            var kingdom = KingdomList.First(k => k.RulerId == rulerId);
            SwornTo = KingdomId = kingdom.KingdomId;
            Standing = RealmStanding.Vassal;
            RealmName = realmName = "Kingdom " + kingdom.KingdomId;
            reason = string.Empty;
            return true;
        }

        public System.Collections.Generic.IReadOnlyList<RealmSuccessor> Successors() =>
            new[] { new RealmSuccessor("hero_1", "A companion", SuccessorKind.Companion) };

        public string? LastSuccessor { get; private set; }

        public int Asked { get; private set; }

        public bool AskSuccessor(System.Collections.Generic.IReadOnlyList<RealmSuccessor> options, out string reason)
        {
            Asked++;
            reason = string.Empty;
            return true;
        }

        public bool LeaveRealm(string? successorId, out int fiefsGiven, out string reason)
        {
            LastSuccessor = successorId;
            fiefsGiven = 0;
            if (FailWith != null)
            {
                reason = FailWith;
                return false;
            }

            Left++;
            fiefsGiven = FiefCount;
            FiefCount = 0;
            Standing = RealmStanding.Independent;
            RealmName = null;
            reason = string.Empty;
            return true;
        }
    }

    public class LandingTests
    {
        private readonly FakeRealm _realm = new FakeRealm();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly List<ScriptLine> _notes = new List<ScriptLine>();

        public LandingTests()
        {
            _kit.World.Clans["main_hero"] = "player_clan";
        }

        private LandingService Service(bool enabled = true, BandLedger? ledger = null, FakeTroopWorld? troops = null) =>
            new LandingService(_realm, _kit.Adventurers, enabled, ledger, troops, _notes.Add);

        private void Adventurer(bool value = true) => _kit.Adventurers.Set(_realm.PlayerClanId!, value);

        // --- Can found -------------------------------------------------------------------------------------------

        [Fact]
        public void AnIndependentAdventurerCanFound()
        {
            Adventurer();
            Assert.Equal(LandingBlock.None, Service().CanFound());
        }

        [Fact]
        public void AMercenaryAdventurerCanFound()
        {
            Adventurer();
            _realm.Standing = RealmStanding.Mercenary;
            Assert.Equal(LandingBlock.None, Service().CanFound());
        }

        [Theory]
        [InlineData(RealmStanding.Vassal)]
        [InlineData(RealmStanding.Ruler)]
        public void ASwornClanCantFound(RealmStanding standing)
        {
            Adventurer();
            _realm.Standing = standing;
            Assert.Equal(LandingBlock.Sworn, Service().CanFound());
        }

        [Fact]
        public void FoundingIsBlockedInOrder()
        {
            Assert.Equal(LandingBlock.Off, Service(enabled: false).CanFound());
            Assert.Equal(LandingBlock.AlreadyLanded, Service().CanFound());

            Adventurer();
            _realm.IsPrisoner = true;
            Assert.Equal(LandingBlock.Prisoner, Service().CanFound());
            _realm.IsPrisoner = false;
            _realm.InEncounter = true;
            Assert.Equal(LandingBlock.InEncounter, Service().CanFound());

            _realm.PlayerClanId = null;
            Assert.Equal(LandingBlock.NoGame, Service().CanFound());
        }

        // --- Can abandon -----------------------------------------------------------------------------------------

        [Fact]
        public void ALandedClanCanAbandon()
        {
            _realm.Standing = RealmStanding.Vassal;
            Assert.Equal(LandingBlock.None, Service().CanAbandon());
        }

        [Fact]
        public void AbandoningIsBlockedInOrder()
        {
            Assert.Equal(LandingBlock.Off, Service(enabled: false).CanAbandon());

            Adventurer();
            Assert.Equal(LandingBlock.AlreadyAdventurer, Service().CanAbandon());
            Adventurer(false);

            _realm.InEncounter = true;
            Assert.Equal(LandingBlock.InEncounter, Service().CanAbandon());
            _realm.InEncounter = false;

            _realm.Standing = RealmStanding.Ruler;
            _realm.HasPendingRealmDecisions = true;
            Assert.Equal(LandingBlock.PendingDecisions, Service().CanAbandon());

            // Votes only hold back a ruler: a vassal's kingdom voting doesn't stop them leaving.
            _realm.Standing = RealmStanding.Vassal;
            Assert.Equal(LandingBlock.None, Service().CanAbandon());
        }

        // --- Found and abandon -----------------------------------------------------------------------------------

        [Fact]
        public void FoundingLandsTheClanAndAsksForAName()
        {
            Adventurer();
            var result = Service().Found();

            Assert.True(result.Applied, result.Message);
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.Equal(1, _realm.Founded);
            Assert.Equal(1, _realm.NameAsked);
            var note = Assert.Single(_notes);
            Assert.StartsWith("{=loa_landing_founded}", note.Template);
            Assert.True(note.IsGood);
        }

        [Fact]
        public void AFailedFoundingKeepsTheClanAnAdventurer()
        {
            Adventurer();
            _realm.FailWith = "no culture";
            var result = Service().Found();

            Assert.False(result.Applied);
            Assert.Equal("no culture", result.Message);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.Equal(0, _realm.NameAsked);
            Assert.Empty(_notes);
        }

        [Fact]
        public void ABlockedFoundingDoesNothing()
        {
            Adventurer();
            _realm.Standing = RealmStanding.Vassal;
            var result = Service().Found();

            Assert.False(result.Applied);
            Assert.Equal(0, _realm.Founded);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Fact]
        public void AbandoningAsksWhoTakesTheRealmThenGivesItToThem()
        {
            _realm.Standing = RealmStanding.Ruler;
            _realm.FiefCount = 2;

            var result = Service().AskToAbandon();

            Assert.True(result.Applied, result.Message);
            Assert.Equal(1, _realm.Asked);
            Assert.Equal(0, _realm.Left);
        }

        [Fact]
        public void AnOptionOfTheDilemmaAbandonsToItsHero()
        {
            _realm.Standing = RealmStanding.Ruler;
            var template = RealmHeirEvent.Build(RealmHeirEvent.Offered(_realm.Successors()));
            var option = template.Options.First(o => o.Id == "heir_1");

            var result = ((LOA.Services.Scripting.IEffect)option.Effects[0]).Apply(Context(Service()));

            Assert.True(result.Applied, result.Message);
            Assert.Equal("hero_1", _realm.LastSuccessor);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Fact]
        public void TheDilemmaOffersAtMostThreeOfEachKindAndAlwaysAWayOut()
        {
            var everyone = Enumerable.Range(1, 5).Select(i => new RealmSuccessor("c" + i, "C" + i, SuccessorKind.Companion))
                .Concat(Enumerable.Range(1, 5).Select(i => new RealmSuccessor("f" + i, "F" + i, SuccessorKind.Family)))
                .Append(new RealmSuccessor(RealmSuccessor.NewHouseId, "Vlandians", SuccessorKind.NewHouse)).ToList();

            var offered = RealmHeirEvent.Offered(everyone);
            var template = RealmHeirEvent.Build(offered);

            Assert.Equal(7, offered.Count);
            Assert.Equal(new[] { "heir_1", "heir_2", "heir_3", "heir_4", "heir_5", "heir_6", "new_house", "lords", "keep" }, template.Options.Select(o => o.Id).ToArray());
        }

        [Fact]
        public void GivingUpAdventuringLandsTheClanWithNoRealmAndAbandonTakesItBack()
        {
            Adventurer();
            _realm.FiefCount = 0;
            _realm.Standing = RealmStanding.Independent;

            var gave = Service().GiveUpAdventuring();

            Assert.True(gave.Applied, gave.Message);
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.False(Service().GiveUpAdventuring().Applied);

            // With nothing to hand over, abandoning skips the picker and goes straight back to the road.
            var back = Service().AskToAbandon();

            Assert.True(back.Applied, back.Message);
            Assert.Equal(0, _realm.Asked);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Fact]
        public void AbandoningToNoOneLeavesItToTheRealmsLords()
        {
            _realm.Standing = RealmStanding.Ruler;

            Assert.True(Service().Abandon().Applied);

            Assert.Null(_realm.LastSuccessor);
        }

        [Fact]
        public void AbandoningMakesTheClanAnAdventurerAndDismissesUnbandedMen()
        {
            var troops = new FakeTroopWorld().Troop("spear", 2, "vlandia").Troop("bow", 2, "vlandia");
            troops.Party["spear"] = 14;
            troops.Party["bow"] = 6;
            var ledger = new BandLedger();
            ledger.Add("loa:spears", "spear", 10, 1, "test", 10);
            _realm.Standing = RealmStanding.Ruler;
            _realm.FiefCount = 2;

            var result = Service(ledger: ledger, troops: troops).Abandon();

            Assert.True(result.Applied, result.Message);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.Equal(1, _realm.Left);
            Assert.Equal(10, troops.GetPartyCount("spear"));
            Assert.Equal(0, troops.GetPartyCount("bow"));
            var note = Assert.Single(_notes);
            Assert.StartsWith("{=loa_landing_abandoned}", note.Template);
            Assert.Equal("10", note.Variables["MEN"]);
        }

        [Fact]
        public void WithoutBandsAbandoningKeepsEveryMan()
        {
            _realm.Standing = RealmStanding.Vassal;
            var result = Service().Abandon();

            Assert.True(result.Applied, result.Message);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Fact]
        public void AFailedAbandonKeepsTheClanLanded()
        {
            _realm.Standing = RealmStanding.Ruler;
            _realm.FailWith = "the game said no";
            var result = Service().Abandon();

            Assert.False(result.Applied);
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.Empty(_notes);
        }

        // --- Following the game ----------------------------------------------------------------------------------

        [Fact]
        public void AKingdomTheGameFoundsForTheAdventurerLandsTheClan()
        {
            Adventurer();
            Assert.Equal(LandingReaction.Landed, Service().OnKingdomCreated(true, "Northmark"));
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));

            // Once landed, a second kingdom event says nothing more.
            Assert.Equal(LandingReaction.None, Service().OnKingdomCreated(true, "Northmark"));
            Assert.Single(_notes);
        }

        [Fact]
        public void SomeoneElsesKingdomChangesNothing()
        {
            Adventurer();
            Assert.Equal(LandingReaction.None, Service().OnKingdomCreated(false, "Rebels"));
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Theory]
        [InlineData(RealmStanding.Vassal, FiefGain.Granted, LandingReaction.Landed)]
        [InlineData(RealmStanding.Vassal, FiefGain.Captured, LandingReaction.Landed)]
        [InlineData(RealmStanding.Vassal, FiefGain.Other, LandingReaction.Landed)]
        [InlineData(RealmStanding.Ruler, FiefGain.Captured, LandingReaction.Landed)]
        [InlineData(RealmStanding.Independent, FiefGain.Captured, LandingReaction.FoundHint)]
        [InlineData(RealmStanding.Independent, FiefGain.Granted, LandingReaction.FoundHint)]
        [InlineData(RealmStanding.Mercenary, FiefGain.Captured, LandingReaction.FoundHint)]
        public void AGainedFiefLandsOrHints(RealmStanding standing, FiefGain how, LandingReaction expected)
        {
            Adventurer();
            _realm.Standing = standing;
            Assert.Equal(expected, Service().OnFiefGained(how, "Pravend"));
            Assert.Equal(expected != LandingReaction.Landed, _kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Fact]
        public void ALandedClanGainingAFiefIsLeftAlone()
        {
            _realm.Standing = RealmStanding.Vassal;
            Assert.Equal(LandingReaction.None, Service().OnFiefGained(FiefGain.Granted, "Pravend"));
            Assert.Equal(LandingReaction.None, Service(enabled: false).OnFiefGained(FiefGain.Granted, "Pravend"));
            Assert.Empty(_notes);
        }

        [Fact]
        public void OnLoadARulerOrAVassalIsLanded()
        {
            // Batch 4 note 1: an oath lands the clan, so a vassal with no fief is landed too.
            Adventurer();
            _realm.Standing = RealmStanding.Vassal;
            Assert.Equal(LandingReaction.Landed, Service().SettleOnLoad());
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));

            Adventurer();
            _realm.FiefCount = 1;
            Assert.Equal(LandingReaction.Landed, Service().SettleOnLoad());
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));

            Adventurer();
            _realm.Standing = RealmStanding.Ruler;
            _realm.FiefCount = 0;
            Assert.Equal(LandingReaction.Landed, Service().SettleOnLoad());

            Adventurer();
            _realm.Standing = RealmStanding.Independent;
            _realm.FiefCount = 3;
            Assert.Equal(LandingReaction.None, Service().SettleOnLoad());
            Assert.Equal(LandingReaction.None, Service(enabled: false).SettleOnLoad());

            // A mercenary's contract is no oath.
            _realm.Standing = RealmStanding.Mercenary;
            Assert.Equal(LandingReaction.None, Service().SettleOnLoad());
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Fact]
        public void ACheckLandsAVassalStillFlaggedAsAnAdventurer()
        {
            Adventurer();
            _realm.Standing = RealmStanding.Vassal;
            _realm.FiefCount = 2;
            Assert.Equal(LandingReaction.Landed, Service().Settle(false));
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.Equal(LandingReaction.None, Service().Settle(false));
        }

        [Fact]
        public void SwearingFealtyLandsAnAdventurer()
        {
            Adventurer();
            Assert.Equal(LandingReaction.None, Service(enabled: false).OnSworeFealty("Vlandia"));
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));

            Assert.Equal(LandingReaction.Landed, Service().OnSworeFealty("Vlandia"));
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.Contains(_notes, n => n.Template.Contains("loa_landing_sworn"));

            // Already landed: nothing more to say.
            var said = _notes.Count;
            Assert.Equal(LandingReaction.None, Service().OnSworeFealty("Vlandia"));
            Assert.Equal(said, _notes.Count);
        }

        // --- Vassal offer (batch 7 note 3) ---------------------------------------------------------------------------

        [Fact]
        public void AcceptingTheVassalOfferSwearsAndLandsTheClan()
        {
            Adventurer();
            _realm.Standing = RealmStanding.Mercenary;
            _realm.KingdomList.Add(new KingdomOption("vlandia", "derthert", false, 0f));

            Assert.Equal(LandingBlock.None, Service().CanSwearFealty("derthert"));
            var result = Service().SwearFealty("derthert");

            Assert.True(result.Applied);
            Assert.Equal("vlandia", _realm.SwornTo);
            Assert.Equal(RealmStanding.Vassal, _realm.Standing);
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.Contains(_notes, n => n.Template.Contains("loa_landing_sworn"));
        }

        [Fact]
        public void TheOfferIsClosedOnceTheRulerTurnsHostile()
        {
            Adventurer();
            _realm.KingdomList.Add(new KingdomOption("vlandia", "derthert", true, 0f));
            _realm.KingdomList.Add(new KingdomOption("sturgia", "raganvad", false, -30f));

            Assert.Equal(LandingBlock.OfferClosed, Service().CanSwearFealty("derthert"));
            Assert.Equal(LandingBlock.OfferClosed, Service().CanSwearFealty("raganvad"));
            Assert.Equal(LandingBlock.OfferClosed, Service().CanSwearFealty("nobody"));
            Assert.Equal(LandingBlock.OfferClosed, Service().CanSwearFealty(null));

            Assert.False(Service().SwearFealty("derthert").Applied);
            Assert.Null(_realm.SwornTo);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Fact]
        public void TheOfferFollowsTheFoundingBlocks()
        {
            _realm.KingdomList.Add(new KingdomOption("vlandia", "derthert", false, 0f));

            Assert.Equal(LandingBlock.AlreadyLanded, Service().CanSwearFealty("derthert"));

            Adventurer();
            Assert.Equal(LandingBlock.Off, Service(enabled: false).CanSwearFealty("derthert"));

            _realm.IsPrisoner = true;
            Assert.Equal(LandingBlock.Prisoner, Service().CanSwearFealty("derthert"));
            Assert.False(Service().SwearFealty("derthert").Applied);
        }

        [Fact]
        public void AFailedOathKeepsTheClanAnAdventurer()
        {
            Adventurer();
            _realm.KingdomList.Add(new KingdomOption("vlandia", "derthert", false, 0f));
            _realm.FailWith = "the hall burned down";

            var result = Service().SwearFealty("derthert");

            Assert.False(result.Applied);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));
        }

        [Fact]
        public void LosingTheLastFiefOffersTheRoad()
        {
            _realm.Standing = RealmStanding.Vassal;
            _realm.FiefCount = 1;
            Assert.Equal(LandingReaction.None, Service().OnFiefLost());
            _realm.FiefCount = 0;
            Assert.Equal(LandingReaction.RealmLost, Service().OnFiefLost());

            Adventurer();
            Assert.Equal(LandingReaction.None, Service().OnFiefLost());
        }

        // --- Unbanded men ----------------------------------------------------------------------------------------

        [Fact]
        public void UnbandedMenAreTheOnesBeyondTheirBands()
        {
            var ledger = new BandLedger();
            ledger.Add("loa:a", "spear", 10, 1, "test", 10);
            ledger.Add("loa:b", "spear", 5, 1, "test", 5);
            ledger.Add("loa:c", "horse", 8, 1, "test", 8);
            var party = new Dictionary<string, int> { ["spear"] = 18, ["horse"] = 4, ["bow"] = 7 };

            var unbanded = LandingService.UnbandedMen(ledger, party);

            Assert.Equal(3, unbanded["spear"]);
            Assert.False(unbanded.ContainsKey("horse"));
            Assert.Equal(7, unbanded["bow"]);
        }

        // --- Scripts ---------------------------------------------------------------------------------------------

        private ScriptContext Context(LandingService? landing)
        {
            var context = _kit.Context();
            context.Landing = landing;
            return context;
        }

        [Fact]
        public void TheConditionsReadTheRealm()
        {
            Adventurer();
            _realm.FiefCount = 1;
            _realm.ClanTier = 2;
            var context = Context(Service());

            Assert.True(_kit.Check("<Condition type=\"landing_enabled\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"fiefs_at_least\" value=\"1\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"fiefs_at_least\" value=\"2\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"clan_tier_at_least\" value=\"3\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"can_found_realm\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"can_abandon_realm\"/>", context).Passed);
            Assert.Empty(_kit.Issues);
        }

        [Fact]
        public void TheConditionsFailWithoutLanding()
        {
            var context = Context(null);

            Assert.False(_kit.Check("<Condition type=\"landing_enabled\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"fiefs_at_least\" value=\"0\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"can_found_realm\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"can_abandon_realm\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"landing_enabled\"/>", Context(Service(enabled: false))).Passed);
        }

        [Fact]
        public void ANegativeFiefCountIsAnError()
        {
            Assert.Null(_kit.Condition("<Condition type=\"fiefs_at_least\" value=\"-1\"/>"));
            Assert.NotEmpty(_kit.Issues);
        }

        [Fact]
        public void TheEffectsFoundAndAbandon()
        {
            Adventurer();
            var context = Context(Service());

            var found = _kit.Effect("<Effect type=\"found_realm\"/>")!.Apply(context);
            Assert.True(found.Applied, found.Message);
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));

            // The effect puts the "Who takes the realm?" dilemma up; its options do the abandoning.
            var abandon = _kit.Effect("<Effect type=\"abandon_realm\"/>")!.Apply(context);
            Assert.True(abandon.Applied, abandon.Message);
            Assert.Equal(1, _realm.Asked);
            Assert.False(_kit.Adventurers.IsAdventurer("player_clan"));
            Assert.True(new AbandonRealmToEffect(null, string.Empty).Apply(context).Applied);
            Assert.True(_kit.Adventurers.IsAdventurer("player_clan"));

            Assert.False(_kit.Effect("<Effect type=\"found_realm\"/>")!.Apply(Context(null)).Applied);
        }

        [Fact]
        public void EveryBlockHasALocalizedLine()
        {
            foreach (var block in new[] { LandingBlock.Off, LandingBlock.NoGame, LandingBlock.AlreadyLanded, LandingBlock.AlreadyAdventurer,
                LandingBlock.Sworn, LandingBlock.InEncounter, LandingBlock.Prisoner, LandingBlock.PendingDecisions })
            {
                Assert.StartsWith("{=loa_", LandingService.Line(block).Template);
                Assert.False(string.IsNullOrEmpty(LandingService.Explain(block)));
            }
        }

        // --- Shipped content -------------------------------------------------------------------------------------

        private static ContentSet LoadShipped()
        {
            var dir = Directory.GetCurrentDirectory();
            while (dir != null && !File.Exists(Path.Combine(dir, "LOA.sln")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return new ContentLoader(ScriptTypeRegistry.CreateDefault())
                .Load(new[] { new PackSource("LOA", Path.Combine(dir!, "src", "LOA.Content", "ModuleData", "LOA")) });
        }

        [Fact]
        public void TheShippedFoundDecisionChargesOnlyWhenItCan()
        {
            var set = LoadShipped();
            var decision = set.Decisions.Find("loa:found_realm")!;
            Assert.NotNull(decision);

            Adventurer();
            _realm.FiefCount = 1;
            _kit.World.Gold["main_hero"] = 20000;
            var context = Context(Service());
            context.Library = set;

            Assert.True(decision.ShowIf!.Evaluate(context).Passed);
            // Prestige is short, so the decision can't be taken.
            Assert.False(decision.ValidIf!.Evaluate(context).Passed);

            // Even if run regardless, a blocked founding is skipped; the gold effect is guarded only by ValidIf.
            _realm.Standing = RealmStanding.Vassal;
            Assert.False(decision.Effects[0].Apply(context).Applied);
        }

        [Fact]
        public void TheShippedAbandonDecisionAndRealmLostEventAreThere()
        {
            var set = LoadShipped();
            var abandon = set.Decisions.Find("loa:abandon_realm")!;
            Assert.NotNull(abandon);
            Assert.Equal(0, abandon.CooldownDays);

            var context = Context(Service());
            Assert.True(abandon.ShowIf!.Evaluate(context).Passed);
            Adventurer();
            Assert.False(abandon.ShowIf!.Evaluate(context).Passed);

            var lost = set.Events.Find(LandingService.RealmLostEventId)!;
            Assert.NotNull(lost);
            Assert.Equal(new[] { "take_road", "stay" }, lost.Options.Select(o => o.Id).ToArray());
            Assert.Null(lost.Options[1].ValidIf);
            Assert.NotNull(lost.Options[0].ValidIf);
        }
    }
}
