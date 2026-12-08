using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Spawning;

namespace LOA.Systems.Activities
{
    /// <summary>Where an activity run stands.</summary>
    public enum ActivityStage
    {
        /// <summary>The site is placed and the party is riding to it.</summary>
        Travelling,

        /// <summary>At the site; the start event offers the pursuit.</summary>
        ChoosingPursuit,

        /// <summary>The dilemmas, phase by phase.</summary>
        Dilemmas,

        /// <summary>The final roll is made and its outcome event is showing.</summary>
        Outcome,

        /// <summary>The outcome is resolved; the activity window shows what the outing won until the player returns to the map.</summary>
        Concluded,
    }

    /// <summary>One line of what an outing won or lost, already rendered, for the conclusion page.</summary>
    public sealed class ActivityResult
    {
        public ActivityResult(string text, bool isGood)
        {
            Text = text;
            IsGood = isGood;
        }

        public string Text { get; }

        public bool IsGood { get; }
    }

    /// <summary>The one activity under way: where its site is, what it hunts and how far it has got.</summary>
    public sealed class ActivityRun
    {
        public ActivityRun(string activityId, MapPoint site, string groundId, string culture, string terrain, double createdDay)
        {
            ActivityId = activityId;
            Site = site;
            GroundId = groundId;
            Culture = culture;
            Terrain = terrain;
            CreatedDay = createdDay;
        }

        public string ActivityId { get; }

        /// <summary>Where the outing is held. A run that begins in a settlement moves it to where the party left the gate.</summary>
        public MapPoint Site { get; internal set; }

        /// <summary>The village the grounds lie by, as a settlement id.</summary>
        public string GroundId { get; }

        /// <summary>The village's culture id, without a prefix, such as "vlandia".</summary>
        public string Culture { get; }

        /// <summary>The site's terrain in lower case, such as "forest". Empty when unknown.</summary>
        public string Terrain { get; }

        public double CreatedDay { get; }

        public ActivityStage Stage { get; internal set; } = ActivityStage.Travelling;

        /// <summary>The pursuit offered at the site, one id per risk, set on arrival.</summary>
        public List<string> PursuitOptions { get; } = new List<string>();

        /// <summary>The pursuit chosen, or empty before the choice.</summary>
        public string Pursuit { get; internal set; } = string.Empty;

        /// <summary>The pursuit's risk id, or empty before the choice.</summary>
        public string Risk { get; internal set; } = string.Empty;

        /// <summary>The phase the dilemmas are in, as an index into the activity's phases.</summary>
        public int Phase { get; internal set; }

        /// <summary>Dilemmas resolved in the current phase.</summary>
        public int PhaseDone { get; internal set; }

        /// <summary>How many dilemmas each phase draws, fixed when the pursuit is chosen.</summary>
        public List<int> PhaseCounts { get; } = new List<int>();

        /// <summary>Every dilemma drawn so far, so none repeats in one run.</summary>
        public List<string> Drawn { get; } = new List<string>();

        /// <summary>Points the dilemmas have added to the chance, or taken from it.</summary>
        public int Progress { get; internal set; }

        /// <summary>The campaign day the next dilemma comes up.</summary>
        public double NextDue { get; internal set; }

        /// <summary>The event the run is waiting on, or empty.</summary>
        public string AwaitingEvent { get; internal set; } = string.Empty;

        /// <summary>The outcome the final roll picked, or empty before it.</summary>
        public string Outcome { get; internal set; } = string.Empty;

        /// <summary>The final chance and roll, kept so a reload shows the same numbers.</summary>
        public int FinalChance { get; internal set; }

        public int FinalRoll { get; internal set; }

        /// <summary>What the outing's events gave and took, in order, for the conclusion page.</summary>
        public List<ActivityResult> Results { get; } = new List<ActivityResult>();

        /// <summary>True from the party's arrival until the run ends: the activity window belongs to these stages.</summary>
        public bool IsAtSite => Stage != ActivityStage.Travelling;
    }

    /// <summary>
    /// Activities' saved state (Activities): the run under way, if any, and when each activity was last planned.
    /// Saved as lines under loa_activities (State/SaveIds.md).
    /// </summary>
    public sealed class ActivityState
    {
        private const char Field = '|';
        private const char Item = ';';
        private readonly Dictionary<string, double> _planned = new Dictionary<string, double>(StringComparer.Ordinal);

        public ActivityRun? Run { get; internal set; }

        /// <summary>The day the activity was last planned, or null.</summary>
        public double? LastPlanned(string activityId) => _planned.TryGetValue(activityId, out var day) ? day : (double?)null;

        public void MarkPlanned(string activityId, double day) => _planned[activityId] = day;

        public bool ForgetCooldown(string activityId) => _planned.Remove(activityId);

