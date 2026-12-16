using LOA.Services.Scripting;
using LOA.State;

namespace LOA.Systems.NpcAdventurers
{
    /// <summary>
    /// Holds when the NPC adventurers switch is on in Mod Options (C25). For a ShowIf, so content about companies hides when it is off.
    /// &lt;Condition type="npc_adventurers_enabled"/&gt;
    /// </summary>
    [LoaCondition("npc_adventurers_enabled")]
    public sealed class NpcAdventurersEnabledCondition : ICondition, IDescribedScript
    {
        public NpcAdventurersEnabledCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.NpcAdventurers?.Enabled == true, "NPC adventurers are switched off");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_npc_enabled}Needs NPC adventurers switched on", false);
    }

    /// <summary>
    /// Holds when the hero in the scope (the player if none) leads an NPC adventurer company (C25).
    /// &lt;Condition type="is_npc_adventurer" scope="rival"/&gt;
    /// </summary>
    [LoaCondition("is_npc_adventurer")]
    public sealed class IsNpcAdventurerCondition : ICondition, IDescribedScript
    {
        private readonly string? _scope;

        public IsNpcAdventurerCondition(ScriptArgs args)
        {
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.NpcAdventurers == null)
            {
                return ConditionResult.Fail("NPC adventurers are not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var heroId, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            return ConditionResult.Of(context.NpcAdventurers.State.FindByHero(heroId) != null, $"{heroId} leads no NPC adventurer company");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_is_npc}Needs the leader of an adventurer company", false);
    }

    /// <summary>
    /// Holds when the player has hired an NPC adventurer company that still rides with them (C25).
    /// &lt;Condition type="has_hired_adventurer"/&gt;
    /// </summary>
    [LoaCondition("has_hired_adventurer")]
    public sealed class HasHiredAdventurerCondition : ICondition, IDescribedScript
    {
        public HasHiredAdventurerCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.NpcAdventurers?.Hired != null, "no adventurer company is hired");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_hired_npc}Needs a hired adventurer company riding with you", false);
    }

    /// <summary>
    /// Spawns an NPC adventurer company (C25) at the settlement in the settlement scope, or near the player if it is unset:
    /// a named adventurer by id, or a generated one of the culture given (a random one if none). Skipped when NPC
    /// adventurers are off, or a unique named adventurer is already out or retired.
    /// &lt;Effect type="spawn_npc_adventurer" adventurer="loa:example" culture="empire"/&gt;
    /// </summary>
    [LoaEffect("spawn_npc_adventurer")]
    public sealed class SpawnNpcAdventurerEffect : IEffect, IDescribedScript
    {
        private readonly string? _adventurer;
        private readonly string? _culture;
        private readonly string _settlement;
        private readonly bool _townCulture;
        private readonly bool _maleLeader;
        private readonly string? _successFlag;

        public SpawnNpcAdventurerEffect(ScriptArgs args)
        {
            _adventurer = args.Optional("adventurer");
            _culture = args.Optional("culture");
            _settlement = args.SettlementScope();
            _townCulture = args.Optional("townCulture") == "true";
            _maleLeader = args.Optional("maleLeader") == "true";
            _successFlag = args.Optional("flag");
            if (_townCulture && (_adventurer != null || _culture != null))
            {
                args.Error("townCulture generates a new company using the town's culture; omit adventurer and culture");
            }

            if (_successFlag != null && !FlagStore.IsValidName(_successFlag))
            {
                args.Error("flag must be a valid story flag");
            }
        }

        public string? Adventurer => _adventurer;

        public EffectResult Apply(ScriptContext context)
        {
            var service = context.NpcAdventurers;
            if (service == null)
            {
                return EffectResult.Skipped("NPC adventurers are not set up in this context");
            }

            if (!service.Enabled)
            {
                return EffectResult.Skipped("NPC adventurers are switched off");
            }

            context.SettlementScopes.TryGetValue(_settlement, out var near);
            if (_successFlag != null && context.Flags == null)
            {
                return EffectResult.Skipped("flags are not set up in this context");
            }

            var culture = _townCulture && near != null ? context.Settlements?.TownCultureId(near) : _culture;
            if (_townCulture && culture == null)
            {
                return EffectResult.Skipped("the settlement scope does not name a town with a culture");
            }

            var result = service.Spawn(_adventurer, culture, near, generatedOnly: _townCulture, maleLeader: _maleLeader);
            if (!result.Ok)
            {
                return EffectResult.Skipped(result.Reason);
            }

            if (_successFlag != null)
            {
                context.Flags!.Set(_successFlag, context.Clock.Now);
            }

            return EffectResult.Done($"spawned {result.Company!.Id}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_spawn_npc}Another adventurer company takes to the roads", true);
    }

    /// <summary>
    /// Hires the company led by the hero in the scope (C25), as its leader's line does: it follows the player and joins
    /// their battles until their next contract ends. free="true" skips the price. Skipped if the hero leads no company,
    /// it is busy, or the player already has one.
    /// &lt;Effect type="hire_npc_adventurer" scope="rival" free="true"/&gt;
    /// </summary>
    [LoaEffect("hire_npc_adventurer")]
    public sealed class HireNpcAdventurerEffect : IEffect, IDescribedScript
    {
        private readonly string? _scope;
        private readonly bool _free;

        public HireNpcAdventurerEffect(ScriptArgs args)
        {
            _scope = args.Scope();
            var free = args.Optional("free");
            _free = free == "true";
            if (free != null && free != "true" && free != "false")
            {
                args.Error($"free=\"{free}\" must be true or false");
            }
        }

        public bool Free => _free;

        public EffectResult Apply(ScriptContext context)
        {
            var service = context.NpcAdventurers;
            if (service == null)
            {
                return EffectResult.Skipped("NPC adventurers are not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var heroId, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var company = service.State.FindByHero(heroId);
            if (company == null)
            {
                return EffectResult.Skipped($"{heroId} leads no NPC adventurer company");
            }

            return service.Hire(company, _free, out reason) ? EffectResult.Done($"hired {company.Id}") : EffectResult.Skipped(reason);
        }

        public ScriptLine? Describe(ScriptContext context) => _free
            ? new ScriptLine("{=loa_fx_hire_npc_free}Their company rides with you until your next contract is done", true)
            : new ScriptLine("{=loa_fx_hire_npc}Hire their company to ride with you until your next contract is done", true);
    }

    /// <summary>
    /// Puts an NPC adventurer company at war with the player's faction (C25), or with hostile="false" ends that war: the
    /// company a named adventurer leads, or the one led by the hero in the scope. Give one of adventurer and scope. A
    /// hostile company can't be hired, and a hired one is let go. Skipped when NPC adventurers are off, the company isn't
    /// out, or it already stands that way.
    /// &lt;Effect type="set_npc_adventurer_hostile" adventurer="loa:ragna_grey_pelt"/&gt;
    /// </summary>
    [LoaEffect("set_npc_adventurer_hostile")]
    public sealed class SetNpcAdventurerHostileEffect : IEffect, IDescribedScript
    {
        private readonly string? _adventurer;
        private readonly string? _scope;
        private readonly bool _hostile;

        public SetNpcAdventurerHostileEffect(ScriptArgs args)
        {
            _adventurer = args.Optional("adventurer");
            var scope = args.Optional("scope");
            if ((_adventurer == null) == (scope == null))
            {
                args.Error("give one of adventurer or scope");
            }

            _scope = scope == null ? null : ScriptContext.NormalizeScopeName(scope);
            var hostile = args.Optional("hostile");
            _hostile = hostile != "false";
            if (hostile != null && hostile != "true" && hostile != "false")
            {
                args.Error($"hostile=\"{hostile}\" must be true or false");
            }
        }

        public bool Hostile => _hostile;

        public EffectResult Apply(ScriptContext context)
        {
            var service = context.NpcAdventurers;
            if (service == null)
            {
                return EffectResult.Skipped("NPC adventurers are not set up in this context");
            }

            NpcCompany? company;
            if (_adventurer != null)
            {
                company = service.FindNamed(_adventurer);
                if (company == null)
                {
                    return EffectResult.Skipped($"{_adventurer} leads no company now");
                }
            }
            else
            {
                if (!context.TryGetHero(_scope, out var heroId, out var missing))
                {
                    return EffectResult.Skipped(missing);
                }

                company = service.State.FindByHero(heroId);
                if (company == null)
                {
                    return EffectResult.Skipped($"{heroId} leads no NPC adventurer company");
                }
            }

            return service.SetHostileToPlayer(company, _hostile, out var reason)
                ? EffectResult.Done($"{company.Id} is now {(_hostile ? "at war with" : "at peace with")} the player")
                : EffectResult.Skipped(reason);
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            if (_adventurer != null)
            {
                return _hostile
                    ? new ScriptLine("{=loa_fx_npc_hostile}{COMPANY} becomes your enemy", false, ("COMPANY", "@company:" + _adventurer))
                    : new ScriptLine("{=loa_fx_npc_hostile_ended}{COMPANY} makes peace with you", true, ("COMPANY", "@company:" + _adventurer));
            }

            return _hostile
                ? new ScriptLine("{=loa_fx_npc_hostile_scope}{HERO}'s company becomes your enemy", false, ("HERO", "@scope:" + _scope))
                : new ScriptLine("{=loa_fx_npc_hostile_scope_ended}{HERO}'s company makes peace with you", true, ("HERO", "@scope:" + _scope));
        }
    }
    /// <summary>
    /// Batch 7 note 5: true if the player can sponsor an adventurer company now: NPC adventurers are on, the clan can field
    /// another party, a companion or grown family member rides with them, and they can pay its gold and Prestige.
    /// &lt;Condition type="can_sponsor_company"/&gt;
    /// </summary>
    [LoaCondition("can_sponsor_company")]
    public sealed class CanSponsorCompanyCondition : ICondition, IDescribedScript
    {
        public CanSponsorCompanyCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.NpcAdventurers == null)
            {
                return ConditionResult.Fail("NPC adventurers are not set up in this context");
            }

            var ok = context.NpcAdventurers.CanSponsor(context.Prestige?.Amount ?? 0f, out var reason);
            return ConditionResult.Of(ok, reason);
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_can_sponsor}Needs room in your clan for another party, a companion or grown family member with you, {GOLD} gold and {PRESTIGE} Prestige", false,
                ("GOLD", NpcAdventurerService.SponsorGold.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("PRESTIGE", NpcAdventurerService.SponsorPrestige.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Batch 7 note 5: asks the player which companion or family member leads a new adventurer company of their clan, then
    /// sends them out with a purse and starting bands. It works contracts on its own and its renown goes to the clan.
    /// &lt;Effect type="sponsor_company"/&gt;
    /// </summary>
    [LoaEffect("sponsor_company")]
    public sealed class SponsorCompanyEffect : IEffect, IDescribedScript
    {
        public SponsorCompanyEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context) =>
            context.NpcAdventurers?.AskToSponsor(context.Prestige) ?? EffectResult.Skipped("NPC adventurers are not set up in this context");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_sponsor_company}Choose a companion or family member to lead a company of your clan. It costs {GOLD} gold, which becomes its purse, and {PRESTIGE} Prestige; it works contracts on its own and earns renown for your clan", true,
                ("GOLD", NpcAdventurerService.SponsorGold.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("PRESTIGE", NpcAdventurerService.SponsorPrestige.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }
}
