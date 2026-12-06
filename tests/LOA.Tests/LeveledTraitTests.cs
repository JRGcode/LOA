using System;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Traits;
using Xunit;

namespace LOA.Tests
{
    public sealed class LeveledTraitTests : IDisposable
    {
        private const string Trait = "a:roadwise";
        private const string Definition =
            "<LeveledTrait id=\"a:roadwise\" name=\"{=loa_test_roadwise}Roadwise\" text=\"{=loa_test_roadwise_text}Knows the roads.\" contractTypes=\"Escort Transport\">"
            + "<Level xp=\"30\"><Modifier stat=\"party_speed\" value=\"0.01\" /></Level>"
            + "<Level xp=\"90\"><Modifier stat=\"party_speed\" value=\"0.02\" /></Level>"
            + "<Level xp=\"180\"><Modifier stat=\"party_speed\" value=\"0.03\" /></Level>"
            + "</LeveledTrait>";

        private readonly XmlPack _pack = new XmlPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly LeveledTraitState _state = new LeveledTraitState();

        public void Dispose() => _pack.Dispose();

        [Fact]
        public void MatchingContractsAwardXpOnEveryFourthSuccessAcrossSaves()
        {
            var service = Service(_state);
            Assert.True(service.Grant(Trait));
            service.RecordContract(ContractType.Deliver);
            service.RecordContract(ContractType.Escort);
            service.RecordContract(ContractType.Transport);
            service.RecordContract(ContractType.Escort);
            Assert.Equal(0, service.LevelOf(Trait));
            Assert.Equal(3, Assert.Single(service.Progress).Contracts);

            var loaded = new LeveledTraitState();
            Assert.Equal(0, loaded.Load(_state.Save()));
            service = Service(loaded);
            service.RecordContract(ContractType.Transport);
            var progress = Assert.Single(service.Progress);
            Assert.Equal(0, progress.Contracts);
            Assert.Equal(30, progress.Xp);
            Assert.Equal(1, progress.Level);
            Assert.Equal(90, progress.Next!.Xp);
        }

        [Fact]
        public void OnlyOwnedTraitsCountContractsAndAGrantStartsAtZeroXpAcrossSaves()
        {
            var service = Service(_state);
            Assert.False(service.Owns(Trait));
            Assert.Empty(service.Owned);
            for (var i = 0; i < 4; i++)
            {
                service.RecordContract(ContractType.Escort);
            }

            Assert.Equal(0, Assert.Single(service.Progress).Contracts);
            Assert.Equal(0, Assert.Single(service.Progress).Xp);

            Assert.True(service.Grant(Trait));
            Assert.False(service.Grant(Trait));
            Assert.False(service.Grant("a:missing"));
            var owned = Assert.Single(service.Owned);
            Assert.Equal(0, owned.Xp);
            Assert.Equal(0, owned.Level);

            // A trait owned at 0 XP stays owned through a save, and only for its hero.
            var loaded = new LeveledTraitState();
            loaded.Load(_state.Save());
            Assert.True(Service(loaded).Owns(Trait));
            Assert.False(Service(loaded, hero: "successor").Owns(Trait));
            Service(loaded).RecordContract(ContractType.Escort);
            Assert.Equal(1, Assert.Single(Service(loaded).Progress).Contracts);
        }

        [Fact]
        public void AnXpRewardGivesATraitTheHeroLacked()
        {
            var service = Service(_state);
            Assert.Equal(10, service.AwardXp(Trait, 10));
            Assert.True(service.Owns(Trait));
        }

        [Fact]
        public void GrantAllGivesAnOldSaveEveryTrackButTheMysteries()
        {
            var set = _pack.Load(("Traits", Definition + Definition
                .Replace("a:roadwise", "a:hidden").Replace("loa_test_roadwise", "loa_test_hidden")
                .Replace("contractTypes=\"Escort Transport\"", "mystery=\"true\" criminalContracts=\"true\"")));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            var service = new LeveledTraitService(set.LeveledTraits, _state, _kit.Modifiers, "main_hero", true);

            Assert.Equal(1, service.GrantAll());
            Assert.True(service.Owns(Trait));
            Assert.False(service.Owns("a:hidden"));
            Assert.Equal(0, service.GrantAll());
        }

