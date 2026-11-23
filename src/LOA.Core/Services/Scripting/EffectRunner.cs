using System;
using System.Collections.Generic;

namespace LOA.Services.Scripting
{
    /// <summary>
    /// Applies effects in order. An effect that is skipped or throws is logged and the rest still run,
    /// so one bad effect never stops a reward or throws into the game loop.
    /// </summary>
    public static class EffectRunner
    {
        public static List<EffectResult> Run(IEnumerable<IEffect> effects, ScriptContext context, string system)
        {
            var results = new List<EffectResult>();
            foreach (var effect in effects)
            {
                EffectResult result;
                try
                {
                    result = effect.Apply(context);
                }
                catch (Exception ex)
                {
                    LoaLog.Error(system, $"Effect {effect.GetType().Name} from {context.SourceId} failed", ex);
                    result = EffectResult.Skipped($"{effect.GetType().Name} failed: {ex.Message}");
                }

                if (!result.Applied)
                {
                    LoaLog.Warn(system, $"Effect from {context.SourceId} skipped: {result.Message}");
                }

                results.Add(result);
            }

            return results;
        }

        /// <summary>Evaluates a condition without letting an exception escape. A throw counts as a failure.</summary>
        public static ConditionResult Check(ICondition condition, ScriptContext context, string system)
        {
            try
            {
                return condition.Evaluate(context);
            }
            catch (Exception ex)
            {
                LoaLog.Error(system, $"Condition {condition.GetType().Name} from {context.SourceId} failed", ex);
                return ConditionResult.Fail($"{condition.GetType().Name} failed: {ex.Message}");
            }
        }
    }
}
