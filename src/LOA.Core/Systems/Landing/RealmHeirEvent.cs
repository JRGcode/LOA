using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Landing
{
    /// <summary>
    /// Gives the realm to a chosen hero, or to the realm's lords when the id is null. The effect of each option in the
    /// "Who takes the realm?" dilemma, which is built at the moment of asking (<see cref="RealmHeirEvent"/>), since who
    /// can take the realm depends on the save.
    /// </summary>
    public sealed class AbandonRealmToEffect : IEffect, IDescribedScript
    {
        private readonly string? _successorId;
        private readonly string _who;

        public AbandonRealmToEffect(string? successorId, string who)
        {
            _successorId = successorId;
            _who = who;
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Landing?.Abandon(_successorId) ?? EffectResult.Skipped("landing is not set up in this context");

        public ScriptLine? Describe(ScriptContext context) => _successorId == null
            ? new ScriptLine("{=loa_fx_realm_to_lords}Give up your lands and titles. Your fiefs return to the rulers of their own people", false)
            : new ScriptLine("{=loa_fx_realm_to_heir}Give up your lands and titles to {WHO}. They take the crown and every town and castle", false, ("WHO", _who));
    }

    /// <summary>
    /// The "Who takes the realm?" dilemma, as the event window shows it: one option for each companion, family member or
    /// heir of a fallen throne who could take it (up to <see cref="MaxHeroes"/>), a new house, the realm's own lords, and
    /// keeping the crown. Built in code for the save in play; plain C#, so tests can build it. The names go in as text
    /// variables <see cref="Variable"/>1 to 8 and CULTURE, which the caller sets on the pending event.
    /// </summary>
    public static class RealmHeirEvent
    {
        public const string EventId = "loa:realm_heir";
        public const int MaxHeroes = 8;
        public const string Variable = "HEIR_";
        public const string CultureVariable = "CULTURE";
        private const int MaxPerKind = 3;

        // One text id per slot: the option shows just the name, which the caller fills in with its relation to the player.
        private static readonly string[] SlotText =
        {
            "{=loa_realm_heir_slot_1}{HEIR_1}", "{=loa_realm_heir_slot_2}{HEIR_2}", "{=loa_realm_heir_slot_3}{HEIR_3}", "{=loa_realm_heir_slot_4}{HEIR_4}",
            "{=loa_realm_heir_slot_5}{HEIR_5}", "{=loa_realm_heir_slot_6}{HEIR_6}", "{=loa_realm_heir_slot_7}{HEIR_7}", "{=loa_realm_heir_slot_8}{HEIR_8}",
        };

        /// <summary>The successors the dilemma offers: at most three of each kind, a new house always last.</summary>
        public static IReadOnlyList<RealmSuccessor> Offered(IEnumerable<RealmSuccessor> all)
        {
            var heroes = all.Where(s => s.Kind != SuccessorKind.NewHouse).ToList();
            var picked = new List<RealmSuccessor>();
            foreach (var kind in new[] { SuccessorKind.Companion, SuccessorKind.Family, SuccessorKind.FormerRuler })
            {
                picked.AddRange(heroes.Where(s => s.Kind == kind).Take(MaxPerKind));
            }

            picked = picked.Take(MaxHeroes).ToList();
            picked.AddRange(all.Where(s => s.Kind == SuccessorKind.NewHouse).Take(1));
            return picked;
        }

        /// <summary>Builds the dilemma for the successors <see cref="Offered"/> returns, in that order.</summary>
        public static EventTemplate Build(IReadOnlyList<RealmSuccessor> offered)
        {
            var options = new List<EventOptionTemplate>();
            var slot = 0;
            foreach (var successor in offered)
            {
                if (successor.Kind == SuccessorKind.NewHouse)
                {
                    options.Add(Option("new_house", "{=loa_realm_heir_opt_new_house}Raise a new house of the {CULTURE}", Tooltip(successor.Kind),
                        new AbandonRealmToEffect(successor.Id, successor.Name)));
                    continue;
                }

                options.Add(Option("heir_" + (slot + 1), SlotText[slot], Tooltip(successor.Kind), new AbandonRealmToEffect(successor.Id, successor.Name)));
                slot++;
            }

            options.Add(Option("lords", "{=loa_realm_heir_opt_lords}Let the realm's lords decide",
                "{=loa_realm_heir_opt_lords_tip}You step down and the realm chooses for itself. Each fief returns to the ruler of its own people, or to a new house of its culture.",
                new AbandonRealmToEffect(null, string.Empty)));
            options.Add(new EventOptionTemplate("keep", "{=loa_realm_heir_opt_keep}Keep the crown for now", null,
                "{=loa_realm_heir_keep_result}You send them away. The realm is still yours, for now.", null, null, null, null,
                Array.Empty<TraitTag>(), 0, Array.Empty<IEffect>(), Array.Empty<IEffect>()));

            return new EventTemplate(EventId, null, EventTriggers.Followup, 1, 0,
                "{=loa_realm_heir_title}Who takes the realm?",
                "{=loa_realm_heir_text}The crown is heavy, and you have decided to set it down. The hall waits to hear who will wear it after you, and who will hold the towns and castles you have gathered. Whoever you name takes the throne and every fief. You take to the road with your company.",
                "LOA/LoaArt/decision/abandon_realm", null, null, null, null, Array.Empty<EventScopeTemplate>(), options, Array.Empty<ScriptReference>());
        }

        private static string Tooltip(SuccessorKind kind)
        {
            switch (kind)
            {
                case SuccessorKind.Companion:
                    return "{=loa_realm_heir_companion_tip}They swear a house of their own and take your throne and lands. They leave your party.";
                case SuccessorKind.Family:
                    return "{=loa_realm_heir_family_tip}They leave your clan to found a house of their own and take your throne and lands. They leave your party.";
                case SuccessorKind.FormerRuler:
                    return "{=loa_realm_heir_former_tip}A line that lost its own throne is given yours.";
                default:
                    return "{=loa_realm_heir_new_house_tip}A new lord, a stranger of your own people, takes your throne and lands.";
            }
        }

        private static EventOptionTemplate Option(string id, string text, string tooltip, IEffect effect) =>
            new EventOptionTemplate(id, text, tooltip,
                "{=loa_realm_heir_result}The crown changes hands. By nightfall your banner is down, and the road is open again.", null, null, null, null,
                Array.Empty<TraitTag>(), 0, new[] { effect }, Array.Empty<IEffect>());
    }
}
