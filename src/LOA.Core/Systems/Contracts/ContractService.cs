using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Spawning;
using LOA.Systems.Prestige;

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
        public ContractQuote(ContractTemplate template, ContractTier tier, int gold, int prestige, int enemyMen, int playerMen, ContractDanger danger)
        {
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
    /// Contract rules (C07): the town boards, what an offer pays, accepting, progress through the spawned
    /// parties' fate, success, failure and cancelling. Every game call goes through <see cref="IContractWorld"/>,
    /// <see cref="IContractJournal"/> and the <see cref="PartySpawner"/>, so this runs in tests. A new, stateless
    /// service each time; the state is the <see cref="ContractState"/>. Design: "Quests and story", Contracts.
    /// </summary>
    public sealed class ContractService
    {
        public const string SystemName = "Contracts";

        /// <summary>The spawner owner id of a contract's parties is this plus the contract id.</summary>
        public const string SpawnOwnerPrefix = "contract:";

        public const string ContractIdPrefix = "loa_contract_";
        public const string OfferIdPrefix = "loa_offer_";

        /// <summary>A board is filled again after this many days.</summary>
        public const double BoardDays = 7;

        /// <summary>Offers on a board, at most one per notable.</summary>
        public const int OffersPerBoard = 3;

        /// <summary>Contracts the player can hold at once.</summary>
        public const int MaxActive = 3;

        /// <summary>A contract that fits the camp's purpose is this many times as likely on the board.</summary>
        public const int PurposeWeightFactor = 3;

        /// <summary>Spawned parties outlast their contract by this many days, so the contract always ends first.</summary>
        public const double PartyExtraDays = 2;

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

        public ContractService(ContractState state, ContentRegistry<ContractTemplate>? templates, IContractWorld world, IContractJournal journal,
            PartySpawner spawner, PrestigeStore prestige, ModifierService modifiers, IRandom random, IGameClock clock, string? purposeId)
        {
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

        /// <summary>
        /// The town's board: its offers, filled again when a week has passed. Offers whose giver died or whose
        /// village is raided are dropped. An empty list if this isn't a town.
        /// </summary>
        public IReadOnlyList<ContractOffer> Board(string townId)
        {
            if (string.IsNullOrEmpty(townId) || !_world.IsTown(townId))
            {
                return Array.Empty<ContractOffer>();
            }

            var day = _state.BoardDay(townId);
            if (day == null || _clock.Now - day.Value >= BoardDays)
            {
                return Refresh(townId);
            }

            var villages = _world.TownVillages(townId);
            foreach (var offer in _state.OffersIn(townId))
            {
                if (!_world.HeroAlive(offer.GiverId) || Template(offer.TemplateId)?.Tier(offer.Tier) == null || !villages.Contains(offer.TargetId))
                {
                    _state.RemoveOffer(offer.Id);
                }
            }

            return _state.OffersIn(townId);
        }

        /// <summary>
        /// Fills the town's board now: up to <see cref="OffersPerBoard"/> offers, each from a different notable.
        /// Notables who like the player more are picked first more often; contracts that fit the camp's purpose
        /// come up more often; the player's renown sets the tiers on offer.
        /// </summary>
        public IReadOnlyList<ContractOffer> Refresh(string townId)
        {
            var offers = new List<ContractOffer>();
            if (string.IsNullOrEmpty(townId) || !_world.IsTown(townId))
            {
                return offers;
            }

            var templates = Templates.Where(Offerable).ToList();
            var villages = _world.TownVillages(townId);
            var notables = _world.TownNotables(townId).Where(_world.HeroAlive).ToList();
            while (offers.Count < OffersPerBoard && notables.Count > 0 && templates.Count > 0 && villages.Count > 0)
            {
                var giver = PickWeighted(notables, n => Math.Max(1, 20 + _world.RelationWithPlayer(n)));
                notables.Remove(giver);

                var template = PickWeighted(templates, t => t.Weight * (FitsPurpose(t) ? PurposeWeightFactor : 1));
                var tier = PickTier(template);
                if (tier == null)
                {
                    continue;
                }

                var village = villages[_random.Next(villages.Count)];
                var parties = _random.Next(tier.MinParties, tier.MaxParties + 1);
                offers.Add(new ContractOffer(OfferIdPrefix + _state.TakeId(), townId, template.Id, tier.Level, giver, village, parties, _clock.Now));
            }

            _state.SetBoard(townId, _clock.Now, offers);
            return offers;
        }

        /// <summary>What the offer pays and how hard it looks against the player's party now, or null if its content is gone.</summary>
        public ContractQuote? Quote(ContractOffer offer)
        {
            var template = Template(offer.TemplateId);
            var tier = template?.Tier(offer.Tier);
            if (template == null || tier == null)
            {
                return null;
            }

            var perParty = _spawner.PreviewSize(template.SpawnId, tier.Level) ?? 0;
            var enemy = perParty * offer.Parties;
            var player = _world.PlayerPartySize;
            return new ContractQuote(template, tier, RaisedGold(tier.Gold), (int)PrestigeStore.Raised(tier.Prestige, _modifiers), enemy, player, DangerOf(enemy, player));
        }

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
        /// Starts a contract without a board offer, for the console. The giver is the town's first notable and the
        /// target a random village of the town.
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

            var giver = _world.TownNotables(townId).FirstOrDefault(_world.HeroAlive);
            var villages = _world.TownVillages(townId);
            if (giver == null)
            {
                return AcceptResult.Fail($"{townId} has no living notable to give the contract");
            }

            if (villages.Count == 0)
            {
                return AcceptResult.Fail($"{townId} has no village that isn't raided");
            }

            var parties = _random.Next(tier.MinParties, tier.MaxParties + 1);
            return Start(templateId, tierLevel, giver, townId, villages[_random.Next(villages.Count)], parties, null);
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
            switch (reason)
            {
                case SpawnEndReason.Defeated:
                    contract.Defeated = Math.Min(contract.Parties, contract.Defeated + 1);
                    if (contract.Defeated >= contract.Parties)
                    {
                        Succeed(contract);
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
                    Succeed(contract);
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

        /// <summary>Cancels every contract with no penalty and empties the boards, e.g. when Contracts is switched off. Returns how many contracts.</summary>
        public int CancelAll(string reason)
        {
            var contracts = _state.Active.ToList();
            foreach (var contract in contracts)
            {
                Cancel(contract, reason);
            }

            foreach (var town in _state.Offers.Select(o => o.TownId).Distinct().ToList())
            {
                _state.SetBoard(town, double.MinValue, Array.Empty<ContractOffer>());
            }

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

                if (contract.PartyIds.Count == 0 && contract.Defeated < contract.Parties)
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

            var near = _world.SettlementPosition(targetId);
            if (near == null)
            {
                return AcceptResult.Fail($"there is no settlement \"{targetId}\"");
            }

            var now = _clock.Now;
            var id = ContractIdPrefix + _state.TakeId();
            var contract = new ActiveContract(id, template.Id, tier.Level, giverId, townId, targetId, parties, now, now + template.Days,
                RaisedGold(tier.Gold), (int)PrestigeStore.Raised(tier.Prestige, _modifiers), tier.Relation, tier.FailRelation);

            var warnings = new List<string>();
            for (var i = 0; i < parties; i++)
            {
                var result = _spawner.Spawn(new SpawnRequest(template.SpawnId, contract.SpawnOwner)
                {
                    Tier = tier.Level,
                    Near = near,
                    LifetimeDays = template.Days + PartyExtraDays,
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
            return AcceptResult.Success(contract, warnings);
        }

        private void Succeed(ActiveContract contract)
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

            _journal.Close(contract, ContractOutcome.Succeeded);
            _state.RaiseEnded(new ContractEnd(contract, ContractOutcome.Succeeded, contract.Gold, prestige, contract.Relation, "every party was beaten"));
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
            template.Tiers.Count > 0 && _spawner.PreviewSize(template.SpawnId, 1) != null;

        private bool FitsPurpose(ContractTemplate template) => _purposeId != null && template.Purposes.Contains(_purposeId);

        /// <summary>A tier the player's renown allows, higher tiers more likely; null if none.</summary>
        private ContractTier? PickTier(ContractTemplate template)
        {
            var renown = _world.PlayerRenown;
            var open = template.Tiers.Where(t => t.Renown <= renown).ToList();
            return open.Count == 0 ? null : PickWeighted(open, t => t.Level);
        }

        private int RaisedGold(int gold) => (int)Math.Max(0, Math.Round(_modifiers.Calculate(StatKeys.ContractGold).ApplyTo(gold)));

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
