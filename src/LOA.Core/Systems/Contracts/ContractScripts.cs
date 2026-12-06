using System;
using LOA.Services.Scripting;

namespace LOA.Systems.Contracts
{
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
