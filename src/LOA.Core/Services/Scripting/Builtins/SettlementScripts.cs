using System;
using System.Globalization;

namespace LOA.Services.Scripting.Builtins
{
    /// <summary>The scoped settlement is a town of this culture. Takes "vlandia" or "culture:vlandia".</summary>
    [LoaCondition("town_culture_is")]
    public sealed class TownCultureIsCondition : ICondition
    {
        private readonly string _settlement;
        private readonly string _culture;

        public TownCultureIsCondition(ScriptArgs args)
        {
            const string prefix = "culture:";
            var value = args.Require("value");
            _culture = value.StartsWith(prefix, StringComparison.Ordinal) ? value.Substring(prefix.Length) : value;
            _settlement = args.SettlementScope();
            if (_culture.Length == 0 && !args.HasErrors)
            {
                args.Error("value needs a culture ID");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var culture = context.Settlements!.TownCultureId(id);
            return ConditionResult.Of(string.Equals(culture, _culture, StringComparison.Ordinal), $"{id} is not a town of culture {_culture}");
        }
    }

    internal static class SettlementArgs
    {
        public static SettlementStat Stat(ScriptArgs args)
        {
            var text = args.Require("stat");
            if (SettlementStats.TryParse(text, out var stat))
            {
                return stat;
            }

            if (text.Length > 0)
            {
                args.Error($"stat=\"{text}\" must be security, loyalty, food, prosperity, hearth or militia");
            }

            return SettlementStat.Security;
        }

        public static string F(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A settlement's stat is below a value, or at least a value (give one of them).
    /// &lt;Condition type="settlement_stat" stat="security" below="40" [settlement="town"]/&gt;
    /// </summary>
    [LoaCondition("settlement_stat")]
    public sealed class SettlementStatCondition : ICondition
    {
        private readonly string _settlement;
        private readonly SettlementStat _stat;
        private readonly float? _below;
        private readonly float? _atLeast;

        public SettlementStatCondition(ScriptArgs args)
        {
            _settlement = args.SettlementScope();
            _stat = SettlementArgs.Stat(args);
            _below = args.OptionalFloat("below");
            _atLeast = args.OptionalFloat("at_least");
            if ((_below == null) == (_atLeast == null) && !args.HasErrors)
            {
                args.Error("needs one of below or at_least");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var name = SettlementStats.Name(_stat);
            if (!context.Settlements!.TryGetStat(id, _stat, out var value))
            {
                return ConditionResult.Fail($"{id} has no {name}");
            }

            return _below != null
                ? ConditionResult.Of(value < _below.Value, $"{id} has {name} {SettlementArgs.F(value)}, not below {SettlementArgs.F(_below.Value)}")
                : ConditionResult.Of(value >= _atLeast!.Value, $"{id} has {name} {SettlementArgs.F(value)}, needs {SettlementArgs.F(_atLeast.Value)}");
        }
    }

    /// <summary>
    /// At least this many bandit parties are within the distance of a settlement.
    /// &lt;Condition type="bandits_near" [at_least="1"] [distance="6"] [settlement="town"]/&gt;
    /// </summary>
    [LoaCondition("bandits_near")]
    public sealed class BanditsNearCondition : ICondition
    {
        public const float DefaultDistance = 6f;

        private readonly string _settlement;
        private readonly int _atLeast;
        private readonly float _distance;

        public BanditsNearCondition(ScriptArgs args)
        {
            _settlement = args.SettlementScope();
            _atLeast = args.OptionalInt("at_least") ?? 1;
            _distance = args.OptionalFloat("distance") ?? DefaultDistance;
            if ((_atLeast < 1 || _distance <= 0) && !args.HasErrors)
            {
                args.Error("at_least must be 1 or more and distance more than 0");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var count = context.Settlements!.BanditPartiesNear(id, _distance);
            return ConditionResult.Of(count >= _atLeast, $"{count} bandit part(ies) near {id}, needs {_atLeast}");
        }
    }

    /// <summary>
    /// At least this many of a town's or castle's villages are raided or being raided.
    /// &lt;Condition type="villages_raided" [at_least="1"] [settlement="town"]/&gt;
    /// </summary>
    [LoaCondition("villages_raided")]
    public sealed class VillagesRaidedCondition : ICondition
    {
        private readonly string _settlement;
        private readonly int _atLeast;

        public VillagesRaidedCondition(ScriptArgs args)
        {
            _settlement = args.SettlementScope();
            _atLeast = args.OptionalInt("at_least") ?? 1;
            if (_atLeast < 1 && !args.HasErrors)
            {
                args.Error("at_least must be 1 or more");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var count = context.Settlements!.RaidedVillages(id);
            return ConditionResult.Of(count >= _atLeast, $"{count} of {id}'s villages raided, needs {_atLeast}");
        }
    }

    /// <summary>The settlement's faction is at war. &lt;Condition type="settlement_at_war" [settlement="town"]/&gt;</summary>
    [LoaCondition("settlement_at_war")]
    public sealed class SettlementAtWarCondition : ICondition
    {
        private readonly string _settlement;

        public SettlementAtWarCondition(ScriptArgs args)
        {
            _settlement = args.SettlementScope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            return ConditionResult.Of(context.Settlements!.AtWar(id), $"{id}'s faction is at peace");
        }
    }

    /// <summary>
    /// Changes a settlement's stat, within the game's limits.
    /// &lt;Effect type="change_settlement" stat="security" value="10" [settlement="town"]/&gt;
    /// </summary>
    [LoaEffect("change_settlement")]
    public sealed class ChangeSettlementEffect : IEffect
    {
        private readonly string _settlement;
        private readonly SettlementStat _stat;
        private readonly float _value;

        public ChangeSettlementEffect(ScriptArgs args)
        {
            _settlement = args.SettlementScope();
            _stat = SettlementArgs.Stat(args);
            _value = args.RequireFloat("value");
            if (_value == 0 && !args.HasErrors)
            {
                args.Error("value=\"0\" does nothing");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var name = SettlementStats.Name(_stat);
            return context.Settlements!.ChangeStat(id, _stat, _value, out var after)
                ? EffectResult.Done($"{id} {name} {_value.ToString("+0.#;-0.#", CultureInfo.InvariantCulture)}, now {SettlementArgs.F(after)}")
                : EffectResult.Skipped($"{id} has no {name}");
        }
    }

    /// <summary>
    /// Adds to (or with a negative value, takes from) a notable's power.
    /// &lt;Effect type="change_power" value="10" scope="giver"/&gt;
    /// </summary>
    [LoaEffect("change_power")]
    public sealed class ChangePowerEffect : IEffect
    {
        private readonly string? _scope;
        private readonly float _value;

        public ChangePowerEffect(ScriptArgs args)
        {
            _scope = args.Scope();
            _value = args.RequireFloat("value");
            if (_value == 0 && !args.HasErrors)
            {
                args.Error("value=\"0\" does nothing");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Settlements == null)
            {
                return EffectResult.Skipped("settlements are not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var before = context.Settlements.HeroPower(hero);
            return context.Settlements.ChangeHeroPower(hero, _value)
                ? EffectResult.Done($"{hero} power {SettlementArgs.F(before)} -> {SettlementArgs.F(context.Settlements.HeroPower(hero))}")
                : EffectResult.Skipped($"{hero} is not a notable");
        }
    }
}
