using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Services.Modifiers
{
    /// <summary>
    /// The bonus stack. Every LOA bonus goes in here, and game models and LOA systems read it back out.
    /// Design: "Troops and rewards", The bonus stack. Flat values add first, then percentages sum and
    /// apply once, and each stat can cap LOA's percent total.
    /// </summary>
    public sealed class ModifierService
    {
        private readonly IGameClock _clock;
        private readonly Dictionary<string, StatDefinition> _stats = new Dictionary<string, StatDefinition>(StringComparer.Ordinal);
        private readonly List<Modifier> _modifiers = new List<Modifier>();

        public ModifierService(IGameClock clock, IEnumerable<StatDefinition>? stats = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            foreach (var stat in stats ?? StatCatalog.Defaults)
            {
                _stats[stat.Key] = stat;
            }
        }

        /// <summary>Raised after any add or remove, so models can refresh cached values.</summary>
        public event Action? Changed;

        /// <summary>Adds a modifier. One source has at most one modifier per stat, so this replaces any earlier one.</summary>
        public void Add(Modifier modifier)
        {
            if (modifier == null)
            {
                throw new ArgumentNullException(nameof(modifier));
            }

            _modifiers.RemoveAll(m => m.SourceId == modifier.SourceId && m.Stat == modifier.Stat);
            _modifiers.Add(modifier);
            Changed?.Invoke();
        }

        /// <summary>Removes every modifier from a source, e.g. when an artifact is unequipped. Returns how many went.</summary>
        public int RemoveSource(string sourceId)
        {
            var removed = _modifiers.RemoveAll(m => m.SourceId == sourceId);
            if (removed > 0)
            {
                Changed?.Invoke();
            }

            return removed;
        }

        /// <summary>Removes every source whose id starts with the prefix, e.g. all console test modifiers.</summary>
        public int RemoveSourcesStartingWith(string prefix)
        {
            var removed = _modifiers.RemoveAll(m => m.SourceId.StartsWith(prefix, StringComparison.Ordinal));
            if (removed > 0)
            {
                Changed?.Invoke();
            }

            return removed;
        }

        /// <summary>Drops modifiers whose end day has passed. Queries already ignore them; this frees them.</summary>
        public int RemoveExpired()
        {
            var now = _clock.Now;
            var removed = _modifiers.RemoveAll(m => !m.IsActiveAt(now));
            if (removed > 0)
            {
                Changed?.Invoke();
            }

            return removed;
        }

        /// <summary>
        /// Replaces every modifier with a loaded set, e.g. from a save. The one-per-source-and-stat rule still
        /// holds: a later duplicate replaces an earlier one. Raises <see cref="Changed"/> once.
        /// </summary>
        public void Restore(IEnumerable<Modifier> modifiers)
        {
            if (modifiers == null)
            {
                throw new ArgumentNullException(nameof(modifiers));
            }

            _modifiers.Clear();
            foreach (var modifier in modifiers)
            {
                if (modifier == null)
                {
                    continue;
                }

                _modifiers.RemoveAll(m => m.SourceId == modifier.SourceId && m.Stat == modifier.Stat);
                _modifiers.Add(modifier);
            }

            Changed?.Invoke();
        }

        /// <summary>Every modifier still in effect, in the order added.</summary>
        public IReadOnlyList<Modifier> GetActive()
        {
            var now = _clock.Now;
            return _modifiers.Where(m => m.IsActiveAt(now)).ToList();
        }

        public StatDefinition? GetDefinition(string stat) => _stats.TryGetValue(stat, out var definition) ? definition : null;

        /// <summary>What LOA adds to a stat now, with the cap applied.</summary>
        public StatBreakdown Calculate(string stat)
        {
            var now = _clock.Now;
            var active = _modifiers.Where(m => m.Stat == stat && m.IsActiveAt(now)).ToList();

            return Sum(stat, active, GetDefinition(stat)?.PercentCap);
        }

        /// <summary>Calculates a modifier scoped to the current calculation, such as a pursuit speed bonus for one party.</summary>
        internal static StatBreakdown CalculateScoped(Modifier modifier) => Sum(modifier.Stat, new[] { modifier }, null);

        private static StatBreakdown Sum(string stat, IReadOnlyList<Modifier> active, float? cap)
        {
            var flat = 0f;
            var percent = 0f;
            foreach (var modifier in active)
            {
                if (modifier.Kind == ModifierKind.Flat)
                {
                    flat += modifier.Value;
                }
                else
                {
                    percent += modifier.Value;
                }
            }

            var capReduction = 0f;
            if (cap.HasValue && percent > cap.Value)
            {
                capReduction = percent - cap.Value;
                percent = cap.Value;
            }

            return new StatBreakdown(stat, active, flat, percent, capReduction);
        }
    }
}
