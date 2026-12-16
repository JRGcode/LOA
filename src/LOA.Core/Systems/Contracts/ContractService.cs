using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Prestige;
using LOA.Systems.Rewards;

namespace LOA.Systems.Contracts
{
    /// <summary>How dangerous a contract's parties are against the player's party now.</summary>
    public enum ContractDanger
    {
        Low,
        Moderate,
        High,
        Deadly,
    }

    /// <summary>What an offer pays and how hard it looks, for the board's tooltip.</summary>
    public sealed class ContractQuote
    {
        public ContractQuote(ContractTemplate template, ContractTier tier, int gold, int prestige, int enemyMen, int playerMen, ContractDanger danger,
            float payFactor = 1f, bool lordGiver = false, int have = 0, bool addsCrime = false, float? days = null)
        {
            PayFactor = payFactor;
            LordGiver = lordGiver;
            Have = have;
            Template = template;
            Tier = tier;
            Gold = gold;
            Prestige = prestige;
            EnemyMen = enemyMen;
            PlayerMen = playerMen;
            Danger = danger;
            Crime = addsCrime ? ContractService.CrimeForTier(tier.Level) : 0;
            Days = days ?? template.Days;
        }

        public ContractTemplate Template { get; }

        public ContractTier Tier { get; }

        /// <summary>Gold after the contract_gold bonus.</summary>
        public int Gold { get; }

        /// <summary>Prestige after the prestige_gain bonus.</summary>
        public int Prestige { get; }

        /// <summary>Men across every party it spawns, at today's party size.</summary>
        public int EnemyMen { get; }

        public int PlayerMen { get; }

        public ContractDanger Danger { get; }

        /// <summary>What the giver's power (a notable) or wealth (a lord) does to the base gold, before contract_gold.</summary>
        public float PayFactor { get; }

        /// <summary>True if a lord gives it, so PayFactor comes from their clan's wealth.</summary>
        public bool LordGiver { get; }

        /// <summary>For a delivery, how many of the item the player carries now.</summary>
        public int Have { get; }
        public int Crime { get; }
        public bool AddsCrime => Crime > 0;
        public float Days { get; }

        /// <summary>True if the player's renown has not yet opened this tier: a board's rare preview of harder work.</summary>
        public bool AboveRenown { get; set; }
        public bool NeedsBoat { get; internal set; }
    }

    /// <summary>The answer to accepting an offer: the contract, or why not.</summary>
    public sealed class AcceptResult
    {
        private AcceptResult(ActiveContract? contract, string? error, IReadOnlyList<string> warnings)
        {
            Contract = contract;
            Error = error;
            Warnings = warnings;
        }

        public bool Ok => Contract != null;

        public ActiveContract? Contract { get; }

        public string? Error { get; }

        public IReadOnlyList<string> Warnings { get; }

        internal static AcceptResult Success(ActiveContract contract, IReadOnlyList<string> warnings) => new AcceptResult(contract, null, warnings);

        internal static AcceptResult Fail(string error, IReadOnlyList<string>? warnings = null) => new AcceptResult(null, error, warnings ?? Array.Empty<string>());
    }

    /// <summary>Why the player can't take another contract, if they can't.</summary>
    public enum AcceptBlock
    {
        None,
        TooMany,
    }

    /// <summary>Why the player can't call on their name for harder work in a town (batch 2 note 9).</summary>
    public enum HarderWorkBlock
    {
        None,

        /// <summary>Not a town, or no contract has a tier above level 1.</summary>
        NoWork,

        /// <summary>The town's board already holds <see cref="ContractService.MaxOffersPerTown"/> offers.</summary>
        BoardFull,

        NotEnoughPrestige,

        /// <summary>Batch 3: called on somewhere in the last <see cref="ContractService.HarderWorkCooldownDays"/> days.</summary>
        Cooldown,
    }

    /// <summary>
    /// Contract rules (C07, C08): posting offers in towns, what an offer pays, accepting, progress through the
    /// spawned parties' fate or a delivery, success, failure, cancelling and the effects on the world. Every game
    /// call goes through <see cref="IContractWorld"/>, <see cref="IContractJournal"/>, the <see cref="PartySpawner"/>
    /// and the script context, so this runs in tests. A new, stateless service each time; the state is the
    /// <see cref="ContractState"/>. Design: "Quests and story", Contracts.
    /// <para>
    /// Offers are rare (C08), so the player has to travel to find work. Each day, towns without an offer may post
    /// one: each contract whose &lt;Post&gt; condition the town meets rolls its chance, and one that hits is
    /// picked by weight. A town holds up to <see cref="MaxOffersPerTown"/> offers, no more than <see cref="MaxSameTypePerTown"/> of one type, the whole map at most <see cref="MapCap"/>, and an
    /// offer lapses after <see cref="OfferDays"/>.
    /// </para>
    /// <para>
    /// Work is found near the player: only the <see cref="NearOfferTowns"/> towns nearest the player post offers,
    /// and an offer is taken down once its town drops out of the <see cref="KeepOfferTowns"/> nearest. The one
    /// exception is a rare, hard offer (tier <see cref="FarTierLevel"/> or higher), which may be posted anywhere
    /// with a <see cref="FarOfferChance"/> chance a day and stays up wherever the player goes, so it is worth the
    /// ride. Contracts started directly (<see cref="StartDirect"/>, events, the console) ignore all this.
    /// </para>
    /// </summary>
    public sealed partial class ContractService
    {
        public const int CriminalAcceptanceCrime = 5;

        internal static int CrimeForTier(int level) => CriminalAcceptanceCrime * level;
        public const string SystemName = "Contracts";

        /// <summary>The spawner owner id of a contract's parties is this plus the contract id.</summary>
        public const string SpawnOwnerPrefix = "contract:";

        public const string ContractIdPrefix = "loa_contract_";
        public const string OfferIdPrefix = "loa_offer_";

        /// <summary>An offer nobody takes lapses after this many days.</summary>
        public const double OfferDays = 10;

        /// <summary>The map holds at least this many offers at once, whatever its size.</summary>
        public const int MinMapOffers = 6;

        /// <summary>The map holds one offer for this many towns.</summary>
        public const int TownsPerOffer = 2;

        /// <summary>The most offers one town's board holds.</summary>
        public const int MaxOffersPerTown = 5;

        /// <summary>The most offers of one level (tier) a town's board holds at once, whatever their types.</summary>
        public const int MaxSameLevelPerTown = 3;

        /// <summary>The most offers of one contract type (escort, deliver, hideout and so on) a town's board holds at once.</summary>
        public const int MaxSameTypePerTown = 2;

        /// <summary>A visit posts work in the town and up to this many of its nearest towns.</summary>
        public const int VisitAreaTowns = 3;

        /// <summary>A visit after a long time away posts between 1 and this many offers.</summary>
        public const int MaxVisitOffers = 3;

        /// <summary>The default number of days away before a visit posts new work (a setting).</summary>
        public const int DefaultVisitDays = 15;

        /// <summary>Only this many towns nearest the player post ordinary offers.</summary>
        public const int NearOfferTowns = 5;

        /// <summary>An ordinary offer is taken down once its town is no longer one of this many nearest the player.</summary>
        public const int KeepOfferTowns = 10;

        /// <summary>An offer of this tier or higher is a hard one: it may be posted far away, and stays up however far the player goes.</summary>
        public const int FarTierLevel = 3;

        /// <summary>The chance a day that a town away from the player posts a hard offer.</summary>
        public const float FarOfferChance = 0.3f;

        /// <summary>Scope names the contract's effects can use.</summary>
        public const string GiverScope = "giver";
        public const string TownScope = "town";
        public const string TargetScope = "target";
        public const string VillageScope = "village";

        /// <summary>Contracts the player can hold at once.</summary>
        public const int MaxActive = 3;

        /// <summary>A contract that fits the camp's purpose is this many times as likely on the board.</summary>
        public const int PurposeWeightFactor = 3;

        /// <summary>Spawned parties outlast their contract by this many days, so the contract always ends first.</summary>
        public const double PartyExtraDays = 2;

        /// <summary>An escort succeeds if the player is this close to the target town's gate when the caravan arrives (C10).</summary>
        public const float EscortRange = 8f;

        /// <summary>An escort goes to one of this many towns nearest the giver's (C10).</summary>
        public const int NearbyTownCount = 4;

        /// <summary>A missive goes to one of this many lords nearest the giver's town (C10).</summary>
        public const int NearbyLordCount = 5;

        /// <summary>How far from the town, in map units, a hideout can be for a clear_hideout contract.</summary>
        public const float HideoutRange = 50f;

        /// <summary>A war contract's Extra when taking it declared the player's war, so ending it makes peace.</summary>
        public const string WarExtra = "war";

        private readonly ContractState _state;
        private readonly ContentRegistry<ContractTemplate>? _templates;
        private readonly IContractWorld _world;
        private readonly IContractJournal _journal;
        private readonly PartySpawner _spawner;
        private readonly PrestigeStore _prestige;
        private readonly ModifierService _modifiers;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly string? _purposeId;
        private readonly Func<string, ScriptContext>? _scripts;
        private readonly RewardService? _rewards;

        /// <param name="rewards">Offers the tier's reward pick on success (C11). Null when reward picks are switched off.</param>
        /// <param name="scripts">Makes a script context for a contract template id, for its post condition and effects. Without it a contract with either is never posted, and effects are skipped.</param>
        public ContractService(ContractState state, ContentRegistry<ContractTemplate>? templates, IContractWorld world, IContractJournal journal,
            PartySpawner spawner, PrestigeStore prestige, ModifierService modifiers, IRandom random, IGameClock clock, string? purposeId,
            Func<string, ScriptContext>? scripts = null, RewardService? rewards = null)
        {
            _scripts = scripts;
            _rewards = rewards;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _templates = templates;
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _journal = journal ?? throw new ArgumentNullException(nameof(journal));
            _spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
            _prestige = prestige ?? throw new ArgumentNullException(nameof(prestige));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _purposeId = purposeId;
        }

        public ContractState State => _state;

        /// <summary>Days away from a town before entering it posts new work there and nearby. 0 posts on every visit.</summary>
        public int VisitDays { get; set; } = DefaultVisitDays;

        public IReadOnlyList<ContractTemplate> Templates => _templates?.Entries.Select(e => e.Value).ToList() ?? new List<ContractTemplate>();

        public ContractTemplate? Template(string templateId) => _templates?.Find(templateId);

        public AcceptBlock CanAccept() => _state.Active.Count >= MaxActive ? AcceptBlock.TooMany : AcceptBlock.None;

        /// <summary>
        /// Prestige per tier level that calling on your name for harder work costs (batch 2 note 9). Batch 3 tripled it,
        /// from 40.
        /// </summary>
        public const int HarderWorkPrestigePerLevel = 240;

        /// <summary>Batch 3: days after calling on your name before you can again, in any town.</summary>
        public const int HarderWorkCooldownDays = 15;

        /// <summary>Whole days until the player can call on their name again; 0 when they can now.</summary>
        public int HarderWorkDaysLeft()
        {
            if (_state.LastHarderDay is not double last)
            {
                return 0;
            }

            var left = HarderWorkCooldownDays - (_clock.Now - last);
            return left <= 0 ? 0 : (int)Math.Ceiling(left);
        }

        /// <summary>
        /// The tier level that calling on your name posts (batch 2 note 9, a use for Prestige as in CK3): one above the
        /// highest tier the player's renown opens, or the highest there is once renown opens them all. 0 when no
        /// offerable contract has a tier above level 1, so there is nothing harder to ask for.
        /// </summary>
        public int HarderWorkLevel()
        {
            var tiers = Templates.Where(Postable).SelectMany(t => t.Tiers).ToList();
            if (tiers.Count == 0)
            {
                return 0;
            }

            var renown = _world.PlayerRenown;
            var top = tiers.Max(t => t.Level);
            var open = tiers.Where(t => t.Renown <= renown).Select(t => t.Level).DefaultIfEmpty(0).Max();
            var level = Math.Min(top, open + 1);
            return level < 2 ? 0 : level;
        }

        /// <summary>The chance a daily posting shows a tier the player's renown has not opened (a preview).</summary>
        public const float PreviewChance = 0.02f;

        /// <summary>The lowest tier a preview shows: 3 stars and up.</summary>
        public const int PreviewMinLevel = 3;

