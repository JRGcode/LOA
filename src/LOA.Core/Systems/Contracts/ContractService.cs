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
            float payFactor = 1f, bool lordGiver = false, int have = 0)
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

    /// <summary>
    /// Contract rules (C07, C08): posting offers in towns, what an offer pays, accepting, progress through the
    /// spawned parties' fate or a delivery, success, failure, cancelling and the effects on the world. Every game
    /// call goes through <see cref="IContractWorld"/>, <see cref="IContractJournal"/>, the <see cref="PartySpawner"/>
    /// and the script context, so this runs in tests. A new, stateless service each time; the state is the
    /// <see cref="ContractState"/>. Design: "Quests and story", Contracts.
    /// <para>
    /// Offers are rare (C08), so the player has to travel to find work. Each day, towns without an offer may post
    /// one: each contract whose &lt;Post&gt; condition the town meets rolls its chance, and one that hits is
    /// picked by weight. A town holds one offer at a time, the whole map at most <see cref="MapCap"/>, and an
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
    public sealed class ContractService
    {
        public const string SystemName = "Contracts";

        /// <summary>The spawner owner id of a contract's parties is this plus the contract id.</summary>
        public const string SpawnOwnerPrefix = "contract:";

        public const string ContractIdPrefix = "loa_contract_";
        public const string OfferIdPrefix = "loa_offer_";

        /// <summary>An offer nobody takes lapses after this many days.</summary>
        public const double OfferDays = 10;

        /// <summary>The map holds at least this many offers at once, whatever its size.</summary>
        public const int MinMapOffers = 2;

        /// <summary>The map holds one offer for this many towns.</summary>
        public const int TownsPerOffer = 5;

        /// <summary>Only this many towns nearest the player post ordinary offers.</summary>
        public const int NearOfferTowns = 3;

        /// <summary>An ordinary offer is taken down once its town is no longer one of this many nearest the player.</summary>
        public const int KeepOfferTowns = 6;

        /// <summary>An offer of this tier or higher is a hard one: it may be posted far away, and stays up however far the player goes.</summary>
        public const int FarTierLevel = 3;

        /// <summary>The chance a day that a town away from the player posts a hard offer.</summary>
        public const float FarOfferChance = 0.1f;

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

        public IReadOnlyList<ContractTemplate> Templates => _templates?.Entries.Select(e => e.Value).ToList() ?? new List<ContractTemplate>();

        public ContractTemplate? Template(string templateId) => _templates?.Find(templateId);

        public AcceptBlock CanAccept() => _state.Active.Count >= MaxActive ? AcceptBlock.TooMany : AcceptBlock.None;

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
                foreach (var offer in _state.Offers.Where(o => o.Tier < FarTierLevel && !keep.Contains(o.TownId)).ToList())
                {
                    _state.RemoveOffer(offer.Id);
                }
            }

            var cap = MapCap;
            var taken = new HashSet<string>(_state.Offers.Select(o => o.TownId), StringComparer.Ordinal);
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
        /// For the console: replaces the town's offer with a new one now, skipping the daily chance and the map cap.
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

            var factor = PayFactor(offer.GiverId);
            var player = _world.PlayerPartySize;
            var prestige = RaisedPrestige(tier.Prestige, template.Type);
            if (template.Type == ContractType.Deliver)
            {
                return new ContractQuote(template, tier, RaisedGold(tier.Gold * factor, template.Type), prestige, 0, player, ContractDanger.Low,
                    factor, _world.IsLord(offer.GiverId), _world.PlayerItemCount(template.ItemId!));
            }

            // An escort's caravan and a missive's letter are the player's charge, so their danger is the ambushers.
            var enemy = template.BeatsParties
                ? (_spawner.PreviewSize(template.SpawnId, tier.Level) ?? 0) * offer.Parties
                : template.AmbushSpawnId == null ? 0 : _spawner.PreviewSize(template.AmbushSpawnId, tier.Level) ?? 0;
            return new ContractQuote(template, tier, RaisedGold(tier.Gold * factor, template.Type), prestige, enemy, player, DangerOf(enemy, player),
                factor, _world.IsLord(offer.GiverId));
        }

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
                : template.BeatsParties ? (_spawner.PreviewSize(template.SpawnId, tier.Level) ?? 0) * offer.Parties
                : template.AmbushSpawnId == null ? 0 : _spawner.PreviewSize(template.AmbushSpawnId, tier.Level) ?? 0;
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
        public bool TakeByRival(string offerId) => _state.FindOffer(offerId) is ContractOffer offer && OfferValid(offer) && _state.RemoveOffer(offerId);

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

            var giver = Givers(template, townId).FirstOrDefault();
            if (giver == null)
            {
                return AcceptResult.Fail($"{townId} has no one who can give {templateId} ({template.Givers})");
            }

            var target = PickTarget(template, townId);
            if (target == null)
            {
                return AcceptResult.Fail(template.Target == ContractTarget.Village ? $"{townId} has no village that isn't raided"
                    : template.Target == ContractTarget.OtherTown ? $"{townId} has no nearby town that isn't hostile, or is hostile itself"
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

            contract.PartyIds.Remove(record.PartyId);
            var template = Template(contract.TemplateId);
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

            switch (reason)
            {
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

        /// <summary>The player's active deliveries that are handed over in this town.</summary>
        public IReadOnlyList<ActiveContract> DeliveriesIn(string townId) =>
            _state.Active.Where(c => c.TownId == townId && Template(c.TemplateId)?.Type == ContractType.Deliver).ToList();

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

        /// <summary>Run every day: fails contracts past their due day and cancels those whose giver died.</summary>
        public void DailyTick()
        {
            var now = _clock.Now;
            foreach (var contract in _state.Active.ToList())
            {
                if (!_world.HeroAlive(contract.GiverId))
                {
                    Cancel(contract, "the giver is dead");
                }
                else if (now >= contract.DueDay)
                {
                    Fail(contract, "time ran out");
                }
                else
                {
                    var template = Template(contract.TemplateId);
                    if (template == null)
                    {
                        continue;
                    }

                    if (template.Type == ContractType.Missive && !_world.HeroAlive(contract.TargetId))
                    {
                        Cancel(contract, "the lord the missive was for is dead");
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
        public bool End(string contractId, ContractOutcome outcome)
        {
            var contract = _state.Find(contractId);
            if (contract == null)
            {
                return false;
            }

            switch (outcome)
            {
                case ContractOutcome.Succeeded:
                    contract.Defeated = contract.Parties;
                    Succeed(contract, "ended from the console");
                    break;
                case ContractOutcome.Failed:
                    Fail(contract, "ended from the console");
                    break;
                default:
                    Cancel(contract, "ended from the console");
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
                foreach (var record in _spawner.Registry.OwnedBy(contract.SpawnOwner))
                {
                    if (!contract.PartyIds.Contains(record.PartyId))
                    {
                        contract.PartyIds.Add(record.PartyId);
                    }
                }

                // Only the main parties count: a contract left with nothing but ambushers has nothing to beat or guard.
                var template = Template(contract.TemplateId);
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

                if (!open.Contains(contract.Id))
                {
                    _journal.Open(contract, Template(contract.TemplateId));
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

            if (!_world.HeroAlive(giverId))
            {
                return AcceptResult.Fail($"the giver {giverId} is dead");
            }

            if (!ContractState.IsSaveableId(giverId) || !ContractState.IsSaveableId(townId) || !ContractState.IsSaveableId(targetId))
            {
                return AcceptResult.Fail("the giver, town or target has an id LOA can't save");
            }

            MapPoint? near = null;
            if (template.Target == ContractTarget.Lord)
            {
                if (!_world.HeroAlive(targetId))
                {
                    return AcceptResult.Fail($"the lord {targetId} the missive is for is dead");
                }
            }
            else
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
            var contract = new ActiveContract(id, template.Id, tier.Level, giverId, townId, targetId, parties, now, now + template.Days,
                RaisedGold(tier.Gold * PayFactor(giverId), template.Type), RaisedPrestige(tier.Prestige, template.Type), tier.Relation, tier.FailRelation);

            var warnings = new List<string>();
            var escort = template.Type == ContractType.Escort;
            var spawns = template.SpawnsParties ? parties : 0;
            for (var i = 0; i < spawns; i++)
            {
                var result = _spawner.Spawn(new SpawnRequest(template.SpawnId, contract.SpawnOwner)
                {
                    Tier = tier.Level,
                    Near = near,
                    LifetimeDays = template.Days + PartyExtraDays,
                    FactionSettlementId = townId,
                    Behaviour = escort ? SpawnBehaviour.Travel : (SpawnBehaviour?)null,
                    TargetSettlementId = escort ? targetId : null,
                });
                warnings.AddRange(result.Warnings);
                if (!result.Ok)
                {
                    _spawner.Release(contract.SpawnOwner);
                    return AcceptResult.Fail($"party {i + 1} of {parties} couldn't be spawned: {result.Error}", warnings);
                }

                contract.PartyIds.Add(result.Record!.PartyId);
            }

            _state.Add(contract);
            if (offerId != null)
            {
                _state.RemoveOffer(offerId);
            }

            _journal.Open(contract, template);
            if (template.ReportDays > 0)
            {
                Report(contract, template);
            }

            return AcceptResult.Success(contract, warnings);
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

        /// <summary>Each day without a live ambusher, rolls the contract's ambush chance and spawns one near the player (C10).</summary>
        private void TryAmbush(ActiveContract contract, ContractTemplate template)
        {
            if (template.AmbushSpawnId == null || template.AmbushChance <= 0f
                || _spawner.Registry.OwnedBy(contract.SpawnOwner).Any(r => r.TemplateId == template.AmbushSpawnId && !r.Releasing)
                || _random.NextFloat() >= template.AmbushChance)
            {
                return;
            }

            var result = _spawner.Spawn(new SpawnRequest(template.AmbushSpawnId, contract.SpawnOwner)
            {
                Tier = contract.Tier,
                FactionSettlementId = contract.TownId,
            });
            foreach (var warning in result.Warnings)
            {
                LoaLog.Warn(SystemName, $"{contract.Id}: {warning}");
            }

            if (result.Ok)
            {
                contract.PartyIds.Add(result.Record!.PartyId);
                LoaLog.Info(SystemName, $"{contract.Id}: {template.AmbushSpawnId} ambushes the player ({result.Size} men)");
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

        private void Succeed(ActiveContract contract, string reason)
        {
            if (!_state.Remove(contract))
            {
                return;
            }

            _spawner.Release(contract.SpawnOwner);
            _world.GivePlayerGold(contract.Gold);
            // The bonuses were applied at accept, so the pay is what the board quoted.
            var prestige = _prestige.Gain(contract.Prestige, null);
            if (contract.Relation != 0)
            {
                _world.ChangeRelationWithPlayer(contract.GiverId, contract.Relation);
            }

            RunEffects(contract, t => t.OnSuccess);
            var tableId = Template(contract.TemplateId)?.Tier(contract.Tier)?.RewardTableId;
            var pick = tableId == null || _rewards == null ? null : _rewards.Offer(tableId, contract.TemplateId, _journal.Title(contract));
            _journal.Close(contract, ContractOutcome.Succeeded);
            _state.RaiseEnded(new ContractEnd(contract, ContractOutcome.Succeeded, contract.Gold, prestige, contract.Relation, reason) { Pick = pick });
        }

        private void Fail(ActiveContract contract, string reason)
        {
            if (!_state.Remove(contract))
            {
                return;
            }

            _spawner.Release(contract.SpawnOwner);
            if (contract.FailRelation != 0 && _world.HeroAlive(contract.GiverId))
            {
                _world.ChangeRelationWithPlayer(contract.GiverId, contract.FailRelation);
            }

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

            _spawner.Release(contract.SpawnOwner);
            _journal.Close(contract, ContractOutcome.Cancelled);
            _state.RaiseEnded(new ContractEnd(contract, ContractOutcome.Cancelled, 0, 0f, 0, reason));
        }

        private bool Offerable(ContractTemplate template) =>
            template.Tiers.Count > 0 && (template.Type == ContractType.Deliver
                ? template.ItemId != null && _world.ItemExists(template.ItemId)
                : template.Type == ContractType.Missive || _spawner.PreviewSize(template.SpawnId, 1) != null);

        private bool OfferValid(ContractOffer offer)
        {
            var template = Template(offer.TemplateId);
            if (template?.Tier(offer.Tier) == null || _clock.Now - offer.CreatedDay >= OfferDays || !_world.HeroAlive(offer.GiverId))
            {
                return false;
            }

            switch (template.Target)
            {
                case ContractTarget.Town:
                    return offer.TargetId == offer.TownId;
                case ContractTarget.OtherTown:
                    return offer.TargetId != offer.TownId && _world.IsTown(offer.TargetId)
                        && !_world.HostileToPlayer(offer.TownId) && !_world.HostileToPlayer(offer.TargetId);
                case ContractTarget.Lord:
                    return _world.HeroAlive(offer.TargetId) && _world.IsLord(offer.TargetId);
                default:
                    return _world.TownVillages(offer.TownId).Contains(offer.TargetId);
            }
        }

        /// <summary>
        /// Posts one offer in the town, or returns null. Without force, each contract the town needs rolls its daily
        /// chance first. With force, the chance is skipped, and if the town needs nothing any contract can come up.
        /// With a minimum tier, only a contract with an open tier that high can be posted, at one of those tiers.
        /// </summary>
        private ContractOffer? TryPost(string townId, bool force, int minTier = 1)
        {
            var offerable = Templates.Where(Offerable).ToList();
            var candidates = offerable.Where(t => NeedReason(t, townId) == null).ToList();
            if (force && candidates.Count == 0)
            {
                candidates = offerable.Where(t => t.PostCondition == null || _scripts != null).ToList();
            }

            if (!force)
            {
                candidates = candidates.Where(t => _random.NextFloat() < t.PostChance).ToList();
            }

            while (candidates.Count > 0)
            {
                var template = PickWeighted(candidates, t => t.Weight * (FitsPurpose(t) ? PurposeWeightFactor : 1));
                candidates.Remove(template);

                var givers = Givers(template, townId);
                var tier = PickTier(template, minTier);
                var target = PickTarget(template, townId);
                if (givers.Count == 0 || tier == null || target == null)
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

        /// <summary>Everyone in the town who may give the contract: its living notables, its lord, or both.</summary>
        private List<string> Givers(ContractTemplate template, string townId)
        {
            var givers = new List<string>();
            if ((template.Givers & ContractGivers.Notable) != 0)
            {
                givers.AddRange(_world.TownNotables(townId).Where(_world.HeroAlive));
            }

            if ((template.Givers & ContractGivers.Lord) != 0)
            {
                var lord = _world.TownLord(townId);
                if (lord != null && _world.HeroAlive(lord) && !givers.Contains(lord))
                {
                    givers.Add(lord);
                }
            }

            return givers.Where(ContractState.IsSaveableId).ToList();
        }

        private string? PickTarget(ContractTemplate template, string townId)
        {
            if (template.Target == ContractTarget.Town)
            {
                return townId;
            }

            if (template.Target == ContractTarget.OtherTown || template.Target == ContractTarget.Lord)
            {
                var near = template.Target == ContractTarget.OtherTown ? NearbyTowns(townId) : NearbyLords(townId);
                return near.Count == 0 ? null : near[_random.Next(near.Count)];
            }

            var villages = _world.TownVillages(townId);
            return villages.Count == 0 ? null : villages[_random.Next(villages.Count)];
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
        private void RunEffects(ActiveContract contract, Func<ContractTemplate, IReadOnlyList<IEffect>> pick)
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
            else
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

        private bool FitsPurpose(ContractTemplate template) => _purposeId != null && template.Purposes.Contains(_purposeId);

        /// <summary>A tier the player's renown allows, at least the minimum, higher tiers more likely; null if none.</summary>
        private ContractTier? PickTier(ContractTemplate template, int minTier = 1)
        {
            var renown = _world.PlayerRenown;
            var open = template.Tiers.Where(t => t.Renown <= renown && t.Level >= minTier).ToList();
            return open.Count == 0 ? null : PickWeighted(open, t => t.Level);
        }

        /// <summary>
        /// A contract's Prestige: contract_prestige and the one for its kind (U01: Letters of claim, the Chronicler,
        /// a purpose), added together, then the general prestige_gain modifiers.
        /// </summary>
        private int RaisedPrestige(float prestige, ContractType type) =>
            (int)PrestigeStore.Raised(Raised(prestige, StatKeys.ContractPrestige, StatKeys.ContractPrestigeOf(type)), _modifiers);

        /// <summary>A contract's pay: contract_gold and the one for its kind, added together.</summary>
        private int RaisedGold(float gold, ContractType type) =>
            (int)Math.Max(0, Math.Round(Raised(gold, StatKeys.ContractGold, StatKeys.ContractGoldOf(type))));

        /// <summary>A value raised by two stats whose bonuses add, as one stack: (base + flats) x (1 + percents).</summary>
        private float Raised(float value, string general, string kind)
        {
            var a = _modifiers.Calculate(general);
            var b = _modifiers.Calculate(kind);
            return (value + a.FlatTotal + b.FlatTotal) * (1f + a.PercentTotal + b.PercentTotal);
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
