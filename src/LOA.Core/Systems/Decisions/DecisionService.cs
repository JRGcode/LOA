using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Decisions
{
    /// <summary>When each decision was last taken (C16). Saved by DecisionsBehavior as loa_decisions.</summary>
    public sealed class DecisionState
    {
        public const double Never = -100000;

        private readonly Dictionary<string, double> _taken = new Dictionary<string, double>(StringComparer.Ordinal);

        public double LastTaken(string decisionId) => _taken.TryGetValue(decisionId, out var day) ? day : Never;

        public bool HasTaken(string decisionId) => _taken.ContainsKey(decisionId);

        public void MarkTaken(string decisionId, double day) => _taken[decisionId] = day;

        public bool Forget(string decisionId) => _taken.Remove(decisionId);

        public List<string> Save() =>
            _taken.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "|" + t.Value.ToString("R", CultureInfo.InvariantCulture)).ToList();

        /// <summary>Replaces the state with saved lines. Returns how many damaged lines were skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            _taken.Clear();
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var parts = (line ?? string.Empty).Split('|');
                if (parts.Length != 2 || parts[0].Length == 0 || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var day))
                {
                    skipped++;
                    continue;
                }

                _taken[parts[0]] = day;
            }

            return skipped;
        }
    }

    /// <summary>A decision as the Decisions tab shows it: whether it can be taken, why not, and what it does.</summary>
    public sealed class DecisionView
    {
        public DecisionView(DecisionTemplate template, bool enabled, IReadOnlyList<ScriptLine> reasons, IReadOnlyList<ScriptLine> effects, double cooldownLeft)
        {
            Template = template;
            Enabled = enabled;
            Reasons = reasons;
            Effects = effects;
            CooldownLeft = cooldownLeft;
        }

        public DecisionTemplate Template { get; }

        public bool Enabled { get; }

        /// <summary>The failing requirements, and the cooldown if it is still running.</summary>
        public IReadOnlyList<ScriptLine> Reasons { get; }

        /// <summary>The cost and the outcome, as lines for the panel.</summary>
        public IReadOnlyList<ScriptLine> Effects { get; }
        public IReadOnlyList<(ScriptLine Line, bool Met, int Depth)> Requirements { get; internal set; } = Array.Empty<(ScriptLine, bool, int)>();

        /// <summary>Days until it can be taken again, 0 when it can.</summary>
        public double CooldownLeft { get; }
    }

    /// <summary>
    /// Decisions (C16): deliberate actions the player takes from the camp screen, as in CK3. ShowIf lists one,
    /// ValidIf and the cooldown say whether it can be taken now, and its effects are its cost and its outcome.
    /// Taking one raises <see cref="Taken"/>, which chains read for their &lt;Entry type="decision"&gt;.
    /// Built fresh for each call from <see cref="LoaServices"/>, so it holds no state of its own.
    /// </summary>
    public sealed class DecisionService
    {
        public const string SystemName = "Decisions";

        private readonly ContentRegistry<DecisionTemplate>? _decisions;
        private readonly DecisionState _state;
        private readonly IGameClock _clock;
        private readonly Func<string, ScriptContext> _newContext;

        public DecisionService(ContentRegistry<DecisionTemplate>? decisions, DecisionState state, IGameClock clock, Func<string, ScriptContext> newContext, bool enabled)
        {
            _decisions = decisions;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _newContext = newContext ?? throw new ArgumentNullException(nameof(newContext));
            Enabled = enabled;
        }

        /// <summary>Raised after a decision is taken, with the context its effects ran in. Static so stateless services share it.</summary>
        public static event Action<DecisionTemplate, ScriptContext>? Taken;

        public bool Enabled { get; }

        public DecisionState State => _state;

        public IEnumerable<DecisionTemplate> All => _decisions?.Entries.Select(e => e.Value) ?? Enumerable.Empty<DecisionTemplate>();

        public DecisionTemplate? Find(string id) => _decisions?.Find(id);

        /// <summary>The decisions the player can see now, by category and then title id, with why any can't be taken.</summary>
        public List<DecisionView> Visible()
        {
            var views = new List<DecisionView>();
            if (!Enabled)
            {
                return views;
            }

            foreach (var template in All.OrderBy(d => d.Category ?? string.Empty, StringComparer.Ordinal).ThenBy(d => d.Id, StringComparer.Ordinal))
            {
                if (template.Once && _state.HasTaken(template.Id))
                {
                    continue;
                }

                var context = NewContext(template);
                if (template.ShowIf != null && !Passes(template.ShowIf, context))
                {
                    continue;
                }

                views.Add(View(template, context));
            }

            return views;
        }

        /// <summary>One decision's view whether or not it is listed, for the console.</summary>
        public DecisionView? ViewOf(string id)
        {
            var template = Find(id);
            return template == null ? null : View(template, NewContext(template));
        }

        /// <summary>Takes a decision: checks it again, runs its effects and starts its cooldown. Force skips the checks (console).</summary>
        public bool Take(string id, bool force, out string message, out IReadOnlyList<ScriptLine> lines)
        {
            lines = Array.Empty<ScriptLine>();
            var template = Find(id);
            if (template == null)
            {
                message = $"there is no decision \"{id}\"";
                return false;
            }

            if (!Enabled && !force)
            {
                message = "decisions are switched off";
                return false;
            }

            var context = NewContext(template);
            if (!force)
            {
                if (template.Once && _state.HasTaken(template.Id))
                {
                    message = "it can only be taken once, and it has been";
                    return false;
                }

                if (template.ShowIf != null && !Passes(template.ShowIf, context))
                {
                    message = "it isn't open to you now";
                    return false;
                }

                var view = View(template, context);
                if (!view.Enabled)
                {
                    message = string.Join("; ", view.Reasons.Select(r => r.Plain()));
                    return false;
                }
            }

            lines = ScriptDescriber.Effects(template.Effects, context);
            _state.MarkTaken(template.Id, _clock.Now);
            EffectRunner.Run(template.Effects, context, SystemName);
            LoaLog.Info(SystemName, $"Took {template.Id}{(force ? " (forced)" : string.Empty)}");
            try
            {
                Taken?.Invoke(template, context);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"A listener failed after {template.Id} was taken", ex);
            }

            message = $"took {template.Id}";
            return true;
        }

        public double CooldownLeft(DecisionTemplate template)
        {
            var left = _state.LastTaken(template.Id) + template.CooldownDays - _clock.Now;
            return left > 0 ? left : 0;
        }

        private DecisionView View(DecisionTemplate template, ScriptContext context)
        {
            var reasons = new List<ScriptLine>();
            if (template.ValidIf != null && !Passes(template.ValidIf, context))
            {
                reasons.AddRange(ScriptDescriber.FailingConditions(template.ValidIf, context));
            }

            var cooldown = CooldownLeft(template);
            if (cooldown > 0)
            {
                reasons.Add(new ScriptLine("{=loa_decision_cooldown}Can be taken again in {DAYS} days", false,
                    ("DAYS", Math.Ceiling(cooldown).ToString("0", CultureInfo.InvariantCulture))));
            }

            return new DecisionView(template, reasons.Count == 0, reasons, ScriptDescriber.Effects(template.Effects, context), cooldown)
            {
                Requirements = ScriptDescriber.Requirements(template.ValidIf, context).ToList(),
            };
        }

        private ScriptContext NewContext(DecisionTemplate template)
        {
            var context = _newContext("decision:" + template.Id);
            context.SpawnOwner = "decision:" + template.Id;
            return context;
        }

        private static bool Passes(ICondition condition, ScriptContext context) => EffectRunner.Check(condition, context, SystemName).Passed;
    }
}
