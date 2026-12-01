using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LOA.Systems.Events
{
    /// <summary>An event waiting to fire: a follow-up from start_event, or a chain's event objective.</summary>
    public sealed class QueuedEvent
    {
        public QueuedEvent(string eventId, double due, string? owner, IReadOnlyDictionary<string, string>? heroes, IReadOnlyDictionary<string, string>? settlements)
        {
            EventId = eventId;
            Due = due;
            Owner = owner;
            Heroes = Copy(heroes);
            Settlements = Copy(settlements);
        }

        private static Dictionary<string, string> Copy(IReadOnlyDictionary<string, string>? scopes)
        {
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in scopes ?? new Dictionary<string, string>())
            {
                copy[pair.Key] = pair.Value;
            }

            return copy;
        }

        public string EventId { get; }

        /// <summary>The campaign day it fires on or after.</summary>
        public double Due { get; }

        /// <summary>Who wants the outcome, e.g. "chain:loa:oathbreaker". Null for a plain follow-up.</summary>
        public string? Owner { get; }

        /// <summary>Hero scopes carried over from the event or chain that queued it.</summary>
        public Dictionary<string, string> Heroes { get; }

        public Dictionary<string, string> Settlements { get; }
    }

    /// <summary>
    /// What the events system saves (C15) under loa_events: per-event and per-category cooldowns, the day the last
    /// random event fired, and the queue. Lines: "L|day" (last random), "E|event|day", "C|category|day",
    /// "Q|event|due|owner|hero scopes|settlement scopes" with scopes as name=id;name=id.
    /// </summary>
    public sealed class EventState
    {
        public const double Never = -100000;

        private readonly Dictionary<string, double> _eventDays = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _categoryDays = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly List<QueuedEvent> _queue = new List<QueuedEvent>();

        /// <summary>The day the last random event fired.</summary>
        public double LastRandomDay { get; set; } = Never;

        public IReadOnlyList<QueuedEvent> Queue => _queue;

        public double LastFired(string eventId) => _eventDays.TryGetValue(eventId, out var day) ? day : Never;

        public double CategoryLastFired(string category) => _categoryDays.TryGetValue(category, out var day) ? day : Never;

        public void MarkFired(string eventId, string? category, double day, bool random)
        {
            _eventDays[eventId] = day;
            if (category != null)
            {
                _categoryDays[category] = day;
            }

            if (random)
            {
                LastRandomDay = day;
            }
        }

        public void Enqueue(QueuedEvent queued) => _queue.Add(queued);

        public bool Remove(QueuedEvent queued) => _queue.Remove(queued);

        /// <summary>Drops every queued event an owner asked for, e.g. when a chain ends.</summary>
        public int RemoveOwnedBy(string owner) => _queue.RemoveAll(q => q.Owner == owner);

        /// <summary>The queued events due on <paramref name="now"/>, soonest first.</summary>
        public List<QueuedEvent> Due(double now) => _queue.Where(q => q.Due <= now).OrderBy(q => q.Due).ToList();

        public List<string> Save()
        {
            var lines = new List<string> { "L|" + Number(LastRandomDay) };
            lines.AddRange(_eventDays.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => "E|" + e.Key + "|" + Number(e.Value)));
            lines.AddRange(_categoryDays.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => "C|" + e.Key + "|" + Number(e.Value)));
            lines.AddRange(_queue.Select(q => string.Join("|", "Q", q.EventId, Number(q.Due), q.Owner ?? string.Empty, Scopes(q.Heroes), Scopes(q.Settlements))));
            return lines;
        }

        /// <summary>Replaces the state with saved lines. Returns how many damaged lines were skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            _eventDays.Clear();
            _categoryDays.Clear();
            _queue.Clear();
            LastRandomDay = Never;
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var parts = (line ?? string.Empty).Split('|');
                if (!TryLoad(parts))
                {
                    skipped++;
                }
            }

            return skipped;
        }

        private bool TryLoad(string[] parts)
        {
            switch (parts[0])
            {
                case "L" when parts.Length == 2 && TryNumber(parts[1], out var last):
                    LastRandomDay = last;
                    return true;
                case "E" when parts.Length == 3 && parts[1].Length > 0 && TryNumber(parts[2], out var day):
                    _eventDays[parts[1]] = day;
                    return true;
                case "C" when parts.Length == 3 && parts[1].Length > 0 && TryNumber(parts[2], out var categoryDay):
                    _categoryDays[parts[1]] = categoryDay;
                    return true;
                case "Q" when parts.Length == 6 && parts[1].Length > 0 && TryNumber(parts[2], out var due)
                    && TryScopes(parts[4], out var heroes) && TryScopes(parts[5], out var settlements):
                    _queue.Add(new QueuedEvent(parts[1], due, parts[3].Length == 0 ? null : parts[3], heroes, settlements));
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Whether a value can go in a saved line: no separators.</summary>
        public static bool IsSaveable(string? value) => value != null && value.IndexOfAny(new[] { '|', ';', '=', '\n', '\r' }) < 0;

        internal static string Scopes(IReadOnlyDictionary<string, string> scopes) =>
            string.Join(";", scopes.Where(s => IsSaveable(s.Key) && IsSaveable(s.Value)).OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Key + "=" + s.Value));

        internal static bool TryScopes(string text, out Dictionary<string, string> scopes)
        {
            scopes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var equals = pair.IndexOf('=');
                if (equals <= 0 || equals == pair.Length - 1)
                {
                    return false;
                }

                scopes[pair.Substring(0, equals)] = pair.Substring(equals + 1);
            }

            return true;
        }

        private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static bool TryNumber(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
