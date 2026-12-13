using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    /// <summary>Holds in a town where the player can be set upon. &lt;Condition type="ambush_available"/&gt;</summary>
    [LoaCondition("ambush_available")]
    public sealed class AmbushAvailableCondition : ICondition
    {
        public AmbushAvailableCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.AmbushAvailable?.Invoke() == true, "no ambush can happen here");
    }

    /// <summary>
    /// A street fight against bandits once the event window closes. Losing costs gold and leaves the player wounded,
    /// winning pays; then the follow-up for how it went. &lt;Effect type="start_ambush" success="..." failure="..."/&gt;
    /// </summary>
    [LoaEffect("start_ambush")]
    public sealed class StartAmbushEffect : IEffect, IDescribedScript
    {
        private readonly string _success;
        private readonly string _failure;

        public StartAmbushEffect(ScriptArgs args)
        {
            _success = Event(args, "success");
            _failure = Event(args, "failure");
        }

        public EffectResult Apply(ScriptContext context) =>
            context.StartAmbush?.Invoke(_success, _failure) == true
                ? EffectResult.Done("ambush requested")
                : EffectResult.Skipped("the ambush can't happen");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_start_ambush}Fight off the bandits", false);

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
