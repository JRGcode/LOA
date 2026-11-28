using System.Globalization;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Paths
{
    /// <summary>
    /// Gives a path XP (C13), raised by path_xp, the path's own bonus and the focus.
    /// &lt;Effect type="add_path_xp" path="loa:diplomacy" xp="60"/&gt;
    /// </summary>
    [LoaEffect("add_path_xp")]
    public sealed class AddPathXpEffect : IEffect
    {
        private readonly string _path;
        private readonly int _xp;

        public AddPathXpEffect(ScriptArgs args)
        {
            _path = args.Require("path");
            _xp = args.RequireInt("xp");
            if (_path.Length > 0 && !ContentIds.IsValid(_path))
            {
                args.Error($"path=\"{_path}\" must be a path id, e.g. \"loa:martial\"");
            }

            if (_xp <= 0 && !args.HasErrors)
            {
                args.Error("xp must be above 0");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Paths == null)
            {
                return EffectResult.Skipped("paths are not set up in this context");
            }

            if (context.Paths.FindPath(_path) == null)
            {
                return EffectResult.Skipped($"there is no path {_path}");
            }

            var added = context.Paths.AddXp(_path, _xp);
            return added > 0f
                ? EffectResult.Done($"{_path} +{added.ToString("0.#", CultureInfo.InvariantCulture)} XP, now level {context.Paths.LevelOf(_path)}")
                : EffectResult.Skipped($"{_path} gained no XP (Paths off, or at the top level)");
        }
    }

    /// <summary>
    /// Gives free perk points, which any path's perks can use.
    /// &lt;Effect type="add_perk_point" value="1"/&gt;
    /// </summary>
    [LoaEffect("add_perk_point")]
    public sealed class AddPerkPointEffect : IEffect
    {
        private readonly int _value;

        public AddPerkPointEffect(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            if (_value <= 0 && !args.HasErrors)
            {
                args.Error("value must be above 0");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Paths == null)
            {
                return EffectResult.Skipped("paths are not set up in this context");
            }

            var added = context.Paths.AddFreePoints(_value);
            return added > 0
                ? EffectResult.Done($"+{added} free perk point(s), now {context.Paths.State.FreePoints}")
                : EffectResult.Skipped("Paths is switched off");
        }
    }

    /// <summary>
    /// Holds when the adventurer has taken a perk.
    /// &lt;Condition type="has_perk" perk="loa:martial_vanguard_3"/&gt;
    /// </summary>
    [LoaCondition("has_perk")]
    public sealed class HasPerkCondition : ICondition
    {
        private readonly string _perk;

        public HasPerkCondition(ScriptArgs args)
        {
            _perk = args.Require("perk");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Paths == null)
            {
                return ConditionResult.Fail("paths are not set up in this context");
            }

            var has = context.Paths.Enabled && context.Paths.HasPerk(_perk);
            return ConditionResult.Of(has, $"the adventurer {(has ? "has" : "lacks")} the perk {_perk}");
        }
    }

    /// <summary>
    /// Holds when a path is at least this level.
    /// &lt;Condition type="path_level_at_least" path="loa:wanderer" value="5"/&gt;
    /// </summary>
    [LoaCondition("path_level_at_least")]
    public sealed class PathLevelAtLeastCondition : ICondition
    {
        private readonly string _path;
        private readonly int _value;

        public PathLevelAtLeastCondition(ScriptArgs args)
        {
            _path = args.Require("path");
            _value = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Paths == null)
            {
                return ConditionResult.Fail("paths are not set up in this context");
            }

            var level = context.Paths.Enabled ? context.Paths.LevelOf(_path) : 0;
            return ConditionResult.Of(level >= _value, $"{_path} is level {level}, needs {_value}");
        }
    }
}