        public int HarderWorkCost() => HarderWorkLevel() * HarderWorkPrestigePerLevel;

        /// <summary>Prestige at which any clan leader at war trusts the player enough to write (batch 2 note 12).</summary>
        public const int PatronPrestige = 300;

        /// <summary>A leader's relation with the player at which they write, whatever the player's Prestige.</summary>
        public const int PatronRelation = 20;

        /// <summary>Days between letters, whether the last was taken or not.</summary>
        public const int PatronCooldownDays = 30;

        /// <summary>The daily chance of a letter once the cooldown is over and someone would write.</summary>
        public const float PatronChance = 0.1f;

        /// <summary>The id <see cref="FindPatron"/>'s offer carries until <see cref="PostPatron"/> posts it under a board id.</summary>
        public const string PatronOfferId = "patron";

        /// <summary>A war contract with the score goal, which only a clan leader offers, on their own town's board.</summary>
        public static bool IsPatronWork(ContractTemplate template) => template.Type == ContractType.War && template.Goal == WarGoal.Score;

        /// <summary>What one deed is worth to a score contract: a captured lord 3, a field battle won 2, a raided village 1.</summary>
        public static int ScorePoints(WarGoal deed) => deed == WarGoal.CaptureLords ? 3 : deed == WarGoal.WinBattles ? 2 : deed == WarGoal.RaidVillages ? 1 : 0;

        /// <summary>Whether the hero trusts the player enough to offer a score contract: enough Prestige, or enough relation.</summary>
        public bool PatronTrusts(string heroId) => _prestige.Whole >= PatronPrestige || _world.RelationWithPlayer(heroId) >= PatronRelation;

        /// <summary>
        /// The daily roll for a clan leader's offer (batch 2 note 12). Once the cooldown is over, on a 1 in 10 chance, a
        /// leader who owns a town, is at war, and trusts the player posts a score contract against an enemy kingdom on
        /// that town's board (batch 5: it used to come as a letter in a pop-up). It is taken like any other offer, and
        /// lapses after <see cref="OfferDays"/>. Starts the cooldown when an offer is posted. Null on most days.
        /// </summary>
        public ContractOffer? PatronDaily()
        {
            if (_state.LastPatronDay is double last && _clock.Now - last < PatronCooldownDays)
            {
                return null;
            }

            if (_random.NextFloat() >= PatronChance)
            {
                return null;
            }

            var offer = PostPatron();
            if (offer != null)
            {
                _state.LastPatronDay = _clock.Now;
            }

            return offer;
        }

        /// <summary>
        /// Posts the offer <see cref="FindPatron"/> finds on the giver's town board, under a board id, and returns it.
        /// Null if no one would offer. Doesn't touch the cooldown, so the console can post one any time.
        /// </summary>
        public ContractOffer? PostPatron(string? giverId = null)
        {
            var found = FindPatron(giverId);
            if (found == null)
            {
                return null;
            }

            var offer = new ContractOffer(OfferIdPrefix + _state.TakeId(), found.TownId, found.TemplateId, found.Tier, found.GiverId,
                found.TargetId, found.Parties, found.CreatedDay);
            _state.AddOffer(offer);
            LoaLog.Info(SystemName, $"{offer.GiverId} posted {offer.Id} ({offer.TemplateId} tier {offer.Tier}) in {offer.TownId} against {offer.TargetId} (score {offer.Parties})");
            return offer;
        }

        /// <summary>
        /// A score contract a trusting clan leader would offer now, or null if no one would: the player serves a kingdom,
        /// holds the most contracts, or no town owner at war trusts them. A town whose board is full, or that already lists
        /// score work, is passed over. With a giver id, only that hero is asked, and trust and a full board are skipped (for
        /// the console). The tier is the highest the player's renown opens, or the lowest if none.
        /// </summary>
        public ContractOffer? FindPatron(string? giverId = null)
        {
            if (_world.PlayerInKingdom || CanAccept() != AcceptBlock.None)
            {
                return null;
            }

            var templates = Templates.Where(t => IsPatronWork(t) && Offerable(t)).ToList();
            if (templates.Count == 0)
            {
                return null;
            }

            var asked = new HashSet<string>();
            var candidates = new List<ContractOffer>();
            foreach (var townId in _world.AllTowns())
            {
                var lord = _world.TownLord(townId);
                if (lord == null || !ContractState.IsSaveableId(lord) || !ContractState.IsSaveableId(townId) || !_world.HeroAlive(lord)
                    || (giverId != null && lord != giverId) || !asked.Add(lord) || (giverId == null && !PatronTrusts(lord)))
                {
                    continue;
                }

                var board = Board(townId);
                if (board.Any(o => Template(o.TemplateId) is ContractTemplate posted && IsPatronWork(posted))
                    || (giverId == null && (board.Count >= MaxOffersPerTown || board.Any(o => o.GiverId == lord))))
                {
                    continue;
                }

                // Naming a giver (the console) skips the board limits, as it skips the full-board check above.
                var open = templates.Where(t => giverId != null || !TypeFull(townId, t)).ToList();
                if (open.Count == 0)
                {
                    continue;
                }

                var template = open[_random.Next(open.Count)];
                var target = PickTarget(template, townId);
                if (target == null || _state.Active.Any(c => c.TargetId == target && Template(c.TemplateId)?.Type == ContractType.War))
                {
                    continue;
                }

                var renown = _world.PlayerRenown;
                var tier = template.Tiers.Where(t => t.Renown <= renown).OrderByDescending(t => t.Level).FirstOrDefault()
                    ?? template.Tiers.OrderBy(t => t.Level).First();
                if (giverId == null && LevelFull(townId, tier.Level))
                {
                    continue;
                }

                candidates.Add(new ContractOffer(PatronOfferId, townId, template.Id, tier.Level, lord, target, tier.Size(template.Type, _random), _clock.Now));
            }

            return candidates.Count == 0 ? null : candidates[_random.Next(candidates.Count)];
        }

        /// <summary>Starts a clan leader's offer from <see cref="FindPatron"/> without posting it. A posted one is taken with <see cref="Accept"/>.</summary>
        public AcceptResult AcceptPatron(ContractOffer offer)
        {
            if (offer == null || Template(offer.TemplateId) is not ContractTemplate template || !IsPatronWork(template))
            {
                return AcceptResult.Fail("that is not a clan leader's score contract");
            }

            if (_world.PlayerInKingdom)
            {
                return AcceptResult.Fail("the player serves a kingdom now");
            }

            return Start(offer.TemplateId, offer.Tier, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties, null);
        }

        /// <summary>Whether the player can call on their name for harder work in the town now, and if not, why.</summary>
        public HarderWorkBlock CanAskHarderWork(string townId)
        {
            if (string.IsNullOrEmpty(townId) || !_world.IsTown(townId) || HarderWorkLevel() == 0)
            {
                return HarderWorkBlock.NoWork;
            }

            if (HarderWorkDaysLeft() > 0)
            {
                return HarderWorkBlock.Cooldown;
            }

            if (Board(townId).Count >= MaxOffersPerTown)
            {
                return HarderWorkBlock.BoardFull;
            }

            return _prestige.Whole < HarderWorkCost() ? HarderWorkBlock.NotEnoughPrestige : HarderWorkBlock.None;
        }

        /// <summary>
        /// Spends Prestige to have the town post one offer at <see cref="HarderWorkLevel"/>, a tier the player's renown
        /// doesn't open yet: harder, and better paid. Null, and nothing spent, when it can't.
        /// </summary>
        public ContractOffer? AskHarderWork(string townId, out HarderWorkBlock block)
        {
            block = CanAskHarderWork(townId);
            if (block != HarderWorkBlock.None)
            {
                return null;
            }

            var level = HarderWorkLevel();
            var cost = HarderWorkCost();
            var offer = TryPost(townId, force: true, exactLevel: level);
            if (offer == null)
            {
                block = HarderWorkBlock.NoWork;
                return null;
            }

            _prestige.TrySpend(cost);
            _state.LastHarderDay = _clock.Now;
            LoaLog.Info(SystemName, $"Called on the player's name in {townId}: posted {offer.Id} ({offer.TemplateId} tier {offer.Tier}) for {cost} Prestige");
            return offer;
        }

        /// <summary>
        /// An exceptional success (the notes batch after C25, after CK3's contracts): done within this share of the
        /// time allowed. It pays <see cref="ExceptionalPay"/> times the gold and Prestige.
        /// </summary>
        public const double ExceptionalShare = 0.25d;

        /// <summary>How much an exceptional success multiplies the gold and Prestige by.</summary>
        public const double ExceptionalPay = 1.5d;

        /// <summary>True when finishing the contract now is an exceptional success: within the first quarter of its time.</summary>
        public static bool IsExceptional(ActiveContract contract, double now) =>
            contract.DueDay > contract.StartDay && now - contract.StartDay <= (contract.DueDay - contract.StartDay) * ExceptionalShare;

        /// <summary>What an exceptional success pays, from what a plain one pays.</summary>
        public static int ExceptionalAmount(int amount) => (int)Math.Round(amount * ExceptionalPay, MidpointRounding.AwayFromZero);

        /// <summary>The most offers the whole map holds at once: one for every <see cref="TownsPerOffer"/> towns, at least <see cref="MinMapOffers"/>.</summary>
        public int MapCap => Math.Max(MinMapOffers, _world.AllTowns().Count / TownsPerOffer);

        /// <summary>
        /// The offers posted in the town, after dropping any that lapsed or whose giver, content or target is
        /// gone. An empty list if this isn't a town. Posting happens in <see cref="PostDaily"/>, not here.
        /// </summary>
        public IReadOnlyList<ContractOffer> Board(string townId)
        {
            if (string.IsNullOrEmpty(townId) || !_world.IsTown(townId))
            {
                return Array.Empty<ContractOffer>();
            }

            foreach (var offer in _state.OffersIn(townId))
            {
                if (!OfferValid(offer))
                {
                    _state.RemoveOffer(offer.Id);
                }
            }

            return _state.OffersIn(townId);
        }

        /// <summary>
        /// Run every day: drops offers that are no longer valid, then lets towns without an offer post one, in a
        /// random order, until the map holds <see cref="MapCap"/>. Returns how many were posted.
        /// </summary>
        public int PostDaily()
        {
            foreach (var offer in _state.Offers.ToList())
            {
                if (!OfferValid(offer))
                {
                    _state.RemoveOffer(offer.Id);
                }
            }

            var byDistance = TownsByDistanceFromPlayer();
            if (byDistance != null)
            {
                var keep = new HashSet<string>(byDistance.Take(KeepOfferTowns), StringComparer.Ordinal);
                foreach (var offer in _state.Offers.Where(o => o.Tier < FarTierLevel && !keep.Contains(o.TownId) && !IsPatronOffer(o)).ToList())
                {
                    _state.RemoveOffer(offer.Id);
                }
            }

            var cap = MapCap;
            var taken = new HashSet<string>(_state.Offers.GroupBy(o => o.TownId).Where(g => g.Count() >= MaxOffersPerTown).Select(g => g.Key),
                StringComparer.Ordinal);
            var near = (byDistance?.Take(NearOfferTowns) ?? _world.AllTowns()).ToList();
            var towns = near.Where(t => !taken.Contains(t)).ToList();
            Shuffle(towns);

            var posted = 0;
            foreach (var town in towns)
            {
                if (_state.Offers.Count >= cap)
                {
                    break;
                }

                if (TryPost(town, force: false) != null)
                {
                    posted++;
                }
            }

            // Now and then, a hard offer somewhere further off.
            if (byDistance != null && _state.Offers.Count < cap && _random.NextFloat() < FarOfferChance)
            {
                var far = byDistance.Skip(NearOfferTowns).Where(t => !taken.Contains(t)).ToList();
                if (far.Count > 0 && TryPost(far[_random.Next(far.Count)], force: false, minTier: FarTierLevel) != null)
                {
                    posted++;
                }
            }

            return posted;
        }

