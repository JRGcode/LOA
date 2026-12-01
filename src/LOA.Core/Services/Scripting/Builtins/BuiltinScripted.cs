using System.Linq;

namespace LOA.Services.Scripting.Builtins
{
    /// <summary>
    /// Runs a &lt;ScriptedCondition&gt; from a content pack by id. Whether the id exists is checked once all packs
    /// have loaded. &lt;Condition type="scripted" id="mypack:can_hire"/&gt;
    /// </summary>
    [LoaCondition("scripted")]
    public sealed class ScriptedConditionReference : ICondition
    {
        private readonly string _id;

        public ScriptedConditionReference(ScriptArgs args)
        {
            _id = args.Require("id");
            if (_id.Length > 0)
            {
                args.Reference(ScriptReferenceKind.Condition, _id);
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var condition = context.Library?.FindCondition(_id);
            if (condition == null)
            {
                return ConditionResult.Fail($"there is no scripted condition \"{_id}\"");
            }

            if (context.Depth >= ScriptContext.MaxDepth)
            {
                return ConditionResult.Fail($"scripted blocks nest more than {ScriptContext.MaxDepth} deep at \"{_id}\"; is there a loop?");
            }

            context.Depth++;
            try
            {
                var result = condition.Evaluate(context);
                return result.Passed ? result : ConditionResult.Fail($"{_id}: {result.Reason}");
            }
            finally
            {
                context.Depth--;
            }
        }
    }

    /// <summary>
    /// Runs a &lt;ScriptedEffect&gt; from a content pack by id: its effects in order, each one on its own, so one
    /// that is skipped or fails does not stop the rest. &lt;Effect type="scripted" id="mypack:pay_off"/&gt;
    /// </summary>
    [LoaEffect("scripted")]
    public sealed class ScriptedEffectReference : IEffect
    {
        private readonly string _id;

        /// <summary>The scripted effect it runs, so tooltips can describe what's inside (C15).</summary>
        public string Id => _id;

        public ScriptedEffectReference(ScriptArgs args)
        {
            _id = args.Require("id");
            if (_id.Length > 0)
            {
                args.Reference(ScriptReferenceKind.Effect, _id);
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var effects = context.Library?.FindEffect(_id);
            if (effects == null)
            {
                return EffectResult.Skipped($"there is no scripted effect \"{_id}\"");
            }

            if (context.Depth >= ScriptContext.MaxDepth)
            {
                return EffectResult.Skipped($"scripted blocks nest more than {ScriptContext.MaxDepth} deep at \"{_id}\"; is there a loop?");
            }

            context.Depth++;
            try
            {
                var results = EffectRunner.Run(effects, context, "Scripting");
                var lines = results.Select(r => (r.Applied ? "done: " : "skipped: ") + r.Message);
                return EffectResult.Done($"{_id} [{string.Join("; ", lines)}]");
            }
            finally
            {
                context.Depth--;
            }
        }
    }
}
