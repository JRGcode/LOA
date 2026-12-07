using System;
using LOA.Services.Scripting;

namespace LOA.Systems.Contracts
{
    [LoaEffect("contract_action")]
    public sealed class ContractActionEffect : IEffect, IDescribedScript
    {
        private readonly string _action;

        public ContractActionEffect(ScriptArgs args)
        {
            _action = args.Require("value");
            if (_action != "start_pursuit" && _action != "fight_pursuit" && _action != "collect_stop" && _action != "retry_stop" && _action != "learn_villa_entrance")
            {
                args.Error("value must be start_pursuit, fight_pursuit, collect_stop, retry_stop or learn_villa_entrance");
            }
        }

        public EffectResult Apply(ScriptContext context) => context.SpawnOwner != null
            && context.ContractAction?.Invoke(context.SpawnOwner, _action) == true
            ? EffectResult.Done(_action) : EffectResult.Skipped("the contract action is no longer available");

        public ScriptLine Describe(ScriptContext context) => _action switch
        {
            "start_pursuit" => new ScriptLine("{=loa_contract_start_pursuit_effect}Bounty hunters begin following your company", false),
            "fight_pursuit" => new ScriptLine("{=loa_contract_fight_pursuit_effect}Face the bounty hunters in battle", false),
            "learn_villa_entrance" => new ScriptLine("{=loa_hostage_villa_revealed}Unlock the stealth mission from the village menu", true),
            "retry_stop" => new ScriptLine("{=loa_contract_retry_stop_effect}Try again later", false),
            _ => new ScriptLine("{=loa_contract_collect_stop_effect}Collect this town's keepsake", true),
        };
    }

    /// <summary>
    /// Wins or loses the contract whose follow-up event is running: how a task contract's dilemma settles it. Outside
    /// a contract's event it does nothing.
    /// &lt;Effect type="end_contract" outcome="success|failure|cancel"/&gt;
    /// </summary>
    [LoaEffect("end_contract")]
    public sealed class EndContractEffect : IEffect, IDescribedScript
    {
        private readonly ContractOutcome _outcome;

        public EndContractEffect(ScriptArgs args)
        {
            var outcome = args.Require("outcome");
            switch (outcome)
            {
                case "success":
                    _outcome = ContractOutcome.Succeeded;
                    break;
                case "failure":
                    _outcome = ContractOutcome.Failed;
                    break;
                case "cancel":
                    _outcome = ContractOutcome.Cancelled;
                    break;
                default:
                    args.Error($"outcome=\"{outcome}\" must be success, failure or cancel");
                    break;
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var owner = context.SpawnOwner;
            if (owner == null || !owner.StartsWith(ContractService.SpawnOwnerPrefix, StringComparison.Ordinal))
            {
                return EffectResult.Skipped("this event was not started by a contract");
            }

            if (context.EndContract == null)
            {
                return EffectResult.Skipped("contracts are not set up in this context");
            }

            var contractId = owner.Substring(ContractService.SpawnOwnerPrefix.Length);
            return context.EndContract(contractId, _outcome)
                ? EffectResult.Done($"{contractId}: {_outcome}")
                : EffectResult.Skipped($"{contractId} has already ended");
        }

        public ScriptLine Describe(ScriptContext context) => _outcome switch
        {
            ContractOutcome.Succeeded => new ScriptLine("{=loa_fx_end_contract_success}The contract is done", true),
            ContractOutcome.Cancelled => new ScriptLine("{=loa_fx_end_contract_cancel}Decline the contract without penalty", false),
            _ => new ScriptLine("{=loa_fx_end_contract_failure}The contract fails", false),
        };
    }
}
