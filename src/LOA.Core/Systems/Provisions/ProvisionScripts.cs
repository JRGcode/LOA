using System;
using LOA.Services.Scripting;

namespace LOA.Systems.Provisions
{
    /// <summary>
    /// Provisions are on for the player: the switch is on and the clan is an adventurer company, so the stores replace
    /// food. For dilemmas about restocking. &lt;Condition type="provisions_enabled"/&gt;
    /// </summary>
    [LoaCondition("provisions_enabled")]
    public sealed class ProvisionsEnabledCondition : ICondition
    {
        public ProvisionsEnabledCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.Provisions != null && context.ProvisionsEnabled, "provisions are switched off");
    }

    /// <summary>What the scoped town's market can still spare, and what the company has room to carry.</summary>
    internal static class MarketStock
    {
        public static bool TryGet(ScriptContext context, string? scope, out string townId, out int spare, out string reason)
        {
            townId = string.Empty;
            spare = 0;
            if (context.Provisions == null || context.TownProsperity == null)
            {
                reason = "provisions are not set up in this context";
                return false;
            }

            if (!context.TryGetSettlement(scope, out townId, out reason))
            {
                return false;
            }

            if (context.TownProsperity(townId) is not float prosperity)
            {
                reason = $"{townId} is not a town";
                return false;
            }

            spare = context.Provisions.TownStockLeft(townId, prosperity);
            reason = string.Empty;
            return true;
        }
    }

    /// <summary>
    /// The scoped town's market can spare at least this many provisions. The reason shown for a greyed-out option says
    /// how many it has. &lt;Condition type="market_provisions_at_least" value="5"/&gt;
    /// </summary>
    [LoaCondition("market_provisions_at_least")]
    public sealed class MarketProvisionsAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;
        private readonly string? _scope;

        public MarketProvisionsAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            _scope = args.Optional("scope");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!MarketStock.TryGet(context, _scope, out _, out var spare, out var reason))
            {
                return ConditionResult.Of(false, reason);
            }

            return ConditionResult.Of(spare >= _value, $"the market can spare only {spare} provisions");
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var have = MarketStock.TryGet(context, _scope, out _, out var spare, out _) ? spare : 0;
            return new ScriptLine("{=loa_cond_market_provisions}The market has {HAVE} provisions to spare, and needs at least {VALUE}", false,
                ("HAVE", have.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("VALUE", _value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    /// <summary>
    /// Buys provisions from the scoped town's market: up to count, as many as the market can spare and the company can
    /// carry, for gold in proportion (the full gold for the full count). The market's stock drops by what was bought, so
    /// it can't be bought dry twice. &lt;Effect type="buy_market_provisions" count="25" gold="120" [scope=".."]/&gt;
    /// </summary>
    [LoaEffect("buy_market_provisions")]
    public sealed class BuyMarketProvisionsEffect : IEffect, IDescribedScript
    {
        private readonly int _count;
        private readonly int _gold;
        private readonly string? _scope;

        public BuyMarketProvisionsEffect(ScriptArgs args)
        {
            _count = args.RequireInt("count");
            _gold = args.RequireInt("gold");
            _scope = args.Optional("scope");
            if ((_count <= 0 || _gold < 0) && !args.HasErrors)
            {
                args.Error("count must be above 0 and gold must not be negative");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!MarketStock.TryGet(context, _scope, out var townId, out var spare, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var provisions = context.Provisions!;
            var bought = Math.Min(_count, Math.Min(spare, provisions.Room));
            if (bought <= 0)
            {
                return EffectResult.Skipped("nothing to buy: the market is sold out or the company is full");
            }

            var cost = (int)Math.Ceiling((double)_gold * bought / _count);
            if (context.World.MainHeroId is string hero)
            {
                context.World.ChangeGold(hero, -cost);
            }

            provisions.Add(bought);
            provisions.SellFromTown(townId, bought);
            return EffectResult.Done($"bought {bought} provisions in {townId} for {cost} gold");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_buy_market_provisions}Up to {COUNT} provisions for {GOLD} gold, as many as the market can spare", true,
                ("COUNT", _count.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("GOLD", _gold.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }
}
