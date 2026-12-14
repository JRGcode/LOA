using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    /// <summary>A look-alike stranger can turn up here: in a town, with a companion slot free. &lt;Condition type="can_summon_sibling"/&gt;</summary>
    [LoaCondition("can_summon_sibling")]
    public sealed class CanSummonSiblingCondition : ICondition
    {
        public CanSummonSiblingCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.CanSummonSibling?.Invoke() == true, "no stranger can join here");
    }

    /// <summary>
    /// Creates a wanderer who looks like the player's kin and puts them in the named scope, for later events.
    /// &lt;Effect type="summon_sibling" scope="sibling"/&gt;
    /// </summary>
    [LoaEffect("summon_sibling")]
    public sealed class SummonSiblingEffect : IEffect
    {
        private readonly string _scope;

        public SummonSiblingEffect(ScriptArgs args)
        {
            _scope = args.Scope() ?? string.Empty;
            if (_scope.Length == 0)
            {
                args.Error("needs a scope name for the new hero");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var hero = context.SummonSibling?.Invoke();
            if (hero == null)
            {
                return EffectResult.Skipped("no sibling can be created here");
            }

            context.SetScope(_scope, hero);
            return EffectResult.Done($"{hero} arrived as {_scope}");
        }
    }

    /// <summary>
    /// Takes the scoped stranger out of the world, if they belong to no company.
    /// &lt;Effect type="remove_stranger" scope="sibling"/&gt;
    /// </summary>
    [LoaEffect("remove_stranger")]
    public sealed class RemoveStrangerEffect : IEffect
    {
        private readonly string? _scope;

        public RemoveStrangerEffect(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public EffectResult Apply(ScriptContext context) =>
            context.TryGetHero(_scope, out var hero, out var reason)
                ? context.RemoveStranger?.Invoke(hero) == true
                    ? EffectResult.Done($"{hero} is gone")
                    : EffectResult.Skipped($"{hero} can't be removed")
                : EffectResult.Skipped(reason);
    }
}
