using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LOA.Systems.NpcAdventurers
{
    /// <summary>What an NPC company is doing now.</summary>
    public enum NpcPlan
    {
        /// <summary>Waiting for its next planning day.</summary>
        Idle,

        /// <summary>Riding to <see cref="NpcCompany.TargetTownId"/>, for an offer there or just to see it.</summary>
        Travel,

        /// <summary>On a contract it took, until <see cref="NpcCompany.WorkDueDay"/>.</summary>
        Working,

        /// <summary>Hired by the player, following them until <see cref="NpcCompany.HiredUntilDay"/> or their contract ends.</summary>
        Following,
    }

    /// <summary>
    /// One NPC adventurer company (C25): a hero leading a small clan with no kingdom and one party. The game objects are
    /// referred to by their string ids; the rest is LOA's own record of what the company wants and is doing.
    /// </summary>
    public sealed class NpcCompany
    {
        public NpcCompany(string id, string definitionId, string heroId, string clanId, string partyId, string goalId, string cultureId, double createdDay)
        {
            Id = id;
            DefinitionId = definitionId;
            HeroId = heroId;
            ClanId = clanId;
            PartyId = partyId;
            GoalId = goalId;
            CultureId = cultureId;
            CreatedDay = createdDay;
        }

        /// <summary>"loa_npc_&lt;n&gt;". Never reused.</summary>
        public string Id { get; }

        /// <summary>The named adventurer it came from, or empty for a generated company.</summary>
        public string DefinitionId { get; }

        public string HeroId { get; }

        public string ClanId { get; }

        /// <summary>The company's party. It can change when the game gives the hero a new party.</summary>
        public string PartyId { get; set; }

        public string GoalId { get; }

        public string CultureId { get; }

        /// <summary>Band template ids for the band's paid strength. Duplicates are separate bands.</summary>
        internal List<string> Bands { get; } = new List<string>();

        public double CreatedDay { get; }

        public int Prestige { get; set; }

        public NpcPlan Plan { get; set; } = NpcPlan.Idle;

        /// <summary>The town it is riding to, or empty.</summary>
        public string TargetTownId { get; set; } = string.Empty;

        /// <summary>The board offer it is riding to take, or empty.</summary>
        public string OfferId { get; set; } = string.Empty;

        /// <summary>The template of the contract it is on, or empty.</summary>
        public string WorkTemplateId { get; set; } = string.Empty;

        public double WorkDueDay { get; set; }

        public int WorkGold { get; set; }

        public int WorkPrestige { get; set; }

        public int WorkEnemyMen { get; set; }

        /// <summary>True if the player saw the offer on a board before the company took it.</summary>
        public bool WorkWasSeen { get; set; }

        /// <summary>The next day it chooses what to do. Spread out so companies don't all plan on the same day.</summary>
        public double NextPlanDay { get; set; }

        public double HiredUntilDay { get; set; }

        /// <summary>Contracts it took that the player saw first. Raises the hire price.</summary>
        public int Rivalry { get; set; }

        public int ContractsDone { get; set; }

        public int ContractsFailed { get; set; }

        /// <summary>True once the player has spoken to its leader.</summary>
        public bool Met { get; set; }

        /// <summary>
        /// At war with the player's faction, which no companies are otherwise: set by content, such as the Grey Wolves
        /// taking Tyal (set_npc_adventurer_hostile). LoaDiplomacyModel makes the war; it can't be hired while it lasts.
        /// </summary>
        public bool HostileToPlayer { get; set; }

        /// <summary>
        /// Batch 7 note 5: a company the player sponsored. Its leader is a companion or family member and its party
        /// belongs to the player's clan, so it is never removed from the game, hired, made hostile or counted towards the
        /// adventurer population; ended, its party becomes an ordinary clan party.
        /// </summary>
        public bool Sponsored { get; set; }

        /// <summary>Drops whatever job it had and waits for its next planning day.</summary>
        internal void ClearJob()
        {
            Plan = NpcPlan.Idle;
            TargetTownId = string.Empty;
            OfferId = string.Empty;
            WorkTemplateId = string.Empty;
            WorkDueDay = 0;
            WorkGold = 0;
            WorkPrestige = 0;
            WorkEnemyMen = 0;
            WorkWasSeen = false;
            HiredUntilDay = 0;
        }
    }

    /// <summary>
    /// Every NPC company. Saved by NpcAdventurerBehavior as lines under one key (State/SaveIds.md), see <see cref="Save"/>.
    /// </summary>
    public sealed class NpcAdventurerState
    {
        private const char Separator = '|';

        private readonly List<NpcCompany> _companies = new List<NpcCompany>();
        private readonly HashSet<string> _retired = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The next number for a company id. Ids are never reused.</summary>
        public int NextId { get; private set; } = 1;

        public IReadOnlyList<NpcCompany> Companies => _companies;

        /// <summary>Unique named adventurers that are gone and don't come back.</summary>
        public IReadOnlyCollection<string> Retired => _retired;

        public bool IsRetired(string definitionId) => _retired.Contains(definitionId);

        internal void Retire(string definitionId) => _retired.Add(definitionId);

        public NpcCompany? Find(string id) => _companies.FirstOrDefault(c => c.Id == id);

        public NpcCompany? FindByHero(string heroId) => string.IsNullOrEmpty(heroId) ? null : _companies.FirstOrDefault(c => c.HeroId == heroId);

        public NpcCompany? FindByParty(string partyId) => string.IsNullOrEmpty(partyId) ? null : _companies.FirstOrDefault(c => c.PartyId == partyId);

        public NpcCompany? FindByClan(string clanId) => string.IsNullOrEmpty(clanId) ? null : _companies.FirstOrDefault(c => c.ClanId == clanId);

        /// <summary>The company the player has hired, or null.</summary>
        public NpcCompany? Hired => _companies.FirstOrDefault(c => c.Plan == NpcPlan.Following);

        internal string TakeId() => "loa_npc_" + (NextId++).ToString(CultureInfo.InvariantCulture);

        internal void Add(NpcCompany company) => _companies.Add(company);

        internal bool Remove(NpcCompany company) => _companies.Remove(company);

        private readonly List<NpcRemoval> _pendingRemovals = new List<NpcRemoval>();

        /// <summary>
        /// Removals waiting for the next hourly tick. A company that ends inside one of the game's own events (a party
        /// being destroyed, a hero being killed) can't be taken apart there: the game is still removing the party, and
        /// destroying it again crashes it. Not saved: a company that ended is already gone from the state.
        /// </summary>
        public IReadOnlyList<NpcRemoval> PendingRemovals => _pendingRemovals;

        internal void QueueRemoval(NpcRemoval removal) => _pendingRemovals.Add(removal);

        internal List<NpcRemoval> TakeRemovals()
        {
            var taken = _pendingRemovals.ToList();
            _pendingRemovals.Clear();
            return taken;
        }

        public void Clear()
        {
            _companies.Clear();
            _pendingRemovals.Clear();
            _retired.Clear();
            NextId = 1;
        }

        /// <summary>
        /// One line per entry: N|next id; C|id|definition|hero|clan|party|goal|culture|created|prestige|plan|town|offer|template|due|gold|
        /// workPrestige|enemy|seen|nextPlan|hiredUntil|rivalry|done|failed|met; H|id for a company at war with the player;
        /// S|id for a company the player sponsored (batch 7; older saves have none);
        /// R|definition for a retired unique adventurer. Game and content ids don't hold '|'.
        /// </summary>
        public List<string> Save()
        {
            var lines = new List<string> { Join("N", I(NextId)) };
            lines.AddRange(_companies.Select(c => Join("C", c.Id, c.DefinitionId, c.HeroId, c.ClanId, c.PartyId, c.GoalId, c.CultureId, D(c.CreatedDay),
                I(c.Prestige), c.Plan.ToString(), c.TargetTownId, c.OfferId, c.WorkTemplateId, D(c.WorkDueDay), I(c.WorkGold), I(c.WorkPrestige),
                I(c.WorkEnemyMen), B(c.WorkWasSeen), D(c.NextPlanDay), D(c.HiredUntilDay), I(c.Rivalry), I(c.ContractsDone), I(c.ContractsFailed), B(c.Met))));
            lines.AddRange(_companies.SelectMany(c => c.Bands.Select(b => Join("B", c.Id, b))));
            lines.AddRange(_companies.Where(c => c.HostileToPlayer).Select(c => Join("H", c.Id)));
            lines.AddRange(_companies.Where(c => c.Sponsored).Select(c => Join("S", c.Id)));
            lines.AddRange(_retired.OrderBy(r => r, StringComparer.Ordinal).Select(r => Join("R", r)));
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

            NextId = Math.Max(NextId, highest + 1);
            return skipped;
        }

        /// <summary>True if the id can be saved: not empty and without the separator.</summary>
        public static bool IsSaveableId(string? id) => !string.IsNullOrEmpty(id) && id!.IndexOf(Separator) < 0;

        private bool LoadLine(string? line, ref int highest)
        {
            if (string.IsNullOrEmpty(line))
            {
                return false;
            }

            var p = line!.Split(Separator);
            if (p[0] == "N" && p.Length == 2 && TryI(p[1], out var next) && next > 0)
            {
                NextId = Math.Max(NextId, next);
                return true;
            }

            if (p[0] == "R" && p.Length == 2 && p[1].Length > 0)
            {
                return _retired.Add(p[1]);
            }

            if (p[0] == "H" && p.Length == 2 && Find(p[1]) is NpcCompany hostile)
            {
                hostile.HostileToPlayer = true;
                return true;
            }

            if (p[0] == "S" && p.Length == 2 && Find(p[1]) is NpcCompany sponsored)
            {
                sponsored.Sponsored = true;
                return true;
            }

            if (p[0] == "B" && p.Length == 3 && IsSaveableId(p[2]) && Find(p[1]) is NpcCompany company)
            {
                company.Bands.Add(p[2]);
                return true;
            }

            if (p[0] != "C" || p.Length != 25 || p[1].Length == 0 || p[3].Length == 0 || p[4].Length == 0 || p[6].Length == 0
                || _companies.Any(c => c.Id == p[1]))
            {
                return false;
            }

            if (!TryD(p[8], out var created) || !TryI(p[9], out var prestige) || !Enum.TryParse<NpcPlan>(p[10], out var plan)
                || !TryD(p[14], out var due) || !TryI(p[15], out var gold) || !TryI(p[16], out var workPrestige) || !TryI(p[17], out var enemy)
                || !TryB(p[18], out var seen) || !TryD(p[19], out var nextPlan) || !TryD(p[20], out var hiredUntil) || !TryI(p[21], out var rivalry)
                || !TryI(p[22], out var done) || !TryI(p[23], out var failed) || !TryB(p[24], out var met))
            {
                return false;
            }

            _companies.Add(new NpcCompany(p[1], p[2], p[3], p[4], p[5], p[6], p[7], created)
            {
                Prestige = prestige,
                Plan = plan,
                TargetTownId = p[11],
                OfferId = p[12],
                WorkTemplateId = p[13],
                WorkDueDay = due,
                WorkGold = gold,
                WorkPrestige = workPrestige,
                WorkEnemyMen = enemy,
                WorkWasSeen = seen,
                NextPlanDay = nextPlan,
                HiredUntilDay = hiredUntil,
                Rivalry = Math.Max(0, rivalry),
                ContractsDone = Math.Max(0, done),
                ContractsFailed = Math.Max(0, failed),
                Met = met,
            });
            highest = Math.Max(highest, NumberOf(p[1]));
            return true;
        }

        private static int NumberOf(string id)
        {
            var underscore = id.LastIndexOf('_');
            return underscore >= 0 && TryI(id.Substring(underscore + 1), out var n) ? n : 0;
        }

        private static string Join(params string[] parts) => string.Join(Separator.ToString(), parts);

        private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string D(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string B(bool value) => value ? "1" : "0";

        private static bool TryI(string text, out int value) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

        private static bool TryB(string text, out bool value)
        {
            value = text == "1";
            return text == "0" || text == "1";
        }

        private static bool TryD(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
    }

    /// <summary>What is left of an ended company, waiting to be taken out of the game.</summary>
    public sealed class NpcRemoval
    {
        public NpcRemoval(string companyId, string heroId, string clanId, string partyId)
        {
            CompanyId = companyId;
            HeroId = heroId;
            ClanId = clanId;
            PartyId = partyId;
        }

        public string CompanyId { get; }

        public string HeroId { get; }

        public string ClanId { get; }

        public string PartyId { get; }
    }
}
