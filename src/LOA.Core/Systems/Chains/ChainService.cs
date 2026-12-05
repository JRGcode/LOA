using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Decisions;
using LOA.Systems.Events;

namespace LOA.Systems.Chains
{
    public enum ChainNoticeKind
    {
        Started,
        StageChanged,
        Ended,
    }

    /// <summary>Something the player should hear about a chain: it started, moved on or ended. The behaviour shows it.</summary>
    public sealed class ChainNotice
    {
        public ChainNotice(ChainNoticeKind kind, ChainTemplate chain, string? stageId, string? text, string? result, ChainRun run)
        {
            Kind = kind;
            Chain = chain;
            StageId = stageId;
            Text = text;
            Result = result;
            Heroes = new Dictionary<string, string>(run.Heroes, StringComparer.Ordinal);
            Settlements = new Dictionary<string, string>(run.Settlements, StringComparer.Ordinal);
        }

        public ChainNoticeKind Kind { get; }

        public ChainTemplate Chain { get; }

        public string? StageId { get; }

        /// <summary>The stage's journal text, or the ending's outcome text.</summary>
        public string? Text { get; }

        /// <summary>For an ending: the ending stage, or "expired", "failed" or "stopped".</summary>
        public string? Result { get; }

        /// <summary>The chain's hero scopes, so the text can name them.</summary>
        public IReadOnlyDictionary<string, string> Heroes { get; }

        /// <summary>The chain's settlement scopes.</summary>
        public IReadOnlyDictionary<string, string> Settlements { get; }
    }

    /// <summary>One objective as the journal shows it.</summary>
    public sealed class ChainObjectiveView
    {
        public ChainObjectiveView(ChainObjectiveTemplate objective, bool done, double? dueInDays = null)
        {
            Objective = objective;
            Done = done;
            DueInDays = dueInDays;
        }

        public ChainObjectiveTemplate Objective { get; }

        public bool Done { get; }

        /// <summary>For an event objective still waiting on its delay, the days until it opens; otherwise null.</summary>
        public double? DueInDays { get; }
    }

    /// <summary>A running chain as the journal shows it.</summary>
    public sealed class ChainJournalEntry
    {
        public ChainJournalEntry(ChainTemplate chain, ChainRun run, ChainStageTemplate stage, IReadOnlyList<ChainObjectiveView> objectives, double? daysLeft)
        {
            Chain = chain;
            Run = run;
            Stage = stage;
            Objectives = objectives;
            DaysLeft = daysLeft;
        }

        public ChainTemplate Chain { get; }

        public ChainRun Run { get; }

        public ChainStageTemplate Stage { get; }

        public IReadOnlyList<ChainObjectiveView> Objectives { get; }

        /// <summary>Days before the stage expires, or null if it never does.</summary>
        public double? DaysLeft { get; }
    }

    /// <summary>A talk_to objective waiting on a conversation with a hero.</summary>
    public sealed class ChainTalk
    {
        public ChainTalk(string chainId, int objective, string eventId)
        {
            ChainId = chainId;
            Objective = objective;
            EventId = eventId;
        }

        public string ChainId { get; }

        public int Objective { get; }

        public string EventId { get; }
    }

    /// <summary>
    /// Chains (C17): authored stories in stages. A chain starts from an event option, a decision, an LOA start or a
    /// start_chain effect, saves its scopes, and moves stage to stage. A stage's objectives are events to answer,
    /// heroes to talk to, places to reach, parties to beat, conditions to meet and days to wait. When they are all
    /// done the stage runs OnSuccess; an event's chosen option can branch first; days running out runs OnExpire;
    /// a lost party runs OnFail. A stage with no objectives is an ending: its OnStart is the outcome and the chain
    /// ends. Ending a chain drops its queued events and releases the parties it spawned.
    /// Built fresh for each call from <see cref="LoaServices"/>; the state is in <see cref="ChainState"/>.
    /// </summary>
    public sealed class ChainService : IChainStarter
    {
        public const string SystemName = "Chains";
        public const string OwnerPrefix = "chain:";
        public const string Expired = "expired";
        public const string Failed = "failed";
        public const string Stopped = "stopped";

