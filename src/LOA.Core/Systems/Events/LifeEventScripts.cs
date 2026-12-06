using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    [LoaCondition("player_family")]
    public sealed class PlayerFamilyCondition : ICondition
    {
        private readonly string? _scope;

        public PlayerFamilyCondition(ScriptArgs args) => _scope = args.Scope();

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            return ConditionResult.Of(context.Heroes is IHeroFamilyWorld family && family.IsFamilyOfPlayer(hero),
                $"{hero} is not close family of the player");
        }
    }

    [LoaCondition("hero_age_between")]
    public sealed class HeroAgeBetweenCondition : ICondition
    {
        private readonly string? _scope;
        private readonly int _min;
        private readonly int _max;

        public HeroAgeBetweenCondition(ScriptArgs args)
        {
            _scope = args.Scope();
            _min = args.RequireInt("minAge");
            _max = args.RequireInt("maxAge");
            if (_min < 0 || _max < _min)
            {
                args.Error("hero_age_between needs 0 <= minAge <= maxAge");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var age = (context.Heroes as IHeroAgeWorld)?.AgeInYears(hero);
            return ConditionResult.Of(age.HasValue && age.Value >= _min && age.Value <= _max,
                $"{hero} must be aged {_min} to {_max}");
        }
    }

    [LoaEffect("shift_trait_level")]
    public sealed class ShiftTraitLevelEffect : IEffect, IDescribedScript
    {
        private readonly string _trait;
        private readonly int _direction;

        public ShiftTraitLevelEffect(ScriptArgs args)
        {
            _trait = EventArgsCheck.Trait(args);
            _direction = args.RequireInt("value");
            if (_direction != -1 && _direction != 1)
            {
                args.Error("shift_trait_level value must be -1 or 1");
            }
        }

        public EffectResult Apply(ScriptContext context) => context.Heroes is IHeroTraitWorld traits
            && traits.ShiftPlayerTraitLevel(_trait, _direction)
                ? EffectResult.Done($"{_trait} level {ScriptLine.Signed(_direction)}")
                : EffectResult.Skipped($"{_trait} level could not move");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_trait_shift}{TRAIT} level {VALUE}, within trait limits", _direction > 0,
                ("TRAIT", "@trait:" + _trait), ("VALUE", ScriptLine.Signed(_direction)));
    }
}
