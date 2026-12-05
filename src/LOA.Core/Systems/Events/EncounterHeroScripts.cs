using System;
using System.Globalization;
using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    [LoaCondition("can_recruit_wanderer")]
    public sealed class CanRecruitWandererCondition : ICondition, IDescribedScript
    {
        private readonly string? _scope;
        private readonly bool _paid;

        public CanRecruitWandererCondition(ScriptArgs args)
        {
            _scope = args.Scope();
            _paid = RecruitWandererEffect.ReadPaid(args);
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var price = (context.Heroes as IEncounterHeroWorld)?.WandererHirePrice(hero);
            if (price == null)
            {
                return ConditionResult.Fail("the wanderer is unavailable or there is no companion slot");
            }

            var affordable = !_paid || (context.World.MainHeroId is string player && context.World.GetGold(player) >= price.Value);
            return ConditionResult.Of(affordable, "the player cannot afford the hiring fee");
        }

        public ScriptLine Describe(ScriptContext context)
        {
            if (_paid && context.TryGetHero(_scope, out var hero, out _)
                && (context.Heroes as IEncounterHeroWorld)?.WandererHirePrice(hero) is int price)
            {
                return new ScriptLine("{=loa_cond_wanderer_price}Needs {PRICE} denars and a free companion slot", false,
                    ("PRICE", price.ToString(CultureInfo.InvariantCulture)));
            }

            return new ScriptLine("{=loa_cond_wanderer_available}Needs an available wanderer and a free companion slot", false);
        }
    }

    [LoaEffect("recruit_wanderer")]
    public sealed class RecruitWandererEffect : IEffect, IDescribedScript
    {
        private readonly string? _scope;
        private readonly bool _paid;

        public RecruitWandererEffect(ScriptArgs args)
        {
            _scope = args.Scope();
            _paid = ReadPaid(args);
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return (context.Heroes as IEncounterHeroWorld)?.RecruitWanderer(hero, _paid) == true
                ? EffectResult.Done($"recruited {hero}") : EffectResult.Skipped("wanderer is no longer recruitable");
        }

        public ScriptLine Describe(ScriptContext context)
        {
            if (_paid && context.TryGetHero(_scope, out var hero, out _)
                && (context.Heroes as IEncounterHeroWorld)?.WandererHirePrice(hero) is int price)
            {
                return new ScriptLine("{=loa_fx_recruit_wanderer_paid}Recruit the wanderer for {PRICE} denars", true,
                    ("PRICE", price.ToString(CultureInfo.InvariantCulture)));
            }

            return new ScriptLine("{=loa_fx_recruit_wanderer}Recruit the wanderer", true);
        }

        internal static bool ReadPaid(ScriptArgs args)
        {
            var value = args.Optional("value");
            if (value != null && value != "paid" && value != "free")
            {
                args.Error("value must be paid or free");
            }

            return value == "paid";
        }
    }

    [LoaEffect("wound_companion")]
    public sealed class WoundCompanionEffect : IEffect, IDescribedScript
    {
        private readonly string _scope;

        public WoundCompanionEffect(ScriptArgs args)
        {
            _scope = args.Scope() ?? string.Empty;
            if (_scope.Length == 0)
            {
                args.Error("needs a companion scope");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return (context.Heroes as IEncounterHeroWorld)?.WoundPartyCompanion(hero) == true
                ? EffectResult.Done($"wounded {hero}") : EffectResult.Skipped("companion is no longer with the party");
        }

        public ScriptLine Describe(ScriptContext context) => new ScriptLine("{=loa_fx_wound_companion}{HERO} is wounded", false, ("HERO", "@scope:" + _scope));
    }
}
