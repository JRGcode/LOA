using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for conditions and effects. The arguments become the same XML a content file holds,
    /// so these test the real parser. Output is developer tooling, so plain English rather than localized.
    /// </summary>
    internal static class LoaScriptCommands
    {
        private const string SystemName = "Scripting";

        /// <summary>loa.condition &lt;type&gt; [name=value ...], e.g. "loa.condition gold_at_least value=500".</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("condition", "loa")]
        public static string Condition(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!ScriptCommand.TryBuildElement("Condition", args ?? new List<string>(), out var element, out var error))
            {
                return error;
            }

            var issues = new List<ContentIssue>();
            var condition = NewParser().ParseCondition(element!, "console", issues);
            if (condition == null)
            {
                return Describe(issues);
            }

            var result = EffectRunner.Check(condition, NewContext(), SystemName);
            return result.Passed ? "PASS" : "FAIL: " + result.Reason;
        });

        /// <summary>loa.effect &lt;type&gt; [name=value ...], e.g. "loa.effect add_gold value=100".</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("effect", "loa")]
        public static string Effect(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!ScriptCommand.TryBuildElement("Effect", args ?? new List<string>(), out var element, out var error))
            {
                return error;
            }

            var issues = new List<ContentIssue>();
            var effect = NewParser().ParseEffect(element!, "console", issues);
            if (effect == null)
            {
                return Describe(issues);
            }

            var results = EffectRunner.Run(new[] { effect }, NewContext(), SystemName);
            return string.Join("\n", results.Select(r => r.Applied ? "DONE: " + r.Message : "SKIPPED: " + r.Message));
        });

        /// <summary>loa.script_types lists every registered condition and effect type.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("script_types", "loa")]
        public static string ScriptTypes(List<string> args)
        {
            var types = LoaServices.ScriptTypes;
            return "Conditions: " + string.Join(", ", types.ConditionNames) + " (plus All, Any, Not)\n"
                + "Effects: " + string.Join(", ", types.EffectNames);
        }

        private static ScriptParser NewParser() => new ScriptParser(LoaServices.ScriptTypes) { AllowPlainText = true };

        /// <summary>A console context. In a settlement, the "town" scope is that settlement, as for an event fired there.</summary>
        private static ScriptContext NewContext()
        {
            var context = LoaServices.NewScriptContext(ScriptCommand.ConsoleSourceId);
            if (context.PlayerParty?.SettlementId is string settlementId)
            {
                context.SetSettlementScope(ScriptContext.DefaultSettlementScope, settlementId);
            }

            return context;
        }

        private static string Describe(List<ContentIssue> issues) =>
            "Could not read it:\n" + string.Join("\n", issues.Select(i => "  " + i.Message));
    }
}