        /// <summary>How many stages one change may pass through before LOA assumes the stages loop.</summary>
        public const int MaxSteps = 16;

        private static readonly string[] SettlementKinds = { "town:", "castle:", "village:", "hideout:", "settlement:" };

        private readonly ContentRegistry<ChainTemplate>? _chains;
        private readonly ChainState _state;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly Func<string, ScriptContext> _newContext;
        private readonly EventService? _events;

        public ChainService(ContentRegistry<ChainTemplate>? chains, ChainState state, IRandom random, IGameClock clock, Func<string, ScriptContext> newContext,
            EventService? events, bool enabled)
        {
            _chains = chains;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _newContext = newContext ?? throw new ArgumentNullException(nameof(newContext));
            _events = events;
            Enabled = enabled;
        }

        /// <summary>Raised when a chain starts, moves to a stage or ends. Static so stateless services share it.</summary>
        public static event Action<ChainNotice>? Noticed;

        /// <summary>Whether new chains may start. Running chains go on with the switch off, so none is left stuck.</summary>
        public bool Enabled { get; }

        public ChainState State => _state;

        public IEnumerable<ChainTemplate> All => _chains?.Entries.Select(e => e.Value) ?? Enumerable.Empty<ChainTemplate>();

        public ChainTemplate? Find(string id) => _chains?.Find(id);

        public bool Exists(string chainId) => _chains?.Contains(chainId) ?? false;

        public bool IsRunning(string chainId) => _state.Run(chainId) != null;

        public string? EndedWith(string chainId) => _state.LastEnd(chainId)?.Result;

        /// <summary>"town:town_S5" and "town_S5" both mean the settlement with the StringId town_S5.</summary>
        public static string NormalizeSettlementId(string id)
        {
            var trimmed = (id ?? string.Empty).Trim();
            foreach (var kind in SettlementKinds)
            {
                if (trimmed.StartsWith(kind, StringComparison.Ordinal))
                {
                    return trimmed.Substring(kind.Length);
                }
            }

            return trimmed;
        }

        public bool Start(string chainId, ScriptContext from, out string reason) =>
            Start(chainId, from?.HeroScopes, from?.SettlementScopes, force: false, out reason);

        /// <summary>
        /// Starts a chain with these scopes, then picks its saved scopes and enters its first stage. Force skips the
        /// switch and the once-only rule (console). False, with a reason, if it can't start.
        /// </summary>
        public bool Start(string chainId, IReadOnlyDictionary<string, string>? heroes, IReadOnlyDictionary<string, string>? settlements, bool force, out string reason)
        {
            var chain = Find(chainId);
            if (chain == null)
            {
                reason = $"there is no chain \"{chainId}\"";
                return false;
            }

            if (!Enabled && !force)
            {
                reason = "chains are switched off";
                return false;
            }

            if (_state.Run(chain.Id) != null)
            {
                reason = $"{chain.Id} is already running";
                return false;
            }

            if (!chain.Repeatable && !force && _state.LastEnd(chain.Id) != null)
            {
                reason = $"{chain.Id} has already run and isn't repeatable";
                return false;
            }

            if (chain.Stages.Count == 0)
            {
                reason = $"{chain.Id} has no stages";
                return false;
            }

            if (!EventState.IsSaveable(chain.Id))
            {
                reason = $"chain id \"{chain.Id}\" can't be saved";
                return false;
            }

            var now = _clock.Now;
            var run = new ChainRun(chain.Id, chain.Stages[0].Id, now, now);
            foreach (var pair in heroes ?? new Dictionary<string, string>())
            {
                run.Heroes[ScriptContext.NormalizeScopeName(pair.Key)] = pair.Value;
            }

            foreach (var pair in settlements ?? new Dictionary<string, string>())
            {
                run.Settlements[ScriptContext.NormalizeScopeName(pair.Key)] = pair.Value;
            }

            if (!PickScopes(chain, run, out reason))
            {
                return false;
            }

            _state.Add(run);
            LoaLog.Info(SystemName, $"Started {chain.Id}{(force ? " (forced)" : string.Empty)}");
            Notify(new ChainNotice(ChainNoticeKind.Started, chain, run.StageId, chain.JournalText, null, run));
            EnterStage(chain, run, chain.Stages[0].Id, 0, announce: false);
            reason = $"started {chain.Id}";
            return true;
        }

