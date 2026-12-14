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

        /// <summary>Makes a townsperson of the town's culture and marries them to the player.</summary>
        bool MarryCommoner(string townId);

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

    /// <summary>The player is grown and unmarried. &lt;Condition type="can_court"/&gt;</summary>
    [LoaCondition("can_court")]
    public sealed class CanCourtCondition : ICondition, IDescribedScript
    {
        public CanCourtCondition(ScriptArgs args) { }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.Life?.CanCourt == true, "you are not free to marry");

        public ScriptLine? Describe(ScriptContext context) => null;
    }

    /// <summary>Marries the player to a commoner of the town in scope. &lt;Effect type="marry_commoner"/&gt;</summary>
    [LoaEffect("marry_commoner")]
    public sealed class MarryCommonerEffect : IEffect, IDescribedScript
    {
        public MarryCommonerEffect(ScriptArgs args) { }

        public EffectResult Apply(ScriptContext context) =>
            LifeArgs.Town(context) is { } town && context.Life?.MarryCommoner(town) == true
                ? EffectResult.Done($"married a commoner of {town}")
                : EffectResult.Skipped("the wedding can't happen");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_marry_commoner}Marry, and welcome a new member of your family", true);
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
