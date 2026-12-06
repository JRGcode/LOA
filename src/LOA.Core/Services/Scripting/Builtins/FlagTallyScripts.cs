using System;
using System.Linq;
using LOA.State;

namespace LOA.Services.Scripting.Builtins
{
    internal static class FlagTally
    {
        public static string[] Read(ScriptArgs args, string name, bool required = true)
        {
            var value = required ? args.Require(name) : args.Optional(name);
            var flags = value?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
            if (value != null && flags.Length > 0 &&
                (flags.Any(flag => !FlagStore.IsValidName(flag)) || flags.Distinct(StringComparer.Ordinal).Count() != flags.Length))
            {
                args.Error($"{name} needs distinct flag names");
            }

            return flags;
        }

        public static int Count(ScriptContext context, string[] flags) =>
            flags.Count(flag => context.Flags?.Has(flag, context.Clock.Now) == true);
    }

    [LoaCondition("flag_count_at_least")]
    public sealed class FlagCountAtLeastCondition : ICondition
    {
        private readonly string[] _flags;
        private readonly int _minimum;

        public FlagCountAtLeastCondition(ScriptArgs args)
        {
            _flags = FlagTally.Read(args, "flags");
            _minimum = args.RequireInt("value");
            if ((_minimum < 1 || _minimum > _flags.Length) && !args.HasErrors)
            {
                args.Error("value must be between one and the number of flags");
            }
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            FlagTally.Count(context, _flags) >= _minimum, $"needs at least {_minimum} of the specified flags");
    }

    [LoaEffect("add_gold_by_flags")]
    public sealed class AddGoldByFlagsEffect : IEffect, IDescribedScript
    {
        private readonly string[] _flags;
        private readonly int _baseGold;
        private readonly int _perFlag;

        public AddGoldByFlagsEffect(ScriptArgs args)
        {
            _flags = FlagTally.Read(args, "flags");
            _baseGold = args.RequireInt("value");
            _perFlag = args.RequireInt("perFlag");
            if ((_baseGold < 0 || _perFlag <= 0 || _baseGold + (long)_perFlag * _flags.Length > int.MaxValue) && !args.HasErrors)
            {
                args.Error("needs a nonnegative value and positive perFlag that together fit a gold amount");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(null, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var gold = Amount(context);
            context.World.ChangeGold(hero, gold);
            return EffectResult.Done($"added {gold} gold");
        }

        public ScriptLine Describe(ScriptContext context) => new ScriptLine(
            "{=loa_fx_gold}{VALUE} gold", true, ("VALUE", ScriptLine.Signed(Amount(context))))
        {
            Resource = ScriptResource.Gold,
            ResourceDelta = Amount(context),
        };

        private int Amount(ScriptContext context) => _baseGold + _perFlag * FlagTally.Count(context, _flags);
    }
}