        /// <summary>
        /// The player entered a town. If they haven't been there for <see cref="VisitDays"/> days (or ever), 1 to
        /// <see cref="MaxVisitOffers"/> offers are posted in it and its nearest towns, skipping the daily chance and the map
        /// cap; the first goes in the town itself if it has room. Returns how many were posted.
        /// </summary>
        public int OnTownEntered(string townId)
        {
            if (string.IsNullOrEmpty(townId) || !_world.IsTown(townId))
            {
                return 0;
            }

            var last = _state.LastVisit(townId);
            _state.MarkVisit(townId, _clock.Now);
            if (last != null && _clock.Now - last.Value < VisitDays)
            {
                return 0;
            }

            return PostAround(townId, 1 + _random.Next(MaxVisitOffers));
        }

        /// <summary>
        /// Posts up to <paramref name="count"/> offers in the town and its nearest towns that have room, skipping the daily
        /// chance and the map cap. The first goes in the town itself if it has room. Returns how many were posted.
        /// </summary>
        private int PostAround(string townId, int count)
        {
            var area = new List<string> { townId };
            area.AddRange(NearbyTowns(townId).Where(t => t != townId).Take(VisitAreaTowns));
            var posted = 0;
            for (var i = 0; i < count; i++)
            {
                var open = area.Where(t => _state.OffersIn(t).Count < MaxOffersPerTown).ToList();
                if (open.Count == 0)
                {
                    break;
                }

                var town = i == 0 && open.Contains(townId) ? townId : open[_random.Next(open.Count)];
                if (TryPost(town, force: true) != null)
                {
                    posted++;
                }
            }

            return posted;
        }

        /// <summary>
        /// Every town, nearest the player first; towns whose place isn't known come last. Null when the player's
        /// place isn't known, and then every town may post.
        /// </summary>
        private List<string>? TownsByDistanceFromPlayer()
        {
            var player = _world.PlayerPosition;
            if (player == null)
            {
                return null;
            }

            return _world.AllTowns()
                .Select((t, i) => (Id: t, Index: i, Position: _world.SettlementPosition(t)))
                .OrderBy(t => t.Position == null ? 1 : 0)
                .ThenBy(t => t.Position == null ? 0f : t.Position.Value.DistanceTo(player.Value))
                .ThenBy(t => t.Index)
                .Select(t => t.Id)
                .ToList();
        }

        /// <summary>
        /// Replaces the town's offers with one new offer now, skipping the daily chance and the map cap.
        /// Contracts the town needs come first; if it needs none, any contract can be posted.
        /// </summary>
        public IReadOnlyList<ContractOffer> Refresh(string townId)
        {
            if (string.IsNullOrEmpty(townId) || !_world.IsTown(townId))
            {
                return Array.Empty<ContractOffer>();
            }

            _state.RemoveOffersIn(townId);
            TryPost(townId, force: true);
            return _state.OffersIn(townId);
        }

        /// <summary>
        /// For the console: replaces the town's offers with a full board now, and posts one in each nearby town with room,
        /// skipping the daily chance and the map cap. Returns the town's new offers.
        /// </summary>
        public IReadOnlyList<ContractOffer> FillBoards(string townId)
        {
            if (string.IsNullOrEmpty(townId) || !_world.IsTown(townId))
            {
                return Array.Empty<ContractOffer>();
            }

            _state.RemoveOffersIn(townId);
            for (var i = 0; i < MaxOffersPerTown; i++)
            {
                TryPost(townId, force: true);
            }

            foreach (var town in NearbyTowns(townId).Where(t => t != townId).Take(VisitAreaTowns))
            {
                if (_state.OffersIn(town).Count < MaxOffersPerTown)
                {
                    TryPost(town, force: true);
                }
            }

            return _state.OffersIn(townId);
        }

        /// <summary>Why the town would or wouldn't post each contract today, for the console.</summary>
        public IReadOnlyList<(ContractTemplate Template, bool Needed, string Reason)> Needs(string townId) =>
            Templates.Select(t =>
            {
                var reason = NeedReason(t, townId);
                return (t, reason == null, reason ?? "needed");
            }).ToList();

        /// <summary>The pay factor for a notable's power: 0.6 at none, 1.0 at 100, at most 1.8.</summary>
        public static float NotablePay(float power) => Clamp(0.6f + power / 250f, 0.6f, 1.8f);

        /// <summary>The pay factor for a lord's clan gold: 0.8 when poor, 1.0 at 10,000, at most 2.0.</summary>
        public static float LordPay(int clanGold) => Clamp(0.8f + clanGold / 50000f, 0.8f, 2f);

        /// <summary>What the giver's standing does to a contract's base gold.</summary>
        public float PayFactor(string giverId) =>
            _world.IsLord(giverId) ? LordPay(_world.ClanGold(giverId)) : NotablePay(_world.HeroPower(giverId));

        /// <summary>What the offer pays and how hard it looks against the player's party now, or null if its content is gone.</summary>
        public ContractQuote? Quote(ContractOffer offer)
        {
            var template = Template(offer.TemplateId);
            var tier = template?.Tier(offer.Tier);
            if (template == null || tier == null)
            {
                return null;
            }

            var quote = QuoteTier(offer, template, tier);
            quote.AboveRenown = tier.Renown > _world.PlayerRenown;
            quote.NeedsBoat = NeedsBoat(template);
            return quote;
        }

        private ContractQuote QuoteTier(ContractOffer offer, ContractTemplate template, ContractTier tier)
        {
            var factor = PayFactor(offer.GiverId);
            var criminal = IsCriminalWork(template, offer.GiverId);
            var player = _world.PlayerPartySize;
            var prestige = RaisedPrestige(tier.Prestige, template.Type, criminal);
            var gold = RaisedGold(tier.Gold * factor, template.Type, criminal);
            var distance = template.LongRoutes && TryRoute(offer.TownId, offer.TargetId, out var route) ? route : 0f;
            var days = DeadlineDays(template, tier.Level, distance);
            if (template.Type == ContractType.Deliver)
            {
                return new ContractQuote(template, tier, gold, prestige, 0, player, ContractDanger.Low,
                    factor, _world.IsLord(offer.GiverId), _world.PlayerItemCount(template.ItemId!), addsCrime: criminal, days: days);
            }

            // A task is a skill check in town, not a fight.
            if (template.Type == ContractType.Task)
            {
                return new ContractQuote(template, tier, gold, prestige, 0, player, ContractDanger.Low, factor, _world.IsLord(offer.GiverId), addsCrime: criminal, days: days);
            }

            // A tournament has no party either: the field is the game's own, and a hard one.
            if (template.Type == ContractType.Tournament)
            {
                return new ContractQuote(template, tier, gold, prestige, 0, player, ContractDanger.High, factor,
                    _world.IsLord(offer.GiverId), addsCrime: criminal, days: days);
            }

            if (template.Type == ContractType.BoardGame || template.Type == ContractType.Smith || template.Type == ContractType.TakeAlley
                || template.Type == ContractType.TradeProfit || template.Type == ContractType.ScoutArmy || template.Type == ContractType.Disguise
                || template.Type == ContractType.HouseJob)
            {
                return new ContractQuote(template, tier, gold, prestige, 0, player,
                    template.Type == ContractType.TakeAlley ? ContractDanger.High
                    : template.Type == ContractType.ScoutArmy || template.Type == ContractType.Disguise ? ContractDanger.Moderate
                    : ContractDanger.Low, factor, _world.IsLord(offer.GiverId),
                    addsCrime: criminal, days: days);
            }

            // A war or a hideout has no party to size up beforehand: a hideout is a fair fight, a war a hard one.
            if (template.Type == ContractType.War || template.Type == ContractType.Hideout)
            {
                return new ContractQuote(template, tier, gold, prestige, 0, player,
                    template.Type == ContractType.War ? ContractDanger.High : ContractDanger.Moderate, factor, _world.IsLord(offer.GiverId), addsCrime: criminal, days: days);
            }

            // An escort's caravan and a missive's letter are the player's charge, so their danger is the ambushers.
            var enemy = template.BeatsParties
                ? (PreviewContractPartySize(template, tier.Level, offer.TargetId) ?? 0) * offer.Parties
                : (template.AmbushSpawnId ?? template.PursuitSpawnId) is string threat ? _spawner.PreviewSize(threat, tier.Level) ?? 0 : 0;
            return new ContractQuote(template, tier, gold, prestige, enemy, player, DangerOf(enemy, player),
                factor, _world.IsLord(offer.GiverId), addsCrime: criminal, days: days);
        }

        private bool IsCriminalWork(ContractTemplate template, string giverId) => template.Givers == ContractGivers.Criminal
            || ((template.Givers & ContractGivers.Criminal) != 0 && _world.IsCriminal(giverId));

        public bool IsCriminalWork(ActiveContract contract) => contract.CriminalWork ??
            (Template(contract.TemplateId) is ContractTemplate template && IsCriminalWork(template, contract.GiverId));

        /// <summary>
        /// C25: an offer's pay, Prestige and enemy men for an NPC company, without the player's own bonuses. Null if its
        /// content is gone.
        /// </summary>
        public (int Gold, int Prestige, int EnemyMen)? BaseTerms(ContractOffer offer)
        {
            var template = Template(offer.TemplateId);
            var tier = template?.Tier(offer.Tier);
            if (template == null || tier == null)
            {
                return null;
            }

            var enemy = template.Type == ContractType.Deliver ? 0
                : template.BeatsParties ? (PreviewContractPartySize(template, tier.Level, offer.TargetId) ?? 0) * offer.Parties
                : (template.AmbushSpawnId ?? template.PursuitSpawnId) is string threat ? _spawner.PreviewSize(threat, tier.Level) ?? 0 : 0;
            return ((int)Math.Round(tier.Gold * PayFactor(offer.GiverId)), tier.Prestige, enemy);
        }

        /// <summary>C25: every offer still posted, after dropping any that are no longer valid.</summary>
        public IReadOnlyList<ContractOffer> PostedOffers()
        {
            foreach (var offer in _state.Offers.ToList())
            {
                if (!OfferValid(offer))
                {
                    _state.RemoveOffer(offer.Id);
                }
            }

            return _state.Offers;
        }

        /// <summary>C25: an NPC company takes the offer off the board. False if it isn't posted.</summary>
        public bool TakeByRival(string offerId) =>
            _state.FindOffer(offerId) is ContractOffer offer && OfferValid(offer) && !IsPatronOffer(offer) && _state.RemoveOffer(offerId);

        /// <summary>True for a clan leader's score work on a board: written for the player's company, so no rival takes it and it isn't culled for distance.</summary>
        public bool IsPatronOffer(ContractOffer offer) => Template(offer.TemplateId) is ContractTemplate template && IsPatronWork(template);

        /// <summary>Danger from the enemy's men against the player's: under 0.75 Low, under 1.25 Moderate, under 2 High, else Deadly.</summary>
        public static ContractDanger DangerOf(int enemyMen, int playerMen)
        {
            var ratio = enemyMen / (float)Math.Max(1, playerMen);
            return ratio < 0.75f ? ContractDanger.Low : ratio < 1.25f ? ContractDanger.Moderate : ratio < 2f ? ContractDanger.High : ContractDanger.Deadly;
        }

        /// <summary>
        /// Takes the offer: spawns its parties near the target and opens the quest. If any party can't be
        /// spawned, the ones that were are removed and the offer stays on the board.
        /// </summary>
        public AcceptResult Accept(string offerId)
        {
            var offer = _state.FindOffer(offerId);
            if (offer == null)
            {
                return AcceptResult.Fail($"there is no offer \"{offerId}\"");
            }

            return Start(offer.TemplateId, offer.Tier, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties, offer.Id);
        }

        /// <summary>
        /// Starts a contract without an offer, for the console. The giver is the town's first notable, or its lord
        /// if the contract only takes lords; the target follows the contract's target.
        /// </summary>
        public AcceptResult StartDirect(string templateId, int tierLevel, string townId)
        {
            var template = Template(templateId);
            if (template == null)
            {
                return AcceptResult.Fail($"there is no contract \"{templateId}\"");
            }

            var tier = template.Tier(tierLevel);
            if (tier == null)
            {
                return AcceptResult.Fail($"{templateId} has no tier {tierLevel}; it has {string.Join(", ", template.Tiers.Select(t => t.Level))}");
            }

            if (!_world.IsTown(townId))
            {
                return AcceptResult.Fail($"\"{townId}\" is not a town");
            }

            var giver = Givers(template, townId, onePerGiver: false).FirstOrDefault();
            if (giver == null)
            {
                return AcceptResult.Fail($"{townId} has no one who can give {templateId} ({template.Givers})");
            }

            var target = PickTarget(template, townId, tier.Level);
            if (target == null)
            {
                return AcceptResult.Fail(template.LongRoutes ? $"{townId} has no safe land route to another town"
                    : template.Target == ContractTarget.Castle ? $"{townId} has no friendly castle to visit"
                    : template.Target == ContractTarget.Village ? $"{townId} has no village that isn't raided"
                    : template.Target == ContractTarget.OtherTown ? $"{townId} has no nearby town that isn't hostile, or is hostile itself"
                    : template.Target == ContractTarget.Hideout ? $"there is no hideout with bandits within {HideoutRange} of {townId}"
                    : template.Target == ContractTarget.Faction ? $"{townId}'s faction is at war with no kingdom the player can fight"
                    : template.Target == ContractTarget.FactionTown ? $"{townId}'s faction has no other town the player can go to"
                    : $"there is no lord to carry a missive to from {townId}");
            }

            return Start(templateId, tierLevel, giver, townId, target, tier.Size(template.Type, _random), null);
        }

