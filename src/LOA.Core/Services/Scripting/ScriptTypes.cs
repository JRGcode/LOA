using System;

namespace LOA.Services.Scripting
{
    /// <summary>A named check used from XML, e.g. &lt;Condition type="gold_at_least" value="500"/&gt;.</summary>
    public interface ICondition
    {
        ConditionResult Evaluate(ScriptContext context);
    }

    /// <summary>A named action used from XML, e.g. &lt;Effect type="add_gold" value="-500"/&gt;.</summary>
    public interface IEffect
    {
        EffectResult Apply(ScriptContext context);
    }

    /// <summary>Whether a condition passed and, if not, why. The reason is debug text, not player-facing.</summary>
    public sealed class ConditionResult
    {
        public static readonly ConditionResult Pass = new ConditionResult(true, string.Empty);

        private ConditionResult(bool passed, string reason)
        {
            Passed = passed;
            Reason = reason;
        }

        public bool Passed { get; }

        public string Reason { get; }

        public static ConditionResult Fail(string reason) => new ConditionResult(false, reason);

        public static ConditionResult Of(bool passed, string reasonIfFailed) => passed ? Pass : Fail(reasonIfFailed);

        public override string ToString() => Passed ? "passed" : "failed: " + Reason;
    }

    /// <summary>What an effect did. The message is debug text, not player-facing.</summary>
    public sealed class EffectResult
    {
        private EffectResult(bool applied, string message)
        {
            Applied = applied;
            Message = message;
        }

        public bool Applied { get; }

        public string Message { get; }

        public static EffectResult Done(string message) => new EffectResult(true, message);

        public static EffectResult Skipped(string reason) => new EffectResult(false, reason);

        public override string ToString() => Applied ? Message : "skipped: " + Message;
    }

    /// <summary>
    /// Registers a condition type under its XML name. The class implements <see cref="ICondition"/> and has a
    /// public constructor taking <see cref="ScriptArgs"/>, which reads its XML attributes.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class LoaConditionAttribute : Attribute
    {
        public LoaConditionAttribute(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    /// <summary>
    /// Registers an effect type under its XML name. The class implements <see cref="IEffect"/> and has a
    /// public constructor taking <see cref="ScriptArgs"/>, which reads its XML attributes.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class LoaEffectAttribute : Attribute
    {
        public LoaEffectAttribute(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }
}
