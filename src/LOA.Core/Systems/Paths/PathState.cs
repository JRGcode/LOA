using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LOA.Systems.Paths
{
    /// <summary>One path's progress: its total XP and the points of its own spent on perks.</summary>
    public sealed class PathProgress
    {
        private float _xp;

        /// <summary>Every XP the path has earned, never below 0. Its level comes from this.</summary>
        public float Xp
        {
            get => _xp;
            set => _xp = float.IsNaN(value) || float.IsInfinity(value) ? 0f : Math.Max(0f, value);
        }

        /// <summary>Points from this path's own levels spent on its perks.</summary>
        public int Spent { get; set; }
    }

    /// <summary>A level gained, waiting for PathsBehavior to tell the player. Not saved.</summary>
    public sealed class PathLevelUp
    {
        public PathLevelUp(string pathId, int level)
        {
            PathId = pathId;
            Level = level;
        }

        public string PathId { get; }

        public int Level { get; }
    }

    /// <summary>
    /// The adventurer's paths (C13): XP and points per path, free points, perks taken, the focus and the travel
    /// tracking. Saved by PathsBehavior under the loa_paths key (State/SaveIds.md), one line each.
    /// </summary>
    public sealed class PathState
    {
        private const char Separator = '|';

        private readonly Dictionary<string, PathProgress> _paths = new Dictionary<string, PathProgress>(StringComparer.Ordinal);
        private readonly HashSet<string> _perks = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _visited = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<PathLevelUp> _levelUps = new List<PathLevelUp>();
        private int _freePoints;

        /// <summary>The path whose XP is raised, or null before the first choice.</summary>
        public string? FocusId { get; set; }

        /// <summary>The day the focus was last chosen, for its cooldown.</summary>
        public double? FocusDay { get; set; }

        /// <summary>Points any path's perks can use, from rewards and scripts.</summary>
        public int FreePoints
        {
            get => _freePoints;
            set => _freePoints = Math.Max(0, value);
        }

        /// <summary>Map distance travelled that hasn't yet made a whole travel step.</summary>
        public float Distance { get; set; }

        public IReadOnlyCollection<string> Perks => _perks;

        public IReadOnlyCollection<string> Visited => _visited;

        public IReadOnlyDictionary<string, PathProgress> Paths => _paths;

        public List<PathLevelUp> LevelUps => _levelUps;

        public PathProgress Progress(string pathId)
        {
            if (!_paths.TryGetValue(pathId, out var progress))
            {
                progress = new PathProgress();
                _paths[pathId] = progress;
            }

            return progress;
        }

        public bool HasPerk(string perkId) => _perks.Contains(perkId);

        public bool AddPerk(string perkId) => _perks.Add(perkId);

        public bool RemovePerk(string perkId) => _perks.Remove(perkId);

        /// <summary>Marks a settlement visited. True the first time.</summary>
        public bool Visit(string settlementId) => _visited.Add(settlementId);

        public void Clear()
        {
            _paths.Clear();
            _perks.Clear();
            _visited.Clear();
            _levelUps.Clear();
            _freePoints = 0;
            FocusId = null;
            FocusDay = null;
            Distance = 0f;
        }

        public List<string> Save()
        {
            var lines = new List<string>
            {
                Line("N", _freePoints.ToString(CultureInfo.InvariantCulture)),
                Line("D", Distance.ToString("R", CultureInfo.InvariantCulture)),
            };
            if (FocusId != null)
            {
                lines.Add(Line("F", Uri.EscapeDataString(FocusId), FocusDay?.ToString("R", CultureInfo.InvariantCulture) ?? "-"));
            }

            lines.AddRange(_paths.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => Line("P", Uri.EscapeDataString(p.Key),
                p.Value.Xp.ToString("R", CultureInfo.InvariantCulture), p.Value.Spent.ToString(CultureInfo.InvariantCulture))));
            lines.AddRange(_perks.OrderBy(p => p, StringComparer.Ordinal).Select(p => Line("K", Uri.EscapeDataString(p))));
            lines.AddRange(_visited.OrderBy(v => v, StringComparer.Ordinal).Select(v => Line("V", Uri.EscapeDataString(v))));
            return lines;
        }

        /// <summary>Puts the saved paths back. A missing list (an old save) is a fresh start. Returns lines skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            Clear();
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var p = (line ?? string.Empty).Split(Separator);
                try
                {
                    switch (p[0])
                    {
                        case "N" when p.Length == 2:
                            FreePoints = int.Parse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture);
                            break;
                        case "D" when p.Length == 2:
                            var distance = float.Parse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture);
                            Distance = float.IsNaN(distance) || distance < 0f ? 0f : distance;
                            break;
                        case "F" when p.Length == 3:
                            FocusId = Uri.UnescapeDataString(p[1]);
                            FocusDay = p[2] == "-" ? (double?)null : double.Parse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture);
                            break;
                        case "P" when p.Length == 4:
                            var progress = Progress(Uri.UnescapeDataString(p[1]));
                            progress.Xp = float.Parse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture);
                            progress.Spent = Math.Max(0, int.Parse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture));
                            break;
                        case "K" when p.Length == 2:
                            _perks.Add(Uri.UnescapeDataString(p[1]));
                            break;
                        case "V" when p.Length == 2:
                            _visited.Add(Uri.UnescapeDataString(p[1]));
                            break;
                        default:
                            skipped++;
                            break;
                    }
                }
                catch (FormatException)
                {
                    skipped++;
                }
                catch (OverflowException)
                {
                    skipped++;
                }
            }

            return skipped;
        }

        private static string Line(params string[] parts) => string.Join(Separator.ToString(), parts);
    }
}
