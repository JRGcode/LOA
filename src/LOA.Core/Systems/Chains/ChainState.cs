using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Systems.Events;

namespace LOA.Systems.Chains
{
    /// <summary>One chain that is running: where it is, who and what it is about, and how far the stage has got.</summary>
    public sealed class ChainRun
    {
        public ChainRun(string chainId, string stageId, double startedDay, double stageDay)
        {
            ChainId = chainId;
            StageId = stageId;
            StartedDay = startedDay;
            StageDay = stageDay;
        }

        public string ChainId { get; }

        public string StageId { get; internal set; }

        public double StartedDay { get; }

        /// <summary>When the current stage started, for its days and its wait objectives.</summary>
        public double StageDay { get; internal set; }

        /// <summary>Hero scopes saved for the whole chain, by name.</summary>
        public Dictionary<string, string> Heroes { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Settlement scopes saved for the whole chain, by name.</summary>
        public Dictionary<string, string> Settlements { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>The current stage's objectives that are done, by index.</summary>
        public HashSet<int> Done { get; } = new HashSet<int>();

        /// <summary>The current stage's objectives whose event has been queued, by index, so it isn't queued twice.</summary>
        public HashSet<int> Fired { get; } = new HashSet<int>();

        /// <summary>The parties the current stage's defeat_party objectives spawned, by objective index.</summary>
        public Dictionary<int, string> Parties { get; } = new Dictionary<int, string>();

        /// <summary>Goes up each time the run moves, so a loop can tell the run moved under it. Not saved.</summary>
        internal int Version { get; set; }

        /// <summary>Who owns the chain's queued events and spawned parties.</summary>
        public string Owner => ChainService.OwnerPrefix + ChainId;
    }

    /// <summary>How a chain ended the last time it ran.</summary>
    public sealed class ChainEnd
    {
        public ChainEnd(string chainId, double day, string result)
        {
            ChainId = chainId;
            Day = day;
            Result = result;
        }

        public string ChainId { get; }

        public double Day { get; }

        /// <summary>The ending stage's id, or "expired", "failed" or "stopped".</summary>
        public string Result { get; }
    }

    /// <summary>
    /// The chains that are running and the ones that have ended (C17). Saved by ChainsBehavior under loa_chains as
    /// lines: "run|chain|stage|started|stageDay|done|fired|heroes|settlements|parties" and "end|chain|day|result".
    /// </summary>
    public sealed class ChainState
    {
        private readonly Dictionary<string, ChainRun> _runs = new Dictionary<string, ChainRun>(StringComparer.Ordinal);
        private readonly Dictionary<string, ChainEnd> _ended = new Dictionary<string, ChainEnd>(StringComparer.Ordinal);

        public IReadOnlyList<ChainRun> Runs => _runs.Values.OrderBy(r => r.StartedDay).ThenBy(r => r.ChainId, StringComparer.Ordinal).ToList();

        public IReadOnlyList<ChainEnd> Ended => _ended.Values.OrderByDescending(e => e.Day).ThenBy(e => e.ChainId, StringComparer.Ordinal).ToList();

        public ChainRun? Run(string chainId) => chainId != null && _runs.TryGetValue(chainId, out var run) ? run : null;

        public ChainEnd? LastEnd(string chainId) => chainId != null && _ended.TryGetValue(chainId, out var end) ? end : null;

        public bool IsRunning(ChainRun run) => _runs.TryGetValue(run.ChainId, out var current) && ReferenceEquals(current, run);

        public void Add(ChainRun run)
        {
            if (run == null)
            {
                throw new ArgumentNullException(nameof(run));
            }

            _runs[run.ChainId] = run;
        }

        /// <summary>Takes the run off and records how it ended.</summary>
        public void End(ChainRun run, double day, string result)
        {
            _runs.Remove(run.ChainId);
            _ended[run.ChainId] = new ChainEnd(run.ChainId, day, result);
        }

        /// <summary>Forgets that a chain ended, so a chain that isn't repeatable can run again (console).</summary>
        public bool ForgetEnd(string chainId) => _ended.Remove(chainId);

        public List<string> Save()
        {
            var lines = new List<string>();
            foreach (var run in Runs)
            {
                if (!Saveable(run.ChainId) || !Saveable(run.StageId))
                {
                    continue;
                }

                lines.Add(string.Join("|", "run", run.ChainId, run.StageId, Number(run.StartedDay), Number(run.StageDay),
                    Ints(run.Done), Ints(run.Fired), EventState.Scopes(run.Heroes), EventState.Scopes(run.Settlements),
                    string.Join(";", run.Parties.Where(p => Saveable(p.Value)).OrderBy(p => p.Key).Select(p => p.Key.ToString(CultureInfo.InvariantCulture) + "=" + p.Value))));
            }

            foreach (var end in Ended.OrderBy(e => e.ChainId, StringComparer.Ordinal))
            {
                if (Saveable(end.ChainId) && Saveable(end.Result))
                {
                    lines.Add(string.Join("|", "end", end.ChainId, Number(end.Day), end.Result));
                }
            }

            return lines;
        }

        /// <summary>Replaces the state with saved lines. Returns how many damaged lines were skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            _runs.Clear();
            _ended.Clear();
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var parts = (line ?? string.Empty).Split('|');
                if (parts.Length == 10 && parts[0] == "run" && TryRun(parts, out var run))
                {
                    _runs[run.ChainId] = run;
                }
                else if (parts.Length == 4 && parts[0] == "end" && parts[1].Length > 0 && parts[3].Length > 0 && TryNumber(parts[2], out var day))
                {
                    _ended[parts[1]] = new ChainEnd(parts[1], day, parts[3]);
                }
                else
                {
                    skipped++;
                }
            }

            return skipped;
        }

        private static bool TryRun(string[] parts, out ChainRun run)
        {
            run = null!;
            if (parts[1].Length == 0 || parts[2].Length == 0 || !TryNumber(parts[3], out var started) || !TryNumber(parts[4], out var stageDay)
                || !TryInts(parts[5], out var done) || !TryInts(parts[6], out var fired)
                || !EventState.TryScopes(parts[7], out var heroes) || !EventState.TryScopes(parts[8], out var settlements)
                || !EventState.TryScopes(parts[9], out var parties))
            {
                return false;
            }

            run = new ChainRun(parts[1], parts[2], started, stageDay);
            run.Done.UnionWith(done);
            run.Fired.UnionWith(fired);
            foreach (var pair in heroes)
            {
                run.Heroes[pair.Key] = pair.Value;
            }

            foreach (var pair in settlements)
            {
                run.Settlements[pair.Key] = pair.Value;
            }

            foreach (var pair in parties)
            {
                if (!int.TryParse(pair.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
                {
                    return false;
                }

                run.Parties[index] = pair.Value;
            }

            return true;
        }

        private static bool Saveable(string? value) => EventState.IsSaveable(value) && value!.Length > 0;

        private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static bool TryNumber(string text, out double value) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        private static string Ints(IEnumerable<int> values) => string.Join(",", values.OrderBy(v => v).Select(v => v.ToString(CultureInfo.InvariantCulture)));

        private static bool TryInts(string text, out List<int> values)
        {
            values = new List<int>();
            foreach (var part in text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value < 0)
                {
                    return false;
                }

                values.Add(value);
            }

            return true;
        }
    }
}
