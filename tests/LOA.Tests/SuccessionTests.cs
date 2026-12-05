using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Succession;
using Xunit;

namespace LOA.Tests
{
    /// <summary>The player's family and companions in memory, so the heir rules run without the game.</summary>
    internal sealed class FakeHeirs : IHeirWorld
    {
        public string? PlayerHeroId { get; set; } = "main_hero";

        public List<HeirCandidate> All { get; } = new List<HeirCandidate>();

        public List<string> MadeKin { get; } = new List<string>();

        public List<string> Joined { get; } = new List<string>();

        public bool FailMakeKin { get; set; }

        public bool FailJoin { get; set; }

        public int Asked { get; private set; }

        public IReadOnlyList<HeirCandidate>? LastChoices { get; private set; }

        public string? LastNamed { get; private set; }

        /// <summary>What the fake picker chooses; null cancels.</summary>
        public string? Pick { get; set; }

        public IReadOnlyList<HeirCandidate> Heroes() => All;

        public bool MakeKin(string heroId, out string reason)
        {
            if (FailMakeKin)
            {
                reason = "could not swear";
                return false;
            }

            MadeKin.Add(heroId);
            reason = string.Empty;
            return true;
        }

        public bool JoinMainParty(string heroId, out string reason)
        {
            if (FailJoin)
            {
                reason = "no room";
                return false;
            }

            Joined.Add(heroId);
            reason = string.Empty;
            return true;
        }

        public void AskForHeir(IReadOnlyList<HeirCandidate> choices, string? named, Action<string> chosen)
        {
            Asked++;
            LastChoices = choices;
            LastNamed = named;
            if (Pick != null)
            {
                chosen(Pick);
            }
        }

        public HeirCandidate Add(string id, HeirRelation relation, int age = 30, bool grown = true)
        {
            var candidate = new HeirCandidate(id, id, relation, age, grown);
            All.Add(candidate);
            return candidate;
        }
    }

    public class SuccessionTests
    {
        private readonly FakeHeirs _heirs = new FakeHeirs();
        private readonly SuccessionState _state = new SuccessionState();
        private readonly List<ScriptLine> _notes = new List<ScriptLine>();
        private readonly ScriptTestKit _kit = new ScriptTestKit();

        private SuccessionService Service(bool enabled = true) => new SuccessionService(_heirs, _state, enabled, _notes.Add);

        // --- Candidates ----------------------------------------------------------------------------------------

        [Fact]
        public void OnlyGrownAndAbleHeroesCanInherit()
        {
            _heirs.Add("child", HeirRelation.Child, age: 9, grown: false);
            _heirs.Add("brother", HeirRelation.Sibling).IsDisabled = true;
            _heirs.Add("wife", HeirRelation.Spouse);
            _heirs.Add("captive", HeirRelation.Kin).IsPrisoner = true;

            var ids = Service().Candidates().Select(c => c.Id).ToArray();

            Assert.Equal(new[] { "wife", "captive" }, ids);
        }

        [Fact]
        public void FamilyComesBeforeCompanionsThenByName()
        {
            _heirs.Add("zed", HeirRelation.Companion);
            _heirs.Add("bran", HeirRelation.Child);
            _heirs.Add("anna", HeirRelation.Companion);
            _heirs.Add("aldo", HeirRelation.Child);
            _heirs.Add("wife", HeirRelation.Spouse);

            var ids = Service().Candidates().Select(c => c.Id).ToArray();

            Assert.Equal(new[] { "wife", "aldo", "bran", "anna", "zed" }, ids);
        }

        [Fact]
        public void NamingIsBlockedWhenOffWithoutAGameOrWithoutCandidates()
        {
            Assert.Equal(HeirBlock.Off, Service(enabled: false).CanName());
            Assert.Equal(HeirBlock.NoCandidates, Service().CanName());

            _heirs.Add("wife", HeirRelation.Spouse);
            Assert.Equal(HeirBlock.None, Service().CanName());

            _heirs.PlayerHeroId = null;
            Assert.Equal(HeirBlock.NoGame, Service().CanName());
        }

        // --- Naming --------------------------------------------------------------------------------------------

        [Fact]
        public void NamingFamilyKeepsThemAsTheyAre()
        {
            _heirs.Add("wife", HeirRelation.Spouse);
            var service = Service();

            var result = service.Name("wife");

            Assert.True(result.Applied, result.Message);
            Assert.Equal("wife", _state.NamedHeirId);
            Assert.Empty(_heirs.MadeKin);
            Assert.True(service.IsNamedHeir("wife"));
            Assert.Equal("wife", service.NamedHeir!.Id);
            Assert.Single(_notes);
            Assert.StartsWith("{=loa_heir_named}", _notes[0].Template);
        }

