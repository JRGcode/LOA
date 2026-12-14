using System;
using System.Globalization;
using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    /// <summary>The scoped hero is one of the player's companions. &lt;Condition type="is_companion" scope="sibling"/&gt;</summary>
    [LoaCondition("is_companion")]
    public sealed class IsCompanionCondition : ICondition
    {
        private readonly string? _scope;

        public IsCompanionCondition(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context) => context.TryGetHero(_scope, out var hero, out var reason)
            ? ConditionResult.Of(context.IsCompanion?.Invoke(hero) == true, $"{hero} is not in the player's company")
            : ConditionResult.Fail(reason);
    }

    /// <summary>The scoped companion leaves the company. &lt;Effect type="dismiss_companion" scope="sibling"/&gt;</summary>
    [LoaEffect("dismiss_companion")]
    public sealed class DismissCompanionEffect : IEffect, IDescribedScript
    {
        private readonly string _scope;

        public DismissCompanionEffect(ScriptArgs args)
        {
            _scope = args.Scope() ?? string.Empty;
            if (_scope.Length == 0)
            {
                args.Error("needs a companion scope");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.DismissCompanion?.Invoke(hero) == true
                ? EffectResult.Done($"{hero} left the company")
                : EffectResult.Skipped($"{hero} is not in the company");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_dismiss_companion}{HERO} leaves your company", false, ("HERO", "@scope:" + _scope));
    }

    /// <summary>Takes a share of the player's gold. &lt;Effect type="lose_gold_percent" value="10"/&gt;</summary>
    [LoaEffect("lose_gold_percent")]
    public sealed class LoseGoldPercentEffect : IEffect, IDescribedScript
    {
        private readonly int _percent;

        public LoseGoldPercentEffect(ScriptArgs args)
        {
            _percent = args.RequireInt("value");
            if ((_percent < 1 || _percent > 100) && !args.HasErrors)
            {
                args.Error("value must be from 1 to 100");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.World.MainHeroId is not { } player)
            {
                return EffectResult.Skipped("there is no player");
            }

            var amount = Amount(context);
            context.World.ChangeGold(player, -amount);
            return EffectResult.Done($"lost {amount} gold");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_lose_gold_percent}Lose {PERCENT}% of your gold ({AMOUNT} denars)", false,
            ("PERCENT", _percent.ToString(CultureInfo.InvariantCulture)), ("AMOUNT", Amount(context).ToString(CultureInfo.InvariantCulture)));

        private int Amount(ScriptContext context) => context.World.MainHeroId is { } player
            ? (int)Math.Max(0, context.World.GetGold(player) * (long)_percent / 100)
            : 0;
    }
}
