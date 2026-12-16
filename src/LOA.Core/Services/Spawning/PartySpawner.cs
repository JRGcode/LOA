using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Services.Spawning
{
    /// <summary>What an owner asks the spawner for.</summary>
    public sealed class SpawnRequest
    {
        public SpawnRequest(string templateId, string ownerId)
        {
            TemplateId = templateId;
            OwnerId = ownerId;
        }

        public string TemplateId { get; }

        /// <summary>Who ends the party: "console", "contract:&lt;id&gt;" and so on. It mustn't hold '|'.</summary>
        public string OwnerId { get; }

        /// <summary>The owner's tier, 1 or more. Each tier above 1 makes the party a quarter bigger.</summary>
        public int Tier { get; set; } = 1;

        /// <summary>Scale the troop quality for spawned opponents in combat contracts.</summary>
        public bool ContractOpponent { get; set; }

        public int? Headcount { get; set; }

        /// <summary>Use the player's ready headcount and a similar troop tier for a dilemma ambush.</summary>
        public bool MatchPlayer { get; set; }

        /// <summary>Where to spawn around. Null for the player's party.</summary>
        public MapPoint? Near { get; set; }

        /// <summary>The settlement a travelling party heads for. Null for the town nearest where it spawns.</summary>
        public string? TargetSettlementId { get; set; }

        public string? TargetPartyId { get; set; }

        public bool UseCaravanTroops { get; set; }

        /// <summary>Overrides the template's behaviour, e.g. for testing from the console.</summary>
        public SpawnBehaviour? Behaviour { get; set; }

        /// <summary>Overrides the template's lifetime in days, e.g. so a contract's parties outlast the contract.</summary>
        public double? LifetimeDays { get; set; }

        /// <summary>The settlement whose clan a faction party serves, or whose culture supplies fallback contract recruits.</summary>
        public string? FactionSettlementId { get; set; }
    }

    /// <summary>The spawner's answer: the party it made, or why it couldn't.</summary>
    public sealed class SpawnResult
    {
        private SpawnResult(SpawnRecord? record, int size, string? error, IReadOnlyList<string> warnings)
        {
            Record = record;
            Size = size;
            Error = error;
            Warnings = warnings;
        }

        public bool Ok => Record != null;

        public SpawnRecord? Record { get; }

        public int Size { get; }

        public string? Error { get; }

        /// <summary>Problems that didn't stop the spawn, e.g. a troop the game doesn't have.</summary>
        public IReadOnlyList<string> Warnings { get; }

        internal static SpawnResult Success(SpawnRecord record, int size, IReadOnlyList<string> warnings) => new SpawnResult(record, size, null, warnings);

        internal static SpawnResult Fail(string error, IReadOnlyList<string>? warnings = null) =>
            new SpawnResult(null, 0, error, warnings ?? Array.Empty<string>());
    }

    /// <summary>
    /// Puts template parties on the map for an owner, drives their behaviour every hour, and takes them off
    /// when their lifetime ends, their owner releases them or they are beaten. Nothing is left orphaned: on
    /// load, LOA parties the registry doesn't know are removed. Every game call goes through
    /// <see cref="IPartyWorld"/>. A new, stateless service each time; the state is the <see cref="SpawnRegistry"/>.
    /// Design: "Quests and story", Spawnable quest parties.
    /// </summary>
    public sealed class PartySpawner
    {
        /// <summary>Every spawned party's id starts with this, so orphans can be found after a load.</summary>
        public const string PartyIdPrefix = "loa_spawn_";

        /// <summary>A travelling party this close to its settlement's gate has arrived.</summary>
        public const float ArrivalDistance = 1.5f;

        /// <summary>A fleeing party runs this many times its radius from where it stands.</summary>
        public const float FleeFactor = 2f;

        public const string SystemName = "Spawner";

        /// <summary>
        /// How far from a settlement's centre a party must spawn. Closer than this it can stand inside the
        /// settlement's footprint, where the player can't reach it.
        /// </summary>
        public const float SettlementClearance = 3f;

        /// <summary>How many points the spawner tries before settling for the one furthest from any settlement.</summary>
        public const int SpawnPointTries = 12;

        /// <summary>How much further out each failed try looks, in map units.</summary>
        public const float SpawnPointStep = 0.5f;

        private readonly SpawnRegistry _registry;
        private readonly ContentRegistry<SpawnTemplate>? _templates;
        private readonly IPartyWorld _world;
        private readonly IRandom _random;
        private readonly IGameClock _clock;

        /// <summary>Multiplies the men in parties spawned as contract opponents. 1 leaves the templates as written.</summary>
        public float ContractStrength { get; set; } = 1f;

        /// <summary>The player's Prestige. With their level it trains contract opponents a few tiers higher (<see cref="SpawnMath.TierBonus"/>).</summary>
        public int PlayerPrestige { get; set; }

        public PartySpawner(SpawnRegistry registry, ContentRegistry<SpawnTemplate>? templates, IPartyWorld world, IRandom random, IGameClock clock)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _templates = templates;
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public SpawnRegistry Registry => _registry;

        /// <summary>Every template, by id.</summary>
        public IReadOnlyList<SpawnTemplate> Templates => _templates?.Entries.Select(e => e.Value).ToList() ?? new List<SpawnTemplate>();

        public SpawnTemplate? Template(string templateId) => _templates?.Find(templateId);

        /// <summary>The settlement's gate, or null if there is no such settlement.</summary>
        public MapPoint? SettlementPosition(string settlementId) => _world.SettlementPosition(settlementId);

        /// <summary>
        /// Has a party LOA spawned fall on the player at once (a failed travel dilemma), so it can't be outrun.
        /// False if LOA didn't spawn it or the game can't start the attack.
        /// </summary>
        public bool AttackPlayerNow(string partyId) => _registry.Find(partyId) != null && _world.AttackPlayerNow(partyId);

        public void FollowPlayerPosition(string partyId)
        {
            if (_world.PlayerPosition is MapPoint point && _world.IsLand(point))
            {
                _world.GoTo(partyId, point);
            }
        }

        public void HoldPosition(string partyId) => _world.Hold(partyId);

        public void EngagePlayer(string partyId) => _world.EngagePlayer(partyId);

        public SpawnResult Spawn(SpawnRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (!SpawnRegistry.IsSaveableId(request.OwnerId))
            {
                return SpawnResult.Fail($"owner \"{request.OwnerId}\" must be a non-empty id without '|'");
            }

            var template = _templates?.Find(request.TemplateId);
            if (template == null)
            {
                return SpawnResult.Fail($"there is no spawn template \"{request.TemplateId}\"");
            }

            var faction = template.Allegiance == SpawnAllegiance.Faction;
            var factionTown = request.FactionSettlementId;
            if (faction && request.MatchPlayer && _world.PlayerPosition is MapPoint player)
            {
                factionTown = _world.NearestHostileTown(player);
                if (factionTown == null || _world.SettlementPosition(factionTown) is not MapPoint town || player.DistanceTo(town) > 70f)
                {
                    return SpawnResult.Fail("there is no nearby town of a faction at war with the player");
                }
            }

            if (faction && string.IsNullOrEmpty(factionTown))
            {
                return SpawnResult.Fail($"{template.Id} is a faction party, so it needs the settlement whose clan it serves");
            }

            if (!faction && !_world.BanditClanExists(template.ClanId))
            {
                return SpawnResult.Fail($"{template.Id}: there is no bandit clan \"{template.ClanId}\" in this game ({Where(template)})");
            }

            var warnings = new List<string>();
            var pool = new List<SpawnTroop>();
            if (template.PartyTemplateId != null)
            {
                var stacks = _world.PartyTemplateTroops(template.PartyTemplateId);
                if (stacks == null)
                {
                    warnings.Add($"{template.Id}: there is no party template \"{template.PartyTemplateId}\" in this game ({Where(template)})");
                }
                else
                {
                    pool.AddRange(stacks);
                }
            }

            foreach (var troop in template.Troops)
            {
                if (_world.TroopExists(troop.TroopId))
                {
                    pool.Add(troop);
                }
                else
                {
                    warnings.Add($"{template.Id}: there is no troop \"{troop.TroopId}\" in this game ({Where(template)})");
                }
            }

            if (pool.Count == 0 && faction)
            {
                var cultureTroops = request.UseCaravanTroops ? _world.SettlementCaravanTroops(factionTown!) : null;
                pool.AddRange(cultureTroops ?? _world.SettlementCultureTroops(factionTown!) ?? Array.Empty<SpawnTroop>());
            }

            if (pool.Count == 0)
            {
                return SpawnResult.Fail($"{template.Id} has no troops this game has", warnings);
            }

            var centre = request.TargetPartyId is string targetParty
                ? _world.PartyPosition(targetParty) : request.Near ?? _world.PlayerPosition;
            if (centre == null)
            {
                return SpawnResult.Fail("there is no player party to spawn near", warnings);
            }

            var behaviour = request.Behaviour ?? template.Behaviour;
            var position = ClearSpawnPoint(centre.Value, template, warnings);
            string? target = null;
            if (behaviour == SpawnBehaviour.Travel)
            {
                target = request.TargetSettlementId ?? _world.NearestTown(position);
                if (target == null || _world.SettlementPosition(target) == null)
                {
                    return SpawnResult.Fail($"{template.Id} travels, but there is no settlement \"{target ?? "(nearest town)"}\" to travel to", warnings);
                }
            }

            IReadOnlyList<KeyValuePair<string, int>>? troops;
            if (request.MatchPlayer)
            {
                var force = _world.PlayerFightingForce;
                var size = Math.Max(template.MinSize, Math.Min(template.MaxSize, force.Ready));
                var options = pool.Concat(TrainedTroops(pool, force.TypicalTier)).GroupBy(t => t.TroopId).Select(g => g.First()).ToList();
                var gap = options.Min(t => Math.Abs(_world.TroopTier(t.TroopId) - force.TypicalTier));
                troops = SpawnMath.RollTroops(options.Where(t => Math.Abs(_world.TroopTier(t.TroopId) - force.TypicalTier) == gap).ToList(), size, _random);
            }
            else
            {
                var size = request.Headcount ?? SpawnMath.Size(template.Strength, template.MinSize, template.MaxSize, _world.PlayerPartySize, request.Tier, request.ContractOpponent, ContractStrength);
                // Contract enemies are trained a step above the contract's tier. Where a game has no such troops,
                // a tier 1 contract still gets the template's own.
                troops = request.ContractOpponent
                    ? RollStrongestContractTroops(pool, size, request.Tier, factionTown, !faction)
                        ?? (request.Tier == 1 ? SpawnMath.RollTroops(pool, size, _random) : null)
                    : SpawnMath.RollTroops(pool, size, _random);
            }
            if (troops == null)
            {
                return SpawnResult.Fail($"{template.Id} has no trained troops for a tier {request.Tier} contract in this game", warnings);
            }
            var now = _clock.Now;
            var lifetime = request.LifetimeDays is double days && days > 0 ? days : template.LifetimeDays;
            var expires = now + lifetime;
            var order = new PartyOrder(PartyIdPrefix + LocalName(template.Id), template.ClanId, template.Name, troops, position,
                template.Tracked, expires, behaviour);
            var partyId = faction
                ? _world.CreateFactionParty(order, factionTown!, out var error)
                : _world.CreateBanditParty(order, out error);
            if (partyId == null)
            {
                return SpawnResult.Fail($"{template.Id}: the game couldn't create the party: {error ?? "no reason given"}", warnings);
            }

            var record = new SpawnRecord(partyId, template.Id, request.OwnerId, behaviour, now, expires, position, target, template.Radius)
            {
                TargetPartyId = request.TargetPartyId,
            };
            _registry.Add(record);
            Drive(record);
            return SpawnResult.Success(record, troops.Sum(t => t.Value), warnings);
        }

        // The difficulty setting or the player's renown trains the enemies one tier up, never both. A troop tree that has no troops that
        // high (bandits top out lower than soldiers) falls back a tier at a time to the contract's own.
        private IReadOnlyList<KeyValuePair<string, int>>? RollStrongestContractTroops(IReadOnlyList<SpawnTroop> pool, int size, int tier, string? townId, bool bandits)
        {
            var raised = Math.Max(ContractStrength > 1f ? 1 : 0, SpawnMath.TierBonus(PlayerPrestige, _world.PlayerLevel));
            for (var wanted = tier + raised; wanted >= tier; wanted--)
            {
                var troops = (bandits ? RollMixedTroops(pool, size, wanted, townId) : null) ?? RollContractTroops(pool, size, wanted, townId);
                if (troops != null)
                {
                    return troops;
                }
            }

            return null;
        }

        // A bandit party sent against the player is half the gang and half trained men of the town's culture. The gang
        // is trained as far toward the tier as its own tree goes; looters, who have none, stay as they are. Null when
        // the town has no such regional troops.
        private IReadOnlyList<KeyValuePair<string, int>>? RollMixedTroops(IReadOnlyList<SpawnTroop> pool, int size, int tier, string? townId)
        {
            var culture = townId == null ? null : _world.SettlementCultureTroops(townId);
            if (culture == null)
            {
                return null;
            }

            var minimumTier = Math.Min(5, tier);
            var regional = TrainedTroops(culture, minimumTier);
            if (regional.Count == 0)
            {
                return null;
            }

            IReadOnlyList<SpawnTroop> gang = pool;
            for (var reached = minimumTier; reached > 1; reached--)
            {
                var trained = TrainedTroops(pool, reached);
                if (trained.Count > 0)
                {
                    gang = trained;
                    break;
                }
            }

            var regionals = size / 2;
            return SpawnMath.RollTroops(gang, size - regionals, _random)
                .Concat(SpawnMath.RollTroops(regional, regionals, _random))
                .GroupBy(t => t.Key, StringComparer.Ordinal)
                .Select(g => new KeyValuePair<string, int>(g.Key, g.Sum(t => t.Value)))
                .OrderByDescending(t => t.Value).ThenBy(t => t.Key, StringComparer.Ordinal).ToList();
        }

        private IReadOnlyList<KeyValuePair<string, int>>? RollContractTroops(IReadOnlyList<SpawnTroop> pool, int size, int tier, string? townId)
        {
            var minimumTier = Math.Min(5, tier);
            var trained = TrainedTroops(pool, minimumTier);
            if (trained.Count == 0 && townId != null)
            {
                // Looter-only templates can draw trained renegades from the posting town's culture.
                var culture = _world.SettlementCultureTroops(townId) ?? Array.Empty<SpawnTroop>();
                trained = TrainedTroops(culture, minimumTier);
                if (trained.Count == 0 && minimumTier > 3)
                {
                    trained = TrainedTroops(pool.Concat(culture), 3);
                }
            }

            if (trained.Count == 0)
            {
                return null;
            }

            var recruits = tier == 2 ? pool.Where(t => t.TroopId == "looter" || _world.TroopTier(t.TroopId) < 2).ToList() : new List<SpawnTroop>();
            var recruitCount = recruits.Count == 0 ? 0 : Math.Min(3, size / 7);
            return SpawnMath.RollTroops(trained, size - recruitCount, _random)
                .Concat(SpawnMath.RollTroops(recruits, recruitCount, _random))
                .OrderByDescending(t => t.Value).ThenBy(t => t.Key, StringComparer.Ordinal).ToList();
        }

        private List<SpawnTroop> TrainedTroops(IEnumerable<SpawnTroop> roots, int minimumTier)
        {
            var trained = new List<SpawnTroop>();
            foreach (var root in roots.Where(t => t.TroopId != "looter"))
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var pending = new Queue<string>();
                pending.Enqueue(root.TroopId);
                while (pending.Count > 0)
                {
                    var troop = pending.Dequeue();
                    if (troop == "looter" || !seen.Add(troop))
                    {
                        continue;
                    }

                    if (_world.TroopTier(troop) >= minimumTier)
                    {
                        trained.Add(new SpawnTroop(troop, root.Weight));
                    }
                    else
                    {
                        foreach (var upgrade in _world.TroopUpgrades(troop))
                        {
                            pending.Enqueue(upgrade);
                        }
                    }
                }
            }

            return trained;
        }

        /// <summary>
        /// How many men the template would spawn at this tier against the player's party now, or null if there is
        /// no such template. The troop roll doesn't change the count, so this is exact for an owner's quote.
        /// </summary>
        public int? PreviewSize(string templateId, int tier, bool contractOpponent = true)
        {
            var template = _templates?.Find(templateId);
            return template == null
                ? (int?)null
                : SpawnMath.Size(template.Strength, template.MinSize, template.MaxSize, _world.PlayerPartySize, tier, contractOpponent, ContractStrength);
        }

        /// <summary>
        /// Run every hour: takes off parties that are gone, out of time or released, and gives the rest their
        /// orders. A party in a battle is left alone until the battle ends.
        /// </summary>
        public void Tick()
        {
            var now = _clock.Now;
            foreach (var record in _registry.Records)
            {
                if (!_world.PartyExists(record.PartyId))
                {
                    _registry.End(record.PartyId, SpawnEndReason.Missing);
                    continue;
                }

                if (_world.IsInBattle(record.PartyId))
                {
                    continue;
                }

                if (record.Releasing || now >= record.ExpiresDay)
                {
                    _world.Destroy(record.PartyId);
                    _registry.End(record.PartyId, record.Releasing ? SpawnEndReason.Released : SpawnEndReason.Expired);
                    continue;
                }

                Drive(record);
            }
        }

        /// <summary>Takes off every party the owner has. Parties in a battle leave once it ends. Returns how many.</summary>
        public int Release(string ownerId) => ReleaseAll(_registry.OwnedBy(ownerId));

        /// <summary>Takes off one party. False if the spawner doesn't own it.</summary>
        public bool ReleaseParty(string partyId)
        {
            var record = _registry.Find(partyId);
            return record != null && ReleaseAll(new[] { record }) == 1;
        }

        /// <summary>Takes off every spawned party, e.g. when the spawner is switched off. Returns how many.</summary>
        public int ReleaseEverything() => ReleaseAll(_registry.Records);

        /// <summary>The game says the party was destroyed (MobilePartyDestroyed). False if the spawner doesn't own it.</summary>
        public bool OnPartyDestroyed(string partyId, bool creditPlayer = false) =>
            _registry.End(partyId, creditPlayer ? SpawnEndReason.DefeatedByPlayer : SpawnEndReason.Defeated);

        /// <summary>The game says a party entered a settlement. A travelling party at its target has arrived.</summary>
        public bool OnSettlementEntered(string partyId, string settlementId)
        {
            var record = _registry.Find(partyId);
            if (record == null || record.Behaviour != SpawnBehaviour.Travel || record.TargetSettlementId != settlementId)
            {
                return false;
            }

            // End first: destroying the party fires the game's MobilePartyDestroyed, which would end it as Defeated.
            var ended = _registry.End(partyId, SpawnEndReason.Arrived);
            _world.Destroy(partyId);
            return ended;
        }

        /// <summary>
        /// After a load: drops records whose party is gone, and removes LOA parties no record owns, so nothing
        /// is left orphaned. Returns how many of each.
        /// </summary>
        public (int MissingRecords, int OrphansRemoved) Reconcile()
        {
            var missing = 0;
            foreach (var record in _registry.Records)
            {
                if (!_world.PartyExists(record.PartyId))
                {
                    _registry.End(record.PartyId, SpawnEndReason.Missing);
                    missing++;
                }
            }

            var orphans = 0;
            foreach (var partyId in _world.PartiesWithPrefix(PartyIdPrefix))
            {
                if (_registry.Find(partyId) == null && !_world.IsInBattle(partyId))
                {
                    _world.Destroy(partyId);
                    orphans++;
                }
            }

            return (missing, orphans);
        }

        private int ReleaseAll(IEnumerable<SpawnRecord> records)
        {
            var count = 0;
            var now = _clock.Now;
            foreach (var record in records.ToList())
            {
                count++;
                if (_world.PartyExists(record.PartyId) && _world.IsInBattle(record.PartyId))
                {
                    record.Releasing = true;
                    record.ExpiresDay = Math.Min(record.ExpiresDay, now);
                    continue;
                }

                _world.Destroy(record.PartyId);
                _registry.End(record.PartyId, SpawnEndReason.Released);
            }

            return count;
        }

        /// <summary>Gives the party its orders. Standing orders are given once a session; reactive ones every hour.</summary>
        private void Drive(SpawnRecord record)
        {
            var first = !record.Ordered;
            record.Ordered = true;
            switch (record.Behaviour)
            {
                case SpawnBehaviour.Patrol:
                    if (first)
                    {
                        _world.Patrol(record.PartyId, record.Anchor);
                    }

                    break;
                case SpawnBehaviour.Hold:
                    if (first)
                    {
                        _world.Hold(record.PartyId);
                    }

                    break;
                case SpawnBehaviour.Hunt:
                    if (record.TargetPartyId is string targetParty)
                    {
                        if (_world.PartyExists(targetParty))
                        {
                            _world.EngageParty(record.PartyId, targetParty);
                        }
                        else
                        {
                            _world.Hold(record.PartyId);
                        }
                    }
                    else
                    {
                        _world.EngagePlayer(record.PartyId);
                    }

                    break;
                case SpawnBehaviour.Ambush:
                    if (!record.Sprung && PlayerWithin(record))
                    {
                        record.Sprung = true;
                    }

                    if (record.Sprung)
                    {
                        _world.EngagePlayer(record.PartyId);
                    }
                    else if (first)
                    {
                        _world.Hold(record.PartyId);
                    }

                    break;
                case SpawnBehaviour.Flee:
                    var player = _world.PlayerPosition;
                    var position = _world.PartyPosition(record.PartyId);
                    if (player != null && position != null && position.Value.DistanceTo(player.Value) <= record.Radius)
                    {
                        // Batch 3: a flee point out at sea would leave the party stuck on the shore; it holds instead.
                        var flee = _world.AccessiblePoint(SpawnMath.FleePoint(position.Value, player.Value, record.Radius * FleeFactor));
                        if (_world.IsLand(flee))
                        {
                            _world.GoTo(record.PartyId, flee);
                        }
                    }
                    else if (first)
                    {
                        _world.Hold(record.PartyId);
                    }

                    break;
                case SpawnBehaviour.Travel:
                    var gate = record.TargetSettlementId == null ? null : _world.SettlementPosition(record.TargetSettlementId);
                    var at = _world.PartyPosition(record.PartyId);
                    if (gate == null)
                    {
                        // The settlement is gone (another mod, a new map): its owner decides; until then it waits.
                        if (first)
                        {
                            _world.Hold(record.PartyId);
                        }
                    }
                    else if (at != null && at.Value.DistanceTo(gate.Value) <= ArrivalDistance)
                    {
                        // End first, as in OnSettlementEntered, so the destroy isn't taken for a defeat.
                        _registry.End(record.PartyId, SpawnEndReason.Arrived);
                        _world.Destroy(record.PartyId);
                    }
                    else if (first)
                    {
                        _world.GoToSettlement(record.PartyId, record.TargetSettlementId!);
                    }

                    break;
            }
        }

        private bool PlayerWithin(SpawnRecord record)
        {
            var player = _world.PlayerPosition;
            var position = _world.PartyPosition(record.PartyId);
            return player != null && position != null && position.Value.DistanceTo(player.Value) <= record.Radius;
        }

        /// <summary>
        /// A standable point on land at the template's distance from the centre, clear of every settlement. Each failed
        /// try turns to a new angle and looks a little further out. A point at sea never counts (batch 3: near a
        /// coastal town half the circle is water). If none is clear it takes the land point furthest from any
        /// settlement and warns; if none is on land, the centre.
        /// </summary>
        private MapPoint ClearSpawnPoint(MapPoint centre, SpawnTemplate template, List<string> warnings)
        {
            var best = centre;
            var bestClearance = float.MinValue;
            for (var i = 0; i < SpawnPointTries; i++)
            {
                var point = _world.AccessiblePoint(SpawnMath.PointAround(centre, template.Distance + (i * SpawnPointStep), _random));
                if (!_world.IsLand(point))
                {
                    continue;
                }

                var clearance = _world.DistanceToNearestSettlement(point);
                if (clearance >= SettlementClearance)
                {
                    return point;
                }

                if (clearance > bestClearance)
                {
                    best = point;
                    bestClearance = clearance;
                }
            }

            if (bestClearance == float.MinValue)
            {
                warnings.Add($"{template.Id}: found no spawn point on land near {centre}; using the centre");
                return _world.AccessiblePoint(centre);
            }

            warnings.Add($"{template.Id}: found no spawn point clear of settlements near {centre}; using the clearest");
            return best;
        }

        private static string LocalName(string id)
        {
            var colon = id.IndexOf(':');
            return colon >= 0 ? id.Substring(colon + 1) : id;
        }

        private static string Where(SpawnTemplate template) => $"{template.File}({template.Line})";
    }
}