        [Fact]
        public void NamingACompanionSwearsThemIntoTheFamily()
        {
            _heirs.Add("ira", HeirRelation.Companion);

            var result = Service().Name("ira");

            Assert.True(result.Applied, result.Message);
            Assert.Equal(new[] { "ira" }, _heirs.MadeKin);
            Assert.Equal("ira", _state.NamedHeirId);
            Assert.StartsWith("{=loa_heir_named_companion}", _notes.Single().Template);
        }

        [Fact]
        public void ACompanionWhoCannotSwearIsNotNamed()
        {
            _heirs.Add("ira", HeirRelation.Companion);
            _heirs.FailMakeKin = true;

            var result = Service().Name("ira");

            Assert.False(result.Applied);
            Assert.Null(_state.NamedHeirId);
            Assert.Empty(_notes);
        }

        [Fact]
        public void AnIneligibleHeroCannotBeNamed()
        {
            _heirs.Add("child", HeirRelation.Child, age: 9, grown: false);
            _heirs.Add("wife", HeirRelation.Spouse);

            Assert.False(Service().Name("child").Applied);
            Assert.False(Service().Name("stranger").Applied);
            Assert.False(Service(enabled: false).Name("wife").Applied);
            Assert.Null(_state.NamedHeirId);
        }

        [Fact]
        public void ThePickerOffersTheCandidatesAndNamesTheChoice()
        {
            _heirs.Add("wife", HeirRelation.Spouse);
            _heirs.Add("ira", HeirRelation.Companion);
            _state.NamedHeirId = "wife";
            _heirs.Pick = "ira";

            var result = Service().AskToName();

            Assert.True(result.Applied, result.Message);
            Assert.Equal(1, _heirs.Asked);
            Assert.Equal(new[] { "wife", "ira" }, _heirs.LastChoices!.Select(c => c.Id).ToArray());
            Assert.Equal("wife", _heirs.LastNamed);
            Assert.Equal("ira", _state.NamedHeirId);
        }

        [Fact]
        public void CancellingThePickerChangesNothing()
        {
            _heirs.Add("wife", HeirRelation.Spouse);
            _state.NamedHeirId = "wife";

            Service().AskToName();

            Assert.Equal("wife", _state.NamedHeirId);
            Assert.Empty(_notes);
        }

        [Fact]
        public void ThePickerDoesNotOpenWhenBlocked()
        {
            Assert.False(Service().AskToName().Applied);
            Assert.Equal(0, _heirs.Asked);
        }

        [Fact]
        public void ClearForgetsTheHeir()
        {
            _state.NamedHeirId = "wife";
            var service = Service();

            Assert.True(service.Clear());
            Assert.Null(_state.NamedHeirId);
            Assert.False(service.Clear());
        }

        [Fact]
        public void TheHeirOrderingIgnoresTheNamedHeirWhenOff()
        {
            _state.NamedHeirId = "wife";

            Assert.True(Service().IsNamedHeir("wife"));
            Assert.False(Service(enabled: false).IsNamedHeir("wife"));
            Assert.False(Service().IsNamedHeir(null));
        }

        // --- Death ---------------------------------------------------------------------------------------------

        [Fact]
        public void AtDeathTheNamedHeirJoinsTheParty()
        {
            _heirs.Add("wife", HeirRelation.Spouse);
            _state.NamedHeirId = "wife";

            Assert.Equal(HeirJoin.Joined, Service().OnPlayerDying(out var message));
            Assert.Equal(new[] { "wife" }, _heirs.Joined);
            Assert.Contains("wife", message);
        }

        [Fact]
        public void AtDeathEachOtherCaseLeavesTheHeirWhereTheyAre()
        {
            Assert.Equal(HeirJoin.Off, Service(enabled: false).OnPlayerDying(out _));
            Assert.Equal(HeirJoin.NoHeir, Service().OnPlayerDying(out _));

            _state.NamedHeirId = "gone";
            Assert.Equal(HeirJoin.NoHeir, Service().OnPlayerDying(out var goneMessage));
            Assert.Contains("gone", goneMessage);

            var wife = _heirs.Add("wife", HeirRelation.Spouse);
            _state.NamedHeirId = "wife";

            wife.InMainParty = true;
            Assert.Equal(HeirJoin.AlreadyInParty, Service().OnPlayerDying(out _));

            wife.InMainParty = false;
            wife.IsPrisoner = true;
            Assert.Equal(HeirJoin.Captive, Service().OnPlayerDying(out _));

            wife.IsPrisoner = false;
            wife.LeadsParty = true;
            Assert.Equal(HeirJoin.LeadsParty, Service().OnPlayerDying(out _));

            wife.LeadsParty = false;
            _heirs.FailJoin = true;
            Assert.Equal(HeirJoin.Failed, Service().OnPlayerDying(out var failMessage));
            Assert.Contains("no room", failMessage);

            Assert.Empty(_heirs.Joined);
        }