        /// <summary>
        /// A spawned party left the map (SpawnRegistry.Ended). A beaten party counts towards the contract, which
        /// succeeds when all are beaten. A party that ran out of time fails it; one that vanished or was removed
        /// cancels it with no penalty. Parties of a contract that has already ended are ignored.
        /// </summary>
        public void OnSpawnEnded(SpawnRecord record, SpawnEndReason reason)
        {
            if (record?.OwnerId == null || !record.OwnerId.StartsWith(SpawnOwnerPrefix, StringComparison.Ordinal))
            {
                return;
            }

            var contract = _state.Find(record.OwnerId.Substring(SpawnOwnerPrefix.Length));
            if (contract == null)
            {
                return;
            }

            var template = Template(contract.TemplateId);
            if (template?.Type != ContractType.DefendRaid)
            {
                contract.PartyIds.Remove(record.PartyId);
            }
            if (template?.PursuitSpawnId == record.TemplateId)
            {
                contract.Pursuit = PursuitStage.None;
                return;
            }

            if (template != null && record.TemplateId != template.SpawnId)
            {
                // An ambusher (C10): whatever became of it, the contract goes on.
                return;
            }

            if (template?.Type == ContractType.Escort)
            {
                EscortEnded(contract, reason);
                return;
            }

            if (template?.Type == ContractType.DefendRaid)
            {
                if (reason == SpawnEndReason.DefeatedByPlayer)
                {
                    WinRaid(contract);
                }
                else if (reason == SpawnEndReason.Expired)
                {
                    Fail(contract, "time ran out");
                }
                else
                {
                    Cancel(contract, "the raiders are no longer attacking");
                }

                return;
            }

            var beatenByPlayer = _state.BeatenByPlayer.Remove(record.PartyId) || reason == SpawnEndReason.DefeatedByPlayer;
            if (template?.OwnKills == true && reason == SpawnEndReason.Defeated && !beatenByPlayer)
            {
                Cancel(contract, "someone else beat one of the bands");
                return;
            }

            switch (reason)
            {
                case SpawnEndReason.DefeatedByPlayer:
                case SpawnEndReason.Defeated:
                    contract.Defeated = Math.Min(contract.Parties, contract.Defeated + 1);
                    if (contract.Defeated >= contract.Parties)
                    {
                        Succeed(contract, "every party was beaten");
                    }
                    else
                    {
                        _journal.Progress(contract);
                    }

                    break;
                case SpawnEndReason.Expired:
                    Fail(contract, "its parties left the map");
                    break;
                default:
                    Cancel(contract, $"a party left the map ({reason})");
                    break;
            }
        }

        /// <summary>The player's active deliveries that are handed over in this town or castle.</summary>
        public IReadOnlyList<ActiveContract> DeliveriesIn(string settlementId) =>
            _state.Active.Where(c => Template(c.TemplateId) is ContractTemplate t && t.Type == ContractType.Deliver && HandOverAt(c, t) == settlementId).ToList();

        /// <summary>Where a delivery is handed over: its castle when it targets one, else the town that posted it.</summary>
        public static string HandOverAt(ActiveContract contract, ContractTemplate template) =>
            template.Target == ContractTarget.Castle && !string.IsNullOrEmpty(contract.TargetId) ? contract.TargetId : contract.TownId;

        /// <summary>How many of the delivery's item the player carries now, or 0 if it isn't a delivery.</summary>
        public int Carried(ActiveContract contract)
        {
            var template = Template(contract.TemplateId);
            return template?.Type == ContractType.Deliver ? _world.PlayerItemCount(template.ItemId!) : 0;
        }

        /// <summary>
        /// Hands over a delivery's goods: takes them from the player and succeeds. The caller checks the player is
        /// in the contract's town. Returns null on success, else why not.
        /// </summary>
        public string? Deliver(string contractId)
        {
            var contract = _state.Find(contractId);
            var template = contract == null ? null : Template(contract.TemplateId);
            if (contract == null || template == null)
            {
                return $"there is no contract \"{contractId}\"";
            }

            if (template.Type != ContractType.Deliver)
            {
                return $"{contractId} is not a delivery";
            }

            var have = _world.PlayerItemCount(template.ItemId!);
            if (have < contract.Parties || !_world.TakePlayerItems(template.ItemId!, contract.Parties))
            {
                return $"the party carries {have} of {contract.Parties} {template.ItemId}";
            }

            contract.Defeated = contract.Parties;
            Succeed(contract, "the goods were delivered");
            return null;
        }

        /// <summary>The player's missives for this lord (C10), for the conversation line.</summary>
        public IReadOnlyList<ActiveContract> MissivesFor(string heroId) =>
            string.IsNullOrEmpty(heroId)
                ? (IReadOnlyList<ActiveContract>)Array.Empty<ActiveContract>()
                : _state.Active.Where(c => c.TargetId == heroId && Template(c.TemplateId)?.Type == ContractType.Missive).ToList();

        /// <summary>
        /// Hands over a missive (C10): it succeeds. The caller checks the player is talking to the lord. Returns null
        /// on success, else why not.
        /// </summary>
        public string? HandOverMissive(string contractId)
        {
            var contract = _state.Find(contractId);
            var template = contract == null ? null : Template(contract.TemplateId);
            if (contract == null || template == null)
            {
                return $"there is no contract \"{contractId}\"";
            }

            if (template.Type != ContractType.Missive)
            {
                return $"{contractId} is not a missive";
            }

            contract.Defeated = contract.Parties;
            Succeed(contract, "the missive was handed over");
            return null;
        }

        /// <summary>
        /// True if a scout report is due today: every <paramref name="reportDays"/> whole days after the start. The
        /// first report comes when the contract is taken.
        /// </summary>
        public static bool ReportDue(double startDay, double now, int reportDays)
        {
            if (reportDays <= 0)
            {
                return false;
            }

            var elapsed = now - startDay;
            return elapsed >= 1 && Math.Floor(elapsed / reportDays) > Math.Floor((elapsed - 1) / reportDays);
        }

