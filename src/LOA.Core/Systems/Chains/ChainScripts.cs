using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Chains
{
    [LoaCondition("chain_available")]
    public sealed class ChainAvailableCondition : ICondition, IDescribedScript
    {
        private readonly string _chain;

        public ChainAvailableCondition(ScriptArgs args)
        {
            _chain = args.Require("chain");
            if (ContentIds.IsValid(_chain))
            {
                args.Reference(ScriptReferenceKind.Chain, _chain);
            }
            else
            {
                args.Error("chain must be a content id");
            }
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.ChainsEnabled && context.Chains?.Exists(_chain) == true && !context.Chains.IsRunning(_chain), $"chain {_chain} is unavailable");

        public ScriptLine Describe(ScriptContext context) => new ScriptLine("{=loa_cond_chain_available}Requires the story to be enabled and available", false);
    }
    internal static class ChainArgsCheck
    {
        public static string Chain(ScriptArgs args)
        {
            var chain = args.Require("chain");
            if (chain.Length > 0 && !ContentIds.IsValid(chain))
            {
                args.Error($"chain=\"{chain}\" must be a chain id, e.g. \"loa:oathbreakers_debt\"");
            }
            else if (chain.Length > 0)
            {
                args.Reference(ScriptReferenceKind.Chain, chain);
            }

            return chain;
        }
    }

    /// <summary>
    /// Starts a chain, carrying this script's scopes into it (C17). A chain that is running, or has run and isn't
    /// repeatable, doesn't start again. &lt;Effect type="start_chain" chain="loa:oathbreakers_debt"/&gt;
    /// </summary>
    [LoaEffect("start_chain")]
    public sealed class StartChainEffect : IEffect
    {
        private readonly string _chain;

        public StartChainEffect(ScriptArgs args)
        {
            _chain = ChainArgsCheck.Chain(args);
        }

        public string ChainId => _chain;

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Chains == null)
            {
                return EffectResult.Skipped("chains are not set up in this context");
            }

            return context.Chains.Start(_chain, context, out var reason)
                ? EffectResult.Done($"started {_chain}")
                : EffectResult.Skipped($"could not start {_chain}: {reason}");
        }
    }

    /// <summary>The chain is running now (C17). &lt;Condition type="chain_active" chain="loa:oathbreakers_debt"/&gt;</summary>
    [LoaCondition("chain_active")]
    public sealed class ChainActiveCondition : ICondition
    {
        private readonly string _chain;

        public ChainActiveCondition(ScriptArgs args)
        {
            _chain = ChainArgsCheck.Chain(args);
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Chains == null)
            {
                return ConditionResult.Fail("chains are not set up in this context");
            }

            return ConditionResult.Of(context.Chains.IsRunning(_chain), $"{_chain} is not running");
        }
    }

    /// <summary>
    /// The chain has ended, with any result or just this one: an ending stage's id, or expired, failed or stopped (C17).
    /// &lt;Condition type="chain_ended" chain="loa:oathbreakers_debt" [result="paid_in_full"]/&gt;
    /// </summary>
    [LoaCondition("chain_ended")]
    public sealed class ChainEndedCondition : ICondition
    {
        private readonly string _chain;
        private readonly string? _result;

        public ChainEndedCondition(ScriptArgs args)
        {
            _chain = ChainArgsCheck.Chain(args);
            _result = args.Optional("result");
            if (_result != null && _result.Length == 0)
            {
                args.Error("result must name an ending stage, or expired, failed or stopped. Leave it out for any result");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Chains == null)
            {
                return ConditionResult.Fail("chains are not set up in this context");
            }

            var ended = context.Chains.EndedWith(_chain);
            if (ended == null)
            {
                return ConditionResult.Fail($"{_chain} has not ended");
            }

            return ConditionResult.Of(_result == null || ended == _result, $"{_chain} ended with {ended}, not {_result}");
        }
    }
}