        /// <summary>Starts every chain whose &lt;Entry type="decision"&gt; names this decision.</summary>
        public void OnDecisionTaken(DecisionTemplate decision, ScriptContext context)
        {
            foreach (var chain in All.Where(c => c.Entries.Any(e => e.Type == ChainEntryTypes.Decision && e.Id == decision.Id)).ToList())
            {
                StartFromEntry(chain, context.HeroScopes, context.SettlementScopes, "decision " + decision.Id);
            }
        }

        /// <summary>
        /// Starts every chain whose &lt;Entry type="start"&gt; names this LOA start (Phase 6), with the start's
        /// companions as hero scopes, so a SaveScope of the same name takes the companion instead of picking.
        /// </summary>
        public void OnStartChosen(string startId, IReadOnlyDictionary<string, string>? heroes = null)
        {
            foreach (var chain in All.Where(c => c.Entries.Any(e => e.Type == ChainEntryTypes.Start && e.Id == startId)).ToList())
            {
                StartFromEntry(chain, heroes, null, "start " + startId);
            }
        }

        /// <summary>
        /// An event was answered. If a chain owns it, its objective is done or a branch moves the chain on. Chains
        /// whose &lt;Entry type="event_option"&gt; names the option start, with the event's scopes.
        /// </summary>
        public void OnEventResolved(EventOutcome outcome)
        {
            if (outcome.Owner != null && outcome.Owner.StartsWith(OwnerPrefix, StringComparison.Ordinal))
            {
                var run = _state.Run(outcome.Owner.Substring(OwnerPrefix.Length));
                var chain = run == null ? null : Find(run.ChainId);
                if (run != null && chain != null)
                {
                    Answered(chain, run, outcome);
                }
            }

            foreach (var chain in All.Where(c => c.Entries.Any(e => e.Type == ChainEntryTypes.EventOption && e.Id == outcome.EventId && e.Option == outcome.OptionId)).ToList())
            {
                StartFromEntry(chain, outcome.Heroes, outcome.Settlements, $"event {outcome.EventId} option {outcome.OptionId}");
            }
        }

        /// <summary>The player entered a settlement: travel_to objectives there are reached.</summary>
        public void OnSettlementEntered(string settlementId)
        {
            foreach (var run in _state.Runs)
            {
                var chain = Find(run.ChainId);
                var stage = chain?.Stage(run.StageId);
                if (chain == null || stage == null)
                {
                    continue;
                }

                var version = run.Version;
                for (var i = 0; i < stage.Objectives.Count; i++)
                {
                    if (run.Version != version || !_state.IsRunning(run))
                    {
                        break;
                    }

                    var objective = stage.Objectives[i];
                    if (objective.Type == ChainObjectiveTypes.TravelTo && !run.Done.Contains(i) && TargetOf(run, objective) == settlementId)
                    {
                        Arrive(chain, run, stage, i);
                    }
                }
            }
        }

        /// <summary>A party left the map. A chain's party beaten is its objective done; one lost any other way fails the stage.</summary>
        public void OnPartyEnded(SpawnRecord record, SpawnEndReason reason)
        {
            if (record == null || reason == SpawnEndReason.Released || !record.OwnerId.StartsWith(OwnerPrefix, StringComparison.Ordinal))
            {
                return;
            }

            var run = _state.Run(record.OwnerId.Substring(OwnerPrefix.Length));
            var chain = run == null ? null : Find(run.ChainId);
            var stage = chain?.Stage(run!.StageId);
            if (run == null || chain == null || stage == null)
            {
                return;
            }

            foreach (var pair in run.Parties.Where(p => p.Value == record.PartyId).ToList())
            {
                run.Parties.Remove(pair.Key);
                if (reason == SpawnEndReason.Defeated)
                {
                    run.Done.Add(pair.Key);
                    LoaLog.Info(SystemName, $"{chain.Id}: beat {record.PartyId}");
                    CheckDone(chain, run, stage, 0);
                }
                else
                {
                    LoaLog.Info(SystemName, $"{chain.Id}: {record.PartyId} got away ({reason})");
                    Fail(chain, run, stage, 0);
                }

                return;
            }
        }

