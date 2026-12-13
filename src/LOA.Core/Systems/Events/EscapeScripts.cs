using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    /// <summary>Holds when the stealth escape mission can run. &lt;Condition type="escape_available"/&gt;</summary>
    [LoaCondition("escape_available")]
    public sealed class EscapeAvailableCondition : ICondition
    {
        public EscapeAvailableCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.EscapeAvailable?.Invoke() == true, "you are in no state to sneak out");
    }

    /// <summary>
    /// Starts a stealth escape once the event window closes, then queues the follow-up for how it ended.
    /// &lt;Effect type="start_escape" success="loa:escaped" failure="loa:recaptured"/&gt;
    /// </summary>
    [LoaEffect("start_escape")]
    public sealed class StartEscapeEffect : IEffect, IDescribedScript
    {
        private readonly string _success;
        private readonly string _failure;

        public StartEscapeEffect(ScriptArgs args)
        {
            _success = Event(args, "success");
            _failure = Event(args, "failure");
        }

        public EffectResult Apply(ScriptContext context) =>
            context.StartEscape?.Invoke(_success, _failure) == true
                ? EffectResult.Done("escape mission requested")
                : EffectResult.Skipped("the escape mission can't run");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_start_escape}Sneak out of the camp", true);

        private static string Event(ScriptArgs args, string name)
        {
            var id = args.Require(name);
            if (ContentIds.IsValid(id))
            {
                args.Reference(ScriptReferenceKind.Event, id);
            }
            else if (id.Length > 0)
            {
                args.Error($"{name}=\"{id}\" must be an event id");
            }

            return id;
        }
    }
}
