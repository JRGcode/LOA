using System;

namespace LOA.Services.Scripting.Builtins
{
    /// <summary>
    /// Who a settlement owner script means: a hero by scope (the player when none is given), a clan by id, or the
    /// company a named NPC adventurer leads. Give at most one of scope, clan and adventurer.
    /// </summary>
    internal sealed class SettlementOwnerTarget
    {
        private const string ClanPrefix = "clan:";

        private readonly Kind _kind;
        private readonly string _id;

        private SettlementOwnerTarget(Kind kind, string id)
        {
            _kind = kind;
            _id = id;
        }

        private enum Kind
        {
            Hero,
            Clan,
            Adventurer,
        }

        /// <summary>True when the target is the player: no scope, clan or adventurer, or scope="root".</summary>
        public bool IsPlayer => _kind == Kind.Hero && _id == ScriptContext.Root;

        public static SettlementOwnerTarget Parse(ScriptArgs args)
        {
            var scope = args.Optional("scope");
            var clan = args.Optional("clan");
            var adventurer = args.Optional("adventurer");
            var given = (scope != null ? 1 : 0) + (clan != null ? 1 : 0) + (adventurer != null ? 1 : 0);
            if (given > 1)
            {
                args.Error("give only one of scope, clan or adventurer");
            }

            if (clan != null)
            {
                var id = clan.StartsWith(ClanPrefix, StringComparison.Ordinal) ? clan.Substring(ClanPrefix.Length) : clan;
                if (id.Length == 0)
                {
                    args.Error("clan is empty");
                }

                return new SettlementOwnerTarget(Kind.Clan, id);
            }

            if (adventurer != null)
            {
                return new SettlementOwnerTarget(Kind.Adventurer, adventurer);
            }

            return new SettlementOwnerTarget(Kind.Hero, ScriptContext.NormalizeScopeName(scope));
        }

        /// <summary>The hero to hand a settlement to: the scoped hero, the clan's leader or the company's leader.</summary>
        public bool TryResolveHero(ScriptContext context, out string heroId, out string reason)
        {
            heroId = string.Empty;
            switch (_kind)
            {
                case Kind.Clan:
                    var leader = context.Settlements?.ClanLeaderId(_id);
                    if (leader == null)
                    {
                        reason = $"clan \"{_id}\" doesn't exist, is gone or has no leader";
                        return false;
                    }

                    heroId = leader;
                    reason = string.Empty;
                    return true;
                case Kind.Adventurer:
                    if (!TryFindCompany(context, out var heroOfCompany, out _, out reason))
                    {
                        return false;
                    }

                    heroId = heroOfCompany;
                    return true;
                default:
                    return context.TryGetHero(_id, out heroId, out reason);
            }
        }

        /// <summary>The clan the target means: the scoped hero's clan, the clan itself or the company's clan.</summary>
        public bool TryResolveClan(ScriptContext context, out string clanId, out string reason)
        {
            clanId = string.Empty;
            switch (_kind)
            {
                case Kind.Clan:
                    clanId = _id;
                    reason = string.Empty;
                    return true;
                case Kind.Adventurer:
                    return TryFindCompany(context, out _, out clanId, out reason);
                default:
                    if (!context.TryGetHero(_id, out var hero, out reason))
                    {
                        return false;
                    }

                    var clan = context.World.GetClanId(hero);
                    if (clan == null)
                    {
                        reason = $"{hero} has no clan";
                        return false;
                    }

                    clanId = clan;
                    return true;
            }
        }

        /// <summary>
        /// The value for a tooltip line, which ScriptLineText looks up when it shows it: the hero in the scope, the clan,
        /// or the named adventurer's company.
        /// </summary>
        public string Describe() => _kind switch
        {
            Kind.Clan => "@clan:" + _id,
            Kind.Adventurer => "@company:" + _id,
            _ => "@scope:" + _id,
        };

        private bool TryFindCompany(ScriptContext context, out string heroId, out string clanId, out string reason)
        {
            heroId = string.Empty;
            clanId = string.Empty;
            if (context.NpcAdventurers == null)
            {
                reason = "NPC adventurers are not set up in this context";
                return false;
            }

            var company = context.NpcAdventurers.FindNamed(_id);
            if (company == null)
            {
                reason = $"{_id} leads no company now";
                return false;
            }

            heroId = company.HeroId;
            clanId = company.ClanId;
            reason = string.Empty;
            return true;
        }
    }