        public List<string> Save()
        {
            var lines = _planned.OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => string.Join(Field.ToString(), "cooldown", p.Key, Num(p.Value)))
                .ToList();
            if (Run is ActivityRun run)
            {
                lines.Add(string.Join(Field.ToString(),
                    "run", run.ActivityId, ((int)run.Stage).ToString(CultureInfo.InvariantCulture),
                    Num(run.Site.X), Num(run.Site.Y), run.GroundId, run.Culture, run.Terrain, Num(run.CreatedDay),
                    string.Join(Item.ToString(), run.PursuitOptions), run.Pursuit, run.Risk,
                    Int(run.Phase), Int(run.PhaseDone), string.Join(Item.ToString(), run.PhaseCounts.Select(Int)),
                    string.Join(Item.ToString(), run.Drawn), Int(run.Progress), Num(run.NextDue), run.AwaitingEvent,
                    run.Outcome, Int(run.FinalChance), Int(run.FinalRoll),
                    string.Join(Item.ToString(), run.Results.Select(r => (r.IsGood ? "+" : "-") + Escape(r.Text)))));
            }

            return lines;
        }

        /// <summary>Replaces the state with saved lines. Returns how many damaged lines were skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            _planned.Clear();
            Run = null;
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var parts = (line ?? string.Empty).Split(Field);
                if (parts[0] == "cooldown" && parts.Length == 3 && parts[1].Length > 0 && TryNum(parts[2], out var day))
                {
                    _planned[parts[1]] = day;
                }
                else if (parts[0] == "run" && (parts.Length == 22 || parts.Length == 23) && Run == null && TryReadRun(parts, out var run))
                {
                    Run = run;
                }
                else
                {
                    skipped++;
                }
            }

            return skipped;
        }

        private static bool TryReadRun(string[] p, out ActivityRun run)
        {
            run = null!;
            if (p[1].Length == 0 || !int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var stage)
                || !Enum.IsDefined(typeof(ActivityStage), stage)
                || !TryFloat(p[3], out var x) || !TryFloat(p[4], out var y) || !TryNum(p[8], out var created)
                || !TryInt(p[12], out var phase) || !TryInt(p[13], out var phaseDone) || !TryInt(p[16], out var progress)
                || !TryNum(p[17], out var nextDue) || !TryInt(p[20], out var finalChance) || !TryInt(p[21], out var finalRoll))
            {
                return false;
            }

            var counts = new List<int>();
            foreach (var count in Items(p[14]))
            {
                if (!TryInt(count, out var n) || n < 0)
                {
                    return false;
                }

                counts.Add(n);
            }

            run = new ActivityRun(p[1], new MapPoint(x, y), p[5], p[6], p[7], created)
            {
                Stage = (ActivityStage)stage,
                Pursuit = p[10],
                Risk = p[11],
                Phase = Math.Max(0, phase),
                PhaseDone = Math.Max(0, phaseDone),
                Progress = progress,
                NextDue = nextDue,
                AwaitingEvent = p[18],
                Outcome = p[19],
                FinalChance = finalChance,
                FinalRoll = finalRoll,
            };
            run.PursuitOptions.AddRange(Items(p[9]));
            run.PhaseCounts.AddRange(counts);
            run.Drawn.AddRange(Items(p[15]));
            if (p.Length > 22)
            {
                // Added with the activity window; older saves have no results.
                foreach (var result in Items(p[22]))
                {
                    run.Results.Add(new ActivityResult(Unescape(result.Substring(1)), result[0] == '+'));
                }
            }

            return true;
        }

        /// <summary>Keeps a result's text from breaking the line: backslash, the separators and line breaks are escaped.</summary>
        internal static string Escape(string text) =>
            text.Replace("\\", "\\\\").Replace("|", "\\p").Replace(";", "\\s").Replace("\r", string.Empty).Replace("\n", "\\n");

        internal static string Unescape(string text)
        {
            var result = new System.Text.StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c != '\\' || i + 1 >= text.Length)
                {
                    result.Append(c);
                    continue;
                }

                var next = text[++i];
                result.Append(next == 'p' ? '|' : next == 's' ? ';' : next == 'n' ? '\n' : next);
            }

            return result.ToString();
        }

        private static IEnumerable<string> Items(string value) => value.Split(new[] { Item }, StringSplitOptions.RemoveEmptyEntries);

        private static string Num(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string Num(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static bool TryNum(string value, out double result) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && !double.IsNaN(result) && !double.IsInfinity(result);

        private static bool TryFloat(string value, out float result)
        {
            var ok = TryNum(value, out double d);
            result = (float)d;
            return ok;
        }

        private static bool TryInt(string value, out int result) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }
}
