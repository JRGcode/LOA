using System;
using System.Globalization;
using LOA.Services.Modifiers;

namespace LOA.Services.Scripting.Builtins
{
    /// <summary>
    /// Gives the scoped hero gold, or takes it with a negative value (never below zero).
    /// &lt;Effect type="add_gold" value="-500" [scope=".."]/&gt;
    /// </summary>
    [LoaEffect("add_gold")]
    public sealed class AddGoldEffect : IEffect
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
    }

    /// <summary>
    /// Adds a bonus to the player's stack, so it shows in the stat's tooltip under its source name. A value
    /// ending in % is a percent bonus, otherwise flat. The source id defaults to whatever runs the effect,
    /// so running it again replaces the bonus rather than stacking it.
    /// &lt;Effect type="add_modifier" stat="party_speed" value="10%" [days="30"] source="{=loa_x}Name" [sourceId="mypack:x"]/&gt;
    /// </summary>
    [LoaEffect("add_modifier")]
    public sealed class AddModifierEffect : IEffect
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
    }
}
