using System;
using System.Globalization;
using System.Linq;
using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    /// <summary>
    /// The game behind the life scripts: weather at sea, forming a caravan, marrying a commoner and receiving a ship.
    /// </summary>
    public interface ILifeWorld
    {
        /// <summary>The weather over the party: clear, light_rain, heavy_rain, snow, blizzard or storm.</summary>
        string? Weather { get; }

        /// <summary>The game's price to form a caravan from the town, or null if no companion can lead one there.</summary>
        int? CaravanPrice(string townId);

        bool FormCaravan(string townId, int price);

        /// <summary>The player is grown and unmarried.</summary>
        bool CanCourt { get; }

        /// <summary>"companion" or "noble" if the hero is someone the player could marry, else null.</summary>
        string? SuitorKind(string heroId);

        /// <summary>The gold a noble's family expects to see, or 0 for a companion.</summary>
        int BridePrice(string heroId);

        /// <summary>Marries the player to the hero. A noble is paid for with the dowry, or eloped with at their clan's cost.</summary>
        bool Marry(string heroId, bool elope);

        /// <summary>War Sails is active and the town has a port.</summary>
        bool CanReceiveShip(string townId);

        bool GiveShip(string townId, string hullId);
    }

    internal static class LifeArgs
    {
        public static string? Town(ScriptContext context) =>
            context.SettlementScopes.TryGetValue(ScriptContext.DefaultSettlementScope, out var town) ? town : null;
    }

    /// <summary>The weather over the party. &lt;Condition type="weather_is" kind="storm"/&gt;</summary>
    [LoaCondition("weather_is")]
    public sealed class WeatherIsCondition : ICondition, IDescribedScript
    {
        private readonly string _kind;

        public WeatherIsCondition(ScriptArgs args)
        {
            _kind = args.Require("kind");
            if (_kind.Length > 0 && _kind != "clear" && _kind != "rain" && _kind != "snow" && _kind != "storm")
            {
                args.Error($"kind=\"{_kind}\" must be clear, rain, snow or storm");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var weather = context.Life?.Weather;
            var holds = _kind == "rain" ? weather == "light_rain" || weather == "heavy_rain"
                : _kind == "storm" ? weather == "storm" || weather == "blizzard"
                : _kind == "snow" ? weather == "snow" || weather == "blizzard"
                : weather == "clear";
            return ConditionResult.Of(holds, $"the weather is not {_kind}");
        }

        public ScriptLine? Describe(ScriptContext context) => null;
    }

    /// <summary>
    /// A companion can lead a caravan from the town in scope. With percent, the player can also pay that share of the price.
    /// &lt;Condition type="can_form_caravan" [percent="50"]/&gt;
    /// </summary>
    [LoaCondition("can_form_caravan")]
    public sealed class CanFormCaravanCondition : ICondition, IDescribedScript
    {
        private readonly int? _percent;

        public CanFormCaravanCondition(ScriptArgs args)
        {
            var text = args.Optional("percent");
            _percent = text == null ? (int?)null : WorkshopArgs.Percent(args, int.TryParse(text, out var value) ? value : 0);
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var price = LifeArgs.Town(context) is { } town ? context.Life?.CaravanPrice(town) : null;
            if (price == null)
            {
                return ConditionResult.Fail("no companion can lead a caravan from here");
            }

            return ConditionResult.Of(_percent is not { } percent
                || (context.World.MainHeroId is { } hero && context.World.GetGold(hero) >= price.Value * percent / 100), "not enough gold");
        }

        public ScriptLine? Describe(ScriptContext context) => null;
    }

    /// <summary>A companion leads a new caravan from the town in scope, at that share of the price. &lt;Effect type="form_caravan" percent="50"/&gt;</summary>
    [LoaEffect("form_caravan")]
    public sealed class FormCaravanEffect : IEffect, IDescribedScript
    {
        private readonly int _percent;

        public FormCaravanEffect(ScriptArgs args)
        {
            _percent = WorkshopArgs.Percent(args, args.RequireInt("percent"));
        }

        public EffectResult Apply(ScriptContext context)
        {
            var town = LifeArgs.Town(context);
            var price = town == null ? null : context.Life?.CaravanPrice(town);
            return price != null && context.Life!.FormCaravan(town!, price.Value * _percent / 100)
                ? EffectResult.Done($"formed a caravan in {town}")
                : EffectResult.Skipped("the caravan can't be formed");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            LifeArgs.Town(context) is { } town && context.Life?.CaravanPrice(town) is { } price
                ? new ScriptLine("{=loa_fx_form_caravan}A caravan for {PRICE} denars, usually {FULL}", true,
                    ("PRICE", (price * _percent / 100).ToString(CultureInfo.InvariantCulture)), ("FULL", price.ToString(CultureInfo.InvariantCulture)))
                : null;
    }

    /// <summary>What a noble family's blessing costs: 50,000 to 90,000 by clan tier, 100,000 for a ruling clan.</summary>
    public static class NobleDowry
    {
        /// <summary>What an elopement costs with the clan.</summary>
        public const int ElopementRelation = -80;

        public static int For(int clanTier, bool rulingClan) =>
            rulingClan ? 100000 : 50000 + (Math.Max(2, Math.Min(6, clanTier)) - 2) * 10000;
    }

    /// <summary>
    /// The player is free to marry, and with a scope, that hero is someone they could marry.
    /// &lt;Condition type="can_court" [scope="target"] [kind="companion|noble"]/&gt;
    /// </summary>
    [LoaCondition("can_court")]
    public sealed class CanCourtCondition : ICondition, IDescribedScript
    {
        private readonly string? _scope;
        private readonly string? _kind;

        public CanCourtCondition(ScriptArgs args)
        {
            _scope = args.Scope();
            _kind = args.Optional("kind");
            if (_kind != null && _kind != "companion" && _kind != "noble")
            {
                args.Error($"kind=\"{_kind}\" must be companion or noble");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Life?.CanCourt != true)
            {
                return ConditionResult.Fail("you are not free to marry");
            }

            if (_scope == null)
            {
                return ConditionResult.Pass;
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var kind = context.Life.SuitorKind(hero);
            return ConditionResult.Of(kind != null && (_kind == null || _kind == kind), "they are not someone you can marry");
        }

        public ScriptLine? Describe(ScriptContext context) => null;
    }

    /// <summary>The player could show the scoped noble's family their dowry. &lt;Condition type="can_afford_bride" scope="target"/&gt;</summary>
    [LoaCondition("can_afford_bride")]
    public sealed class CanAffordBrideCondition : ICondition, IDescribedScript
    {
        private readonly string? _scope;

        public CanAffordBrideCondition(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Life == null || !context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail("there is no one to marry");
            }

            return ConditionResult.Of(context.World.MainHeroId is { } player && context.World.GetGold(player) >= context.Life.BridePrice(hero),
                "you can't show enough gold");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            context.Life != null && context.TryGetHero(_scope, out var hero, out _) && context.Life.BridePrice(hero) is var price && price > 0
                ? new ScriptLine("{=loa_cond_bride_price}Needs {PRICE} denars to be taken seriously", false,
                    ("PRICE", price.ToString(CultureInfo.InvariantCulture)))
                : null;
    }

    /// <summary>
    /// Marries the player to the scoped hero. A noble is paid the dowry, or with elope="true" their clan is wronged
    /// instead. &lt;Effect type="marry_hero" scope="target" [elope="true"]/&gt;
    /// </summary>
    [LoaEffect("marry_hero")]
    public sealed class MarryHeroEffect : IEffect, IDescribedScript
    {
        private readonly string? _scope;
        private readonly bool _elope;

        public MarryHeroEffect(ScriptArgs args)
        {
            _scope = args.Scope();
            _elope = args.Optional("elope") == "true";
        }

        public EffectResult Apply(ScriptContext context) =>
            context.TryGetHero(_scope, out var hero, out _) && context.Life?.Marry(hero, _elope) == true
                ? EffectResult.Done($"married {hero}")
                : EffectResult.Skipped("the wedding can't happen");

        public ScriptLine? Describe(ScriptContext context)
        {
            if (_elope)
            {
                return new ScriptLine("{=loa_fx_elope}Marry without consent. Their clan will not forgive it", false);
            }

            var price = context.Life != null && context.TryGetHero(_scope, out var hero, out _) ? context.Life.BridePrice(hero) : 0;
            return price > 0
                ? new ScriptLine("{=loa_fx_marry_dowry}Pay a dowry of {PRICE} denars and marry", true, ("PRICE", price.ToString(CultureInfo.InvariantCulture)))
                : new ScriptLine("{=loa_fx_marry}Marry", true);
        }
    }

    /// <summary>War Sails is active and the town in scope has a port. &lt;Condition type="can_receive_ship"/&gt;</summary>
    [LoaCondition("can_receive_ship")]
    public sealed class CanReceiveShipCondition : ICondition, IDescribedScript
    {
        public CanReceiveShipCondition(ScriptArgs args) { }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(LifeArgs.Town(context) is { } town && context.Life?.CanReceiveShip(town) == true, "there is nowhere here to take a ship");

        public ScriptLine? Describe(ScriptContext context) => null;
    }

    /// <summary>Gives the player a ship at the port in scope. &lt;Effect type="give_ship" hull="northern_light_ship"/&gt;</summary>
    [LoaEffect("give_ship")]
    public sealed class GiveShipEffect : IEffect, IDescribedScript
    {
        private readonly string _hull;

        public GiveShipEffect(ScriptArgs args)
        {
            _hull = args.Require("hull");
        }

        public EffectResult Apply(ScriptContext context) =>
            LifeArgs.Town(context) is { } town && context.Life?.GiveShip(town, _hull) == true
                ? EffectResult.Done($"gave the ship {_hull}")
                : EffectResult.Skipped("the ship can't be given");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_give_ship}A ship joins your fleet", true);
    }
}
