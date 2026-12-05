using System;

namespace LOA.Services.Scripting.Builtins
{
    /// <summary>
    /// The scoped hero's clan is an adventurer company. &lt;Condition type="is_adventurer" [scope=".."]/&gt;
    /// </summary>
    [LoaCondition("is_adventurer")]
    public sealed class IsAdventurerCondition : ICondition
    {
        private readonly string? _scope;

        public IsAdventurerCondition(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var clan = context.World.GetClanId(hero);
            return ConditionResult.Of(context.Adventurers.IsAdventurer(clan), clan == null
                ? $"{hero} has no clan"
                : $"{hero}'s clan {clan} is not an adventurer company");
        }
    }

    /// <summary>The scoped hero has at least this much gold. &lt;Condition type="gold_at_least" value="500" [scope=".."]/&gt;</summary>
    [LoaCondition("gold_at_least")]
    public sealed class GoldAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;
        private readonly string? _scope;

        public GoldAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var gold = context.World.GetGold(hero);
            return ConditionResult.Of(gold >= _value, $"{hero} has {gold} gold, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_gold}Needs {VALUE} gold", false, ("VALUE", _value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// The scoped hero's skill is at least this value. Skill ids are the game's, e.g. "Leadership".
    /// &lt;Condition type="skill_at_least" skill="Leadership" value="50" [scope=".."]/&gt;
    /// </summary>
    [LoaCondition("skill_at_least")]
    public sealed class SkillAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly string _skill;
        private readonly int _value;
        private readonly string? _scope;

        public SkillAtLeastCondition(ScriptArgs args)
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

            if (!context.World.TryGetSkill(hero, _skill, out var value))
            {
                return ConditionResult.Fail($"there is no skill \"{_skill}\" in this game");
            }

            return ConditionResult.Of(value >= _value, $"{hero} has {_skill} {value}, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_skill}Needs {SKILL} {VALUE}", false, ("SKILL", "@skill:" + _skill), ("VALUE", _value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// The scoped hero's culture. Takes "vlandia" or "culture:vlandia".
    /// &lt;Condition type="culture_is" value="vlandia" [scope=".."]/&gt;
    /// </summary>
    [LoaCondition("culture_is")]
    public sealed class CultureIsCondition : ICondition
    {
        private const string Prefix = "culture:";
        private readonly string _culture;
        private readonly string? _scope;

        public CultureIsCondition(ScriptArgs args)
        {
            var value = args.Require("value");
            _culture = value.StartsWith(Prefix, StringComparison.Ordinal) ? value.Substring(Prefix.Length) : value;
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var culture = context.World.GetCultureId(hero);
            return ConditionResult.Of(string.Equals(culture, _culture, StringComparison.Ordinal), $"{hero}'s culture is {culture ?? "none"}, not {_culture}");
        }
    }

    /// <summary>
    /// Batch 2 note 7: true for a few days out of every so many, so a decision or event can be rare without saved
    /// state. Each source (the decision or event's id) opens on its own days, from a stable hash of its id.
    /// &lt;Condition type="rare_window" every="90" days="7"/&gt;
    /// </summary>
    [LoaCondition("rare_window")]
    public sealed class RareWindowCondition : ICondition
    {
        private readonly int _every;
        private readonly int _days;

        public RareWindowCondition(ScriptArgs args)
        {
            _every = Math.Max(1, args.RequireInt("every"));
            _days = Math.Max(1, Math.Min(_every, args.RequireInt("days")));
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var day = (long)Math.Floor(context.Clock.Now) + Offset(context.SourceId);
            var place = (int)(((day % _every) + _every) % _every);
            return ConditionResult.Of(place < _days, $"opens {_days} day(s) in every {_every}; {_every - place} day(s) until it opens again");
        }

        /// <summary>FNV-1a over the id, so the offset is the same on every machine and every load.</summary>
        internal static long Offset(string? id)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (var c in id ?? string.Empty)
                {
                    hash = (hash ^ c) * 16777619;
                }

                return hash % 100000;
            }
        }
    }
}
