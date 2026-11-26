using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Systems.Rewards
{
    /// <summary>
    /// One reward as offered: the table entry with its amount, skill or stat already rolled, so the popup,
    /// the tooltip and the grant all show the same thing, and a save keeps it.
    /// </summary>
    public sealed class RewardOption
    {
        public RewardOption(RewardKind kind, string? id, int amount, float value = 0f, bool percent = false, float days = 0f)
        {
            Kind = kind;
            Id = string.IsNullOrEmpty(id) ? null : id;
            Amount = amount;
            Value = value;
            Percent = percent;
            Days = days;
        }

        public RewardKind Kind { get; }

        /// <summary>The band template id, the skill id or the bonus's stat key. Null for the rest.</summary>
        public string? Id { get; }

        /// <summary>Gold, Prestige (already raised by prestige_gain), skill levels or points. 0 for a band or bonus.</summary>
        public int Amount { get; }

        /// <summary>A bonus's size: a fraction when <see cref="Percent"/>, else flat.</summary>
        public float Value { get; }

        public bool Percent { get; }

        public float Days { get; }

        public override string ToString() => Kind switch
        {
            RewardKind.Band => $"band {Id}",
            RewardKind.Bonus => $"bonus {Id} {(Percent ? (Value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%" : Value.ToString("0.##", CultureInfo.InvariantCulture))} for {Days.ToString("0.#", CultureInfo.InvariantCulture)} days",
            RewardKind.Skill => $"skill {Id} +{Amount}",
            _ => $"{Kind.ToString().ToLowerInvariant()} {Amount}",
        };

        internal string Save() => string.Join("~",
            Kind.ToString(), Id ?? string.Empty, Amount.ToString(CultureInfo.InvariantCulture), Value.ToString("R", CultureInfo.InvariantCulture),
            Percent ? "1" : "0", Days.ToString("R", CultureInfo.InvariantCulture));

        internal static RewardOption? Load(string text)
        {
            var parts = text.Split('~');
            if (parts.Length != 6 || !Enum.TryParse<RewardKind>(parts[0], out var kind)
                || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount)
                || !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                || !float.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var days))
            {
                return null;
            }

            return new RewardOption(kind, parts[1], amount, value, parts[4] == "1", days);
        }
    }

    /// <summary>A reward pick the player has been offered and not yet chosen from.</summary>
    public sealed class PendingPick
    {
        public PendingPick(string id, string sourceId, string sourceName, string tableId, IReadOnlyList<RewardOption> options)
        {
            Id = id;
            SourceId = sourceId;
            SourceName = sourceName;
            TableId = tableId;
            Options = options;
        }

        public string Id { get; }

        /// <summary>What paid it out, such as a contract template id.</summary>
        public string SourceId { get; }

        /// <summary>The source's player-facing name with its text id, such as a contract title. A bonus shows it in tooltips.</summary>
        public string SourceName { get; }

        public string TableId { get; }

        public IReadOnlyList<RewardOption> Options { get; }
    }

    /// <summary>
    /// The picks waiting for the player, oldest first. Saved by RewardsBehavior under loa_reward_picks as
    /// "N|next id", then one "P|id|source id|table id|options|source name" line per pick.
    /// </summary>
    public sealed class RewardState
    {
        private readonly List<PendingPick> _pending = new List<PendingPick>();
        private int _nextId = 1;

        public IReadOnlyList<PendingPick> Pending => _pending;

        public PendingPick? Find(string id) => _pending.FirstOrDefault(p => p.Id == id);

        internal string NewId() => "reward_" + (_nextId++).ToString(CultureInfo.InvariantCulture);

        internal void Add(PendingPick pick) => _pending.Add(pick);

        internal bool Remove(PendingPick pick) => _pending.Remove(pick);

        public List<string> Save()
        {
            var lines = new List<string> { "N|" + _nextId.ToString(CultureInfo.InvariantCulture) };
            foreach (var pick in _pending)
            {
                lines.Add(string.Join("|", "P", pick.Id, pick.SourceId, pick.TableId, string.Join(";", pick.Options.Select(o => o.Save())), pick.SourceName));
            }

            return lines;
        }

        /// <summary>Replaces the state with saved lines. Bad lines are logged and skipped. Null (an old save) clears it.</summary>
        public void Load(List<string>? lines)
        {
            _pending.Clear();
            _nextId = 1;
            if (lines == null)
            {
                return;
            }

            foreach (var line in lines)
            {
                if (line == null)
                {
                    continue;
                }

                if (line.StartsWith("N|", StringComparison.Ordinal))
                {
                    if (int.TryParse(line.Substring(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var next) && next > 0)
                    {
                        _nextId = Math.Max(_nextId, next);
                    }

                    continue;
                }

                var parts = line.Split(new[] { '|' }, 6);
                var options = parts.Length == 6 && parts[0] == "P"
                    ? parts[4].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(RewardOption.Load).ToList()
                    : null;
                if (options == null || options.Count == 0 || options.Any(o => o == null) || parts[1].Length == 0)
                {
                    LoaLog.Warn(RewardService.SystemName, $"Skipped a saved reward pick that could not be read: {line}");
                    continue;
                }

                _pending.Add(new PendingPick(parts[1], parts[2], parts[5], parts[3], options.Select(o => o!).ToList()));
            }
        }
    }
}
