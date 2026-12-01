using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.State;
using LOA.Systems.Events;
using LOA.Systems.Traits;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Trait bonuses, trait-gated options and trait lines in the event window (C23).</summary>
    public sealed class TraitTests : IDisposable
    {
        private const string Player = "main_hero";
        private readonly XmlPack _pack = new XmlPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeHeroWorld _heroes = new FakeHeroWorld();
        private readonly Dictionary<string, int> _levels = new Dictionary<string, int>(StringComparer.Ordinal);

        public void Dispose() => _pack.Dispose();

        private const string Valor =
            "<Trait id=\"a:valor\" trait=\"valor\">"
            + "<Level value=\"1\"><Modifier stat=\"party_morale\" value=\"3\" kind=\"flat\"/></Level>"
            + "<Level value=\"2\"><Modifier stat=\"party_morale\" value=\"6\" kind=\"flat\"/><Modifier stat=\"troop_battle_xp\" value=\"0.1\"/></Level>"
            + "<Level value=\"-1\"><Modifier stat=\"battle_deaths\" value=\"-0.05\"/></Level>"
            + "</Trait>";

        private ContentSet LoadTraits(string body, bool clean = true)
        {
            var set = _pack.Load(("Traits", body));
            if (clean)
            {
                Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            }

            return set;
        }

        private TraitBonusService Service(ContentSet set, Func<string, int, string>? names = null) =>
            new TraitBonusService(set, _kit.Modifiers, t => _levels.TryGetValue(t, out var l) ? l : 0, names ?? ((t, l) => $"{t}#{l}"));

        // ----- Loading -----

        [Fact]
        public void ATraitLoadsWithItsLevels()
        {
            var template = LoadTraits(Valor).TraitBonuses.Find("a:valor")!;
            Assert.Equal("valor", template.Trait);
            Assert.Equal(new[] { -1, 1, 2 }, template.Levels.Keys.OrderBy(k => k));
            Assert.Equal(2, template.At(2).Count);
            Assert.Equal(ModifierKind.Flat, template.At(1).Single().Kind);
            Assert.Empty(template.At(-2));
        }

        [Fact]
        public void AnUnknownTraitIsAnError()
        {
            var set = LoadTraits("<Trait id=\"a:luck\" trait=\"luck\"/>", clean: false);
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("needs trait="));
            Assert.Null(set.TraitBonuses.Find("a:luck"));
        }

        [Fact]
        public void LevelZeroAndADuplicateLevelAreErrors()
        {
            var set = LoadTraits("<Trait id=\"a:v\" trait=\"valor\"><Level value=\"0\"/><Level value=\"1\"/><Level value=\"1\"/></Trait>", clean: false);
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("Level 0 has no bonuses"));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("named twice"));
        }

        [Fact]
        public void AnUnknownAttributeIsReported()
        {
            var set = LoadTraits("<Trait id=\"a:v\" trait=\"valor\" colour=\"red\"/>", clean: false);
            Assert.Contains(set.Issues, i => i.Message.Contains("unknown attribute colour"));
        }

        [Fact]
        public void ALaterPackCanRemoveATrait()
        {
            var set = _pack.Load(("Traits", Valor), ("Traits", "<Trait id=\"a:valor\" mode=\"remove\"/>"));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            Assert.Null(set.TraitBonuses.Find("a:valor"));
        }

        // ----- Bonuses -----

        [Fact]
        public void TheBonusesMatchThePlayersLevel()
        {
            var service = Service(LoadTraits(Valor));
            _levels["valor"] = 2;
            var active = Assert.Single(service.Active());
            Assert.Equal(2, active.Level);
            Assert.Equal("valor#2", active.SourceName);
            Assert.Equal(2, active.Modifiers.Count);
        }

        [Fact]
        public void LevelZeroAndAnUnlistedLevelGiveNothing()
        {
            var service = Service(LoadTraits(Valor));
            Assert.Empty(service.Active());
            _levels["valor"] = -2;
            Assert.Empty(service.Active());
        }

        [Fact]
        public void ALevelPastTwoCountsAsTwo()
        {
            var service = Service(LoadTraits(Valor));
            _levels["valor"] = 5;
            Assert.Equal(2, Assert.Single(service.Active()).Level);
        }

        [Fact]
        public void ApplyPutsTheBonusesInUnderTheLevelName()
        {
            var service = Service(LoadTraits(Valor));
            _levels["valor"] = 1;
            Assert.Equal(1, service.Apply());

            var breakdown = _kit.Modifiers.Calculate(StatKeys.PartyMorale);
            var modifier = Assert.Single(breakdown.Modifiers);
            Assert.Equal(3f, modifier.Value);
            Assert.Equal("valor#1", modifier.SourceName);
            Assert.Equal(TraitBonusService.Source("a:valor"), modifier.SourceId);
        }

        [Fact]
        public void ApplyingAgainReplacesTheOldLevel()
        {
            var service = Service(LoadTraits(Valor));
            _levels["valor"] = 1;
            service.Apply();
            _levels["valor"] = 2;
            Assert.Equal(2, service.Apply());

            Assert.Equal(6f, Assert.Single(_kit.Modifiers.Calculate(StatKeys.PartyMorale).Modifiers).Value);
            Assert.Single(_kit.Modifiers.Calculate(StatKeys.TroopBattleXp).Modifiers);
        }

        [Fact]
        public void ClearTakesOnlyTraitBonusesOut()
        {
            var service = Service(LoadTraits(Valor));
            _kit.Modifiers.Add(new Modifier(StatKeys.PartyMorale, 1f, ModifierKind.Flat, "loa_camp:x", "Camp"));
            _levels["valor"] = 2;
            service.Apply();

            Assert.Equal(2, service.Clear());
            Assert.Equal("loa_camp:x", Assert.Single(_kit.Modifiers.GetActive()).SourceId);
        }

        [Fact]
        public void AMissingOrFailingLevelNameFallsBackToTheTraitAndLevel()
        {
            var set = LoadTraits(Valor);
            _levels["valor"] = -1;
            Assert.Equal("valor -1", Assert.Single(Service(set, (t, l) => string.Empty).Active()).SourceName);
            Assert.Equal("valor -1", Assert.Single(Service(set, (t, l) => throw new InvalidOperationException()).Active()).SourceName);
        }

        // ----- Trait-gated options -----

        private static string Event(string id, string inner) =>
            $"<Event id=\"{id}\" title=\"{{=a_t}}Title\" text=\"{{=a_x}}Text\" trigger=\"followup\">{inner}</Event>";

        private const string PlainOption = "<Option id=\"go\" text=\"{=a_go}Go\"/>";

        private static string Gated(string id, string condition, string attributes = "") =>
            $"<Option id=\"{id}\" text=\"{{=a_{id}}}{id}\" {attributes}><ShowIf>{condition}</ShowIf></Option>";

        private EventService Events(ContentSet set) =>
            new EventService(set.Events, set.EventCategories, new EventState(), new ScriptedRandom(), _kit.Clock, NewContext, 1f);

        private ScriptContext NewContext(string sourceId)
        {
            var context = _kit.Context(sourceId);
            context.Heroes = _heroes;
            context.Flags = new FlagStore();
            return context;
        }

        private List<EventOptionView> Options(string inner)
        {
            var set = _pack.Load(("Events", Event("a:e", inner)));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            var service = Events(set);
            var pending = service.PrepareById("a:e", null, null, null, null, false, out _)!;
            return service.Options(pending);
        }

        [Fact]
        public void ATraitOptionShowsOnlyToAPlayerWithTheTrait()
        {
            var inner = PlainOption + Gated("brave", "<Condition type=\"trait_at_least\" trait=\"valor\" value=\"1\"/>");
            Assert.Equal(new[] { "go" }, Options(inner).Select(o => o.Option.Id));

            _heroes.SetTrait(Player, "valor", 1);
            Assert.Equal(new[] { "go", "brave" }, Options(inner).Select(o => o.Option.Id));
        }

        [Fact]
        public void TheGateIsFoundAtTheTopOrInsideAll()
        {
            _heroes.SetTrait(Player, "honor", -2);
            var options = Options(PlainOption
                + Gated("top", "<Condition type=\"trait_at_most\" trait=\"honor\" value=\"-1\"/>")
                + Gated("all", "<All><Not><Condition type=\"has_flag\" flag=\"a:none\"/></Not><Condition type=\"trait_at_least\" trait=\"honor\" value=\"-2\"/></All>"));

            var top = options.Single(o => o.Option.Id == "top").TraitGate!;
            Assert.Equal("honor", top.Trait);
            Assert.True(top.AtMost);
            Assert.Equal(-1, top.Level);

            var all = options.Single(o => o.Option.Id == "all").TraitGate!;
            Assert.False(all.AtMost);
            Assert.Null(options.Single(o => o.Option.Id == "go").TraitGate);
        }

        [Fact]
        public void ATraitTestUnderAnyOrNotOrOnAnotherHeroIsNotAGate()
        {
            Assert.Null(TraitGate.Find(null));
            var options = Options(PlainOption
                + Gated("any", "<Any><Condition type=\"trait_at_least\" trait=\"valor\" value=\"1\"/><Not><Condition type=\"has_flag\" flag=\"a:none\"/></Not></Any>")
                + Gated("not", "<Not><Condition type=\"trait_at_least\" trait=\"valor\" value=\"1\"/></Not>"));
            Assert.All(options, o => Assert.Null(o.TraitGate));

            var scoped = _kit.Condition("<Condition type=\"trait_at_least\" trait=\"valor\" value=\"1\" scope=\"rival\"/>");
            Assert.IsType<TraitAtLeastCondition>(scoped);
            Assert.Null(TraitGate.Find(scoped));
        }

        [Fact]
        public void TheMarkerNamesThePlayersOwnLevelWhenItIsPastTheGate()
        {
            var gate = new TraitGate("valor", 1, atMost: false);
            var context = NewContext("t");
            Assert.Equal(1, gate.LevelFor(context));

            _heroes.SetTrait(Player, "valor", 2);
            Assert.Equal(2, gate.LevelFor(context));

            Assert.Equal(-1, new TraitGate("mercy", 0, atMost: true).LevelFor(context));
            Assert.Equal(1, new TraitGate("mercy", 0, atMost: false).MarkerLevel);
            Assert.Equal("@traitlevel:valor/2", TraitGate.LevelValue("valor", 2));
        }

        [Fact]
        public void TraitLinesShowEachTagAndItsXp()
        {
            var options = Options("<Option id=\"go\" text=\"{=a_go}Go\" trait=\"valor -mercy\" traitXp=\"20\"/>"
                + "<Option id=\"bare\" text=\"{=a_b}Bare\" trait=\"honor\"/>");

            var go = options.Single(o => o.Option.Id == "go").TraitLines;
            Assert.Equal(2, go.Count);
            Assert.Equal("Shows valor (+20 trait XP)", go[0].Plain());
            Assert.True(go[0].IsGood);
            Assert.Equal("Goes against mercy (-20 trait XP)", go[1].Plain());
            Assert.False(go[1].IsGood);

            Assert.Equal("Shows honor", Assert.Single(options.Single(o => o.Option.Id == "bare").TraitLines).Plain());
        }

        [Fact]
        public void AnEventWhoseEveryOptionNeedsATraitIsWarned()
        {
            var set = _pack.Load(("Events", Event("a:e",
                Gated("a", "<Condition type=\"trait_at_least\" trait=\"valor\" value=\"1\"/>")
                + Gated("b", "<Condition type=\"trait_at_most\" trait=\"valor\" value=\"-1\"/>"))));
            Assert.Equal(0, set.ErrorCount);
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("every option needs a trait level"));
        }

        [Fact]
        public void AnEventWithAnOpenOptionBesideTraitOptionsIsNotWarned()
        {
            var set = _pack.Load(("Events", Event("a:e", PlainOption + Gated("a", "<Condition type=\"trait_at_least\" trait=\"valor\" value=\"1\"/>"))));
            Assert.Empty(set.Issues);
        }
    }
}
