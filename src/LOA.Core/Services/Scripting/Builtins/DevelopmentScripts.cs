using System.Globalization;

namespace LOA.Services.Scripting.Builtins
{
    // Attributes and focus for a chosen attribute or skill. Ids are the game's: vigor, control, endurance, cunning,
    // social and intelligence; skills as in skill_at_least.

    /// <summary>&lt;Effect type="add_attribute" attribute="vigor" value="1" [scope=".."]/&gt;</summary>
    [LoaEffect("add_attribute")]
    public sealed class AddAttributeEffect : IEffect, IDescribedScript
    {
        private readonly string _attribute;
        private readonly int _value;
        private readonly string? _scope;

        public AddAttributeEffect(ScriptArgs args)
        {
            _attribute = args.Require("attribute");
            _value = args.RequireInt("value");
            _scope = args.Scope();
            if ((_value < 1 || _value > 10) && !args.HasErrors)
            {
                args.Error("value must be between 1 and 10 attribute levels");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.World.TryAddAttribute(hero, _attribute, _value)
                ? EffectResult.Done($"{hero} gained {_value} {_attribute}")
                : EffectResult.Skipped($"{hero} could not gain {_attribute}");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_attribute}{HERO} gains {VALUE} {ATTRIBUTE}", true,
            ("HERO", "@scope:" + ScriptContext.NormalizeScopeName(_scope)), ("VALUE", ScriptLine.Signed(_value)),
            ("ATTRIBUTE", "@attribute:" + _attribute));
    }

    /// <summary>&lt;Effect type="add_focus" skill="Bow" value="1" [scope=".."]/&gt;</summary>
    [LoaEffect("add_focus")]
    public sealed class AddFocusEffect : IEffect, IDescribedScript
    {
        private readonly string _skill;
        private readonly int _value;
        private readonly string? _scope;

        public AddFocusEffect(ScriptArgs args)
        {
            _skill = args.Require("skill");
            _value = args.RequireInt("value");
            _scope = args.Scope();
            if ((_value < 1 || _value > 5) && !args.HasErrors)
            {
                args.Error("value must be between 1 and 5 focus points");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.World.TryAddFocus(hero, _skill, _value)
                ? EffectResult.Done($"{hero} gained {_value} focus in {_skill}")
                : EffectResult.Skipped($"{hero} could not gain focus in {_skill}");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_focus}{HERO} gains {VALUE} focus in {SKILL}", true,
            ("HERO", "@scope:" + ScriptContext.NormalizeScopeName(_scope)), ("VALUE", ScriptLine.Signed(_value)),
            ("SKILL", "@skill:" + _skill));
    }

    /// <summary>&lt;Effect type="add_attribute_points" value="1" [scope=".."]/&gt;: unspent points.</summary>
    [LoaEffect("add_attribute_points")]
    public sealed class AddAttributePointsEffect : IEffect, IDescribedScript
    {
        private readonly int _value;
        private readonly string? _scope;

        public AddAttributePointsEffect(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            _scope = args.Scope();
            if ((_value < 1 || _value > 5) && !args.HasErrors)
            {
                args.Error("value must be between 1 and 5 attribute points");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.World.TryAddAttributePoints(hero, _value)
                ? EffectResult.Done($"{hero} gained {_value} attribute points")
                : EffectResult.Skipped($"{hero} could not gain attribute points");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            "{=loa_fx_attribute_points}{HERO} gains {VALUE} attribute point(s)", true,
            ("HERO", "@scope:" + ScriptContext.NormalizeScopeName(_scope)), ("VALUE", ScriptLine.Signed(_value)));
    }

    /// <summary>&lt;Condition type="attribute_at_least" attribute="vigor" value="4" [scope=".."]/&gt;</summary>
    [LoaCondition("attribute_at_least")]
    public sealed class AttributeAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly string _attribute;
        private readonly int _value;
        private readonly string? _scope;

        public AttributeAtLeastCondition(ScriptArgs args)
        {
            _attribute = args.Require("attribute");
            _value = args.RequireInt("value");
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            if (!context.World.TryGetAttribute(hero, _attribute, out var value))
            {
                return ConditionResult.Fail($"there is no attribute \"{_attribute}\" in this game");
            }

            return ConditionResult.Of(value >= _value, $"{hero} has {_attribute} {value}, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_cond_attribute}Needs {ATTRIBUTE} {VALUE}", false,
            ("ATTRIBUTE", "@attribute:" + _attribute), ("VALUE", _value.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>&lt;Condition type="focus_at_least" skill="Bow" value="2" [scope=".."]/&gt;</summary>
    [LoaCondition("focus_at_least")]
    public sealed class FocusAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly string _skill;
        private readonly int _value;
        private readonly string? _scope;

        public FocusAtLeastCondition(ScriptArgs args)
        {
            _skill = args.Require("skill");
            _value = args.RequireInt("value");
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            if (!context.World.TryGetFocus(hero, _skill, out var value))
            {
                return ConditionResult.Fail($"there is no skill \"{_skill}\" in this game");
            }

            return ConditionResult.Of(value >= _value, $"{hero} has {value} focus in {_skill}, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_cond_focus}Needs {VALUE} focus in {SKILL}", false,
            ("SKILL", "@skill:" + _skill), ("VALUE", _value.ToString(CultureInfo.InvariantCulture)));
    }
}
