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

    /// <summary>A contract on a town's board, not yet taken.</summary>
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

        /// <summary>The notable offering it.</summary>
        public string GiverId { get; }

        /// <summary>The settlement it is about: for Clear the road, the village whose road is raided.</summary>
        public string TargetId { get; }

        /// <summary>How many parties it spawns.</summary>
        public int Parties { get; }

        public double CreatedDay { get; }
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

        /// <summary>Parties to beat.</summary>
        public int Parties { get; }

        /// <summary>Parties beaten so far.</summary>
        public int Defeated { get; internal set; }

        public double StartDay { get; }

        public double DueDay { get; }

        public int Gold { get; }

        public int Prestige { get; }

        public int Relation { get; }

        public int FailRelation { get; }

        /// <summary>The spawned parties still on the map.</summary>
        public List<string> PartyIds { get; } = new List<string>();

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
    }

    /// <summary>
    /// The boards' offers and the player's contracts. Saved by ContractsBehavior as lines under one key,
    /// see <see cref="Save"/>. The key is in State/SaveIds.md.
    /// </summary>
    public sealed class ContractState
    {
        private const char Separator = '|';
        private const char ListSeparator = ',';

        private readonly Dictionary<string, double> _boards = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly List<ContractOffer> _offers = new List<ContractOffer>();
        private readonly List<ActiveContract> _active = new List<ActiveContract>();

        /// <summary>Raised once when a contract ends, after it is taken out of the state.</summary>
        public event Action<ContractEnd>? Ended;

        /// <summary>The next number for an offer or contract id. Ids are never reused.</summary>
        public int NextId { get; private set; } = 1;

        public IReadOnlyList<ContractOffer> Offers => _offers;

        public IReadOnlyList<ActiveContract> Active => _active;

        public IReadOnlyList<ContractOffer> OffersIn(string townId) => _offers.Where(o => o.TownId == townId).ToList();

        public ContractOffer? FindOffer(string offerId) => _offers.FirstOrDefault(o => o.Id == offerId);

        public ActiveContract? Find(string contractId) => _active.FirstOrDefault(c => c.Id == contractId);

        /// <summary>The day the town's board was last filled, or null if never.</summary>
        public double? BoardDay(string townId) => _boards.TryGetValue(townId, out var day) ? day : (double?)null;

        internal int TakeId() => NextId++;

        internal void SetBoard(string townId, double day, IEnumerable<ContractOffer> offers)
        {
            _offers.RemoveAll(o => o.TownId == townId);
            _offers.AddRange(offers);
            _boards[townId] = day;
        }

        internal bool RemoveOffer(string offerId) => _offers.RemoveAll(o => o.Id == offerId) > 0;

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

        public void Clear()
        {
            _boards.Clear();
            _offers.Clear();
            _active.Clear();
            NextId = 1;
        }

        /// <summary>
        /// One line per entry:
        /// N|next id;
        /// B|town|day;
        /// O|id|town|template|tier|giver|target|parties|created;
        /// A|id|template|tier|giver|town|target|parties|defeated|start|due|gold|prestige|relation|failRelation|party,party.
        /// Ids can't hold '|' or ',' (content ids are checked, game ids don't use them), so the split is safe.
        /// </summary>
        public List<string> Save()
        {
            var lines = new List<string> { Join("N", NextId.ToString(CultureInfo.InvariantCulture)) };
            lines.AddRange(_boards.OrderBy(b => b.Key, StringComparer.Ordinal).Select(b => Join("B", b.Key, D(b.Value))));
            lines.AddRange(_offers.Select(o => Join("O", o.Id, o.TownId, o.TemplateId, I(o.Tier), o.GiverId, o.TargetId, I(o.Parties), D(o.CreatedDay))));
            lines.AddRange(_active.Select(c => Join("A", c.Id, c.TemplateId, I(c.Tier), c.GiverId, c.TownId, c.TargetId, I(c.Parties), I(c.Defeated),
                D(c.StartDay), D(c.DueDay), I(c.Gold), I(c.Prestige), I(c.Relation), I(c.FailRelation), string.Join(ListSeparator.ToString(), c.PartyIds))));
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
                case "N" when p.Length == 2 && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var next) && next > 0:
                    NextId = Math.Max(NextId, next);
                    return true;

                case "B" when p.Length == 3 && p[1].Length > 0 && TryD(p[2], out var day):
                    _boards[p[1]] = day;
                    return true;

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
