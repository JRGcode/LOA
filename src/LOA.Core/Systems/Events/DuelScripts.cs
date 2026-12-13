using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    /// <summary>Holds in a town with an arena when the player is fit to fight. &lt;Condition type="duel_available"/&gt;</summary>
    [LoaCondition("duel_available")]
    public sealed class DuelAvailableCondition : ICondition
    {
        public DuelAvailableCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.DuelAvailable?.Invoke() == true, "you can't fight a duel here now");
    }

    /// <summary>
    /// A one against one fight in the town's arena once the event window closes, then the follow-up for how it went.
    /// The follow-up keeps this script's owner, so end_contract works in it.
    /// &lt;Effect type="start_duel" success="loa:duel_won" failure="loa:duel_lost"/&gt;
    /// </summary>
    [LoaEffect("start_duel")]
    public sealed class StartDuelEffect : IEffect, IDescribedScript
    {
        private readonly string _success;
        private readonly string _failure;

        public StartDuelEffect(ScriptArgs args)
        {
            _success = Event(args, "success");
            _failure = Event(args, "failure");
        }

        public EffectResult Apply(ScriptContext context) =>
            context.StartDuel?.Invoke(_success, _failure, context.SpawnOwner) == true
                ? EffectResult.Done("duel requested")
                : EffectResult.Skipped("the duel can't be fought");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_start_duel}Fight a duel in the arena", true);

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