        /// <summary>Checks every running chain: stage days, wait and condition objectives, and arrivals. Called hourly.</summary>
        public void Tick()
        {
            foreach (var run in _state.Runs)
            {
                var chain = Find(run.ChainId);
                if (chain == null)
                {
                    continue;
                }

                var stage = chain.Stage(run.StageId);
                if (stage != null)
                {
                    Evaluate(chain, run, stage, 0);
                }
            }
        }

        /// <summary>Ends runs whose chain or stage is gone, e.g. after a content pack was removed. Called on load.</summary>
        public int EndBroken()
        {
            var ended = 0;
            foreach (var run in _state.Runs)
            {
                var chain = Find(run.ChainId);
                if (chain != null && chain.Stage(run.StageId) != null)
                {
                    continue;
                }

                LoaLog.Warn(SystemName, $"Ended {run.ChainId}: its {(chain == null ? "chain" : "stage " + run.StageId)} is no longer loaded");
                CleanUp(run, all: true);
                _state.End(run, _clock.Now, Failed);
                ended++;
            }

            return ended;
        }

        /// <summary>Ends a running chain without an outcome (console).</summary>
        public bool Stop(string chainId, out string reason)
        {
            var run = _state.Run(chainId);
            var chain = run == null ? null : Find(run.ChainId);
            if (run == null)
            {
                reason = $"{chainId} isn't running";
                return false;
            }

            if (chain == null)
            {
                CleanUp(run, all: true);
                _state.End(run, _clock.Now, Stopped);
            }
            else
            {
                Finish(chain, run, Stopped, null, dropEvents: true);
            }

            reason = $"stopped {chainId}";
            return true;
        }

        /// <summary>Moves a running chain straight to a stage (console). The stage's OnStart runs; the old stage's exits don't.</summary>
        public bool GoTo(string chainId, string stageId, out string reason)
        {
            var run = _state.Run(chainId);
            var chain = run == null ? null : Find(run.ChainId);
            if (run == null || chain == null)
            {
                reason = $"{chainId} isn't running";
                return false;
            }

            if (chain.Stage(stageId) == null)
            {
                reason = $"{chainId} has no stage \"{stageId}\". Stages: {string.Join(", ", chain.Stages.Select(s => s.Id))}";
                return false;
            }

            CleanUp(run, all: false);
            EnterStage(chain, run, stageId, 0);
            reason = _state.IsRunning(run) ? $"{chainId} is on {run.StageId}" : $"{chainId} ended with {EndedWith(chainId)}";
            return true;
        }

        /// <summary>talk_to objectives waiting on a conversation with this hero.</summary>
        public List<ChainTalk> TalksWith(string heroId)
        {
            var talks = new List<ChainTalk>();
            foreach (var run in _state.Runs)
            {
                var stage = Find(run.ChainId)?.Stage(run.StageId);
                if (stage == null)
                {
                    continue;
                }

                for (var i = 0; i < stage.Objectives.Count; i++)
                {
                    var objective = stage.Objectives[i];
                    if (objective.Type == ChainObjectiveTypes.TalkTo && objective.EventId != null && !run.Done.Contains(i) && !run.Fired.Contains(i)
                        && objective.Scope != null && run.Heroes.TryGetValue(ScriptContext.NormalizeScopeName(objective.Scope), out var target) && target == heroId)
                    {
                        talks.Add(new ChainTalk(run.ChainId, i, objective.EventId));
                    }
                }
            }

            return talks;
        }