        /// <summary>True if the spawn record is one of the contract's ambushers, not a party it must beat or guard (C10).</summary>
        public bool IsAmbusher(SpawnRecord record)
        {
            if (record?.OwnerId == null || !record.OwnerId.StartsWith(SpawnOwnerPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            var contract = _state.Find(record.OwnerId.Substring(SpawnOwnerPrefix.Length));
            var template = contract == null ? null : Template(contract.TemplateId);
            return template != null && record.TemplateId != template.SpawnId;
        }

        /// <summary>The player agreed to leave a hideout alone: any contract to clear it is failed.</summary>
        public int FailHideout(string hideoutId)
        {
            var held = _state.Active.Where(c => c.TargetId == hideoutId && Template(c.TemplateId)?.Type == ContractType.Hideout).ToList();
            foreach (var contract in held)
            {
                Fail(contract, "the bandits were paid to be left alone");
            }

            return held.Count;
        }

        /// <summary>A tournament ended: its contracts succeed if the player won it and fail if anyone else did.</summary>
        public void OnTournamentFinished(string townId, bool playerWon)
        {
            foreach (var contract in _state.Active.Where(c => c.TargetId == townId && Template(c.TemplateId)?.Type == ContractType.Tournament).ToList())
            {
                if (playerWon)
                {
                    Succeed(contract, "the player won the tournament");
                }
                else
                {
                    Fail(contract, "someone else won the tournament");
                }
            }
        }

        private bool TournamentAt(string townId) =>
            _world is IContractTournaments tournaments && tournaments.HasTournament(townId) && !_world.HostileToPlayer(townId);

        /// <summary>Run every day: fails contracts past their due day and cancels those whose giver died.</summary>
        public void DailyTick()
        {
            var now = _clock.Now;
            foreach (var contract in _state.Active.ToList())
            {
                var template = Template(contract.TemplateId);
                if (!_world.HeroAlive(contract.GiverId))
                {
                    Cancel(contract, "the giver is dead");
                }
                else if ((template?.Type == ContractType.Task || template?.Type == ContractType.ScholarTour || template?.Type == ContractType.VillageRescue
                    || template?.Type == ContractType.HouseJob) && !TaskEventsEnabled(template))
                {
                    Cancel(contract, "dilemmas are unavailable");
                }
                else if (template != null && IsFieldWork(template.Type) && !FieldObjectiveAvailable(contract, template))
                {
                    Cancel(contract, "the contract target is no longer available");
                }
                else if (template?.Type == ContractType.Tournament && _world is IContractTournaments held && !held.HasTournament(contract.TargetId))
                {
                    Cancel(contract, "the tournament was called off");
                }
                else if (now >= contract.DueDay)
                {
                    Fail(contract, "time ran out");
                }
                else
                {
                    if (template == null)
                    {
                        continue;
                    }

                    if (template.Type == ContractType.Missive && !_world.HeroAlive(contract.TargetId))
                    {
                        Cancel(contract, "the lord the missive was for is dead");
                        continue;
                    }

                    if (template.Type == ContractType.Hideout && !_world.HideoutInfested(contract.TargetId))
                    {
                        Cancel(contract, "the hideout has no bandits left");
                        continue;
                    }

                    if (template.Type == ContractType.War && (!_world.AtWar(contract.TownId, contract.TargetId)
                        || (_world.PlayerInKingdom && !_world.PlayerAtWarWith(contract.TargetId))))
                    {
                        Cancel(contract, "the war is over");
                        continue;
                    }

                    if (template.Type == ContractType.Vip && (contract.Extra == null || !_world.VipWithPlayer(contract.Extra)))
                    {
                        Fail(contract, "the person in the player's care is no longer with them");
                        continue;
                    }

                    TryAmbush(contract, template);
                    if (ReportDue(contract.StartDay, now, template.ReportDays))
                    {
                        Report(contract, template);
                    }
                }
            }
        }

        /// <summary>The game ended the contract's quest (it timed out, or the game cancelled it). Does nothing if the contract already ended.</summary>
        public void OnQuestEnded(string contractId, bool timedOut)
        {
            var contract = _state.Find(contractId);
            if (contract == null)
            {
                return;
            }

            if (timedOut)
            {
                Fail(contract, "the quest timed out");
            }
            else
            {
                Cancel(contract, "the game cancelled the quest");
            }
        }

        /// <summary>The player gives up: it counts as a failure. False if there is no such contract.</summary>
        public bool Abandon(string contractId)
        {
            var contract = _state.Find(contractId);
            if (contract == null)
            {
                return false;
            }

            Fail(contract, "the player abandoned it");
            return true;
        }

        /// <summary>Ends the contract now as the console asks. False if there is no such contract.</summary>
        public bool End(string contractId, ContractOutcome outcome) => End(contractId, outcome, "ended from the console");

        /// <summary>Ends the contract now, e.g. when a task's dilemma is settled. False if there is no such contract.</summary>
        public bool End(string contractId, ContractOutcome outcome, string reason)
        {
            var contract = _state.Find(contractId);
            if (contract == null)
            {
                return false;
            }

            if (outcome != ContractOutcome.Cancelled && Template(contract.TemplateId)?.Type == ContractType.Task
                && IsCriminalWork(contract))
            {
                ChargeCrime(contract);
            }

            switch (outcome)
            {
                case ContractOutcome.Succeeded:
                    contract.Defeated = contract.Parties;
                    Succeed(contract, reason);
                    break;
                case ContractOutcome.Failed:
                    Fail(contract, reason);
                    break;
                default:
                    Cancel(contract, reason);
                    break;
            }

            return true;
        }

        /// <summary>Cancels every contract with no penalty and drops every offer, e.g. when Contracts is switched off. Returns how many contracts.</summary>
        public int CancelAll(string reason)
        {
            var contracts = _state.Active.ToList();
            foreach (var contract in contracts)
            {
                Cancel(contract, reason);
            }

            _state.ClearOffers();

            return contracts.Count;
        }

        /// <summary>
        /// After a load: drops party ids the spawner no longer has, cancels contracts left with nothing to beat,
        /// reopens missing quests and closes quests no contract owns. Returns how many were cancelled, reopened and closed.
        /// </summary>
        public (int Cancelled, int Reopened, int Closed) Reconcile()
        {
            var cancelled = 0;
            var reopened = 0;
            var open = new HashSet<string>(_journal.OpenIds(), StringComparer.Ordinal);
            foreach (var contract in _state.Active.ToList())
            {
                contract.PartyIds.RemoveAll(id => _spawner.Registry.Find(id)?.OwnerId != contract.SpawnOwner);
                var owned = _spawner.Registry.OwnedBy(contract.SpawnOwner);
                foreach (var record in owned)
                {
                    if (!contract.PartyIds.Contains(record.PartyId))
                    {
                        contract.PartyIds.Add(record.PartyId);
                    }
                }

                // Only the main parties count: a contract left with nothing but ambushers has nothing to beat or guard.
                var template = Template(contract.TemplateId);
                if (template?.Type == ContractType.ScholarTour && contract.Itinerary.Count != ScholarRoute.StopCount)
                {
                    Cancel(contract, "its itinerary was lost");
                    cancelled++;
                    continue;
                }

                var needsParties = template?.SpawnsParties ?? true;
                var mains = template == null
                    ? contract.PartyIds.Count
                    : contract.PartyIds.Count(id => _spawner.Registry.Find(id)?.TemplateId == template.SpawnId);
                if (needsParties && mains == 0 && contract.Defeated < contract.Parties)
                {
                    Cancel(contract, "its parties were gone after loading");
                    cancelled++;
                    continue;
                }

                if (template?.Type == ContractType.Escort && template.AmbushSpawnId != null)
                {
                    var caravan = owned.FirstOrDefault(r => r.TemplateId == template.SpawnId && !r.Releasing);
                    var raider = owned.FirstOrDefault(r => r.TemplateId == template.AmbushSpawnId && !r.Releasing);
                    if (caravan != null && raider != null)
                    {
                        raider.TargetPartyId = caravan.PartyId;
                    }
                }

                if (template?.Type == ContractType.DefendRaid && _world is IContractVillageRaids raids
                    && contract.PartyIds.FirstOrDefault() is string villageRaider && !raids.BeginRaid(contract.TargetId, villageRaider))
                {
                    Cancel(contract, "the raid could not be restored");
                    cancelled++;
                    continue;
                }

                if (!open.Contains(contract.Id))
                {
                    _journal.Open(contract, template);
                    reopened++;
                }
            }

            // Asked again: contracts cancelled above have already closed their own quests.
            var closed = 0;
            foreach (var id in _journal.OpenIds().ToList())
            {
                if (_state.Find(id) == null)
                {
                    _journal.CloseOrphan(id);
                    closed++;
                }
            }

            return (cancelled, reopened, closed);
        }

        private AcceptResult Start(string templateId, int tierLevel, string giverId, string townId, string targetId, int parties, string? offerId)
        {
            if (CanAccept() == AcceptBlock.TooMany)
            {
                return AcceptResult.Fail($"the player already holds {MaxActive} contracts");
            }

            var template = Template(templateId);
            var tier = template?.Tier(tierLevel);
            if (template == null || tier == null)
            {
                return AcceptResult.Fail($"contract \"{templateId}\" tier {tierLevel} is no longer in the content");
            }

            if (template.Type == ContractType.Task && (!TaskEventsEnabled(template) || NeedReason(template, townId) != null))
            {
                return AcceptResult.Fail("the settlement dilemma is unavailable");
            }

            if (!_world.HeroAlive(giverId))
            {
                return AcceptResult.Fail($"the giver {giverId} is dead");
            }

            if (!ContractState.IsSaveableId(giverId) || !ContractState.IsSaveableId(townId) || !ContractState.IsSaveableId(targetId))
            {
                return AcceptResult.Fail("the giver, town or target has an id LOA can't save");
            }

            if (template.Type == ContractType.Tournament && !TournamentAt(targetId))
            {
                return AcceptResult.Fail("the tournament is no longer being held");
            }

            var fieldObjective = PrepareFieldObjective(template, townId, targetId);
            if (NeedsBoat(template))
            {
                return AcceptResult.Fail("the player needs a ship to take this bounty");
            }

            if (template.Type == ContractType.VillageRescue && FieldWorld?.VillaTutorialAvailable != true)
            {
                return AcceptResult.Fail("the installed StoryMode villa controller is unavailable; check the LOA log");
            }

            if (template.Type == ContractType.VillageRescue && fieldObjective == null)
            {
                return AcceptResult.Fail("this village already has an active hostage rescue");
            }

            if (IsFieldWork(template.Type) && !ContractState.IsSaveableId(fieldObjective))
            {
                return AcceptResult.Fail("the prisoner, villa or pirate crew is no longer available");
            }

            MapPoint? near = null;
            if (template.Target == ContractTarget.Lord)
            {
                if (!_world.HeroAlive(targetId))
                {
                    return AcceptResult.Fail($"the lord {targetId} the missive is for is dead");
                }
            }
            else if (template.Target == ContractTarget.Faction)
            {
                if (!_world.AtWar(townId, targetId))
                {
                    return AcceptResult.Fail($"{townId}'s faction is not at war with {targetId}");
                }

                if (_world.PlayerInKingdom && !_world.PlayerAtWarWith(targetId))
                {
                    return AcceptResult.Fail($"the player's kingdom is not at war with {targetId}");
                }
            }
            else if (template.Target == ContractTarget.Hideout && !_world.HideoutInfested(targetId))
            {
                return AcceptResult.Fail($"the hideout {targetId} has no bandits");
            }
            else if (template.Target != ContractTarget.PirateParty)
            {
                near = _world.SettlementPosition(targetId);
                if (near == null)
                {
                    return AcceptResult.Fail($"there is no settlement \"{targetId}\"");
                }

                if (template.Type == ContractType.Escort)
                {
                    // The caravan sets out from the giver's town.
                    near = _world.SettlementPosition(townId);
                    if (near == null)
                    {
                        return AcceptResult.Fail($"there is no settlement \"{townId}\"");
                    }
                }
            }

            var now = _clock.Now;
            var id = ContractIdPrefix + _state.TakeId();
            var distance = 0f;
            if (template.LongRoutes && !TryRoute(townId, targetId, out distance))
            {
                return AcceptResult.Fail("the destination can no longer be reached by a safe land route");
            }

            var route = template.Type == ContractType.ScholarTour ? PickScholarRoute(townId, tier.Level) : Array.Empty<string>();
            if (template.Type == ContractType.ScholarTour && (route.Count != ScholarRoute.StopCount || !TaskEventsEnabled(template)))
            {
                return AcceptResult.Fail("the scholar needs three reachable towns of different cultures and enabled dilemmas");
            }

            if (template.Type == ContractType.DefendRaid && !_world.TownVillages(townId).Contains(targetId))
            {
                return AcceptResult.Fail("the village is no longer available for a defence");
            }

            // A contract that sends hostile parties against the player sends them as one large group with the men of all of
            // them, which is harder than several small groups the player can take one at a time.
            var offerParties = parties;
            var merged = template.Type == ContractType.BeatParties && parties > 1;
            var singleSize = merged ? PreviewContractPartySize(template, tier.Level, targetId) : null;
            if (singleSize is int each)
            {
                parties = 1;
            }
            else
            {
                merged = false;
            }

            var deadlineDays = DeadlineDays(template, tier.Level, distance);
            var criminal = IsCriminalWork(template, giverId);
            var contract = new ActiveContract(id, template.Id, tier.Level, giverId, townId, targetId, parties, now, now + deadlineDays,
                RaisedGold(tier.Gold * PayFactor(giverId), template.Type, criminal), RaisedPrestige(tier.Prestige, template.Type, criminal),
                tier.Relation, tier.FailRelation) { CriminalWork = criminal, StartingStrength = _world.PlayerPartySize };

            contract.FieldObjective = fieldObjective;
            contract.Itinerary.AddRange(route);
            var warnings = new List<string>();
            var escort = template.Type == ContractType.Escort;
            var spawns = template.SpawnsParties ? parties : 0;
            for (var i = 0; i < spawns; i++)
            {
                var result = _spawner.Spawn(new SpawnRequest(template.SpawnId, contract.SpawnOwner)
                {
                    Tier = tier.Level,
                    ContractOpponent = template.BeatsParties,
                    Headcount = merged ? singleSize * offerParties : template.Type == ContractType.DefendRaid ? PreviewContractPartySize(template, tier.Level, targetId) : null,
                    Near = near,
                    LifetimeDays = deadlineDays + PartyExtraDays,
                    FactionSettlementId = townId,
                    Behaviour = escort ? SpawnBehaviour.Travel : template.Type == ContractType.DefendRaid ? SpawnBehaviour.Hold : (SpawnBehaviour?)null,
                    TargetSettlementId = escort ? targetId : null,
                    UseCaravanTroops = escort,
                });
                warnings.AddRange(result.Warnings);
                if (!result.Ok)
                {
                    _spawner.Release(contract.SpawnOwner);
                    return AcceptResult.Fail($"party {i + 1} of {parties} couldn't be spawned: {result.Error}", warnings);
                }

                contract.PartyIds.Add(result.Record!.PartyId);
            }

            if (template.Type == ContractType.DefendRaid
                && (_world is not IContractVillageRaids raids || !raids.BeginRaid(targetId, contract.PartyIds[0])))
            {
                _spawner.Release(contract.SpawnOwner);
                return AcceptResult.Fail("the raid could not begin", warnings);
            }

            if (template.Type == ContractType.ScholarTour && !QueueScholarStop(contract, template))
            {
                return AcceptResult.Fail("the scholar's first stop is unavailable", warnings);
            }

            if (template.Type == ContractType.VillageRescue && !QueueVillageClue(contract, template))
            {
                return AcceptResult.Fail("the village dilemma is unavailable");
            }

            if (template.Type == ContractType.Vip)
            {
                var vip = _world.CreateVip(townId);
                if (vip == null || !ContractState.IsSaveableId(vip) || vip == WarExtra)
                {
                    if (vip != null)
                    {
                        _world.RemoveVip(vip);
                    }

                    _spawner.Release(contract.SpawnOwner);
                    return AcceptResult.Fail("the person to escort couldn't be made", warnings);
                }

                contract.Extra = vip;
            }
            else if (template.Type == ContractType.War && !_world.PlayerInKingdom && !_world.PlayerAtWarWith(targetId))
            {
                // An adventurer's clan outside a kingdom goes to war as a sellsword; ending the contract makes peace.
                _world.DeclarePlayerWar(targetId);
                contract.Extra = WarExtra;
            }
            else if (template.Type == ContractType.Hideout)
            {
                _world.RevealHideout(targetId);
            }
            else if (template.Type == ContractType.HouseJob && !ReserveHouse(contract))
            {
                _spawner.Release(contract.SpawnOwner);
                return AcceptResult.Fail("no house in the town is free for the job", warnings);
            }

            LoadCargo(contract, template, tier.Level);
            _state.Add(contract);
            if (offerId != null)
            {
                _state.RemoveOffer(offerId);
            }

            _journal.Open(contract, template);
            if (criminal && template.Type != ContractType.Task)
            {
                ChargeCrime(contract);
            }

            if (template.ReportDays > 0)
            {
                Report(contract, template);
            }

            RunEffects(contract, t => t.OnAccept, contract.SpawnOwner);
            return AcceptResult.Success(contract, warnings);
        }

        private static float DeadlineDays(ContractTemplate template, int tier, float distance) =>
            template.Days + (tier - 1) * 2f + (float)Math.Min(14d, Math.Ceiling(distance / 20d));

        private void ChargeCrime(ActiveContract contract)
        {
            var crime = CrimeForTier(contract.Tier);
            if (_world.AddCrimeAtTown(contract.TownId, crime))
            {
                LoaLog.Info(SystemName, $"{contract.Id}: applied {crime} crime for work posted in {contract.TownId}");
            }
            else
            {
                LoaLog.Warn(SystemName, $"{contract.Id}: {contract.TownId} has no faction to record the crime");
            }
        }

        /// <summary>An escort's caravan left the map (C10): it arrived, with or without the player, or it was lost.</summary>
        private void EscortEnded(ActiveContract contract, SpawnEndReason reason)
        {
            switch (reason)
            {
                case SpawnEndReason.Arrived:
                    var gate = _world.SettlementPosition(contract.TargetId);
                    var player = _world.PlayerPosition;
                    if (gate != null && player != null && player.Value.DistanceTo(gate.Value) <= EscortRange)
                    {
                        contract.Defeated = contract.Parties;
                        Succeed(contract, "the caravan arrived with the player");
                    }
                    else
                    {
                        Fail(contract, "the caravan arrived without the player");
                    }

                    break;
                case SpawnEndReason.Defeated:
                    Fail(contract, "the caravan was destroyed");
                    break;
                case SpawnEndReason.Expired:
                    Fail(contract, "the caravan ran out of time");
                    break;
                default:
                    Cancel(contract, $"the caravan left the map ({reason})");
                    break;
            }
        }

        /// <summary>Each day without a live ambusher, rolls for one near the party it is meant to attack.</summary>
        private void TryAmbush(ActiveContract contract, ContractTemplate template)
        {
            if (template.AmbushSpawnId == null || template.AmbushChance <= 0f)
            {
                return;
            }

            var owned = _spawner.Registry.OwnedBy(contract.SpawnOwner);
            var escort = template.Type == ContractType.Escort;
            var targetParty = escort ? owned.FirstOrDefault(r => r.TemplateId == template.SpawnId && !r.Releasing)?.PartyId : null;
            if (escort && targetParty == null)
            {
                return;
            }

            var active = owned.FirstOrDefault(r => r.TemplateId == template.AmbushSpawnId && !r.Releasing);
            if (active != null)
            {
                active.TargetPartyId = targetParty;
                return;
            }

            var chance = Math.Min(1f, template.AmbushChance * (1f + 0.25f * (contract.Tier - 1)));
            if (_random.NextFloat() >= chance)
            {
                return;
            }

            var result = _spawner.Spawn(new SpawnRequest(template.AmbushSpawnId, contract.SpawnOwner)
            {
                Tier = contract.Tier,
                ContractOpponent = true,
                FactionSettlementId = contract.TownId,
                Behaviour = escort ? SpawnBehaviour.Hunt : (SpawnBehaviour?)null,
                TargetPartyId = targetParty,
            });
            foreach (var warning in result.Warnings)
            {
                LoaLog.Warn(SystemName, $"{contract.Id}: {warning}");
            }

            if (result.Ok)
            {
                contract.PartyIds.Add(result.Record!.PartyId);
                LoaLog.Info(SystemName, $"{contract.Id}: {template.AmbushSpawnId} ambushes {targetParty ?? "the player"} ({result.Size} men)");
            }
            else
            {
                LoaLog.Warn(SystemName, $"{contract.Id}: no ambush: {result.Error}");
            }
        }

        /// <summary>Writes a scout report (C10): the settlement nearest the contract's quarry, the lord for a missive or its first main party.</summary>
        private void Report(ActiveContract contract, ContractTemplate template)
        {
            MapPoint? position;
            if (template.Target == ContractTarget.Lord)
            {
                position = _world.HeroPosition(contract.TargetId);
            }
            else
            {
                var party = contract.PartyIds.FirstOrDefault(id => _spawner.Registry.Find(id)?.TemplateId == template.SpawnId);
                position = party == null ? null : _world.PartyPosition(party);
            }

            var settlement = position == null ? null : _world.NearestSettlement(position.Value);
            if (settlement != null)
            {
                var from = _world.SettlementPosition(settlement);
                _journal.Sighted(contract, settlement, from == null ? null : MapDirections.From(from.Value, position!.Value));
            }
        }

        private void Succeed(ActiveContract contract, string reason, bool? exceptionalOverride = null)
        {
            if (!_state.Remove(contract))
            {
                return;
            }

            CloseRaid(contract, looted: false);
            _spawner.Release(contract.SpawnOwner);
            // The bonuses were applied at accept, so the pay is what the board quoted, or half again for an exceptional success.
            var exceptional = exceptionalOverride ?? (Template(contract.TemplateId)?.Type != ContractType.Task && IsExceptional(contract, _clock.Now));
            var gold = exceptional ? ExceptionalAmount(contract.Gold) : contract.Gold;
            _world.GivePlayerGold(gold);
            var prestige = _prestige.Gain(exceptional ? ExceptionalAmount(contract.Prestige) : contract.Prestige, null);
            // 3-star work and up builds the company's name a little (clan renown), so it rises without battles too.
            var renown = Template(contract.TemplateId)?.Tier(contract.Tier)?.RenownGain ?? 0;
            _world.GivePlayerRenown(renown);
            if (contract.Relation != 0)
            {
                _world.ChangeRelationWithPlayer(contract.GiverId, contract.Relation);
            }

            ChangeVillageRelation(contract, contract.Relation);

            CleanUp(contract);
            RunSuccessEffects(contract, exceptional);
            GrantTierArtifact(contract);
            GrantTierGear(contract);
            var tableId = Template(contract.TemplateId)?.Tier(contract.Tier)?.RewardTableId;
            var pick = tableId == null || _rewards == null ? null : _rewards.Offer(tableId, contract.TemplateId, _journal.Title(contract));
            _journal.Close(contract, ContractOutcome.Succeeded);
            _state.RecordSuccess(IsCriminalWork(contract), (_world as IContractPatronCulture)?.LordCulture(contract.GiverId));
            _state.RaiseEnded(new ContractEnd(contract, ContractOutcome.Succeeded, gold, prestige, contract.Relation, reason) { Pick = pick, Exceptional = exceptional, Renown = renown });
        }

        /// <summary>
        /// The notable who speaks for the village a contract is about, or null if it isn't about a village. Not saved:
        /// the first living one by id, so the board and the payout name the same person.
        /// </summary>
        public string? VillageNotable(ContractTemplate? template, string targetId, string giverId) =>
            template?.Target != ContractTarget.Village ? null
                : _world.TownNotables(targetId).FirstOrDefault(id => id != giverId && _world.HeroAlive(id));

        private void ChangeVillageRelation(ActiveContract contract, int change)
        {
            if (change != 0 && VillageNotable(Template(contract.TemplateId), contract.TargetId, contract.GiverId) is string notable)
            {
                _world.ChangeRelationWithPlayer(notable, change);
            }
        }

        private void Fail(ActiveContract contract, string reason)
        {
            if (!_state.Remove(contract))
            {
                return;
            }

            CloseRaid(contract, looted: true);
            _spawner.Release(contract.SpawnOwner);
            if (CargoOf(contract) != null)
            {
                _world.AddCrimeAtTown(contract.TownId, StolenGoodsCrime);
            }
            if (contract.FailRelation != 0 && _world.HeroAlive(contract.GiverId))
            {
                _world.ChangeRelationWithPlayer(contract.GiverId, contract.FailRelation);
            }

            ChangeVillageRelation(contract, contract.FailRelation);
            CleanUp(contract);
            RunEffects(contract, t => t.OnFail);
            _journal.Close(contract, ContractOutcome.Failed);
            _state.RaiseEnded(new ContractEnd(contract, ContractOutcome.Failed, 0, 0f, contract.FailRelation, reason));
        }

        private void Cancel(ActiveContract contract, string reason)
        {
            if (!_state.Remove(contract))
            {
                return;
            }

            CloseRaid(contract, looted: false);
            _spawner.Release(contract.SpawnOwner);
            // A job called off through no fault of the player's: the goods go back.
            if (CargoOf(contract) is { } cargo)
            {
                _world.TakePlayerItems(cargo.Item, Math.Min(cargo.Amount, _world.PlayerItemCount(cargo.Item)));
            }

            CleanUp(contract);
            _journal.Close(contract, ContractOutcome.Cancelled);
            _state.RaiseEnded(new ContractEnd(contract, ContractOutcome.Cancelled, 0, 0f, 0, reason));
        }

        /// <summary>
        /// What an ended contract leaves behind: the escorted person leaves the game, and a war the contract declared ends
        /// in peace, unless another war contract on the same kingdom is still running, which takes over the war.
        /// </summary>
        private void CleanUp(ActiveContract contract)
        {
            if (contract.Extra == null)
            {
                return;
            }

            if (HouseOf(contract) is { } house)
            {
                QuietWork?.ReleaseHouse(contract.TargetId, house);
                contract.Extra = null;
                return;
            }

            if (contract.Extra != WarExtra)
            {
                _world.RemoveVip(contract.Extra);
                return;
            }

            var heir = _state.Active.FirstOrDefault(c => c.TargetId == contract.TargetId && c.Extra == null
                && Template(c.TemplateId)?.Type == ContractType.War);
            if (heir != null)
            {
                heir.Extra = WarExtra;
            }
            else
            {
                _world.MakePlayerPeace(contract.TargetId);
            }
        }

        /// <summary>
        /// The player won the battle at a hideout: a clear_hideout contract on it succeeds. A quiet contract pays half
        /// again only when the player went in by the quiet approach (the game's night ambush), whatever the time taken.
        /// </summary>
        public void OnHideoutWon(string hideoutId, bool quietApproach = false)
        {
            foreach (var contract in _state.Active.Where(c => c.TargetId == hideoutId && Template(c.TemplateId)?.Type == ContractType.Hideout).ToList())
            {
                contract.Defeated = contract.Parties;
                _journal.Progress(contract);
                Succeed(contract, quietApproach ? "the hideout was cleared quietly" : "the hideout was cleared",
                    Template(contract.TemplateId)?.Quiet == true ? quietApproach : (bool?)null);
            }
        }

        /// <summary>
        /// The player did a deed against a kingdom: captured one of its lords, beat one of its armies in the field or
        /// raided one of its villages. War contracts with that goal on that kingdom count it, and succeed when they have
        /// enough. Returns how many contracts counted it.
        /// </summary>
        public int OnWarDeed(WarGoal goal, string factionId)
        {
            var counted = 0;
            foreach (var contract in _state.Active.ToList())
            {
                var template = Template(contract.TemplateId);
                if (template?.Type != ContractType.War || (template.Goal != goal && template.Goal != WarGoal.Score) || contract.TargetId != factionId)
                {
                    continue;
                }

                counted++;
                contract.Defeated = Math.Min(contract.Parties, contract.Defeated + (template.Goal == WarGoal.Score ? ScorePoints(goal) : 1));
                _journal.Progress(contract);
                if (contract.Defeated >= contract.Parties)
                {
                    Succeed(contract, "the war work is done");
                }
            }

            return counted;
        }

        /// <summary>
        /// The player reached a town: transport contracts to it succeed, and so do escort_person contracts to it while
        /// the person is still in the party. Returns how many succeeded.
        /// </summary>
        public int OnArrived(string townId)
        {
            var done = 0;
            foreach (var contract in _state.Active.Where(c => c.TargetId == townId).ToList())
            {
                var type = Template(contract.TemplateId)?.Type;
                if (type == ContractType.ScholarTour && contract.Itinerary.Count == ScholarRoute.StopCount
                    && contract.Defeated == ScholarRoute.StopCount)
                {
                    Succeed(contract, "the scholar received every keepsake");
                    done++;
                    continue;
                }

                if (type != ContractType.Transport && type != ContractType.Vip)
                {
                    continue;
                }

                if (type == ContractType.Vip && (contract.Extra == null || !_world.VipWithPlayer(contract.Extra)
                    || contract.Pursuit >= PursuitStage.Confronting))
                {
                    continue;
                }

                if (CargoOf(contract) is { } cargo)
                {
                    if (_world.PlayerItemCount(cargo.Item) < cargo.Amount || !_world.TakePlayerItems(cargo.Item, cargo.Amount))
                    {
                        Fail(contract, "the goods did not all arrive");
                        continue;
                    }
                }

                contract.Defeated = contract.Parties;
                _journal.Progress(contract);
                Succeed(contract, type == ContractType.Vip ? "the person arrived safely" : "the goods arrived");
                done++;
            }

            return done;
        }

        /// <summary>Crime rating for losing or keeping a client's goods.</summary>
        public const float StolenGoodsCrime = 20f;

        /// <summary>A transport's cargo, kept in the contract's field objective as "item*amount". Null without one.</summary>
        public (string Item, int Amount)? CargoOf(ActiveContract contract) => CargoOf(contract, Template(contract.TemplateId));

        public static (string Item, int Amount)? CargoOf(ActiveContract contract, ContractTemplate? template)
        {
            var parts = contract.FieldObjective?.Split('*');
            return parts?.Length == 2 && int.TryParse(parts[1], out var amount) && amount > 0
                && template?.Type == ContractType.Transport ? (parts[0], amount) : ((string, int)?)null;
        }

        private void LoadCargo(ActiveContract contract, ContractTemplate template, int tier)
        {
            var goods = template.Cargo.Where(_world.ItemExists).ToList();
            if (template.Type != ContractType.Transport || goods.Count == 0)
            {
                return;
            }

            var item = goods[_random.Next(goods.Count)];
            var amount = template.CargoAmount * Math.Max(1, tier);
            if (_world.GivePlayerItems(item, amount))
            {
                contract.FieldObjective = item + "*" + amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        /// <summary>The hero ids of everyone the player is escorting now.</summary>
        public IReadOnlyList<string> VipIds() =>
            _state.Active.Where(c => c.Extra != null && c.Extra != WarExtra && !IsHouseExtra(c.Extra)).Select(c => c.Extra!).ToList();

        // Score contracts are posted only by a trusting clan leader (batch 2 note 12, PostPatron), never by the daily roll.
        private bool Postable(ContractTemplate template) => Offerable(template) && !IsPatronWork(template);

        private bool Offerable(ContractTemplate template) =>
            (template.Type != ContractType.PirateBounty || FieldWorld?.NavalContractsAvailable == true)
                && (template.Type != ContractType.VillageRescue || (TaskEventsEnabled(template) && FieldWorld?.VillaTutorialAvailable == true))
                && template.Tiers.Count > 0 && ((template.Type != ContractType.Task && template.Type != ContractType.ScholarTour && template.Type != ContractType.HouseJob) || TaskEventsEnabled(template))
                && (template.Type != ContractType.Disguise || QuietWork?.DisguiseAvailable == true)
                && (template.Type != ContractType.ScoutArmy && template.Type != ContractType.HouseJob || QuietWork != null)
                && (template.Type == ContractType.Deliver
                ? template.ItemId != null && _world.ItemExists(template.ItemId)
                : !template.SpawnsParties || _spawner.PreviewSize(template.SpawnId, 1) != null);

        private bool TaskEventsEnabled(ContractTemplate template) =>
            _scripts?.Invoke(template.Id) is { EventsEnabled: true, Events: not null };

        private bool OfferValid(ContractOffer offer)
        {
            var template = Template(offer.TemplateId);
            if (template?.Tier(offer.Tier) == null || _clock.Now - offer.CreatedDay >= OfferDays || !_world.HeroAlive(offer.GiverId))
            {
                return false;
            }

            if (template.Type == ContractType.VillageRescue && !Offerable(template))
            {
                return false;
            }

            if (template.Type == ContractType.Task && (!TaskEventsEnabled(template) || NeedReason(template, offer.TownId) != null))
            {
                return false;
            }

            // A company in a kingdom fights its kingdom's wars, and no one else hires it for score work.
            if (IsPatronWork(template) && _world.PlayerInKingdom)
            {
                return false;
            }

            if (!QuietOfferable(template, offer.TownId, offer.TargetId))
            {
                return false;
            }

            if (template.LongRoutes)
            {
                return TryRoute(offer.TownId, offer.TargetId, out _);
            }

            switch (template.Target)
            {
                case ContractTarget.TournamentTown:
                    return TournamentAt(offer.TargetId);
                case ContractTarget.Town:
                    return offer.TargetId == offer.TownId
                        && (template.Type != ContractType.TakeAlley || Ventures?.AlleyForTaking(offer.TownId) == true);
                case ContractTarget.OtherTown:
                    return offer.TargetId != offer.TownId && _world.IsTown(offer.TargetId)
                        && !_world.HostileToPlayer(offer.TownId) && !_world.HostileToPlayer(offer.TargetId);
                case ContractTarget.Castle:
                    return template.Type == ContractType.PrisonBreak
                        ? FieldWorld?.CaptivesNear(offer.TownId).Any(c => c.Keep == offer.TargetId && CaptiveAvailable(c.Prisoner)) == true
                        : _world.TownCastles(offer.TownId).Contains(offer.TargetId);
                case ContractTarget.PirateParty:
                    return (template.Type == ContractType.PartyBounty ? FieldWorld?.CanHuntParty(offer.TargetId) : FieldWorld?.CanHuntPirate(offer.TargetId)) == true
                        && _state.Active.All(c => c.TargetId != offer.TargetId);
                case ContractTarget.Lord:
                    return _world.HeroAlive(offer.TargetId) && _world.IsLord(offer.TargetId);
                case ContractTarget.Hideout:
                    return _world.HideoutInfested(offer.TargetId);
                case ContractTarget.Faction:
                    return !_world.HostileToPlayer(offer.TownId) && _world.AtWar(offer.TownId, offer.TargetId)
                        && (!_world.PlayerInKingdom || _world.PlayerAtWarWith(offer.TargetId));
                case ContractTarget.FactionTown:
                    return offer.TargetId != offer.TownId && _world.IsTown(offer.TargetId)
                        && !_world.HostileToPlayer(offer.TownId) && !_world.HostileToPlayer(offer.TargetId);
                default:
                    return _world.TownVillages(offer.TownId).Contains(offer.TargetId)
                        && (template.Type != ContractType.Task || !_world.HostileToPlayer(offer.TargetId));
            }
        }

        /// <summary>
        /// Posts one offer in the town, or returns null. Without force, each contract the town needs rolls its daily
        /// chance first. With force, the chance is skipped, and if the town needs nothing any contract can come up.
        /// With a minimum tier, only a contract with an open tier that high can be posted, at one of those tiers.
        /// With an exact level (batch 2 note 9), only a contract with a tier of that level, whatever the player's renown.
        /// </summary>
        private ContractOffer? TryPost(string townId, bool force, int minTier = 1, int exactLevel = 0)
        {
            // A board never holds more than MaxSameTypePerTown offers of one type, even when the post is forced.
            var offerable = Templates.Where(Postable).Where(t => !TypeFull(townId, t)).ToList();
            var candidates = offerable.Where(t => NeedReason(t, townId) == null).ToList();
            if (force && candidates.Count == 0)
            {
                candidates = offerable.Where(t => t.PostCondition == null || _scripts != null).ToList();
            }

            if (!force)
            {
                candidates = candidates.Where(t => _random.NextFloat() < Math.Min(1f, t.PostChance * PurposeMultiplier(t))).ToList();
            }

            // A board doesn't list the same contract twice while others are open to it.
            var posted = new HashSet<string>(_state.OffersIn(townId).Select(o => o.TemplateId), StringComparer.Ordinal);
            var fresh = candidates.Where(t => !posted.Contains(t.Id)).ToList();
            if (fresh.Count > 0)
            {
                candidates = fresh;
            }

            while (candidates.Count > 0)
            {
                var template = PickWeighted(candidates, t => t.Weight * PurposeMultiplier(t));
                candidates.Remove(template);

                var givers = Givers(template, townId);
                var tier = exactLevel > 0 ? template.Tiers.FirstOrDefault(t => t.Level == exactLevel)
                    : template.Type == ContractType.Smith ? RandomOpenTier(template, minTier) : PickTier(template, minTier);
                if (givers.Count == 0 || tier == null || LevelFull(townId, tier.Level))
                {
                    continue;
                }

                var target = PickTarget(template, townId, tier.Level);
                if (target == null)
                {
                    continue;
                }

                var giver = PickWeighted(givers, g => Math.Max(1, 20 + _world.RelationWithPlayer(g)));
                var offer = new ContractOffer(OfferIdPrefix + _state.TakeId(), townId, template.Id, tier.Level, giver, target,
                    tier.Size(template.Type, _random), _clock.Now);
                _state.AddOffer(offer);
                return offer;
            }

            return null;
        }

        /// <summary>Whether the town's board already holds <see cref="MaxSameTypePerTown"/> offers of the template's type.</summary>
        private bool TypeFull(string townId, ContractTemplate template) =>
            _state.OffersIn(townId).Count(o => Template(o.TemplateId)?.Type == template.Type) >= MaxSameTypePerTown;

        /// <summary>Whether the town's board already holds <see cref="MaxSameLevelPerTown"/> offers of the level.</summary>
        private bool LevelFull(string townId, int level) =>
            _state.OffersIn(townId).Count(o => o.Tier == level) >= MaxSameLevelPerTown;

        // A smithing order's difficulty is rolled: any tier the player's renown has opened.
        private ContractTier? RandomOpenTier(ContractTemplate template, int minTier)
        {
            var open = template.Tiers.Where(t => t.Renown <= _world.PlayerRenown && t.Level >= minTier).ToList();
            return open.Count == 0 ? null : open[_random.Next(open.Count)];
        }

        /// <summary>Null if the town needs the contract now (its post condition passes, or it has none), else why not.</summary>
        private string? NeedReason(ContractTemplate template, string townId)
        {
            if (template.PostCondition == null)
            {
                return null;
            }

            if (_scripts == null)
            {
                return "scripts are not set up";
            }

            var context = _scripts(template.Id);
            context.SetSettlementScope(TownScope, townId);
            var result = EffectRunner.Check(template.PostCondition, context, SystemName);
            return result.Passed ? null : result.Reason;
        }

        /// <summary>Everyone in the town who may give the contract: its living notables, its lord, its criminals, or a mix.</summary>
        private List<string> Givers(ContractTemplate template, string townId, bool onePerGiver = true)
        {
            var givers = new List<string>();
            if ((template.Givers & ContractGivers.Notable) != 0)
            {
                givers.AddRange(_world.TownNotables(townId).Where(_world.HeroAlive));
            }

            // Batch 3: criminal work comes from gang leaders and notables of bad character.
            if ((template.Givers & ContractGivers.Criminal) != 0)
            {
                givers.AddRange(_world.TownNotables(townId).Where(h => _world.HeroAlive(h) && _world.IsCriminal(h) && !givers.Contains(h)));
            }

            if ((template.Givers & ContractGivers.Lord) != 0)
            {
                var lord = _world.TownLord(townId);
                if (lord != null && _world.HeroAlive(lord) && !givers.Contains(lord))
                {
                    givers.Add(lord);
                }

                // The rest of the owning clan's lords and ladies post there too.
                givers.AddRange(_world.TownOwnerClanLords(townId).Where(h => _world.HeroAlive(h) && !givers.Contains(h)));

                // Lords whose home is the town post there too, wherever they are on the map.
                givers.AddRange(_world.TownHomeLords(townId).Where(h => _world.HeroAlive(h) && !givers.Contains(h)));
            }

            // One offer per giver on a town's board: someone with work already posted there posts no more.
            var posting = new HashSet<string>(_state.OffersIn(townId).Select(o => o.GiverId), StringComparer.Ordinal);
            return givers.Where(g => ContractState.IsSaveableId(g) && (!onePerGiver || !posting.Contains(g))).ToList();
        }

        private string? PickTarget(ContractTemplate template, string townId, int tier = 1)
        {
            if (template.LongRoutes)
            {
                return PickLandRoute(template.Target, townId, tier);
            }

            if (IsBounty(template.Type))
            {
                return PickPirate(townId, template.Type, tier);
            }

            if (template.Type == ContractType.PrisonBreak)
            {
                return PickBreakoutKeep(townId, tier);
            }

            if (template.Target == ContractTarget.TournamentTown)
            {
                // One contract per tournament, so a single win can't be paid twice.
                var held = new[] { townId }.Concat(NearbyTowns(townId))
                    .Where(id => TournamentAt(id) && ContractState.IsSaveableId(id)
                        && _state.Active.All(c => c.TargetId != id || Template(c.TemplateId)?.Type != ContractType.Tournament))
                    .Distinct().ToList();
                return held.Count == 0 ? null : held[_random.Next(held.Count)];
            }

            if (template.Type == ContractType.TakeAlley && Ventures?.AlleyForTaking(townId) != true)
            {
                return null;
            }

            if (template.Target == ContractTarget.Town)
            {
                if (template.Type == ContractType.ScholarTour && (_world is not IContractCultureRoutes routes
                    || _world.AllTowns().Where(t => t != townId && !_world.HostileToPlayer(t)).Select(routes.TownCulture)
                        .Where(c => c != null).Distinct(StringComparer.Ordinal).Count() < ScholarRoute.StopCount))
                {
                    return null;
                }

                return townId;
            }

            if (template.Type == ContractType.ScoutArmy)
            {
                return PickArmy(townId, tier);
            }

            if (template.Type == ContractType.Disguise)
            {
                // Without the game's disguise mission there is no way to set up the contact, even from the console.
                if (QuietWork is not { DisguiseAvailable: true } quiet)
                {
                    return null;
                }

                var unknown = NearbyTowns(townId).Where(t => !quiet.ContactSet(t)).ToList();
                return unknown.Count == 0 ? null : PickByDistance(unknown, tier);
            }

            if (template.Target == ContractTarget.OtherTown || template.Target == ContractTarget.Lord)
            {
                var near = template.Target == ContractTarget.OtherTown ? NearbyTowns(townId) : NearbyLords(townId);
                return PickByDistance(near, tier);
            }

            if (template.Target == ContractTarget.Hideout)
            {
                return PickHideout(townId, tier);
            }

            if (template.Target == ContractTarget.Faction || template.Target == ContractTarget.FactionTown)
            {
                if (_world.HostileToPlayer(townId))
                {
                    return null;
                }

                var options = template.Target == ContractTarget.Faction
                    ? _world.TownEnemies(townId).Where(f => ContractState.IsSaveableId(f) && (!_world.PlayerInKingdom || _world.PlayerAtWarWith(f))).ToList()
                    : _world.FactionTowns(townId).Where(t => t != townId && ContractState.IsSaveableId(t) && !_world.HostileToPlayer(t)).ToList();
                return options.Count == 0 ? null : options[_random.Next(options.Count)];
            }

            var destinations = template.Target == ContractTarget.Castle ? _world.TownCastles(townId) : _world.TownVillages(townId);
            var origin = _world.SettlementPosition(townId);
            var nearby = destinations.Where(ContractState.IsSaveableId)
                .Where(id => template.Type != ContractType.Task || !_world.HostileToPlayer(id))
                .Where(id => template.Type != ContractType.VillageRescue || _state.Active.All(c => c.FieldObjective != id))
                .Select(id => (Id: id, Position: _world.SettlementPosition(id)))
                .Where(s => s.Position != null)
                .OrderBy(s => origin == null ? 0f : s.Position!.Value.DistanceTo(origin.Value))
                .Select(s => s.Id).Take(NearbyTownCount).ToList();
            return nearby.Count == 0 ? null : tier == 1 ? nearby[_random.Next(nearby.Count)] : PickByDistance(nearby, tier);
        }

        private string? PickLandRoute(ContractTarget target, string townId, int tier)
        {
            var routes = new List<(string Town, float Distance)>();
            foreach (var destination in _world.AllTowns())
            {
                if (TryRoute(townId, destination, out var distance))
                {
                    routes.Add((destination, distance));
                }
            }

            var ordered = routes.OrderBy(r => r.Distance).ThenBy(r => r.Town, StringComparer.Ordinal).ToList();
            if (tier == 1 && target == ContractTarget.FactionTown)
            {
                var sameFaction = new HashSet<string>(_world.FactionTowns(townId), StringComparer.Ordinal);
                var local = ordered.Take(NearbyTownCount).Where(r => sameFaction.Contains(r.Town)).Select(r => r.Town).ToList();
                if (local.Count > 0)
                {
                    return PickByDistance(local, tier);
                }
            }

            if (tier == 1 && ordered.Count > NearbyTownCount && _random.Next(8) == 0)
            {
                var distant = ordered.Skip(NearbyTownCount).Take(12).ToList();
                return distant[_random.Next(distant.Count)].Town;
            }

            var routesByDistance = ordered.Take(NearbyTownCount * ContractTemplate.MaxTierLevel).Select(r => r.Town).ToList();
            return tier == 1 && routesByDistance.Count > 0
                ? routesByDistance[_random.Next(Math.Min(NearbyTownCount, routesByDistance.Count))]
                : PickByDistance(routesByDistance, tier);
        }

        // Higher tiers draw from farther destinations, falling back to the last reachable choices when the pool is small.
        private string? PickByDistance(IReadOnlyList<string> ordered, int tier)
        {
            if (ordered.Count == 0)
            {
                return null;
            }

            var step = Math.Max(1, Math.Min(NearbyTownCount, ordered.Count / 3));
            var first = Math.Min((tier - 1) * step, ordered.Count - 1);
            return ordered[first + _random.Next(Math.Min(step, ordered.Count - first))];
        }

        private bool TryRoute(string fromTown, string destination, out float distance)
        {
            distance = 0f;
            if (fromTown == destination || !ContractState.IsSaveableId(destination) || !_world.IsTown(destination)
                || _world.HostileToPlayer(fromTown) || _world.HostileToPlayer(destination)
                || _world.LandRouteDistance(fromTown, destination) is not float reachableDistance)
            {
                return false;
            }

            distance = reachableDistance;
            return true;
        }

        /// <summary>The towns nearest this one that aren't hostile to the player, for an escort. Empty if this town is hostile.</summary>
        private List<string> NearbyTowns(string townId)
        {
            var here = _world.SettlementPosition(townId);
            if (here == null || _world.HostileToPlayer(townId))
            {
                return new List<string>();
            }

            return _world.AllTowns()
                .Where(t => t != townId && ContractState.IsSaveableId(t) && !_world.HostileToPlayer(t))
                .Select(t => (Id: t, Position: _world.SettlementPosition(t)))
                .Where(t => t.Position != null)
                .OrderBy(t => t.Position!.Value.DistanceTo(here.Value))
                .Take(NearbyTownCount)
                .Select(t => t.Id)
                .ToList();
        }

        /// <summary>A nearby infested hideout, farther out for harder jobs when available.</summary>
        private string? PickHideout(string townId, int tier)
        {
            var here = _world.SettlementPosition(townId);
            if (here == null)
            {
                return null;
            }

            var hideouts = _world.InfestedHideouts()
                .Where(ContractState.IsSaveableId)
                .Select(h => (Id: h, Position: _world.SettlementPosition(h)))
                .Where(h => h.Position != null && h.Position.Value.DistanceTo(here.Value) <= HideoutRange)
                .OrderBy(h => h.Position!.Value.DistanceTo(here.Value))
                .Select(h => h.Id)
                .ToList();
            return hideouts.Count == 0 ? null : hideouts[Math.Min(tier - 1, hideouts.Count - 1)];
        }

        /// <summary>The lords nearest the town who can take a missive, not the town's own lord, who may be the giver.</summary>
        private List<string> NearbyLords(string townId)
        {
            var here = _world.SettlementPosition(townId);
            if (here == null)
            {
                return new List<string>();
            }

            var own = _world.TownLord(townId);
            return _world.MissiveRecipients()
                .Where(h => h != own && ContractState.IsSaveableId(h) && _world.HeroAlive(h))
                .Select(h => (Id: h, Position: _world.HeroPosition(h)))
                .Where(h => h.Position != null)
                .OrderBy(h => h.Position!.Value.DistanceTo(here.Value))
                .Take(NearbyLordCount)
                .Select(h => h.Id)
                .ToList();
        }

        /// <summary>Runs the contract's success or failure effects with the giver, town and target scopes. Skipped without scripts.</summary>
        private void RunEffects(ActiveContract contract, Func<ContractTemplate, IReadOnlyList<IEffect>> pick, string? owner = null)
        {
            var template = Template(contract.TemplateId);
            if (template == null || _scripts == null)
            {
                return;
            }

            var effects = pick(template);
            if (effects.Count == 0)
            {
                return;
            }

            var context = _scripts(template.Id);
            if (owner != null)
            {
                context.SpawnOwner = owner;
            }
            if (_world.HeroAlive(contract.GiverId))
            {
                context.SetScope(GiverScope, contract.GiverId);
            }

            context.SetSettlementScope(TownScope, contract.TownId);
            if (template.Target == ContractTarget.Lord)
            {
                // A missive's target is the lord, a hero scope.
                if (_world.HeroAlive(contract.TargetId))
                {
                    context.SetScope(TargetScope, contract.TargetId);
                }
            }
            else if (template.Target != ContractTarget.Faction && template.Target != ContractTarget.PirateParty)
            {
                context.SetSettlementScope(TargetScope, contract.TargetId);
            }

            if (template.Target == ContractTarget.Village)
            {
                context.SetSettlementScope(VillageScope, contract.TargetId);
            }

            foreach (var result in EffectRunner.Run(effects, context, SystemName).Where(r => r.Applied))
            {
                LoaLog.Info(SystemName, $"{contract.Id}: {result.Message}");
            }
        }

        private void Shuffle<T>(IList<T> items)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = _random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;

        private int PurposeMultiplier(ContractTemplate template) =>
            _purposeId != null && template.Purposes.Contains(_purposeId) ? PurposeWeightFactor : 1;

        /// <summary>
        /// A tier the player's renown allows, at least the minimum, higher tiers more likely; null if none. Now and then
        /// (<see cref="PreviewChance"/>) the board posts instead a high tier, <see cref="PreviewMinLevel"/> or more, that
        /// the player's renown has not opened yet: a glimpse of the danger and the pay ahead. It can still be taken.
        /// </summary>
        private ContractTier? PickTier(ContractTemplate template, int minTier = 1)
        {
            var renown = _world.PlayerRenown;
            var locked = template.Tiers.Where(t => t.Renown > renown && t.Level >= Math.Max(PreviewMinLevel, minTier)).ToList();
            if (locked.Count > 0 && _random.NextFloat() < PreviewChance)
            {
                return PickWeighted(locked, t => 1 << (ContractTemplate.MaxTierLevel - t.Level));
            }

            var open = template.Tiers.Where(t => t.Renown <= renown && t.Level >= minTier).ToList();
            return open.Count == 0 ? null : PickWeighted(open, t => t.Level);
        }

        /// <summary>
        /// A contract's Prestige: contract_prestige and the one for its kind (U01: Letters of claim, the Chronicler,
        /// a purpose), added together, then the general prestige_gain modifiers.
        /// </summary>
        private int RaisedPrestige(float prestige, ContractType type, bool criminal) =>
            (int)PrestigeStore.Raised(Raised(prestige, StatKeys.ContractPrestige, type == ContractType.Task ? null : StatKeys.ContractPrestigeOf(type),
                criminal ? StatKeys.CriminalContractPrestige : StatKeys.LawfulContractPrestige), _modifiers);

        /// <summary>A contract's pay: contract_gold and the one for its kind, added together.</summary>
        private int RaisedGold(float gold, ContractType type, bool criminal) =>
            (int)Math.Max(0, Math.Round(Raised(gold, StatKeys.ContractGold, type == ContractType.Task ? null : StatKeys.ContractGoldOf(type),
                criminal ? StatKeys.CriminalContractGold : null)));

        /// <summary>A value raised by two stats whose bonuses add, as one stack: (base + flats) x (1 + percents).</summary>
        private float Raised(float value, string general, string? kind, string? work)
        {
            var a = _modifiers.Calculate(general);
            var b = kind == null ? null : _modifiers.Calculate(kind);
            var flat = a.FlatTotal + (b?.FlatTotal ?? 0f);
            var percent = a.PercentTotal + (b?.PercentTotal ?? 0f);
            if (work == null)
            {
                return (value + flat) * (1f + percent);
            }

            var c = _modifiers.Calculate(work);
            return (value + flat + c.FlatTotal) * (1f + percent + c.PercentTotal);
        }

        private T PickWeighted<T>(IReadOnlyList<T> items, Func<T, int> weight)
        {
            var weights = items.Select(i => Math.Max(1, weight(i))).ToList();
            var roll = _random.Next(weights.Sum());
            for (var i = 0; i < items.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0)
                {
                    return items[i];
                }
            }

            return items[items.Count - 1];
        }
    }
}
