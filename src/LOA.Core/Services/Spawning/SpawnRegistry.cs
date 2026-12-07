using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Services.Spawning
{
    /// <summary>Why a spawned party left the map.</summary>
    public enum SpawnEndReason
    {
        /// <summary>Its lifetime ran out.</summary>
        Expired,

        /// <summary>It was destroyed, usually beaten in battle.</summary>
        Defeated,

        /// <summary>It reached the settlement it was travelling to.</summary>
        Arrived,

        /// <summary>Its owner ended, or the console removed it.</summary>
        Released,

        /// <summary>It was gone when LOA looked for it, e.g. another mod removed it.</summary>
        Missing,

        /// <summary>A contract target destroyed directly by the main party.</summary>
        DefeatedByPlayer,
    }

    /// <summary>One party the spawner put on the map, and who owns it. Saved by SpawnBehavior.</summary>
    public sealed class SpawnRecord
    {
        public SpawnRecord(string partyId, string templateId, string ownerId, SpawnBehaviour behaviour, double spawnedDay, double expiresDay,
            MapPoint anchor, string? targetSettlementId, float radius)
        {
            PartyId = partyId;
            TemplateId = templateId;
            OwnerId = ownerId;
            Behaviour = behaviour;
            SpawnedDay = spawnedDay;
            ExpiresDay = expiresDay;
            Anchor = anchor;
            TargetSettlementId = targetSettlementId;
            Radius = radius;
        }

        public string PartyId { get; }

        public string TemplateId { get; }

        /// <summary>Who ends it: "console", or later "contract:&lt;id&gt;", "event:&lt;id&gt;" and so on.</summary>
        public string OwnerId { get; }

        public SpawnBehaviour Behaviour { get; }

        public double SpawnedDay { get; }

        /// <summary>The day it leaves the map. Release sets it to now, so a party in battle leaves once the battle ends.</summary>
        public double ExpiresDay { get; internal set; }

        /// <summary>Where it spawned: the patrol centre, the ambush spot, the guarded spot.</summary>
        public MapPoint Anchor { get; }

        /// <summary>The settlement a travelling party heads for.</summary>
        public string? TargetSettlementId { get; }

        public float Radius { get; }

        /// <summary>True once an ambush has sprung, so it keeps after the player.</summary>
        public bool Sprung { get; internal set; }

        public string? TargetPartyId { get; internal set; }

        /// <summary>True once its owner released it; it leaves as soon as it isn't in a battle.</summary>
        public bool Releasing { get; internal set; }

        /// <summary>True once the first orders were given this session. Not saved: orders are given again after a load.</summary>
        internal bool Ordered { get; set; }
    }

    /// <summary>
    /// The parties the spawner owns, by party id. Owners (contracts, events, chains) watch <see cref="Ended"/> to
    /// learn their parties' fate. Saved as one line per party, see <see cref="Save"/>.
    /// </summary>
    public sealed class SpawnRegistry
    {
        private const char Separator = '|';
        private const int OriginalFieldCount = 12;
        private const int FieldCount = OriginalFieldCount + 1;

        private readonly Dictionary<string, SpawnRecord> _records = new Dictionary<string, SpawnRecord>(StringComparer.Ordinal);

        /// <summary>Raised once for each party that leaves the map, after it is taken out of the registry.</summary>
        public event Action<SpawnRecord, SpawnEndReason>? Ended;

        /// <summary>Raised once for each newly spawned party, after it is registered. Not raised for parties loaded from a save.</summary>
        public event Action<SpawnRecord>? Added;

        public int Count => _records.Count;

        /// <summary>Every record, oldest first.</summary>
        public IReadOnlyList<SpawnRecord> Records => _records.Values.OrderBy(r => r.SpawnedDay).ThenBy(r => r.PartyId, StringComparer.Ordinal).ToList();

        public SpawnRecord? Find(string partyId) => partyId != null && _records.TryGetValue(partyId, out var record) ? record : null;

        public IReadOnlyList<SpawnRecord> OwnedBy(string ownerId) => Records.Where(r => r.OwnerId == ownerId).ToList();

        public void Add(SpawnRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            _records[record.PartyId] = record;
            Added?.Invoke(record);
        }

        /// <summary>Takes the party out and tells its owner why. False if it wasn't registered.</summary>
        public bool End(string partyId, SpawnEndReason reason)
        {
            if (partyId == null || !_records.TryGetValue(partyId, out var record))
            {
                return false;
            }

            _records.Remove(partyId);
            try
            {
                Ended?.Invoke(record, reason);
            }
            catch (Exception ex)
            {
                // An owner's mistake mustn't stop the rest of the cleanup.
                LoaLog.Error("Spawner", $"An owner failed to handle {partyId} ending ({reason})", ex);
            }

            return true;
        }

        public void Clear() => _records.Clear();

        /// <summary>
        /// One line per party: party|template|owner|behaviour|spawned|expires|x|y|target|radius|sprung|releasing|targetParty.
        /// Ids can't hold '|' (content and owner ids are checked), so the split is safe.
        /// </summary>
        public List<string> Save() => Records.Select(r => string.Join(Separator.ToString(), new[]
        {
            r.PartyId,
            r.TemplateId,
            r.OwnerId,
            r.Behaviour.ToString(),
            r.SpawnedDay.ToString("R", CultureInfo.InvariantCulture),
            r.ExpiresDay.ToString("R", CultureInfo.InvariantCulture),
            r.Anchor.X.ToString("R", CultureInfo.InvariantCulture),
            r.Anchor.Y.ToString("R", CultureInfo.InvariantCulture),
            r.TargetSettlementId ?? string.Empty,
            r.Radius.ToString("R", CultureInfo.InvariantCulture),
            r.Sprung ? "1" : "0",
            r.Releasing ? "1" : "0",
            r.TargetPartyId ?? string.Empty,
        })).ToList();

        /// <summary>Replaces the registry with saved lines. Returns how many damaged lines were skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            _records.Clear();
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                var record = Parse(line);
                if (record == null || _records.ContainsKey(record.PartyId))
                {
                    skipped++;
                    continue;
                }

                _records.Add(record.PartyId, record);
            }

            return skipped;
        }

        /// <summary>True if the id can be saved: not empty and without the separator.</summary>
        public static bool IsSaveableId(string? id) => !string.IsNullOrEmpty(id) && id!.IndexOf(Separator) < 0;

        private static SpawnRecord? Parse(string? line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return null;
            }

            var parts = line!.Split(Separator);
            if ((parts.Length != FieldCount && parts.Length != OriginalFieldCount) || parts[0].Length == 0 || parts[1].Length == 0 || parts[2].Length == 0)
            {
                return null;
            }

            if (!Enum.TryParse<SpawnBehaviour>(parts[3], out var behaviour) || !Enum.IsDefined(typeof(SpawnBehaviour), behaviour)
                || !TryDouble(parts[4], out var spawned) || !TryDouble(parts[5], out var expires)
                || !TryFloat(parts[6], out var x) || !TryFloat(parts[7], out var y) || !TryFloat(parts[9], out var radius))
            {
                return null;
            }

            return new SpawnRecord(parts[0], parts[1], parts[2], behaviour, spawned, expires, new MapPoint(x, y),
                parts[8].Length == 0 ? null : parts[8], radius)
            {
                Sprung = parts[10] == "1",
                Releasing = parts[11] == "1",
                TargetPartyId = parts.Length == FieldCount && parts[12].Length > 0 ? parts[12] : null,
            };
        }

        private static bool TryDouble(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);

        private static bool TryFloat(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
