using System.Globalization;
using LOA.Services.Scripting;

namespace LOA.Systems.Landing
{
    /// <summary>
    /// Holds when the Landing switch is on in Mod Options (C24). For a ShowIf, so the realm decisions hide when it is off.
    /// &lt;Condition type="landing_enabled"/&gt;
    /// </summary>
    [LoaCondition("landing_enabled")]
    public sealed class LandingEnabledCondition : ICondition, IDescribedScript
    {
        public LandingEnabledCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.Landing?.Enabled == true, LandingService.Explain(LandingBlock.Off));

        public ScriptLine? Describe(ScriptContext context) => LandingService.Line(LandingBlock.Off);
    }

    /// <summary>
    /// Holds when the player's clan has at least this many towns and castles (C24). Villages don't count.
    /// &lt;Condition type="fiefs_at_least" value="1"/&gt;
    /// </summary>
    [LoaCondition("fiefs_at_least")]
    public sealed class FiefsAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;

        public FiefsAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            if (_value < 0 && !args.HasErrors)
            {
                args.Error("value can't be below 0");
            }
        }

        public int Value => _value;

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Landing == null)
            {
                return ConditionResult.Fail("landing is not set up in this context");
            }

            var fiefs = context.Landing.Realm.FiefCount;
            return ConditionResult.Of(fiefs >= _value, $"the player's clan holds {fiefs} town(s) and castle(s), needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) => _value == 1
            ? new ScriptLine("{=loa_cond_fiefs_one}Needs a town or castle of your own", false)
            : new ScriptLine("{=loa_cond_fiefs}Needs {VALUE} towns or castles of your own", false, ("VALUE", _value.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Holds when the player's clan is at least this tier (C24).
    /// &lt;Condition type="clan_tier_at_least" value="3"/&gt;
    /// </summary>
    [LoaCondition("clan_tier_at_least")]
    public sealed class ClanTierAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;

        public ClanTierAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Landing == null)
            {
                return ConditionResult.Fail("landing is not set up in this context");
            }

            var tier = context.Landing.Realm.ClanTier;
            return ConditionResult.Of(tier >= _value, $"the player's clan is tier {tier}, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_clan_tier}Needs clan tier {VALUE}", false, ("VALUE", _value.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Holds when the player could found a realm now (C24): Landing is on, the clan is an adventurer company that
    /// answers to no liege (a mercenary contract is fine), and the player is free and not in a battle or a siege.
    /// The costs and the fief are separate conditions, so each shows its own line.
    /// &lt;Condition type="can_found_realm"/&gt;
    /// </summary>
    [LoaCondition("can_found_realm")]
    public sealed class CanFoundRealmCondition : ICondition, IDescribedScript
    {
        public CanFoundRealmCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var block = context.Landing?.CanFound() ?? LandingBlock.NoGame;
            return ConditionResult.Of(block == LandingBlock.None, LandingService.Explain(block));
        }

        public ScriptLine? Describe(ScriptContext context) => LandingService.Line(context.Landing?.CanFound() ?? LandingBlock.NoGame);
    }

    /// <summary>
    /// Holds when the player could give up adventuring now: Landing is on, the clan is an adventurer company, and the
    /// player is free and not in a battle or siege. &lt;Condition type="can_give_up_adventuring"/&gt;
    /// </summary>
    [LoaCondition("can_give_up_adventuring")]
    public sealed class CanGiveUpAdventuringCondition : ICondition, IDescribedScript
    {
        public CanGiveUpAdventuringCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var block = context.Landing?.CanFound() ?? LandingBlock.NoGame;
            return ConditionResult.Of(block == LandingBlock.None, LandingService.Explain(block));
        }

        public ScriptLine? Describe(ScriptContext context) => LandingService.Line(context.Landing?.CanFound() ?? LandingBlock.NoGame);
    }

    /// <summary>
    /// The clan stops adventuring and plays the vanilla way, with no realm needed: landed at once, recruiting through
    /// towns and villages, the camp kept at a quarter. &lt;Effect type="give_up_adventuring"/&gt;
    /// </summary>
    [LoaEffect("give_up_adventuring")]
    public sealed class GiveUpAdventuringEffect : IEffect, IDescribedScript
    {
        public GiveUpAdventuringEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Landing?.GiveUpAdventuring() ?? EffectResult.Skipped("landing is not set up in this context");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_give_up_adventuring}Return to the vanilla game. Towns and villages raise men for you again, provisions end and the camp's bonuses ease to a quarter over a month. Abandon your realm takes you back to the road", false);
    }

    /// <summary>
    /// Holds when the player could abandon their realm now (C24): Landing is on, the clan is landed, the player is free
    /// and not in a battle or a siege, and a ruler's kingdom has no votes waiting.
    /// &lt;Condition type="can_abandon_realm"/&gt;
    /// </summary>
    [LoaCondition("can_abandon_realm")]
    public sealed class CanAbandonRealmCondition : ICondition, IDescribedScript
    {
        public CanAbandonRealmCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var block = context.Landing?.CanAbandon() ?? LandingBlock.NoGame;
            return ConditionResult.Of(block == LandingBlock.None, LandingService.Explain(block));
        }

        public ScriptLine? Describe(ScriptContext context) => LandingService.Line(context.Landing?.CanAbandon() ?? LandingBlock.NoGame);
    }

    /// <summary>
    /// Founds a kingdom ruled by the player's clan, which becomes landed, and asks the player to name it (C24). Put the
    /// costs in their own effects and guard them with can_found_realm, since effects after a skipped one still run.
    /// &lt;Effect type="found_realm"/&gt;
    /// </summary>
    [LoaEffect("found_realm")]
    public sealed class FoundRealmEffect : IEffect, IDescribedScript
    {
        public FoundRealmEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Landing?.Found() ?? EffectResult.Skipped("landing is not set up in this context");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_found_realm}Found a kingdom of your own. Your company is landed: towns and villages raise men for you again, and the camp's bonuses ease to a quarter over a month", true);
    }

    /// <summary>
    /// Gives up the player's throne, kingdom and every town and castle; men not in a band leave, and the clan is an
    /// adventurer company again (C24). Artifacts, bands and companions are kept.
    /// &lt;Effect type="abandon_realm"/&gt;
    /// </summary>
    [LoaEffect("abandon_realm")]
    public sealed class AbandonRealmEffect : IEffect, IDescribedScript
    {
        public AbandonRealmEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Landing?.AskToAbandon() ?? EffectResult.Skipped("landing is not set up in this context");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_abandon_realm}Choose who takes your realm, then give up your lands and titles and take to the road. Men not in a band leave; artifacts, bands and companions stay", false);
    }

    /// <summary>
    /// Holds when the player could swear fealty now to the kingdom the scoped hero rules (batch 7 note 3): Landing is on,
    /// the clan is an adventurer sworn to no one (a mercenary contract is fine), the player is free, and the ruler is
    /// alive, at peace with the player and at -10 relation or better.
    /// &lt;Condition type="can_swear_fealty" scope="ruler"/&gt;
    /// </summary>
    [LoaCondition("can_swear_fealty")]
    public sealed class CanSwearFealtyCondition : ICondition, IDescribedScript
    {
        private readonly string _scope;

        public CanSwearFealtyCondition(ScriptArgs args)
        {
            _scope = args.Scope() ?? string.Empty;
            if (_scope.Length == 0)
            {
                args.Error("needs the ruler's scope, e.g. scope=\"ruler\"");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var ruler, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var block = context.Landing?.CanSwearFealty(ruler) ?? LandingBlock.NoGame;
            return ConditionResult.Of(block == LandingBlock.None, LandingService.Explain(block));
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var ruler = context.TryGetHero(_scope, out var hero, out _) ? hero : null;
            var block = context.Landing?.CanSwearFealty(ruler) ?? LandingBlock.NoGame;
            return block == LandingBlock.None ? null : LandingService.Line(block);
        }
    }

    /// <summary>
    /// Swears the player's clan to the kingdom the scoped hero rules, as a vassal, with the game's vassal rewards. The
    /// company is landed (batch 7 note 3). Guard it with can_swear_fealty.
    /// &lt;Effect type="swear_fealty" scope="ruler"/&gt;
    /// </summary>
    [LoaEffect("swear_fealty")]
    public sealed class SwearFealtyEffect : IEffect, IDescribedScript
    {
        private readonly string _scope;

        public SwearFealtyEffect(ScriptArgs args)
        {
            _scope = args.Scope() ?? string.Empty;
            if (_scope.Length == 0)
            {
                args.Error("needs the ruler's scope, e.g. scope=\"ruler\"");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.TryGetHero(_scope, out var ruler, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            return context.Landing?.SwearFealty(ruler) ?? EffectResult.Skipped("landing is not set up in this context");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_swear_fealty}Swear fealty as a vassal. Your company is landed: towns and villages raise men for you again, and the camp's bonuses ease to a quarter over a month. You receive the realm's vassal gifts of influence, men and gear", true);
    }

    /// <summary>
    /// Holds when the player's clan answers to no other ruler: in no kingdom, or ruling its own (batch 6). A vassal or a
    /// mercenary would drag their liege's realm into the wars it starts.
    /// &lt;Condition type="serves_no_liege"/&gt;
    /// </summary>
    [LoaCondition("serves_no_liege")]
    public sealed class ServesNoLiegeCondition : ICondition, IDescribedScript
    {
        public ServesNoLiegeCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Landing == null || context.Landing.Realm.PlayerClanId == null)
            {
                return ConditionResult.Fail("landing is not set up in this context");
            }

            var standing = context.Landing.Realm.Standing;
            return ConditionResult.Of(standing == RealmStanding.Independent || standing == RealmStanding.Ruler,
                $"the player's clan is a {standing.ToString().ToLowerInvariant()}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_no_liege}Needs your clan sworn to no ruler, as a vassal or a mercenary, unless it rules its own realm", false);
    }
}
