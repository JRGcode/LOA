using System.Globalization;
using LOA.Services.Scripting;

namespace LOA.Systems.Prestige
{
    /// <summary>
    /// Gives the player Prestige, raised by the prestige_gain bonus, or takes it with a negative value (which can
    /// take it below zero). Prestige is the player's, so there is no scope.
    /// &lt;Effect type="add_prestige" value="50"/&gt;
    /// </summary>
    [LoaEffect("add_prestige")]
    public sealed class AddPrestigeEffect : IEffect, IDescribedScript
    {
        private readonly int _value;

        public AddPrestigeEffect(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            if (_value == 0 && !args.HasErrors)
            {
                args.Error("value=\"0\" does nothing");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Prestige == null)
            {
                return EffectResult.Skipped("Prestige is not set up in this context");
            }

            var before = context.Prestige.Whole;
            var change = context.Prestige.Gain(_value, context.Modifiers);
            return EffectResult.Done($"Prestige {before} -> {context.Prestige.Whole} ({change.ToString("+0;-0;0", CultureInfo.InvariantCulture)})");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_prestige}{VALUE} Prestige", _value > 0, ("VALUE", ScriptLine.Signed(_value)))
            {
                Resource = ScriptResource.Prestige,
                ResourceDelta = _value,
            };
    }

    /// <summary>
    /// Holds when the player has at least this much Prestige.
    /// &lt;Condition type="prestige_at_least" value="100"/&gt;
    /// </summary>
    [LoaCondition("prestige_at_least")]
    public sealed class PrestigeAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;

        public PrestigeAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Prestige == null)
            {
                return ConditionResult.Fail("Prestige is not set up in this context");
            }

            var prestige = context.Prestige.Whole;
            return ConditionResult.Of(prestige >= _value, $"the player has {prestige} Prestige, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_prestige}Needs {VALUE} Prestige", false, ("VALUE", _value.ToString(CultureInfo.InvariantCulture)));
    }
}