    /// <summary>
    /// A town or castle is held by the clan of the hero in the scope (the player if none), a clan, or a named NPC
    /// adventurer's company. Give at most one of scope, clan and adventurer.
    /// &lt;Condition type="settlement_owner_is" settlement="tyal" adventurer="loa:ragna_grey_pelt"/&gt;
    /// </summary>
    [LoaCondition("settlement_owner_is")]
    public sealed class SettlementOwnerIsCondition : ICondition, IDescribedScript, IDescribedNegation
    {
        private readonly string _settlement;
        private readonly SettlementOwnerTarget _owner;

        public SettlementOwnerIsCondition(ScriptArgs args)
        {
            _settlement = args.SettlementScope();
            _owner = SettlementOwnerTarget.Parse(args);
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var owner = context.Settlements!.OwnerClanId(id);
            if (owner == null)
            {
                return ConditionResult.Fail($"{id} is not a town or castle");
            }

            if (!_owner.TryResolveClan(context, out var clan, out reason))
            {
                return ConditionResult.Fail(reason);
            }

            return ConditionResult.Of(owner == clan, $"{id} is held by {owner}, not {clan}");
        }

        public ScriptLine Describe(ScriptContext context) => _owner.IsPlayer
            ? new ScriptLine("{=loa_cond_settlement_owner_player}Needs {TOWN} to be yours", false, ("TOWN", "@town:" + _settlement))
            : new ScriptLine("{=loa_cond_settlement_owner}Needs {TOWN} held by {OWNER}", false, ("TOWN", "@town:" + _settlement), ("OWNER", _owner.Describe()));

        public ScriptLine DescribeNegation() => _owner.IsPlayer
            ? new ScriptLine("{=loa_cond_settlement_owner_not_player}Needs {TOWN} not to be yours", false, ("TOWN", "@town:" + _settlement))
            : new ScriptLine("{=loa_cond_settlement_owner_not}Needs {TOWN} not held by {OWNER}", false, ("TOWN", "@town:" + _settlement), ("OWNER", _owner.Describe()));
    }

    /// <summary>
    /// Hands a town or castle, with its villages, to the clan of the hero in the scope (the player if none), to a clan's
    /// leader, or to a named NPC adventurer's company. Skipped for a village, a hero with no clan, a clan or company
    /// that isn't there, a settlement the new owner already holds, or one under siege.
    /// &lt;Effect type="change_settlement_owner" settlement="tyal" [scope="jarl" | clan="clan:clan_s_1" | adventurer="loa:ragna_grey_pelt"]/&gt;
    /// </summary>
    [LoaEffect("change_settlement_owner")]
    public sealed class ChangeSettlementOwnerEffect : IEffect, IDescribedScript
    {
        private readonly string _settlement;
        private readonly SettlementOwnerTarget _owner;

        public ChangeSettlementOwnerEffect(ScriptArgs args)
        {
            _settlement = args.SettlementScope();
            _owner = SettlementOwnerTarget.Parse(args);
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var before = context.Settlements!.OwnerClanId(id);
            if (before == null)
            {
                return EffectResult.Skipped($"{id} is not a town or castle, so it has no owner of its own");
            }

            if (!_owner.TryResolveHero(context, out var hero, out reason))
            {
                return EffectResult.Skipped(reason);
            }

            if (!context.Settlements.ChangeOwner(id, hero, out reason))
            {
                return EffectResult.Skipped(reason);
            }

            return EffectResult.Done($"{id} passed from {before} to {context.Settlements.OwnerClanId(id) ?? "?"} ({hero})");
        }

        public ScriptLine Describe(ScriptContext context) => _owner.IsPlayer
            ? new ScriptLine("{=loa_fx_settlement_owner_player}{TOWN} becomes yours", true, ("TOWN", "@town:" + _settlement))
            : new ScriptLine("{=loa_fx_settlement_owner}{TOWN} passes to {OWNER}", false, ("TOWN", "@town:" + _settlement), ("OWNER", _owner.Describe()));
    }
}
