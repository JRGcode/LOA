using System;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Traits
{
    [LoaEffect("record_trait_deed")]
    public sealed class RecordTraitDeedEffect : IEffect, IDescribedScript
    {
        private readonly string _deed;
        private readonly string? _distinctFrom;

        public RecordTraitDeedEffect(ScriptArgs args)
        {
            _deed = args.Require("value");
            _distinctFrom = args.Optional("distinctFrom");
            if (!ScopeNames.IsValid(_deed))
            {
                args.Error("value must be a deed name");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var target = context.TryGetSettlement(null, out var settlement, out _) ? settlement
                : FormattableString.Invariant($"{context.SourceId}:{System.Math.Floor(context.Clock.Now / 30)}");
            return context.LeveledTraits?.RecordDeed(_deed, target, context.Clock.Now, _distinctFrom) == true
                ? EffectResult.Done("recorded a trait deed") : EffectResult.Skipped("trait deed already recorded or unavailable");
        }

        public ScriptLine? Describe(ScriptContext context) => context.LeveledTraits?.Enabled == true
            ? new ScriptLine("{=loa_fx_trait_deed}May advance a mystery trait", true) : null;
    }

    [LoaCondition("trait_deed_at_least")]
    public sealed class TraitDeedAtLeastCondition : ICondition
    {
        private readonly string _trait;
        private readonly string _deed;
        private readonly int _count;

        public TraitDeedAtLeastCondition(ScriptArgs args)
        {
            _trait = LeveledTraitAtLeastCondition.ReadTrait(args);
            _deed = args.Require("deed");
            _count = args.RequireInt("value");
            if (!ScopeNames.IsValid(_deed) || _count < 1)
            {
                args.Error("a deed name and a positive value are required");
            }
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.LeveledTraits?.Enabled == true && context.LeveledTraits.DeedCount(_trait, _deed) >= _count,
            "requires more evidence of the specified deed");
    }

    [LoaCondition("settlement_matches_player_culture")]
    public sealed class SettlementMatchesPlayerCultureCondition : ICondition
    {
        private readonly string _scope;

        public SettlementMatchesPlayerCultureCondition(ScriptArgs args) => _scope = args.SettlementScope();

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetSettlement(_scope, out var town, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var culture = context.Settlements?.TownCultureId(town);
            return ConditionResult.Of(culture != null && context.World.MainHeroId is string player &&
                culture == context.World.GetCultureId(player), "requires a town of your culture");
        }
    }

    [LoaEffect("renounce_leveled_trait")]
    public sealed class RenounceLeveledTraitEffect : IEffect, IDescribedScript
    {
        private readonly string _trait;

        public RenounceLeveledTraitEffect(ScriptArgs args) => _trait = LeveledTraitAtLeastCondition.ReadTrait(args);

        public EffectResult Apply(ScriptContext context) => context.LeveledTraits?.Renounce(_trait) == true
            ? EffectResult.Done("renounced trait and reset its progress") : EffectResult.Skipped("trait unavailable");

        public ScriptLine? Describe(ScriptContext context) => context.LeveledTraits?.Find(_trait) is LeveledTraitTemplate template
            ? new ScriptLine("{=loa_fx_trait_renounce}Lose {TRAIT} and its accumulated progress", false, ("TRAIT", template.Name)) : null;
    }
}
