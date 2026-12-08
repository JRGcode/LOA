using System;
using System.Globalization;
using LOA.Services.Modifiers;

namespace LOA.Services.Scripting.Builtins
{
    /// <summary>Gives the scoped hero skill XP as an explicit training award.</summary>
    [LoaEffect("add_skill_xp")]
    public sealed class AddSkillXpEffect : IEffect, IDescribedScript
    {
        private readonly string[] _skills;
        private readonly int _amount;
        private readonly string? _scope;

        public AddSkillXpEffect(ScriptArgs args)
        {
            _skills = args.Require("skill").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (_skills.Length == 0 && !args.HasErrors)
            {
                args.Error("skill must name at least one skill");
            }
            _amount = args.RequireInt("value");
            _scope = args.Scope();
            if ((_amount < 1 || _amount > 10000) && !args.HasErrors)
            {
                args.Error("value must be between 1 and 10000 skill XP");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            if (_skills.Length == 0 || (_skills.Length > 1 && context.Random == null))
            {
                return EffectResult.Skipped("skill training has no skills or random source");
            }

            var skill = _skills.Length == 1 ? _skills[0] : _skills[context.Random!.Next(_skills.Length)];
            return context.World.TryAddSkillXp(hero, skill, _amount)
                ? EffectResult.Done($"{hero} gained {_amount} {skill} XP")
                : EffectResult.Skipped($"{hero} could not gain {skill} XP");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            _skills.Length == 1 ? "{=loa_fx_skill_xp}{HERO} gains {VALUE} {SKILL} XP"
                : "{=loa_fx_random_skill_xp}{HERO} gains {VALUE} XP in a random skill", true,
            ("HERO", "@scope:" + ScriptContext.NormalizeScopeName(_scope)), ("VALUE", ScriptLine.Signed(_amount)),
            ("SKILL", _skills.Length == 1 ? "@skill:" + _skills[0] : string.Empty));
    }

    /// <summary>
    /// Gives the scoped hero unspent focus points.
    /// &lt;Effect type="add_focus_points" value="1" [scope=".."]/&gt;
    /// </summary>
    [LoaEffect("add_focus_points")]
    public sealed class AddFocusPointsEffect : IEffect, IDescribedScript
    {
        private readonly int _value;
        private readonly string? _scope;

        public AddFocusPointsEffect(ScriptArgs args)
        {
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

            return context.World.TryAddFocusPoints(hero, _value)
                ? EffectResult.Done($"{hero} gained {_value} focus points")
                : EffectResult.Skipped($"{hero} could not gain focus points");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            "{=loa_fx_focus_points}{HERO} gains {VALUE} focus point(s)", true,
            ("HERO", "@scope:" + ScriptContext.NormalizeScopeName(_scope)), ("VALUE", ScriptLine.Signed(_value)));
    }

    /// <summary>
    /// Gives the scoped hero gold, or takes it with a negative value (never below zero).
    /// &lt;Effect type="add_gold" value="-500" [scope=".."]/&gt;
    /// </summary>
    [LoaEffect("add_gold")]
    public sealed class AddGoldEffect : IEffect, IDescribedScript
    {
        private readonly int _value;
        private readonly string? _scope;

        public AddGoldEffect(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            if (_value == 0 && !args.HasErrors)
            {
                args.Error("value=\"0\" does nothing");
            }

            _scope = args.Scope();
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var before = context.World.GetGold(hero);
            context.World.ChangeGold(hero, _value);
            var after = context.World.GetGold(hero);
            return EffectResult.Done($"{hero} gold {before} -> {after}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            _scope == null || ScriptContext.NormalizeScopeName(_scope) == ScriptContext.Root
                ? new ScriptLine("{=loa_fx_gold}{VALUE} gold", _value > 0, ("VALUE", ScriptLine.Signed(_value)))
                {
                    Resource = ScriptResource.Gold,
                    ResourceDelta = _value,
                }
                : null;
    }

    /// <summary>
    /// Adds a bonus to the player's stack, so it shows in the stat's tooltip under its source name. A value
    /// ending in % is a percent bonus, otherwise flat. The source id defaults to whatever runs the effect,
    /// so running it again replaces the bonus rather than stacking it.
    /// &lt;Effect type="add_modifier" stat="party_speed" value="10%" [days="30"] source="{=loa_x}Name" [sourceId="mypack:x"]/&gt;
    /// </summary>
    [LoaEffect("add_modifier")]
    public sealed class AddModifierEffect : IEffect, IDescribedScript
    {
        private readonly string _stat;
        private readonly float _value;
        private readonly ModifierKind _kind;
        private readonly float? _days;
        private readonly string _sourceName;
        private readonly string? _sourceId;

        public AddModifierEffect(ScriptArgs args)
        {
            _stat = args.Require("stat");
            var valueText = args.Require("value");
            _kind = ModifierKind.Flat;
            if (valueText.EndsWith("%", StringComparison.Ordinal))
            {
                _kind = ModifierKind.Percent;
                valueText = valueText.Substring(0, valueText.Length - 1);
            }

            if (valueText.Length > 0)
            {
                if (float.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && !float.IsNaN(value) && !float.IsInfinity(value))
                {
                    _value = _kind == ModifierKind.Percent ? value / 100f : value;
                }
                else
                {
                    args.Error($"value=\"{valueText}\" is not a number, or a number followed by %");
                }
            }

            _days = args.OptionalFloat("days");
            if (_days.HasValue && _days.Value <= 0f)
            {
                args.Error("days must be more than 0. Leave it out for a bonus that lasts until removed");
            }

            _sourceName = args.RequireText("source");
            _sourceId = args.Optional("sourceId");
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Modifiers.GetDefinition(_stat) == null)
            {
                return EffectResult.Skipped($"unknown stat \"{_stat}\"");
            }

            double? endDay = _days.HasValue ? context.Clock.Now + _days.Value : (double?)null;
            var modifier = new Modifier(_stat, _value, _kind, _sourceId ?? context.SourceId, _sourceName, endDay);
            context.Modifiers.Add(modifier);
            return EffectResult.Done($"added {modifier}");
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var value = _kind == ModifierKind.Percent
                ? (_value * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%"
                : _value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
            var good = _value > 0f != StatKeys.LowerIsBetter(_stat);
            var stat = "@stat:" + _stat;
            return _days.HasValue
                ? new ScriptLine("{=loa_fx_modifier_days}{VALUE} {STAT} for {DAYS} days", good, ("VALUE", value), ("STAT", stat),
                    ("DAYS", _days.Value.ToString("0.#", CultureInfo.InvariantCulture)))
                : new ScriptLine("{=loa_fx_modifier}{VALUE} {STAT}", good, ("VALUE", value), ("STAT", stat));
        }
    }
}
