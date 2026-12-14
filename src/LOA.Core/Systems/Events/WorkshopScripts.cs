using System;
using System.Globalization;
using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    /// <summary>The workshop a story would sell the player in one town.</summary>
    public sealed class WorkshopOffer
    {
        public WorkshopOffer(string name, int fullPrice, bool hasRoom)
        {
            Name = name;
            FullPrice = fullPrice;
            HasRoom = hasRoom;
        }

        public string Name { get; }

        /// <summary>What the game would ask for it.</summary>
        public int FullPrice { get; }

        /// <summary>False when the player's clan tier allows no more workshops.</summary>
        public bool HasRoom { get; }

        public int Price(int percent) => (int)Math.Round(FullPrice * (percent / 100.0));
    }

    internal static class WorkshopArgs
    {
        public static int Percent(ScriptArgs args, int? value)
        {
            var percent = value ?? 100;
            if (percent < 1 || percent > 100)
            {
                args.Error("percent must be from 1 to 100");
            }

            return percent;
        }

        public static WorkshopOffer? Offer(ScriptContext context) =>
            context.SettlementScopes.TryGetValue(ScriptContext.DefaultSettlementScope, out var town)
                ? context.Workshop?.Invoke(town) : null;
    }

    /// <summary>
    /// The town in scope has a workshop the player may take on. With percent, they can also pay that share of its price.
    /// &lt;Condition type="can_buy_workshop" [percent="25"]/&gt;
    /// </summary>
    [LoaCondition("can_buy_workshop")]
    public sealed class CanBuyWorkshopCondition : ICondition, IDescribedScript
    {
        private readonly int? _percent;

        public CanBuyWorkshopCondition(ScriptArgs args)
        {
            var text = args.Optional("percent");
            _percent = text == null ? (int?)null : WorkshopArgs.Percent(args, int.TryParse(text, out var value) ? value : 0);
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var offer = WorkshopArgs.Offer(context);
            if (offer == null || !offer.HasRoom)
            {
                return ConditionResult.Fail("there is no workshop here the player can take on");
            }

            return ConditionResult.Of(_percent is not { } percent
                || (context.World.MainHeroId is { } hero && context.World.GetGold(hero) >= offer.Price(percent)), "not enough gold");
        }

        public ScriptLine? Describe(ScriptContext context) => _percent is { } percent && WorkshopArgs.Offer(context) is { } offer
            ? new ScriptLine("{=loa_cond_buy_workshop}Needs {PRICE} denars and room for another workshop", false,
                ("PRICE", offer.Price(percent).ToString(CultureInfo.InvariantCulture)))
            : null;
    }

    /// <summary>
    /// Makes the player owner of a workshop in the town in scope for that share of the game's price.
    /// &lt;Effect type="buy_workshop" percent="25"/&gt;
    /// </summary>
    [LoaEffect("buy_workshop")]
    public sealed class BuyWorkshopEffect : IEffect, IDescribedScript
    {
        private readonly int _percent;

        public BuyWorkshopEffect(ScriptArgs args)
        {
            _percent = WorkshopArgs.Percent(args, args.RequireInt("percent"));
        }

        public EffectResult Apply(ScriptContext context)
        {
            var offer = WorkshopArgs.Offer(context);
            return offer != null && offer.HasRoom
                && context.SettlementScopes.TryGetValue(ScriptContext.DefaultSettlementScope, out var town)
                && context.BuyWorkshop?.Invoke(town, offer.Price(_percent)) == true
                ? EffectResult.Done($"bought a workshop in {town}")
                : EffectResult.Skipped("the workshop can't be bought");
        }

        public ScriptLine? Describe(ScriptContext context) => WorkshopArgs.Offer(context) is { } offer
            ? new ScriptLine("{=loa_fx_buy_workshop}{WORKSHOP} for {PRICE} denars, usually {FULL}", true, ("WORKSHOP", offer.Name),
                ("PRICE", offer.Price(_percent).ToString(CultureInfo.InvariantCulture)), ("FULL", offer.FullPrice.ToString(CultureInfo.InvariantCulture)))
            : null;
    }
}
