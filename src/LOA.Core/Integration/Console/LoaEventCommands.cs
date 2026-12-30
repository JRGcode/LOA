using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.State;
using LOA.Systems.Events;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for events and flags (C15). Plain English, as console output is developer tooling.
    /// Pattern as in LoaSpawnCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaEventCommands
    {
        private const string SystemName = EventService.SystemName;

        /// <summary>loa.fire_event &lt;id&gt; shows an event as soon as the console closes, skipping its conditions and cooldown.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("locations", "loa")]
        public static string Locations(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var hero = TaleWorlds.CampaignSystem.Hero.MainHero?.StringId ?? string.Empty;
            return string.Join("\n", (LoaServices.Content?.Locations.Entries.Select(e => e.Value) ?? Enumerable.Empty<LOA.Services.Content.LocationTemplate>())
                .Select(l => $"{l.Id}: {l.SettlementId}, {l.Trait} +{l.Xp}, "
                    + (LoaServices.Flags.Has(LocationVisits.Flag(l.Id, hero), LoaServices.Clock.Now) ? "visited" : "not visited")));
        });

        /// <summary>loa.villa_fall drops the player off the walls during a villa escape or rescue.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("villa_fall", "loa")]
        public static string VillaFall(List<string> args) => ConsoleGuard.Run(SystemName, () =>
            HostageVillaMission.ForceFall()
                ? "Dropped you below the walls. Close the console: you should be moved back within two seconds."
                : "Use this inside a villa escape or rescue mission.");

        [CommandLineFunctionality.CommandLineArgumentFunction("fire_event", "loa")]
        public static string FireEvent(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Events;
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.fire_event <event id> [scope=hero_id ...]. Events: " + string.Join(", ", service.All.Select(e => e.Id));
            }

            var behavior = EventsBehavior.Current;
            if (behavior == null)
            {
                return "The events behaviour is not running.";
            }

            var settlement = MobileParty.MainParty?.CurrentSettlement?.StringId;
            var heroes = new Dictionary<string, string>();
            foreach (var argument in args.Skip(1))
            {
                var pair = argument.Split(new[] { '=' }, 2);
                if (pair.Length != 2 || !ScopeNames.IsValid(pair[0]) || heroes.ContainsKey(pair[0])
                    || CampaignContracts.FindHero(pair[1]) == null)
                {
                    return $"Invalid hero scope override: {argument}. Use scope=hero_id.";
                }

                heroes.Add(pair[0], pair[1]);
            }

            if (EventTriggers.IsDeathMemory(service.Find(args[0])?.Trigger) && !heroes.ContainsKey(EventService.DeceasedScope))
            {
                return "Supply deceased=hero_id to preview a death memory.";
            }

            var pending = service.PrepareById(args[0], settlement, owner: null, heroes, settlements: null, force: true, out var reason);
            if (pending == null)
            {
                return $"Not fired: {reason}.";
            }

            if (!behavior.Offer(pending, out reason))
            {
                return $"Not fired: {reason}.";
            }

            var scopes = string.Join(", ", pending.Context.HeroScopes.Select(p => $"{p.Key}={p.Value}")
                .Concat(pending.Context.SettlementScopes.Select(p => $"{p.Key}={p.Value}")));
            var blocked = EventsBehavior.CanShow(out var why) ? "Close the console to see it." : $"It will show once the map is free ({why}).";
            return $"{pending.Template.Id} is waiting to show{(scopes.Length == 0 ? string.Empty : $" with {scopes}")}. {blocked}";
        });

        /// <summary>loa.events lists the events, their cooldowns, the queue and the trigger chances.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("events", "loa")]
        public static string Events(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Events;
            var state = service.State;
            var now = LoaServices.Clock.Now;
            var text = new StringBuilder($"Random events {LoaServices.Settings.EventsEnabled}, frequency {LoaServices.Settings.EventFrequency:0.0}. ");
            text.Append(state.LastRandomDay <= EventState.Never ? "No random event yet." : $"Last random event {now - state.LastRandomDay:0.#} day(s) ago.");
            var behavior = EventsBehavior.Current;
            text.Append($"\nWaiting: {behavior?.Pending?.Template.Id ?? "-"}{(behavior?.IsShowing == true ? " (a window is open)" : string.Empty)}. ");
            text.Append(EventsBehavior.CanShow(out var why) ? "The map is free." : $"Can't show now: {why}.");
            text.Append("\nTrigger chances: ").Append(string.Join(", ", EventTriggers.All.Where(t => !EventTriggers.IsNeverRolled(t) && !EventTriggers.IsDeathMemory(t))
                .Select(t => $"{t} {service.TriggerChance(t) * 100f:0}%")));

            var events = service.All.OrderBy(e => e.Trigger).ThenBy(e => e.Id).ToList();
            text.Append($"\nEvents: {events.Count}");
            foreach (var e in events)
            {
                var last = state.LastFired(e.Id);
                var ready = service.IsOffCooldown(e, now) ? "ready" : "cooling down";
                text.Append($"\n  {e.Id} [{e.Trigger}{(e.Category == null ? string.Empty : ", " + e.Category)}] weight {e.Weight}, cooldown {e.CooldownDays}d, "
                    + $"{(last <= EventState.Never ? "never fired" : $"fired {now - last:0.#}d ago")}, {ready}");
            }

            text.Append($"\nQueued: {state.Queue.Count}");
            foreach (var q in state.Queue.OrderBy(q => q.Due))
            {
                text.Append($"\n  {q.EventId} in {q.Due - now:0.#}d{(q.Owner == null ? string.Empty : $" for {q.Owner}")}");
            }

            return text.ToString();
        });

        /// <summary>loa.flags lists the flags that are set and when they run out.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("flags", "loa")]
        public static string Flags(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var now = LoaServices.Clock.Now;
            var flags = LoaServices.Flags.Active(now).OrderBy(f => f.Key).ToList();
            if (flags.Count == 0)
            {
                return "No flags are set.";
            }

            return "Flags:\n" + string.Join("\n", flags.Select(f => $"  {f.Key}: {(f.Value < 0 ? "permanent" : $"{f.Value - now:0.#} day(s) left")}"));
        });

        /// <summary>loa.flag_set &lt;name&gt; [days] sets a flag, for good or for some days.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("flag_set", "loa")]
        public static string FlagSet(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.flag_set <name> [days]";
            }

            if (!FlagStore.IsValidName(args[0]))
            {
                return $"'{args[0]}' is not a flag name: lower case letters, digits and underscores, with an optional prefix: in front, up to 80 characters.";
            }

            double? days = null;
            if (args.Count > 1)
            {
                if (!double.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var d) || d <= 0)
                {
                    return $"'{args[1]}' is not a number of days above 0.";
                }

                days = d;
            }

            LoaServices.Flags.Set(args[0], LoaServices.Clock.Now, days);
            return days == null ? $"Set {args[0]} for good." : $"Set {args[0]} for {days:0.#} day(s).";
        });

        /// <summary>loa.flag_clear &lt;name&gt; clears a flag.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("flag_clear", "loa")]
        public static string FlagClear(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.flag_clear <name>";
            }

            return LoaServices.Flags.Clear(args[0]) ? $"Cleared {args[0]}." : $"{args[0]} was not set.";
        });
    }
}
