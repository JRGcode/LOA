using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LOA.Systems.Contracts
{
    /// <summary>How a contract ended.</summary>
    public enum ContractOutcome
    {
        /// <summary>The player did the job and was paid.</summary>
        Succeeded,

        /// <summary>The player ran out of time or abandoned it: the giver thinks less of them.</summary>
        Failed,

        /// <summary>It ended through no fault of the player's (the giver died, the parties vanished, the system was switched off). No penalty.</summary>
        Cancelled,
    }

    /// <summary>A contract posted in a town, not yet taken. Parties is the amount to bring for a delivery.</summary>
    public sealed class ContractOffer
    {
        public ContractOffer(string id, string townId, string templateId, int tier, string giverId, string targetId, int parties, double createdDay)
        {
            Id = id;
            TownId = townId;
            TemplateId = templateId;
            Tier = tier;
            GiverId = giverId;
            TargetId = targetId;
            Parties = parties;
            CreatedDay = createdDay;
        }

        public string Id { get; }

        public string TownId { get; }

        public string TemplateId { get; }

        public int Tier { get; }

        /// <summary>The notable or lord offering it.</summary>
        public string GiverId { get; }

        /// <summary>The settlement it is about: a village of the town, or the town itself.</summary>
        public string TargetId { get; }

        /// <summary>How many parties it spawns, or how many items a delivery needs.</summary>
        public int Parties { get; }

        public double CreatedDay { get; }
    }

    public enum PursuitStage
    {
        None,
        Following,
        Confronting,
        Fighting,
    }

    /// <summary>A contract the player took. The pay is fixed when it is accepted, so later bonuses don't change it.</summary>
    public sealed class ActiveContract
    {
        public ActiveContract(string id, string templateId, int tier, string giverId, string townId, string targetId, int parties,
            double startDay, double dueDay, int gold, int prestige, int relation, int failRelation)
        {
            Id = id;
            TemplateId = templateId;
            Tier = tier;
            GiverId = giverId;
            TownId = townId;
            TargetId = targetId;
            Parties = parties;
            StartDay = startDay;
            DueDay = dueDay;
            Gold = gold;
            Prestige = prestige;
            Relation = relation;
            FailRelation = failRelation;
        }

        /// <summary>"loa_contract_&lt;n&gt;", also the quest's id.</summary>
        public string Id { get; }

        public string TemplateId { get; }

        public int Tier { get; }

        public string GiverId { get; }

        public string TownId { get; }

        public string TargetId { get; }

        /// <summary>Parties to beat, or for a delivery the items to bring.</summary>
        public int Parties { get; }

        /// <summary>Parties beaten so far. A delivery sets it to Parties when the goods are handed over.</summary>
        public int Defeated { get; internal set; }

        public double StartDay { get; }

        public double DueDay { get; }

        public int Gold { get; }

        public int Prestige { get; }

        public int Relation { get; }

        public int FailRelation { get; }

        /// <summary>The classification when accepted. Missing for contracts saved before criminal work was recorded.</summary>
        public bool? CriminalWork { get; internal set; }
        public int StartingStrength { get; internal set; }
        public string? FieldObjective { get; internal set; }
        public PursuitStage Pursuit { get; internal set; }
        public List<string> Itinerary { get; } = new List<string>();

        /// <summary>The spawned parties still on the map.</summary>
        public List<string> PartyIds { get; } = new List<string>();

        /// <summary>
        /// What some types need to remember: the escorted person's hero id for escort_person, or "war" when taking a war
        /// contract declared the player's war, so ending it makes peace. Null for the rest.
        /// </summary>
        public string? Extra { get; internal set; }

        /// <summary>The owner id its parties carry in the spawner.</summary>
        public string SpawnOwner => ContractService.SpawnOwnerPrefix + Id;
    }

    /// <summary>How a contract ended and what it paid or cost, for the messages the player sees.</summary>
    public sealed class ContractEnd
    {
        public ContractEnd(ActiveContract contract, ContractOutcome outcome, int gold, float prestige, int relation, string reason)
        {
            Contract = contract;
            Outcome = outcome;
            Gold = gold;
            Prestige = prestige;
            Relation = relation;
            Reason = reason;
        }

        public ActiveContract Contract { get; }

        public ContractOutcome Outcome { get; }

        public int Gold { get; }

        public float Prestige { get; }

        public int Relation { get; }

        /// <summary>Why, for the log.</summary>
        public string Reason { get; }

        /// <summary>The reward pick a success offered (C11), or null for none.</summary>
        public LOA.Systems.Rewards.PendingPick? Pick { get; internal set; }

        /// <summary>True for a success done within the first half of the time, which paid half again.</summary>
        public bool Exceptional { get; internal set; }

        /// <summary>Clan renown gained on success, 0 for none.</summary>
        public int Renown { get; internal set; }
    }

    /// <summary>
    /// The posted offers and the player's contracts. Saved by ContractsBehavior as lines under one key,
    /// see <see cref="Save"/>. The key is in State/SaveIds.md.
    /// </summary>
    public sealed class ContractState
    {
        // Parties the player has just beaten, held from the battle result until the game destroys them. Not saved.
        internal HashSet<string> BeatenByPlayer { get; } = new HashSet<string>(StringComparer.Ordinal);

        private const char Separator = '|';
        private const char ListSeparator = ',';

        private readonly List<(string ArtifactId, string GiverId)> _scholarReceipts = new List<(string, string)>();

        internal IReadOnlyList<(string ArtifactId, string GiverId)> ScholarReceipts => _scholarReceipts;

        internal void AddScholarReceipt(string artifactId, string giverId)
        {
            if (IsSaveableId(artifactId) && IsSaveableId(giverId) && _scholarReceipts.All(r => r.ArtifactId != artifactId))
            {
                _scholarReceipts.Add((artifactId, giverId));
            }
        }

        internal void AcknowledgeScholarReceipt(string artifactId) => _scholarReceipts.RemoveAll(r => r.ArtifactId == artifactId);

        private readonly List<ContractOffer> _offers = new List<ContractOffer>();
        private readonly List<ActiveContract> _active = new List<ActiveContract>();
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _visits = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Raised once when a contract ends, after it is taken out of the state.</summary>
        public event Action<ContractEnd>? Ended;

        /// <summary>The next number for an offer or contract id. Ids are never reused.</summary>
        public int NextId { get; private set; } = 1;

        public IReadOnlyList<ContractOffer> Offers => _offers;

        public IReadOnlyList<ActiveContract> Active => _active;

        public IReadOnlyList<ContractOffer> OffersIn(string townId) => _offers.Where(o => o.TownId == townId).ToList();

        public ContractOffer? FindOffer(string offerId) => _offers.FirstOrDefault(o => o.Id == offerId);

        public ActiveContract? Find(string contractId) => _active.FirstOrDefault(c => c.Id == contractId);

        /// <summary>True if the player has looked at a board that listed the offer (C25: a company taking it is a rival).</summary>
        public bool WasSeen(string offerId) => _seen.Contains(offerId);

        /// <summary>Notes that the player looked at a board listing these offers.</summary>
        public void MarkSeen(IEnumerable<string> offerIds)
        {
            foreach (var id in offerIds ?? Enumerable.Empty<string>())
            {
                if (_offers.Any(o => o.Id == id))
                {
                    _seen.Add(id);
                }
            }
        }

        /// <summary>The day the player last entered the town, or null if never.</summary>
        public double? LastVisit(string townId) => townId != null && _visits.TryGetValue(townId, out var day) ? day : (double?)null;

        /// <summary>Notes that the player entered the town on this day.</summary>
        public void MarkVisit(string townId, double day)
        {
            if (IsSaveableId(townId))
            {
                _visits[townId] = day;
            }
        }

        internal int TakeId() => NextId++;

        internal void AddOffer(ContractOffer offer) => _offers.Add(offer);

        internal int RemoveOffersIn(string townId)
        {
            _seen.RemoveWhere(id => _offers.Any(o => o.Id == id && o.TownId == townId));
            return _offers.RemoveAll(o => o.TownId == townId);
        }

        internal void ClearOffers()
        {
            _offers.Clear();
            _seen.Clear();
        }

        internal bool RemoveOffer(string offerId)
        {
            _seen.Remove(offerId);
            return _offers.RemoveAll(o => o.Id == offerId) > 0;
        }

        internal void Add(ActiveContract contract) => _active.Add(contract);

        internal bool Remove(ActiveContract contract) => _active.Remove(contract);

        internal void RaiseEnded(ContractEnd end)
        {
            try
            {
                Ended?.Invoke(end);
            }
            catch (Exception ex)
            {
                LOA.Services.LoaLog.Error(ContractService.SystemName, $"A listener failed to handle {end.Contract.Id} ending", ex);
            }
        }

        /// <summary>The day a clan leader last wrote to offer a score contract (batch 2 note 12), or null if none has.</summary>
        public double? LastPatronDay { get; set; }

        /// <summary>
        /// Batch 3: the day the player last called on their name for harder work, anywhere on the map, or null if never.
        /// Saved as an <c>H|day</c> line, which older builds skip.
        /// </summary>
        public double? LastHarderDay { get; set; }

        /// <summary>
        /// Batch 4: how many contracts the player has finished with a success, counted from this build on. Mercenary
        /// offers wait for 50 of them (or 2,500 Prestige). Saved as a <c>D|count</c> line, which older builds skip;
        /// an older save starts at 0.
        /// </summary>
        public int Succeeded { get; set; }

        private readonly Dictionary<string, int> _lordContracts = new Dictionary<string, int>(StringComparer.Ordinal);

        public int CriminalSucceeded { get; private set; }

        public IReadOnlyDictionary<string, int> LordContractsByCulture => _lordContracts;

        public int LordContracts(string culture) => _lordContracts.TryGetValue(culture, out var count) ? count : 0;

        internal void RecordSuccess(bool criminal, string? lordCulture)
        {
            Succeeded++;
            if (criminal)
            {
                CriminalSucceeded++;
            }

            if (lordCulture != null)
            {
                _lordContracts[lordCulture] = LordContracts(lordCulture) + 1;
            }
        }

        public void Clear()
        {
            _offers.Clear();
            _active.Clear();
            _scholarReceipts.Clear();
            _seen.Clear();
            _visits.Clear();
            LastPatronDay = null;
            LastHarderDay = null;
            Succeeded = 0;
            CriminalSucceeded = 0;
            _lordContracts.Clear();
            NextId = 1;
        }

        /// <summary>
        /// One line per entry:
        /// N|next id;
        /// O|id|town|template|tier|giver|target|parties|created;
        /// A|id|template|tier|giver|town|target|parties|defeated|start|due|gold|prestige|relation|failRelation|party,party.
        /// Ids can't hold '|' or ',' (content ids are checked, game ids don't use them), so the split is safe.
        /// S|offer for an offer the player has seen (C25).
        /// V|town|day for the day the player last entered a town.
        /// E|contract|value for an active contract's Extra; it comes after the A lines.
        /// K|contract|criminal bit|starting strength for an active contract's acceptance snapshot.
        /// L|day for the day a clan leader last wrote with a score contract (batch 2 note 12).
        /// H|day for the day the player last called on their name for harder work (batch 3 note 11).
        /// D|count for how many contracts the player has finished with a success (batch 4 note 5).
        /// C07 saves also have B|town|day lines, the day a board was filled; C08 posts offers one at a time, so they are read and dropped.
        /// </summary>
        public List<string> Save()
        {
            var lines = new List<string> { Join("N", NextId.ToString(CultureInfo.InvariantCulture)) };
            lines.AddRange(_scholarReceipts.Select(r => Join("Y", r.ArtifactId, r.GiverId)));
            lines.AddRange(_offers.Select(o => Join("O", o.Id, o.TownId, o.TemplateId, I(o.Tier), o.GiverId, o.TargetId, I(o.Parties), D(o.CreatedDay))));
            lines.AddRange(_active.Select(c => Join("A", c.Id, c.TemplateId, I(c.Tier), c.GiverId, c.TownId, c.TargetId, I(c.Parties), I(c.Defeated),
                D(c.StartDay), D(c.DueDay), I(c.Gold), I(c.Prestige), I(c.Relation), I(c.FailRelation), string.Join(ListSeparator.ToString(), c.PartyIds))));
            lines.AddRange(_active.Where(c => IsSaveableId(c.FieldObjective)).Select(c => Join("F", c.Id, c.FieldObjective!)));
            lines.AddRange(_active.Where(c => c.Pursuit != PursuitStage.None).Select(c => Join("U", c.Id, c.Pursuit.ToString())));
            lines.AddRange(_active.Where(c => c.Itinerary.Count == 3 && c.Itinerary.All(IsSaveableId))
                .Select(c => Join("I", c.Id, string.Join(ListSeparator.ToString(), c.Itinerary))));
            lines.AddRange(_active.Where(c => IsSaveableId(c.Extra)).Select(c => Join("E", c.Id, c.Extra!)));
            lines.AddRange(_active.Where(c => c.CriminalWork.HasValue)
                .Select(c => Join("K", c.Id, c.CriminalWork == true ? "1" : "0", I(c.StartingStrength))));
            lines.AddRange(_seen.Where(id => _offers.Any(o => o.Id == id)).OrderBy(id => id, StringComparer.Ordinal).Select(id => Join("S", id)));
            lines.AddRange(_visits.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => Join("V", v.Key, D(v.Value))));
            if (LastPatronDay is double patron)
            {
                lines.Add(Join("L", D(patron)));
            }

            if (LastHarderDay is double harder)
            {
                lines.Add(Join("H", D(harder)));
            }

            if (Succeeded > 0)
            {
                lines.Add(Join("D", I(Succeeded)));
            }

            if (CriminalSucceeded > 0)
            {
                lines.Add(Join("R", I(CriminalSucceeded)));
            }

            lines.AddRange(_lordContracts.OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .Select(entry => Join("P", entry.Key, I(entry.Value))));
            return lines;
        }

        /// <summary>Replaces the state with saved lines. Returns how many damaged lines were skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            Clear();
            var skipped = 0;
            var highest = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                if (!LoadLine(line, ref highest))
                {
                    skipped++;
                }
            }

            // Never hand out an id a saved entry already has, even if the N line was damaged.
            NextId = Math.Max(NextId, highest + 1);
            return skipped;
        }

        /// <summary>True if the id can be saved: not empty and without the separators.</summary>
        public static bool IsSaveableId(string? id) => !string.IsNullOrEmpty(id) && id!.IndexOf(Separator) < 0 && id.IndexOf(ListSeparator) < 0;

        private bool LoadLine(string? line, ref int highest)
        {
            if (string.IsNullOrEmpty(line))
            {
                return false;
            }

            var p = line!.Split(Separator);
            switch (p[0])
            {
                case "R" when p.Length == 2 && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var criminal) && criminal >= 0:
                    CriminalSucceeded = criminal;
                    return true;

                case "Y" when p.Length == 3 && IsSaveableId(p[1]) && IsSaveableId(p[2]):
                    AddScholarReceipt(p[1], p[2]);
                    return true;
                case "F" when p.Length == 3 && IsSaveableId(p[2]) && Find(p[1]) is ActiveContract field:
                    field.FieldObjective = p[2];
                    return true;
                case "U" when p.Length == 3 && Find(p[1]) is ActiveContract pursuit
                    && Enum.TryParse(p[2], out PursuitStage stage) && Enum.IsDefined(typeof(PursuitStage), stage):
                    pursuit.Pursuit = stage;
                    return true;
                case "I" when p.Length == 3 && Find(p[1]) is ActiveContract traveller:
                    var stops = p[2].Split(ListSeparator);
                    if (stops.Length != 3 || !stops.All(IsSaveableId) || stops.Distinct(StringComparer.Ordinal).Count() != 3)
                    {
                        return false;
                    }

                    traveller.Itinerary.Clear();
                    traveller.Itinerary.AddRange(stops);
                    return true;
                case "P" when p.Length == 3 && IsSaveableId(p[1]) && int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var patron) && patron > 0:
                    _lordContracts[p[1]] = patron;
                    return true;

                case "N" when p.Length == 2 && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var next) && next > 0:
                    NextId = Math.Max(NextId, next);
                    return true;

                case "B" when p.Length == 3 && p[1].Length > 0 && TryD(p[2], out _):
                    return true;

                case "V" when p.Length == 3 && p[1].Length > 0 && TryD(p[2], out var visited):
                    _visits[p[1]] = visited;
                    return true;

                case "L" when p.Length == 2 && TryD(p[1], out var patronDay):
                    LastPatronDay = patronDay;
                    return true;

                case "H" when p.Length == 2 && TryD(p[1], out var harderDay):
                    LastHarderDay = harderDay;
                    return true;

                case "D" when p.Length == 2 && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var succeeded) && succeeded >= 0:
                    Succeeded = succeeded;
                    return true;

                // Active lines come before extra lines, so an E line for a contract that isn't there is dropped as damaged.
                case "E" when p.Length == 3 && p[2].Length > 0 && _active.FirstOrDefault(c => c.Id == p[1]) is ActiveContract owner:
                    owner.Extra = p[2];
                    return true;

                case "K" when p.Length == 4 && (p[2] == "0" || p[2] == "1") && TryI(p[3], out var startingStrength)
                    && startingStrength >= 0 && Find(p[1]) is ActiveContract classified:
                    classified.CriminalWork = p[2] == "1";
                    classified.StartingStrength = startingStrength;
                    return true;

                // Offer lines come before seen lines, so an S line for an offer that isn't there is dropped as damaged.
                case "S" when p.Length == 2 && _offers.Any(o => o.Id == p[1]):
                    return _seen.Add(p[1]);

                case "O" when p.Length == 9 && p.Skip(1).Take(3).All(s => s.Length > 0) && p[5].Length > 0 && p[6].Length > 0
                        && TryI(p[4], out var tier) && TryI(p[7], out var parties) && TryD(p[8], out var created) && tier > 0 && parties > 0:
                    if (_offers.Any(o => o.Id == p[1]))
                    {
                        return false;
                    }

                    _offers.Add(new ContractOffer(p[1], p[2], p[3], tier, p[5], p[6], parties, created));
                    highest = Math.Max(highest, NumberOf(p[1]));
                    return true;

                case "A" when p.Length == 16 && p[1].Length > 0 && p[2].Length > 0 && p[4].Length > 0 && p[5].Length > 0 && p[6].Length > 0:
                    if (!TryI(p[3], out var t) || !TryI(p[7], out var n) || !TryI(p[8], out var defeated) || !TryD(p[9], out var start)
                        || !TryD(p[10], out var due) || !TryI(p[11], out var gold) || !TryI(p[12], out var prestige) || !TryI(p[13], out var relation)
                        || !TryI(p[14], out var failRelation) || t < 1 || n < 1 || defeated < 0 || _active.Any(c => c.Id == p[1]))
                    {
                        return false;
                    }

                    var contract = new ActiveContract(p[1], p[2], t, p[4], p[5], p[6], n, start, due, gold, prestige, relation, failRelation)
                    {
                        Defeated = Math.Min(defeated, n),
                    };
                    contract.PartyIds.AddRange(p[15].Split(new[] { ListSeparator }, StringSplitOptions.RemoveEmptyEntries));
                    _active.Add(contract);
                    highest = Math.Max(highest, NumberOf(p[1]));
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>The number at the end of "loa_contract_12" or "loa_offer_12", or 0.</summary>
        private static int NumberOf(string id)
        {
            var underscore = id.LastIndexOf('_');
            return underscore >= 0 && int.TryParse(id.Substring(underscore + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        }

        private static string Join(params string[] parts) => string.Join(Separator.ToString(), parts);

        private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string D(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static bool TryI(string text, out int value) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

        private static bool TryD(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
