using LOA.Services.Scripting;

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

        public SpawnNpcAdventurerEffect(ScriptArgs args)
        {
            _adventurer = args.Optional("adventurer");
            _culture = args.Optional("culture");
            _settlement = args.SettlementScope();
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
            var result = service.Spawn(_adventurer, _culture, near);
            return result.Ok ? EffectResult.Done($"spawned {result.Company!.Id}") : EffectResult.Skipped(result.Reason);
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
}
