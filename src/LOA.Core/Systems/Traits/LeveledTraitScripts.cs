using System.Globalization;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Traits
{
    [LoaEffect("add_leveled_trait_xp")]
    public sealed class AddLeveledTraitXpEffect : IEffect, IDescribedScript
    {
        private readonly string _trait;
        private readonly int _amount;

        public AddLeveledTraitXpEffect(ScriptArgs args)
        {
            _trait = LeveledTraitAtLeastCondition.ReadTrait(args);
            _amount = args.RequireInt("value");
            if (_amount <= 0)
            {
                args.Error("value must be positive");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var gained = context.LeveledTraits?.AwardXp(_trait, _amount) ?? 0;
            return gained > 0 ? EffectResult.Done($"{_trait} +{gained} XP") : EffectResult.Skipped("leveled trait XP not awarded");
        }

        public ScriptLine? Describe(ScriptContext context) => context.LeveledTraits?.Find(_trait) is LeveledTraitTemplate template
            && context.LeveledTraits.Enabled
            ? new ScriptLine("{=loa_fx_leveled_trait_xp}{TRAIT} XP {VALUE}", true, ("TRAIT", template.Name), ("VALUE", ScriptLine.Signed(_amount)))
            : null;
    }

    [LoaCondition("leveled_trait_at_least")]
    public sealed class LeveledTraitAtLeastCondition : ICondition, IDescribedScript
    {
        public LeveledTraitAtLeastCondition(ScriptArgs args)
        {
            Trait = ReadTrait(args);
            Level = args.RequireInt("value");
            if (Level < 0)
            {
                args.Error("value must be zero or a positive rank");
            }
        }

        public string Trait { get; }
        public int Level { get; }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var service = context.LeveledTraits;
            // Rank 0 asks only that the hero has the trait; a higher rank implies it.
            return ConditionResult.Of(service?.Enabled == true && service.Owns(Trait) && service.LevelOf(Trait) >= Level,
                $"{Trait} rank {Level} is required");
        }

        public ScriptLine Describe(ScriptContext context)
        {
            if (context.LeveledTraits?.Enabled != true)
            {
                return new ScriptLine("{=loa_cond_leveled_traits_enabled}Requires trait progression in Mod Options", false);
            }

            var name = context.LeveledTraits.Find(Trait)?.Name ?? Trait;
            return Level == 0 ? new ScriptLine("{=loa_cond_leveled_trait_owned}Requires the {TRAIT} trait", false, ("TRAIT", name))
                : new ScriptLine("{=loa_cond_leveled_trait_rank}Requires {TRAIT} rank {RANK}", false,
                    ("TRAIT", name), ("RANK", Level.ToString(CultureInfo.InvariantCulture)));
        }

        public static LeveledTraitAtLeastCondition? FindGate(ICondition? condition) => condition switch
        {
            LeveledTraitAtLeastCondition gate when gate.Level > 0 => gate,
            AllCondition all => all.Children.Select(FindGate).FirstOrDefault(gate => gate != null),
            _ => null,
        };

        internal static string ReadTrait(ScriptArgs args)
        {
            var trait = args.Require("trait");
            if (ContentIds.IsValid(trait))
            {
                args.Reference(ScriptReferenceKind.LeveledTrait, trait);
            }
            else if (trait.Length > 0)
            {
                args.Error("trait must be a leveled trait id, e.g. loa:roadwise");
            }

            return trait;
        }
    }
}