        [Fact]
        public void PlayingAsTheHeirClearsTheNamedHeir()
        {
            _state.NamedHeirId = "wife";
            var service = Service();

            Assert.False(service.OnPlayerChanged("someone_else"));
            Assert.Equal("wife", _state.NamedHeirId);
            Assert.False(service.OnPlayerChanged(null));

            Assert.True(service.OnPlayerChanged("wife"));
            Assert.Null(_state.NamedHeirId);
        }

        // --- State ---------------------------------------------------------------------------------------------

        [Fact]
        public void TheStateSavesAndLoads()
        {
            var state = new SuccessionState { NamedHeirId = "lord_1_1" };
            var loaded = new SuccessionState();

            loaded.Load(state.Save());
            Assert.Equal("lord_1_1", loaded.NamedHeirId);

            loaded.Load(new SuccessionState().Save());
            Assert.Null(loaded.NamedHeirId);

            loaded.Load(null);
            Assert.Null(loaded.NamedHeirId);

            loaded.Load("  lord_2  ");
            Assert.Equal("lord_2", loaded.NamedHeirId);
        }

        // --- Scripts -------------------------------------------------------------------------------------------

        private ScriptContext Context(SuccessionService? succession)
        {
            var context = _kit.Context();
            context.Succession = succession;
            return context;
        }

        [Fact]
        public void TheConditionsReadTheHeirRules()
        {
            Assert.True(_kit.Check("<Condition type=\"heirs_enabled\"/>", Context(Service())).Passed);
            Assert.False(_kit.Check("<Condition type=\"heirs_enabled\"/>", Context(Service(enabled: false))).Passed);
            Assert.False(_kit.Check("<Condition type=\"heirs_enabled\"/>", Context(null)).Passed);

            Assert.False(_kit.Check("<Condition type=\"has_heir_candidates\"/>", Context(Service())).Passed);
            _heirs.Add("wife", HeirRelation.Spouse);
            Assert.True(_kit.Check("<Condition type=\"has_heir_candidates\"/>", Context(Service())).Passed);
            Assert.False(_kit.Check("<Condition type=\"has_heir_candidates\"/>", Context(null)).Passed);
            Assert.Empty(_kit.Issues);
        }

        [Fact]
        public void TheEffectOpensThePicker()
        {
            _heirs.Add("wife", HeirRelation.Spouse);
            _heirs.Pick = "wife";

            var result = _kit.Effect("<Effect type=\"name_heir\"/>")!.Apply(Context(Service()));

            Assert.True(result.Applied, result.Message);
            Assert.Equal("wife", _state.NamedHeirId);
            Assert.False(_kit.Effect("<Effect type=\"name_heir\"/>")!.Apply(Context(null)).Applied);
        }

        [Fact]
        public void EveryBlockHasALocalizedLine()
        {
            foreach (var block in new[] { HeirBlock.None, HeirBlock.Off, HeirBlock.NoGame, HeirBlock.NoCandidates })
            {
                Assert.StartsWith("{=loa_", SuccessionService.Line(block).Template);
                Assert.False(string.IsNullOrEmpty(SuccessionService.Explain(block)));
            }
        }

        // --- Shipped content -----------------------------------------------------------------------------------

        [Fact]
        public void TheShippedHeirDecisionIsThere()
        {
            var dir = Directory.GetCurrentDirectory();
            while (dir != null && !File.Exists(Path.Combine(dir, "LOA.sln")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault())
                .Load(new[] { new PackSource("LOA", Path.Combine(dir!, "src", "LOA.Content", "ModuleData", "LOA")) });
            var decision = set.Decisions.Find("loa:name_heir")!;
            Assert.NotNull(decision);

            Assert.True(decision.ShowIf!.Evaluate(Context(Service())).Passed);
            Assert.False(decision.ShowIf!.Evaluate(Context(Service(enabled: false))).Passed);
            Assert.False(decision.ValidIf!.Evaluate(Context(Service())).Passed);

            _heirs.Add("wife", HeirRelation.Spouse);
            Assert.True(decision.ValidIf!.Evaluate(Context(Service())).Passed);
        }
    }
}
