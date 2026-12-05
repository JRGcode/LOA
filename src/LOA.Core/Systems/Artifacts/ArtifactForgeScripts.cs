using System;
using System.Globalization;
using System.Linq;
using LOA.Services.Scripting;

namespace LOA.Systems.Artifacts
{
    [LoaCondition("artifact_forge")]
    public sealed class ArtifactForgeCondition : ICondition, IDescribedScript
    {
        private readonly string _state;

        public ArtifactForgeCondition(ScriptArgs args)
        {
            _state = args.Require("value");
            if (_state != "offer" && _state != "workshop" && _state != "pending" && _state != "ready")
            {
                args.Error("value must be offer, workshop, pending or ready");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var forge = context.Forge;
            var passed = _state switch
            {
                "offer" => forge?.Quotes().Count > 0,
                "workshop" => forge != null && forge.Town != null && forge.Quotes().Any(quote => quote.Cost <= forge.Gold),
                "pending" => forge?.Pending != null && context.Artifacts?.Enabled == true,
                "ready" => forge?.ReadyHere == true,
                _ => false,
            };
            return ConditionResult.Of(passed, $"forge is not {_state}");
        }

        public ScriptLine Describe(ScriptContext context)
        {
            if (_state == "ready" && context.Forge is ArtifactForgeService forge && forge.PendingTown is string town)
            {
                return forge.DaysLeft > 0
                    ? new ScriptLine("{=loa_cond_forge_wait}Return to {TOWN} in {DAYS} days", false,
                        ("TOWN", town), ("DAYS", forge.DaysLeft.ToString(CultureInfo.InvariantCulture)))
                    : new ScriptLine("{=loa_cond_forge_return}Collect from the smith in {TOWN}", false, ("TOWN", town));
            }

            return new ScriptLine("{=loa_cond_forge_workshop}Visit a town with enough denars for an eligible piece", false);
        }
    }

    [LoaEffect("artifact_forge")]
    public sealed class ArtifactForgeEffect : IEffect, IDescribedScript
    {
        private readonly bool _collect;

        public ArtifactForgeEffect(ScriptArgs args)
        {
            var value = args.Require("value");
            _collect = value == "collect";
            if (!_collect && value != "order")
            {
                args.Error("value must be order or collect");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var forge = context.Forge;
            var ok = _collect ? forge?.Collect() : forge?.OpenPicker();
            return ok == true ? EffectResult.Done(_collect ? "collected smith's order" : "opened smith's order picker")
                : EffectResult.Skipped("smith's order unavailable");
        }

        public ScriptLine Describe(ScriptContext context)
        {
            if (_collect)
            {
                return new ScriptLine("{=loa_fx_forge_collect}Receive {ITEM} in the party inventory", true,
                    ("ITEM", context.Forge?.PendingItem ?? "{=loa_forge_finished_equipment}the finished equipment"));
            }

            return new ScriptLine("{=loa_fx_forge_quote}The smith quotes gold and time for each design before you pay", false, isCost: true);
        }
    }
}
