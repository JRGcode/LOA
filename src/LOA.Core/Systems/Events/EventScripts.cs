using System;
using System.Globalization;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.State;

namespace LOA.Systems.Events
{
    [LoaCondition("at_sea")]
    public sealed class AtSeaCondition : ICondition, IDescribedScript
    {
        public AtSeaCondition(ScriptArgs args) { }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.PlayerParty is ISeaPartyWorld { IsWarSailsActive: true, IsAtSea: true }, "the party is not at sea");

        public ScriptLine Describe(ScriptContext context) => new ScriptLine("{=loa_cond_at_sea}Be at sea", false);
    }
    internal static class EventArgsCheck
    {
        public static string Trait(ScriptArgs args, string name = "trait")
        {
            var trait = args.Require(name);
            if (trait.Length > 0 && !TraitNames.IsKnown(trait))
            {
                args.Error($"{name}=\"{trait}\" must be one of {string.Join(", ", TraitNames.All)}");
            }

            return trait;
        }

        public static string Flag(ScriptArgs args)
        {
            var flag = args.Require("flag");
            if (flag.Length > 0 && !FlagStore.IsValidName(flag))
            {
                args.Error($"flag=\"{flag}\" must be lower case with underscores, with an optional namespace, e.g. \"mypack:spared_the_deserter\"");
            }

            return flag;
        }

        public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Queues another event, now or after some days, carrying this script's scopes (C15). Follow-ups ignore the
    /// event's trigger and weight but still check its conditions when they fire.
    /// &lt;Effect type="start_event" event="loa:deserter_returns" [days="5"]/&gt;
    /// </summary>
    [LoaEffect("start_event")]
    public sealed class StartEventEffect : IEffect, IDescribedScript
    {
        private readonly string _event;
        private readonly string[] _events;
        private readonly float _days;
        private readonly float _chance;

        public StartEventEffect(ScriptArgs args)
        {
            // One id, or several separated by spaces: one of them is picked at random each time.
            _events = args.Require("event").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            _event = _events.Length > 0 ? _events[0] : string.Empty;
            foreach (var id in _events)
            {
                if (!ContentIds.IsValid(id))
                {
                    args.Error($"event=\"{id}\" must be an event id, e.g. \"loa:deserter_returns\"");
                }
                else
                {
                    args.Reference(ScriptReferenceKind.Event, id);
                }
            }

            _chance = args.OptionalFloat("chance") ?? 1f;
            if (_chance < 0f || _chance > 1f)
            {
                args.Error("chance must be from 0 to 1");
            }

            _days = args.OptionalFloat("days") ?? 0f;
            if (_days < 0f || _days > 365f)
            {
                args.Error("days must be from 0 to 365");
            }
        }

        public string EventId => _event;

        public ScriptLine Describe(ScriptContext context) => _chance >= 1f
            ? new ScriptLine("{=loa_fx_open_dilemma}Starts a dilemma", true)
            : new ScriptLine("{=loa_fx_open_dilemma_chance}{CHANCE} chance of a dilemma", true,
                ("CHANCE", _chance.ToString("P0", CultureInfo.CurrentCulture)));

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Events == null)
            {
                return EffectResult.Skipped("events are not set up in this context");
            }

            if (_chance < 1f && (context.Random == null || context.Random.NextFloat() >= _chance))
            {
                return EffectResult.Skipped($"chance to queue {_event} did not pass");
            }

            var picked = _events.Length > 1 && context.Random != null ? _events[context.Random.Next(_events.Length)] : _event;
            return context.Events.Schedule(picked, _days, context, out var reason)
                ? EffectResult.Done($"queued {picked} in {_days.ToString("0.#", CultureInfo.InvariantCulture)} day(s)")
                : EffectResult.Skipped($"could not queue {picked}: {reason}");
        }
    }

    [LoaCondition("event_available")]
    public sealed class EventAvailableCondition : ICondition, IDescribedScript
    {
        private readonly string _event;

        public EventAvailableCondition(ScriptArgs args)
        {
            _event = args.Require("event");
            if (ContentIds.IsValid(_event))
            {
                args.Reference(ScriptReferenceKind.Event, _event);
            }
            else if (_event.Length > 0)
            {
                args.Error("event must be a content id");
            }
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.EventsEnabled && context.Events?.Exists(_event) == true, $"event {_event} is unavailable");

        public ScriptLine Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_dilemma_available}Requires the associated dilemma to be enabled", false);
    }

    /// <summary>Sets a story flag, for good or for some days. &lt;Effect type="set_flag" flag="loa:spared_the_deserter" [days="60"]/&gt;</summary>
    [LoaEffect("set_flag")]
    public sealed class SetFlagEffect : IEffect
    {
        private readonly string _flag;
        private readonly float? _days;

        public SetFlagEffect(ScriptArgs args)
        {
            _flag = EventArgsCheck.Flag(args);
            _days = args.OptionalFloat("days");
            if (_days.HasValue && _days.Value <= 0f)
            {
                args.Error("days must be more than 0. Leave it out for a flag that stays");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Flags == null)
            {
                return EffectResult.Skipped("flags are not set up in this context");
            }

            context.Flags.Set(_flag, context.Clock.Now, _days);
            return EffectResult.Done($"set flag {_flag}");
        }
    }

    /// <summary>Clears a story flag. &lt;Effect type="clear_flag" flag="loa:spared_the_deserter"/&gt;</summary>
    [LoaEffect("clear_flag")]
    public sealed class ClearFlagEffect : IEffect
    {
        private readonly string _flag;

        public ClearFlagEffect(ScriptArgs args)
        {
            _flag = EventArgsCheck.Flag(args);
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Flags == null)
            {
                return EffectResult.Skipped("flags are not set up in this context");
            }

            return context.Flags.Clear(_flag) ? EffectResult.Done($"cleared flag {_flag}") : EffectResult.Done($"flag {_flag} was not set");
        }
    }

    /// <summary>Holds while a story flag is set. &lt;Condition type="has_flag" flag="loa:spared_the_deserter"/&gt;</summary>
    [LoaCondition("has_flag")]
    public sealed class HasFlagCondition : ICondition
    {
        private readonly string _flag;

        public HasFlagCondition(ScriptArgs args)
        {
            _flag = EventArgsCheck.Flag(args);
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Flags == null)
            {
                return ConditionResult.Fail("flags are not set up in this context");
            }

            return ConditionResult.Of(context.Flags.Has(_flag, context.Clock.Now), $"flag {_flag} is not set");
        }
    }

    /// <summary>
    /// The scoped hero's trait is at least this level (-2 to 2). Use a negative value with &lt;Not&gt; or
    /// trait_at_most for the other end. &lt;Condition type="trait_at_least" trait="mercy" value="1" [scope=".."]/&gt;
    /// </summary>
    [LoaCondition("trait_at_least")]
    public sealed class TraitAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly string _trait;
        private readonly int _value;
        private readonly string? _scope;

        public TraitAtLeastCondition(ScriptArgs args)
        {
            _trait = EventArgsCheck.Trait(args);
            _value = args.RequireInt("value");
            if (_value < -2 || _value > 2)
            {
                args.Error("value must be from -2 to 2");
            }

            _scope = args.Scope();
        }

        /// <summary>The trait, for the event window's trait marker (C23).</summary>
        public string Trait => _trait;

        /// <summary>The level, -2 to 2.</summary>
        public int Value => _value;

        /// <summary>The hero scope, or null for the player.</summary>
        public string? Scope => _scope;

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Heroes == null)
            {
                return ConditionResult.Fail("hero facts are not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var level = context.Heroes.GetTraitLevel(hero, _trait);
            return ConditionResult.Of(level >= _value, $"{hero} has {_trait} {level}, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_trait}Needs {TRAIT} {VALUE}", false, ("TRAIT", "@trait:" + _trait), ("VALUE", ScriptLine.Signed(_value)));
    }

    /// <summary>The scoped hero's trait is at most this level. &lt;Condition type="trait_at_most" trait="honor" value="-1" [scope=".."]/&gt;</summary>
    [LoaCondition("trait_at_most")]
    public sealed class TraitAtMostCondition : ICondition, IDescribedScript
    {
        private readonly string _trait;
        private readonly int _value;
        private readonly string? _scope;

        public TraitAtMostCondition(ScriptArgs args)
        {
            _trait = EventArgsCheck.Trait(args);
            _value = args.RequireInt("value");
            if (_value < -2 || _value > 2)
            {
                args.Error("value must be from -2 to 2");
            }

            _scope = args.Scope();
        }

        /// <summary>The trait, for the event window's trait marker (C23).</summary>
        public string Trait => _trait;

        /// <summary>The level, -2 to 2.</summary>
        public int Value => _value;

        /// <summary>The hero scope, or null for the player.</summary>
        public string? Scope => _scope;

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Heroes == null)
            {
                return ConditionResult.Fail("hero facts are not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            var level = context.Heroes.GetTraitLevel(hero, _trait);
            return ConditionResult.Of(level <= _value, $"{hero} has {_trait} {level}, needs at most {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_trait_most}Needs {TRAIT} {VALUE} or lower", false, ("TRAIT", "@trait:" + _trait), ("VALUE", ScriptLine.Signed(_value)));
    }

    /// <summary>
    /// Gives the player trait XP, the way vanilla incidents do; a negative value moves the trait the other way.
    /// &lt;Effect type="add_trait_xp" trait="mercy" value="20"/&gt;
    /// </summary>
    [LoaEffect("add_trait_xp")]
    public sealed class AddTraitXpEffect : IEffect, IDescribedScript
    {
        public const int MaxXp = 500;

        private readonly string _trait;
        private readonly int _value;

        public AddTraitXpEffect(ScriptArgs args)
        {
            _trait = EventArgsCheck.Trait(args);
            _value = args.RequireInt("value");
            if ((_value == 0 || Math.Abs(_value) > MaxXp) && !args.HasErrors)
            {
                args.Error($"value must be from -{MaxXp} to {MaxXp} and not 0");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Heroes == null)
            {
                return EffectResult.Skipped("hero facts are not set up in this context");
            }

            context.Heroes.AddPlayerTraitXp(_trait, _value);
            return EffectResult.Done($"{_trait} XP {ScriptLine.Signed(_value)}");
        }

        public ScriptLine? Describe(ScriptContext context) => _value > 0
            ? new ScriptLine("{=loa_fx_trait_up}Seen as more {TRAIT}", true, ("TRAIT", "@trait:" + _trait))
            : new ScriptLine("{=loa_fx_trait_down}Seen as less {TRAIT}", false, ("TRAIT", "@trait:" + _trait));
    }

    /// <summary>Changes the player's relation with the scoped hero. &lt;Effect type="change_relation" value="5" scope="target"/&gt;</summary>
    [LoaEffect("change_relation")]
    public sealed class ChangeRelationEffect : IEffect, IDescribedScript
    {
        private readonly int _value;
        private readonly string _scope;
        private readonly string? _bonusStat;

        public ChangeRelationEffect(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            _bonusStat = args.Optional("bonusStat");
            if (_bonusStat != null && !LOA.Services.Modifiers.StatCatalog.Defaults.Any(stat => stat.Key == _bonusStat))
            {
                args.Error($"unknown bonusStat \"{_bonusStat}\"");
            }
            if ((_value == 0 || Math.Abs(_value) > 100) && !args.HasErrors)
            {
                args.Error("value must be from -100 to 100 and not 0");
            }

            _scope = args.Scope() ?? string.Empty;
            if (_scope.Length == 0 || ScriptContext.NormalizeScopeName(_scope) == ScriptContext.Root)
            {
                args.Error("change_relation needs scope=\"...\", the hero whose relation with the player changes");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Heroes == null)
            {
                return EffectResult.Skipped("hero facts are not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var change = Value(context);
            context.Heroes.ChangeRelationWithPlayer(hero, change);
            return EffectResult.Done($"relation with {hero} {ScriptLine.Signed(change)}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_relation}{VALUE} relation with {HERO}", Value(context) > 0, ("VALUE", ScriptLine.Signed(Value(context))),
                ("HERO", "@scope:" + ScriptContext.NormalizeScopeName(_scope)));

        private int Value(ScriptContext context) => _bonusStat == null ? _value
            : Math.Max(-100, Math.Min(100, (int)Math.Round(context.Modifiers.Calculate(_bonusStat).ApplyTo(_value))));
    }

    /// <summary>The player's relation with the scoped hero is at least this. &lt;Condition type="relation_at_least" value="10" scope="target"/&gt;</summary>
    [LoaCondition("relation_at_least")]
    public sealed class RelationAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;
        private readonly string? _scope;

        public RelationAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            _scope = args.Scope();
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Heroes == null)
            {
                return ConditionResult.Fail("hero facts are not set up in this context");
            }

            if (!context.TryGetHero(_scope, out var hero, out var reason))
            {
                return ConditionResult.Fail(reason);
            }

            if (hero == context.World.MainHeroId)
            {
                return ConditionResult.Fail("relation_at_least needs a scope other than the player");
            }

            var relation = context.Heroes.GetRelationWithPlayer(hero);
            return ConditionResult.Of(relation >= _value, $"relation with {hero} is {relation}, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_relation}Needs relation {VALUE} with {HERO}", false, ("VALUE", EventArgsCheck.Number(_value)),
                ("HERO", "@scope:" + ScriptContext.NormalizeScopeName(_scope)));
    }

    /// <summary>
    /// Gives the player provisions (up to what the camp can carry), or takes them with a negative value.
    /// &lt;Effect type="add_provisions" value="-20"/&gt;
    /// </summary>
    [LoaEffect("add_provisions")]
    public sealed class AddProvisionsEffect : IEffect, IDescribedScript
    {
        private readonly int _value;
        private readonly string? _bonusStat;

        public AddProvisionsEffect(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            _bonusStat = args.Optional("bonusStat");
            if (_bonusStat != null && !LOA.Services.Modifiers.StatCatalog.Defaults.Any(stat => stat.Key == _bonusStat))
            {
                args.Error($"unknown bonusStat \"{_bonusStat}\"");
            }
            if (_value == 0 && !args.HasErrors)
            {
                args.Error("value=\"0\" does nothing");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Provisions == null)
            {
                return EffectResult.Skipped("provisions are not set up in this context");
            }

            var store = context.Provisions.Store;
            var before = store.Whole;
            var change = Value(context);
            if (change > 0)
            {
                context.Provisions.Add(change);
            }
            else
            {
                store.Amount = Math.Max(0f, store.Amount + change);
            }

            return EffectResult.Done($"provisions {before} -> {store.Whole}");
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var change = Value(context);
            return new ScriptLine("{=loa_fx_provisions}{VALUE} provisions", change > 0, ("VALUE", ScriptLine.Signed(change)))
            {
                Resource = ScriptResource.Provisions,
                ResourceDelta = change,
            };
        }

        private int Value(ScriptContext context) => _bonusStat == null ? _value
            : (int)Math.Round(context.Modifiers.Calculate(_bonusStat).ApplyTo(_value));
    }

    /// <summary>The player has at least this many provisions. &lt;Condition type="provisions_at_least" value="20"/&gt;</summary>
    [LoaCondition("provisions_at_least")]
    public sealed class ProvisionsAtLeastCondition : ICondition, IDescribedScript, IDescribedNegation
    {
        private readonly int _value;

        public ProvisionsAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Provisions == null)
            {
                return ConditionResult.Fail("provisions are not set up in this context");
            }

            var have = context.Provisions.Store.Whole;
            return ConditionResult.Of(have >= _value, $"the player has {have} provisions, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_provisions}Needs {VALUE} provisions", false, ("VALUE", EventArgsCheck.Number(_value)));

        public ScriptLine DescribeNegation() =>
            new ScriptLine("{=loa_cond_provisions_below}Fewer than {VALUE} provisions", false, ("VALUE", EventArgsCheck.Number(_value)));
    }

    /// <summary>
    /// The terrain under the player's party is one of these (lower-case TerrainType names, refs/1.5.7 TaleWorlds.Core).
    /// &lt;Condition type="terrain_is" value="forest mountain"/&gt;
    /// </summary>
    [LoaCondition("terrain_is")]
    public sealed class TerrainIsCondition : ICondition
    {
        public static readonly string[] Known =
        {
            "plain", "desert", "snow", "forest", "steppe", "fording", "mountain", "lake", "water", "river", "canyon", "ruralarea", "swamp", "dune",
            "bridge", "coastalsea", "opensea", "beach", "cliff",
        };

        private readonly string[] _terrains;

        public TerrainIsCondition(ScriptArgs args)
        {
            _terrains = args.Require("value").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var terrain in _terrains.Where(t => Array.IndexOf(Known, t) < 0))
            {
                args.Error($"\"{terrain}\" is not a terrain. Use {string.Join(", ", Known)}");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.PlayerParty == null)
            {
                return ConditionResult.Fail("the player's party is not set up in this context");
            }

            var terrain = context.PlayerParty.Terrain;
            return ConditionResult.Of(terrain != null && Array.IndexOf(_terrains, terrain) >= 0, $"the party is on {terrain ?? "no land"}");
        }
    }

    /// <summary>
    /// The player's party is inside a settlement, optionally of a kind: town, castle, village or hideout.
    /// &lt;Condition type="in_settlement" [kind="town castle"]/&gt;
    /// </summary>
    [LoaCondition("in_settlement")]
    public sealed class InSettlementCondition : ICondition, IDescribedScript, IDescribedNegation
    {
        private static readonly string[] Kinds = { "town", "castle", "village", "hideout" };
        private readonly string[] _kinds;

        public InSettlementCondition(ScriptArgs args)
        {
            _kinds = (args.Optional("kind") ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var kind in _kinds.Where(k => Array.IndexOf(Kinds, k) < 0))
            {
                args.Error($"kind \"{kind}\" must be town, castle, village or hideout");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.PlayerParty == null)
            {
                return ConditionResult.Fail("the player's party is not set up in this context");
            }

            var kind = context.PlayerParty.SettlementKind;
            if (kind == null)
            {
                return ConditionResult.Fail("the party is not in a settlement");
            }

            return ConditionResult.Of(_kinds.Length == 0 || Array.IndexOf(_kinds, kind) >= 0, $"the party is in a {kind}");
        }

        public ScriptLine Describe(ScriptContext context) => new ScriptLine(
            _kinds.Length == 1 && _kinds[0] == "town" ? "{=loa_cond_inside_town}Be in a town" : "{=loa_cond_inside_settlement}Be in the required settlement",
            false);

        public ScriptLine DescribeNegation() => new ScriptLine(
            _kinds.Length == 0 ? "{=loa_cond_outside_settlement}Be away from settlements" : "{=loa_cond_outside_settlement_kind}Be outside the specified settlement type",
            false);
    }

    /// <summary>The player's party has at least this many healthy men. &lt;Condition type="men_at_least" value="20"/&gt;</summary>
    [LoaCondition("men_at_least")]
    public sealed class MenAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;

        public MenAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.PlayerParty == null)
            {
                return ConditionResult.Fail("the player's party is not set up in this context");
            }

            var men = context.PlayerParty.HealthyMen;
            return ConditionResult.Of(men >= _value, $"the party has {men} healthy men, needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_men}Needs {VALUE} healthy men", false, ("VALUE", EventArgsCheck.Number(_value)));
    }

    /// <summary>
    /// The player's company is small: at most this many healthy men. For discreet work that a big company can't do.
    /// &lt;Condition type="men_at_most" value="20"/&gt;
    /// </summary>
    [LoaCondition("men_at_most")]
    public sealed class MenAtMostCondition : ICondition, IDescribedScript
    {
        private readonly int _value;

        public MenAtMostCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.PlayerParty == null)
            {
                return ConditionResult.Fail("the player's party is not set up in this context");
            }

            var men = context.PlayerParty.HealthyMen;
            return ConditionResult.Of(men <= _value, $"the party has {men} healthy men, allows at most {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_men_at_most}A small company of {VALUE} healthy men or fewer", false, ("VALUE", EventArgsCheck.Number(_value)));
    }

    /// <summary>Wounds a share of the player's healthy troops. &lt;Effect type="wound_troops" share="0.1"/&gt;</summary>
    [LoaEffect("wound_troops")]
    public sealed class WoundTroopsEffect : IEffect, IDescribedScript
    {
        private readonly float _share;

        public WoundTroopsEffect(ScriptArgs args)
        {
            _share = args.RequireFloat("share");
            if ((_share <= 0f || _share > 1f) && !args.HasErrors)
            {
                args.Error("share must be more than 0 and at most 1, e.g. 0.1 for a tenth");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.PlayerParty == null)
            {
                return EffectResult.Skipped("the player's party is not set up in this context");
            }

            return EffectResult.Done($"wounded {context.PlayerParty.WoundTroops(_share)} men");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_wound}About {VALUE}% of your men are wounded", false,
                ("VALUE", (_share * 100f).ToString("0", CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Spawns a hostile party from a spawn template near the player (C15). It belongs to whatever ran the effect,
    /// so a chain can clean it up when it ends. &lt;Effect type="spawn_party" spawn="loa:deserters" [tier="2"] [days="3"]/&gt;
    /// </summary>
    [LoaEffect("spawn_party")]
    public sealed class SpawnPartyEffect : IEffect, IDescribedScript
    {
        private readonly string _spawn;
        private readonly int _tier;
        private readonly float? _days;
        private readonly bool _matchPlayer;
        private readonly bool _attack;
        private readonly string? _fallbackSpawn;

        public SpawnPartyEffect(ScriptArgs args)
        {
            _spawn = args.Require("spawn");
            _tier = args.OptionalInt("tier") ?? 1;
            _days = args.OptionalFloat("days");
            _fallbackSpawn = args.Optional("fallbackSpawn");
            var match = args.Optional("matchPlayer");
            if (match != null && !bool.TryParse(match, out _matchPlayer))
            {
                args.Error("matchPlayer must be true or false");
            }

            // attack="true": the party falls on the player at once, so it can't be outrun on the map.
            var attack = args.Optional("attack");
            if (attack != null && !bool.TryParse(attack, out _attack))
            {
                args.Error("attack must be true or false");
            }
            if ((_tier < 1 || _tier > 6 || _days is float d && d <= 0f) && !args.HasErrors)
            {
                args.Error("tier must be from 1 to 6 and days more than 0");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Spawner == null)
            {
                return EffectResult.Skipped("the spawner is not set up in this context");
            }

            if (context.Spawner.Template(_spawn) == null)
            {
                return EffectResult.Skipped($"there is no spawn template \"{_spawn}\"");
            }

            var owner = context.SpawnOwner ?? "script:" + context.SourceId;
            SpawnResult Spawn(string template) => context.Spawner.Spawn(new SpawnRequest(template, owner)
            {
                Tier = _tier,
                LifetimeDays = _days,
                MatchPlayer = _matchPlayer,
            });
            var result = Spawn(_spawn);
            if (!result.Ok && _fallbackSpawn != null)
            {
                result = Spawn(_fallbackSpawn);
            }
            if (!result.Ok)
            {
                return EffectResult.Skipped($"couldn't spawn {_spawn}: {result.Error}");
            }

            var attacks = _attack && result.Record != null && context.Spawner.AttackPlayerNow(result.Record.PartyId);
            return EffectResult.Done($"spawned {_spawn} ({result.Size} men) for {owner}{(attacks ? ", attacking the player now" : string.Empty)}");
        }

        public ScriptLine? Describe(ScriptContext context) => _attack
            ? new ScriptLine("{=loa_fx_spawn_attack}Enemies fall on you at once", false)
            : new ScriptLine("{=loa_fx_spawn}Enemies take the field near you", false);
    }
}