        [Fact]
        public void OnlyTheCurrentHeroAndRankContributeModifiers()
        {
            var service = Service(_state);
            Assert.Equal(30, service.AwardXp(Trait, 30));
            Assert.Equal(60, service.AwardXp(Trait, 60));
            var active = Assert.Single(_kit.Modifiers.Calculate(StatKeys.PartySpeed).Modifiers);
            Assert.Equal(0.02f, active.Value);
            Assert.Equal("{=loa_test_roadwise}Roadwise", active.SourceName);

            var successor = Service(_state, hero: "successor");
            Assert.Equal(0, successor.Apply());
            Assert.Empty(_kit.Modifiers.Calculate(StatKeys.PartySpeed).Modifiers);
            Assert.Equal(1, service.Apply());
            Assert.Equal(90, Assert.Single(service.Progress).Xp);
        }

        [Fact]
        public void DisablingProgressionPausesAwardsAndRemovesTheBonus()
        {
            Service(_state).AwardXp(Trait, 30);
            var disabled = Service(_state, enabled: false);
            Assert.Equal(0, disabled.Apply());
            Assert.Empty(_kit.Modifiers.Calculate(StatKeys.PartySpeed).Modifiers);
            Assert.Equal(0, disabled.AwardXp(Trait, 90));
            disabled.RecordContract(ContractType.Escort);
            Assert.Equal(30, Assert.Single(disabled.Progress).Xp);
            Assert.Equal(0, Assert.Single(disabled.Progress).Contracts);
            Assert.Equal(0, disabled.LevelOf(Trait));
        }

        [Fact]
        public void ScriptsAwardXpAndRecognizeMandatoryRankGates()
        {
            var context = _kit.Context();
            context.LeveledTraits = Service(_state);
            var effect = _kit.Effect("<Effect type=\"add_leveled_trait_xp\" trait=\"a:roadwise\" value=\"30\" />")!;
            var gate = _kit.Condition("<Condition type=\"leveled_trait_at_least\" trait=\"a:roadwise\" value=\"1\" />")!;
            Assert.Empty(_kit.Issues);
            Assert.False(gate.Evaluate(context).Passed);
            Assert.Same(gate, LeveledTraitAtLeastCondition.FindGate(new AllCondition(new[] { gate })));
            Assert.Null(LeveledTraitAtLeastCondition.FindGate(new AnyCondition(new[] { gate })));
            Assert.False(gate.Evaluate(context).Passed);
            effect.Apply(context);
            Assert.True(gate.Evaluate(context).Passed);
        }

        [Fact]
        public void RejectsDecreasingThresholdsAndMissingScriptReferences()
        {
            var set = _pack.Load(("Traits", Definition.Replace("xp=\"90\"", "xp=\"20\"")),
                ("Decisions", "<Decision id=\"a:decision\" title=\"{=loa_test_decision}Test\" text=\"{=loa_test_text}Test\">"
                    + "<Effects><Effect type=\"add_leveled_trait_xp\" trait=\"a:missing\" value=\"10\" /></Effects></Decision>"));
            Assert.Contains(set.Issues, issue => issue.Message.Contains("increasing positive XP"));
            Assert.Contains(set.Issues, issue => issue.Message.Contains("no leveled trait"));
        }

        private LeveledTraitService Service(LeveledTraitState state, string hero = "main_hero", bool enabled = true)
        {
            var set = _pack.Load(("Traits", Definition));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            return new LeveledTraitService(set.LeveledTraits, state, _kit.Modifiers, hero, enabled);
        }
    }
}
