using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    public class ScriptingTests
    {
        private readonly ScriptTestKit _kit = new ScriptTestKit();

        [Fact]
        public void GoldAtLeastPassesAndFailsWithAReason()
        {
            _kit.World.Gold["main_hero"] = 400;

            Assert.True(_kit.Check("<Condition type=\"gold_at_least\" value=\"400\"/>").Passed);
            var result = _kit.Check("<Condition type=\"gold_at_least\" value=\"500\"/>");
            Assert.False(result.Passed);
            Assert.Contains("400", result.Reason);
            Assert.Contains("500", result.Reason);
        }

        [Fact]
        public void SkillAtLeastFailsForAnUnknownSkill()
        {
            _kit.World.Skills["Leadership"] = 60;

            Assert.True(_kit.Check("<Condition type=\"skill_at_least\" skill=\"Leadership\" value=\"50\"/>").Passed);
            Assert.False(_kit.Check("<Condition type=\"skill_at_least\" skill=\"Leadership\" value=\"61\"/>").Passed);
            Assert.Contains("no skill", _kit.Check("<Condition type=\"skill_at_least\" skill=\"Juggling\" value=\"1\"/>").Reason);
        }

        [Fact]
        public void RareWindowOpensForItsDaysInEveryCycle()
        {
            const string xml = "<Condition type=\"rare_window\" every=\"30\" days=\"3\"/>";
            var open = 0;
            for (var day = 0; day < 300; day++)
            {
                _kit.Clock.Now = day + 0.5;
                if (_kit.Check(xml, _kit.Context("loa:some_decision")).Passed)
                {
                    open++;
                }
            }

            Assert.Equal(30, open);

            var openDays = new System.Collections.Generic.List<int>();
            for (var day = 0; day < 30; day++)
            {
                _kit.Clock.Now = day;
                if (_kit.Check(xml, _kit.Context("loa:other_decision")).Passed)
                {
                    openDays.Add(day);
                }
            }

            Assert.Equal(3, openDays.Count);
        }

        [Fact]
        public void CultureIsTakesTheCulturePrefix()
        {
            _kit.World.Cultures["main_hero"] = "vlandia";

            Assert.True(_kit.Check("<Condition type=\"culture_is\" value=\"vlandia\"/>").Passed);
            Assert.True(_kit.Check("<Condition type=\"culture_is\" value=\"culture:vlandia\"/>").Passed);
            Assert.False(_kit.Check("<Condition type=\"culture_is\" value=\"sturgia\"/>").Passed);
        }

        [Fact]
        public void IsAdventurerReadsTheHerosClan()
        {
            _kit.World.Clans["main_hero"] = "clan_player";
            Assert.False(_kit.Check("<Condition type=\"is_adventurer\"/>").Passed);

            _kit.Adventurers.Set("clan_player", true);
            Assert.True(_kit.Check("<Condition type=\"is_adventurer\"/>").Passed);
        }

        [Fact]
        public void ScopesNameOtherHeroes()
        {
            _kit.World.Heroes.Add("lord_1");
            _kit.World.Gold["lord_1"] = 9000;
            var context = _kit.Context();

            var unset = _kit.Check("<Condition type=\"gold_at_least\" value=\"1\" scope=\"giver\"/>", context);
            Assert.False(unset.Passed);
            Assert.Contains("not set", unset.Reason);

            context.SetScope("scope:giver", "lord_1");
            Assert.True(_kit.Check("<Condition type=\"gold_at_least\" value=\"5000\" scope=\"giver\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"gold_at_least\" value=\"5000\" scope=\"scope:giver\"/>", context).Passed);

            _kit.World.Heroes.Remove("lord_1");
            Assert.Contains("no longer exists", _kit.Check("<Condition type=\"gold_at_least\" value=\"1\" scope=\"giver\"/>", context).Reason);
            Assert.Throws<ArgumentException>(() => context.SetScope("root", "lord_1"));
        }

        [Fact]
        public void NoPlayerHeroFailsRatherThanThrows()
        {
            _kit.World.MainHeroId = null;

            Assert.Contains("no player hero", _kit.Check("<Condition type=\"gold_at_least\" value=\"1\"/>").Reason);
        }

        [Fact]
        public void AllAnyAndNotCombine()
        {
            _kit.World.Gold["main_hero"] = 100;
            const string rich = "<Condition type=\"gold_at_least\" value=\"1000\"/>";
            const string poor = "<Condition type=\"gold_at_least\" value=\"10\"/>";

            Assert.False(_kit.Check($"<All>{poor}{rich}</All>").Passed);
            Assert.True(_kit.Check($"<Any>{rich}{poor}</Any>").Passed);
            Assert.True(_kit.Check($"<Not>{rich}</Not>").Passed);
            Assert.False(_kit.Check($"<Not>{poor}</Not>").Passed);
            Assert.True(_kit.Check("<All/>").Passed);

            var none = _kit.Check($"<Any>{rich}{rich.Replace("1000", "2000")}</Any>");
            Assert.False(none.Passed);
            Assert.Contains("1000", none.Reason);
            Assert.Contains("2000", none.Reason);
        }

        [Fact]
        public void EmptyAnyOrNotIsAnError()
        {
            Assert.Null(_kit.Condition("<Any/>"));
            Assert.Null(_kit.Condition("<Not/>"));
            Assert.Equal(2, _kit.Issues.Count);
        }

        [Fact]
        public void AddGoldGivesAndTakesButNeverBelowZero()
        {
            _kit.World.Gold["main_hero"] = 100;

            var give = _kit.Effect("<Effect type=\"add_gold\" value=\"50\"/>")!;
            Assert.True(give.Apply(_kit.Context()).Applied);
            Assert.Equal(150, _kit.World.Gold["main_hero"]);

            _kit.Effect("<Effect type=\"add_gold\" value=\"-500\"/>")!.Apply(_kit.Context());
            Assert.Equal(0, _kit.World.Gold["main_hero"]);
        }

        [Fact]
        public void AddGoldOfZeroIsAnError()
        {
            Assert.Null(_kit.Effect("<Effect type=\"add_gold\" value=\"0\"/>"));
            Assert.Contains("does nothing", Assert.Single(_kit.Issues).Message);
        }

        [Fact]
        public void AddModifierAddsAPercentBonusUnderTheRunnersSource()
        {
            var effect = _kit.Effect("<Effect type=\"add_modifier\" stat=\"party_speed\" value=\"10%\" days=\"30\" source=\"{=loa_test_source}Test\"/>")!;

            Assert.True(effect.Apply(_kit.Context("loa:event_x")).Applied);

            var modifier = Assert.Single(_kit.Modifiers.GetActive());
            Assert.Equal(StatKeys.PartySpeed, modifier.Stat);
            Assert.Equal(ModifierKind.Percent, modifier.Kind);
            Assert.Equal(0.1f, modifier.Value, 3);
            Assert.Equal("loa:event_x", modifier.SourceId);
            Assert.Equal(130.0, modifier.EndDay);
        }

        [Fact]
        public void AddModifierCanNameItsOwnSourceAndIsFlatWithoutPercent()
        {
            var effect = _kit.Effect("<Effect type=\"add_modifier\" stat=\"party_speed\" value=\"2\" source=\"{=loa_test_source}Test\" sourceId=\"mypack:boots\"/>")!;
            effect.Apply(_kit.Context());

            var modifier = Assert.Single(_kit.Modifiers.GetActive());
            Assert.Equal(ModifierKind.Flat, modifier.Kind);
            Assert.Equal("mypack:boots", modifier.SourceId);
            Assert.Null(modifier.EndDay);
        }

        [Fact]
        public void AddModifierSkipsAnUnknownStat()
        {
            var effect = _kit.Effect("<Effect type=\"add_modifier\" stat=\"luck\" value=\"1\" source=\"{=loa_test_source}Test\"/>")!;

            var result = effect.Apply(_kit.Context());

            Assert.False(result.Applied);
            Assert.Contains("luck", result.Message);
            Assert.Empty(_kit.Modifiers.GetActive());
        }

        [Fact]
        public void PlayerTextNeedsATextIdExceptFromTheConsole()
        {
            const string xml = "<Effect type=\"add_modifier\" stat=\"party_speed\" value=\"1\" source=\"Plain words\"/>";

            Assert.Null(_kit.Effect(xml));
            Assert.Contains("text id", Assert.Single(_kit.Issues).Message);
            Assert.NotNull(_kit.Effect(xml, allowPlainText: true));
        }

        [Fact]
        public void ProblemsAreReportedWithTheirLine()
        {
            var parser = _kit.Parser();
            var block = ScriptTestKit.Parse("<ShowIf>\n  <Condition type=\"gold_at_least\" value=\"1\"/>\n  <Condition type=\"no_such_type\"/>\n  <Condition type=\"gold_at_least\"/>\n  <Condition type=\"gold_at_least\" valeu=\"5\" value=\"5\"/>\n  <Condition type=\"gold_at_least\" value=\"lots\"/>\n  <Condition/>\n</ShowIf>");

            Assert.Null(parser.ParseConditionBlock(block, "events.xml", _kit.Issues));

            Assert.Contains(_kit.Issues, i => i.Line == 3 && i.Message.Contains("unknown condition type \"no_such_type\""));
            Assert.Contains(_kit.Issues, i => i.Line == 4 && i.Message.Contains("needs a value attribute"));
            Assert.Contains(_kit.Issues, i => i.Line == 5 && i.Message.Contains("unknown attribute valeu"));
            Assert.Contains(_kit.Issues, i => i.Line == 6 && i.Message.Contains("not a whole number"));
            Assert.Contains(_kit.Issues, i => i.Line == 7 && i.Message.Contains("needs a type attribute"));
            Assert.All(_kit.Issues, i => Assert.Equal("events.xml", i.File));
        }

        [Fact]
        public void WrongElementsAreErrors()
        {
            Assert.Null(_kit.Condition("<Effect type=\"add_gold\" value=\"1\"/>"));
            Assert.Null(_kit.Effect("<Condition type=\"gold_at_least\" value=\"1\"/>"));
            Assert.Null(_kit.Condition("<Condition type=\"gold_at_least\" value=\"1\"><All/></Condition>"));
            Assert.Equal(3, _kit.Issues.Count);
        }

        [Fact]
        public void OtherAssembliesCanAddTypes()
        {
            var problems = _kit.Types.RegisterAssembly(typeof(ScriptingTests).Assembly);

            Assert.True(_kit.Types.HasCondition("test_always"));
            Assert.True(_kit.Check("<Condition type=\"test_always\"/>").Passed);
            Assert.Contains(problems, p => p.Contains(nameof(NoConstructorCondition)));
            Assert.Contains(problems, p => p.Contains("gold_at_least"));
            Assert.Empty(_kit.Types.RegisterAssembly(typeof(ScriptingTests).Assembly));
        }

        [Fact]
        public void TheRunnerCarriesOnAfterAnEffectThrows()
        {
            _kit.World.Gold["main_hero"] = 0;
            var effects = new IEffect[] { new ThrowingEffect(), _kit.Effect("<Effect type=\"add_gold\" value=\"10\"/>")! };

            var results = EffectRunner.Run(effects, _kit.Context(), "Test");

            Assert.False(results[0].Applied);
            Assert.True(results[1].Applied);
            Assert.Equal(10, _kit.World.Gold["main_hero"]);
            Assert.False(EffectRunner.Check(new ThrowingCondition(), _kit.Context(), "Test").Passed);
        }

        [Fact]
        public void ScriptedReferencesNeedALibraryAndStopAtTheDepthLimit()
        {
            var reference = _kit.Condition("<Condition type=\"scripted\" id=\"test:self\"/>")!;
            Assert.Contains("no scripted condition", reference.Evaluate(_kit.Context()).Reason);

            var library = new LoopingLibrary(reference);
            var result = reference.Evaluate(_kit.Context(library: library));

            Assert.False(result.Passed);
            Assert.Contains("loop", result.Reason);
        }

        [Theory]
        [InlineData(new[] { "gold_at_least", "value=500" }, true)]
        [InlineData(new[] { "gold_at_least", "value=a=b" }, true)]
        [InlineData(new[] { "gold_at_least", "value" }, false)]
        [InlineData(new[] { "gold_at_least", "value=1", "value=2" }, false)]
        [InlineData(new[] { "gold_at_least", "=1" }, false)]
        [InlineData(new string[0], false)]
        public void ConsoleArgumentsBecomeXml(string[] args, bool ok)
        {
            Assert.Equal(ok, ScriptCommand.TryBuildElement("Condition", args.ToList(), out var element, out var error));
            if (ok)
            {
                Assert.Equal("gold_at_least", (string?)element!.Attribute("type"));
            }
            else
            {
                Assert.False(string.IsNullOrEmpty(error));
            }
        }

        private sealed class ThrowingEffect : IEffect
        {
            public EffectResult Apply(ScriptContext context) => throw new InvalidOperationException("boom");
        }

        private sealed class ThrowingCondition : ICondition
        {
            public ConditionResult Evaluate(ScriptContext context) => throw new InvalidOperationException("boom");
        }

        private sealed class LoopingLibrary : IScriptLibrary
        {
            private readonly ICondition _condition;

            public LoopingLibrary(ICondition condition)
            {
                _condition = condition;
            }

            public ICondition? FindCondition(string id) => _condition;

            public IReadOnlyList<IEffect>? FindEffect(string id) => null;
        }
    }

    [LoaCondition("test_always")]
    public sealed class AlwaysCondition : ICondition
    {
        public AlwaysCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Pass;
    }

    [LoaCondition("test_no_constructor")]
    public sealed class NoConstructorCondition : ICondition
    {
        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Pass;
    }

    [LoaCondition("gold_at_least")]
    public sealed class DuplicateNameCondition : ICondition
    {
        public DuplicateNameCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Fail("the built-in should win");
    }
}