        /// <summary>The player chose to talk about a talk_to objective: its event is queued to show after the conversation.</summary>
        public bool Talk(ChainTalk talk, out string reason)
        {
            var run = _state.Run(talk.ChainId);
            if (run == null || run.Fired.Contains(talk.Objective) || run.Done.Contains(talk.Objective))
            {
                reason = "that conversation has already happened";
                return false;
            }

            if (!Queue(run, talk.EventId, 0, out reason))
            {
                return false;
            }

            run.Fired.Add(talk.Objective);
            return true;
        }

        /// <summary>The running chains for the journal, in the order they started.</summary>
        public List<ChainJournalEntry> Journal()
        {
            var entries = new List<ChainJournalEntry>();
            foreach (var run in _state.Runs)
            {
                var chain = Find(run.ChainId);
                var stage = chain?.Stage(run.StageId);
                if (chain == null || stage == null)
                {
                    continue;
                }

                var now = _clock.Now;
                var objectives = stage.Objectives.Select((o, i) =>
                {
                    var done = run.Done.Contains(i);
                    var due = run.StageDay + o.Days - now;
                    return new ChainObjectiveView(o, done, !done && o.Type == ChainObjectiveTypes.Event && due > 0 ? due : (double?)null);
                }).ToList();
                double? left = stage.Days > 0 ? Math.Max(0, run.StageDay + stage.Days - _clock.Now) : (double?)null;
                entries.Add(new ChainJournalEntry(chain, run, stage, objectives, left));
            }

            return entries;
        }

        /// <summary>A context for the run's scripts: its scopes, its owner, and the events and chains services.</summary>
        public ScriptContext Context(ChainRun run)
        {
            var context = _newContext(run.Owner);
            context.SpawnOwner = run.Owner;
            foreach (var pair in run.Heroes)
            {
                context.SetScope(pair.Key, pair.Value);
            }

            foreach (var pair in run.Settlements)
            {
                context.SetSettlementScope(pair.Key, pair.Value);
            }

            if (_events != null)
            {
                context.Events = _events;
            }

            context.Chains ??= this;
            return context;
        }

        private void StartFromEntry(ChainTemplate chain, IReadOnlyDictionary<string, string>? heroes, IReadOnlyDictionary<string, string>? settlements, string from)
        {
            if (_state.Run(chain.Id) != null || (!chain.Repeatable && _state.LastEnd(chain.Id) != null))
            {
                return;
            }

            if (!Start(chain.Id, heroes, settlements, force: false, out var reason))
            {
                LoaLog.Info(SystemName, $"{chain.Id} did not start from {from}: {reason}");
            }
        }

        private bool PickScopes(ChainTemplate chain, ChainRun run, out string reason)
        {
            var context = Context(run);
            var here = context.PlayerParty?.SettlementId;
            foreach (var scope in chain.Scopes)
            {
                var name = ScriptContext.NormalizeScopeName(scope.Name);
                if (scope.IsSettlement)
                {
                    if (run.Settlements.ContainsKey(name))
                    {
                        continue;
                    }

                    var id = NormalizeSettlementId(scope.SettlementId!);
                    if (context.Settlements != null && !context.Settlements.SettlementExists(id))
                    {
                        if (scope.Optional)
                        {
                            continue;
                        }

                        reason = $"settlement \"{scope.SettlementId}\" of scope \"{scope.Name}\" doesn't exist";
                        return false;
                    }

                    run.Settlements[name] = id;
                    context.SetSettlementScope(name, id);
                    continue;
                }

                if (run.Heroes.ContainsKey(name))
                {
                    continue;
                }

                var picked = PickHero(scope, context, here);
                if (picked != null)
                {
                    run.Heroes[name] = picked;
                    context.SetScope(name, picked);
                }
                else if (!scope.Optional)
                {
                    reason = $"no hero fits scope \"{scope.Name}\" ({scope.Pick})";
                    return false;
                }
            }

            reason = string.Empty;
            return true;
        }

