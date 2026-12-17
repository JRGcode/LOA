using System;
using System.Globalization;
using LOA.Services.Scripting;
using LOA.State;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// Holds when the player has finished at least value contracts for lords of a culture (ContractState.LordContracts).
    /// &lt;Condition type="lord_contracts_at_least" culture="vlandia" value="10"/&gt;
    /// </summary>
    [LoaCondition("lord_contracts_at_least")]
    public sealed class LordContractsAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly string _culture;
        private readonly int _required;

        public LordContractsAtLeastCondition(ScriptArgs args)
        {
            _culture = BandUnlocks.NormalizeCulture(args.Require("culture"));
            _required = args.RequireInt("value");
            if (_required <= 0 && !args.HasErrors)
            {
                args.Error("value must be a positive number of lord contracts");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var done = Done(context);
            return ConditionResult.Of(done >= _required, $"{done} of {_required} lord contracts for {_culture}");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            "{=loa_cond_lord_contracts_at_least}Contracts for {CULTURE} lords: {DONE} / {REQUIRED}", false,
            ("CULTURE", "@culture:" + _culture),
            ("DONE", Done(context).ToString(CultureInfo.InvariantCulture)),
            ("REQUIRED", _required.ToString(CultureInfo.InvariantCulture)));

        private int Done(ScriptContext context) => context.ContractProgress?.LordContracts(_culture) ?? 0;
    }

    /// <summary>
    /// Opens every recruitable band of a culture to camp recruitment, as if it were the hero's own culture. The
    /// Barracks tents still set the highest tier.
    /// &lt;Effect type="unlock_culture_bands" culture="vlandia"/&gt;
    /// </summary>
    [LoaEffect("unlock_culture_bands")]
    public sealed class UnlockCultureBandsEffect : IEffect, IDescribedScript
    {
        private readonly string _culture;

        public UnlockCultureBandsEffect(ScriptArgs args)
        {
            _culture = BandUnlocks.NormalizeCulture(args.Require("culture"));
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.BandUnlocks == null)
            {
                return EffectResult.Skipped("bands are not set up in this context");
            }

            return context.BandUnlocks.UnlockCulture(_culture)
                ? EffectResult.Done($"unlocked the {_culture} bands")
                : EffectResult.Done($"the {_culture} bands were already unlocked");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            "{=loa_fx_culture_bands}Your camp can recruit {CULTURE} bands of every tier your Barracks tents allow", true,
            ("CULTURE", "@culture:" + _culture));
    }

    /// <summary>
    /// Holds when the player's relation with the leader of a clan is at least value. A clan that is gone, or has no
    /// living leader, fails it.
    /// &lt;Condition type="clan_relation_at_least" clan="clan:ghilman" value="90"/&gt;
    /// </summary>
    [LoaCondition("clan_relation_at_least")]
    public sealed class ClanRelationAtLeastCondition : ICondition, IDescribedScript
    {
        private const string Prefix = "clan:";
        private readonly string _clan;
        private readonly int _required;

        public ClanRelationAtLeastCondition(ScriptArgs args)
        {
            var clan = args.Require("clan").Trim();
            _clan = clan.StartsWith(Prefix, StringComparison.Ordinal) ? clan.Substring(Prefix.Length) : clan;
            _required = args.RequireInt("value");
            if ((_required < -100 || _required > 100) && !args.HasErrors)
            {
                args.Error("value must be a relation from -100 to 100");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var relation = Relation(context);
            return relation == null
                ? ConditionResult.Fail($"clan {_clan} has no leader to ask")
                : ConditionResult.Of(relation.Value >= _required, $"relation with the {_clan} leader is {relation.Value}, not {_required}");
        }

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            "{=loa_cond_clan_relation_at_least}Relation with the leader of {CLAN}: {RELATION} / {REQUIRED}", false,
            ("CLAN", "@clan:" + _clan),
            ("RELATION", (Relation(context) ?? 0).ToString(CultureInfo.InvariantCulture)),
            ("REQUIRED", _required.ToString(CultureInfo.InvariantCulture)));

        private int? Relation(ScriptContext context) =>
            context.Heroes is IClanLeaderWorld clans && clans.ClanLeaderId(_clan) is string leader
                ? context.Heroes.GetRelationWithPlayer(leader)
                : (int?)null;
    }
}
