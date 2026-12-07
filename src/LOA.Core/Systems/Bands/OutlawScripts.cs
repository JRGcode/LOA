using LOA.Services;
using LOA.Services.Scripting;

namespace LOA.Systems.Bands
{
    [LoaCondition("criminal_contracts_at_least")]
    public sealed class CriminalContractsAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _required;

        public CriminalContractsAtLeastCondition(ScriptArgs args)
        {
            _required = args.RequireInt("value");
            if (_required <= 0 && !args.HasErrors)
            {
                args.Error("value must be a positive number of criminal contracts");
            }
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.ContractProgress != null && context.ContractProgress.CriminalSucceeded >= _required,
            $"fewer than {_required} successful criminal contracts");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            "{=loa_cond_criminal_contracts_at_least}Successful criminal contracts: {DONE} / {REQUIRED}", false,
            ("DONE", (context.ContractProgress?.CriminalSucceeded ?? 0).ToString()),
            ("REQUIRED", _required.ToString()));
    }

    [LoaEffect("become_outlaw")]
    public sealed class BecomeOutlawEffect : IEffect, IDescribedScript
    {
        public BecomeOutlawEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Flags == null || context.RefreshFactionHostility == null)
            {
                return EffectResult.Skipped("outlaw status is unavailable");
            }

            context.Flags.Set(LoaServices.OutlawFlag, context.Clock.Now);
            context.RefreshFactionHostility();
            return EffectResult.Done("the player clan is now outlawed");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            "{=loa_fx_become_outlaw}All factions become hostile. Bandit bands replace culture bands in camp recruitment.", false);
    }
}