        private string? PickHero(ChainScopeTemplate scope, ScriptContext context, string? settlementId)
        {
            if (context.Heroes == null || scope.Pick == null)
            {
                return null;
            }

            var candidates = context.Heroes.Candidates(scope.Pick, settlementId).Where(h => !context.HeroScopes.Values.Contains(h)).ToList();
            for (var i = candidates.Count - 1; i > 0; i--)
            {
                var j = _random.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            foreach (var candidate in candidates)
            {
                if (scope.Filter == null)
                {
                    return candidate;
                }

                context.SetScope(scope.Name, candidate);
                var previous = context.DefaultScope;
                context.DefaultScope = scope.Name;
                try
                {
                    if (Passes(scope.Filter, context))
                    {
                        return candidate;
                    }
                }
                finally
                {
                    context.DefaultScope = previous;
                }
            }

            context.ClearScope(scope.Name);
            return null;
        }

        private void EnterStage(ChainTemplate chain, ChainRun run, string stageId, int steps, bool announce = true)
        {
            if (steps > MaxSteps)
            {
                LoaLog.Error(SystemName, $"{chain.Id}: more than {MaxSteps} stages in one go; the stages loop. Ending it");
                Finish(chain, run, Failed, null, dropEvents: true);
                return;
            }

            var stage = chain.Stage(stageId);
            if (stage == null)
            {
                LoaLog.Error(SystemName, $"{chain.Id}: there is no stage \"{stageId}\". Ending it");
                Finish(chain, run, Failed, null, dropEvents: true);
                return;
            }

            run.StageId = stage.Id;
            run.StageDay = _clock.Now;
            run.Done.Clear();
            run.Fired.Clear();
            run.Parties.Clear();
            var version = ++run.Version;
            LoaLog.Info(SystemName, $"{chain.Id}: stage {stage.Id}");

            var context = Context(run);
            EffectRunner.Run(stage.OnStart, context, SystemName);
            if (run.Version != version || !_state.IsRunning(run))
            {
                return;
            }

            if (stage.IsEnding)
            {
                Finish(chain, run, stage.Id, stage.Text);
                return;
            }

            if (announce)
            {
                Notify(new ChainNotice(ChainNoticeKind.StageChanged, chain, stage.Id, stage.Text, null, run));
            }

            for (var i = 0; i < stage.Objectives.Count; i++)
            {
                var objective = stage.Objectives[i];
                if (objective.Type == ChainObjectiveTypes.Event && objective.EventId != null)
                {
                    if (!Queue(run, objective.EventId, objective.Days, out var reason))
                    {
                        LoaLog.Warn(SystemName, $"{chain.Id} stage {stage.Id}: {reason}");
                        Fail(chain, run, stage, steps + 1);
                        return;
                    }

                    run.Fired.Add(i);
                }
                else if (objective.Type == ChainObjectiveTypes.DefeatParty && objective.Spawn != null)
                {
                    if (!SpawnFor(run, objective, context, out var partyId, out var reason))
                    {
                        LoaLog.Warn(SystemName, $"{chain.Id} stage {stage.Id}: could not spawn {objective.Spawn}: {reason}");
                        Fail(chain, run, stage, steps + 1);
                        return;
                    }

                    run.Parties[i] = partyId;
                }
            }

            Evaluate(chain, run, stage, steps + 1);
        }

        private bool SpawnFor(ChainRun run, ChainObjectiveTemplate objective, ScriptContext context, out string partyId, out string reason)
        {
            partyId = string.Empty;
            var spawner = context.Spawner;
            if (spawner == null)
            {
                reason = "the spawner is not set up";
                return false;
            }

            var request = new SpawnRequest(objective.Spawn!, run.Owner)
            {
                Tier = Math.Max(1, objective.Tier),
                LifetimeDays = objective.Days > 0 ? objective.Days : (double?)null,
            };
            if (objective.Scope != null && run.Settlements.TryGetValue(ScriptContext.NormalizeScopeName(objective.Scope), out var near))
            {
                request.Near = spawner.SettlementPosition(near);
            }

            var result = spawner.Spawn(request);
            if (!result.Ok)
            {
                reason = result.Error ?? "the spawn failed";
                return false;
            }

            partyId = result.Record!.PartyId;
            reason = string.Empty;
            return true;
        }

        private bool Queue(ChainRun run, string eventId, double days, out string reason)
        {
            if (_events == null)
            {
                reason = "events are not set up";
                return false;
            }

            return _events.Schedule(eventId, days, run.Owner, run.Heroes, run.Settlements, out reason);
        }

        private void Answered(ChainTemplate chain, ChainRun run, EventOutcome outcome)
        {
            var stage = chain.Stage(run.StageId);
            if (stage == null)
            {
                return;
            }

            // Scopes the event picked carry on into the rest of the chain.
            foreach (var pair in outcome.Heroes)
            {
                run.Heroes[pair.Key] = pair.Value;
            }

            foreach (var pair in outcome.Settlements.Where(p => p.Key != ScriptContext.DefaultSettlementScope || !run.Settlements.ContainsKey(p.Key)))
            {
                run.Settlements[pair.Key] = pair.Value;
            }

            var index = -1;
            for (var i = 0; i < stage.Objectives.Count; i++)
            {
                var objective = stage.Objectives[i];
                if (objective.PicksOption && objective.EventId == outcome.EventId && !run.Done.Contains(i))
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                // A follow-up the chain queued from an effect, not one of this stage's objectives.
                return;
            }

            var branch = stage.Branches.FirstOrDefault(b => b.Matches(outcome.OptionId, outcome.Success));
            if (branch != null)
            {
                LoaLog.Info(SystemName, $"{chain.Id}: {outcome.EventId} option {outcome.OptionId} branches to {branch.Next}");
                CleanUp(run, all: false);
                var version = run.Version;
                EffectRunner.Run(branch.Effects, Context(run), SystemName);
                if (run.Version == version && _state.IsRunning(run))
                {
                    EnterStage(chain, run, branch.Next, 0);
                }

                return;
            }

            run.Done.Add(index);
            CheckDone(chain, run, stage, 0);
        }

        private void Arrive(ChainTemplate chain, ChainRun run, ChainStageTemplate stage, int index)
        {
            var objective = stage.Objectives[index];
            if (objective.EventId == null)
            {
                run.Done.Add(index);
                LoaLog.Info(SystemName, $"{chain.Id}: reached {TargetOf(run, objective)}");
                CheckDone(chain, run, stage, 0);
                return;
            }

            if (run.Fired.Contains(index))
            {
                return;
            }

            if (Queue(run, objective.EventId, 0, out var reason))
            {
                run.Fired.Add(index);
            }
            else
            {
                LoaLog.Warn(SystemName, $"{chain.Id}: {reason}");
            }
        }

        private void Evaluate(ChainTemplate chain, ChainRun run, ChainStageTemplate stage, int steps)
        {
            var now = _clock.Now;
            if (stage.Days > 0 && now >= run.StageDay + stage.Days)
            {
                LoaLog.Info(SystemName, $"{chain.Id}: stage {stage.Id} ran out of time");
                Exit(chain, run, stage.OnExpire, Expired, steps);
                return;
            }

            var version = run.Version;
            ScriptContext? context = null;
            var here = _newContext(run.Owner).PlayerParty?.SettlementId;
            for (var i = 0; i < stage.Objectives.Count; i++)
            {
                if (run.Done.Contains(i))
                {
                    continue;
                }

                var objective = stage.Objectives[i];
                switch (objective.Type)
                {
                    case ChainObjectiveTypes.Wait:
                        if (now >= run.StageDay + objective.Days)
                        {
                            run.Done.Add(i);
                        }

                        break;
                    case ChainObjectiveTypes.Condition:
                        context ??= Context(run);
                        if (objective.Condition == null || Passes(objective.Condition, context))
                        {
                            run.Done.Add(i);
                        }

                        break;
                    case ChainObjectiveTypes.TravelTo:
                        if (here != null && TargetOf(run, objective) == here)
                        {
                            Arrive(chain, run, stage, i);
                            if (run.Version != version || !_state.IsRunning(run))
                            {
                                return;
                            }
                        }

                        break;
                }
            }

            CheckDone(chain, run, stage, steps);
        }

        private void CheckDone(ChainTemplate chain, ChainRun run, ChainStageTemplate stage, int steps)
        {
            if (!_state.IsRunning(run) || run.StageId != stage.Id || stage.Objectives.Count == 0)
            {
                return;
            }

            for (var i = 0; i < stage.Objectives.Count; i++)
            {
                if (!run.Done.Contains(i))
                {
                    return;
                }
            }

            LoaLog.Info(SystemName, $"{chain.Id}: stage {stage.Id} done");
            Exit(chain, run, stage.OnSuccess, stage.Id, steps);
        }

        private void Fail(ChainTemplate chain, ChainRun run, ChainStageTemplate stage, int steps)
        {
            LoaLog.Info(SystemName, $"{chain.Id}: stage {stage.Id} failed");
            Exit(chain, run, stage.OnFail, Failed, steps);
        }

        /// <summary>Leaves the stage through an exit: its effects, then its next stage, or the end with <paramref name="result"/>.</summary>
        private void Exit(ChainTemplate chain, ChainRun run, ChainExitTemplate? exit, string result, int steps)
        {
            CleanUp(run, all: false);
            if (exit == null)
            {
                Finish(chain, run, result, null);
                return;
            }

            var version = run.Version;
            EffectRunner.Run(exit.Effects, Context(run), SystemName);
            if (run.Version != version || !_state.IsRunning(run))
            {
                return;
            }

            if (exit.Next == null)
            {
                Finish(chain, run, result, null);
            }
            else
            {
                EnterStage(chain, run, exit.Next, steps + 1);
            }
        }

        /// <summary>
        /// Ends the run with <paramref name="result"/>. Its parties all go. Its queued events go only with
        /// <paramref name="dropEvents"/>: an ending's OnStart may have queued follow-ups that should still fire.
        /// </summary>
        private void Finish(ChainTemplate chain, ChainRun run, string result, string? text, bool dropEvents = false)
        {
            CleanUp(run, all: true, events: dropEvents);
            run.Version++;
            _state.End(run, _clock.Now, result);
            LoaLog.Info(SystemName, $"{chain.Id} ended: {result}");
            Notify(new ChainNotice(ChainNoticeKind.Ended, chain, run.StageId, text, result, run));
        }

        /// <summary>
        /// Drops the stage's queued events and releases its parties. With <paramref name="all"/>, every party the
        /// chain owns goes too, spawn_party ones included.
        /// </summary>
        private void CleanUp(ChainRun run, bool all, bool events = true)
        {
            var removed = events ? _events?.State.RemoveOwnedBy(run.Owner) ?? 0 : 0;
            var spawner = _newContext(run.Owner).Spawner;
            var released = 0;
            var parties = run.Parties.Values.ToList();
            run.Parties.Clear();
            if (spawner != null)
            {
                foreach (var party in parties)
                {
                    released += spawner.ReleaseParty(party) ? 1 : 0;
                }

                if (all)
                {
                    released += spawner.Release(run.Owner);
                }
            }

            if (removed + released > 0)
            {
                LoaLog.Info(SystemName, $"{run.ChainId}: dropped {removed} queued event(s), released {released} part(ies)");
            }
        }

        private static string? TargetOf(ChainRun run, ChainObjectiveTemplate objective)
        {
            if (objective.SettlementId != null)
            {
                return NormalizeSettlementId(objective.SettlementId);
            }

            return objective.Scope != null && run.Settlements.TryGetValue(ScriptContext.NormalizeScopeName(objective.Scope), out var id) ? id : null;
        }

        private static bool Passes(ICondition condition, ScriptContext context) => EffectRunner.Check(condition, context, SystemName).Passed;

        private static void Notify(ChainNotice notice)
        {
            try
            {
                Noticed?.Invoke(notice);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"A listener failed on {notice.Kind} of {notice.Chain.Id}", ex);
            }
        }
    }
}
