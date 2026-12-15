using System;
using System.Collections.Generic;
using LOA.Services.Content;

namespace LOA.Services.Spawning
{
    /// <summary>A point on the campaign map, in map units. Plain, so the spawner logic runs in tests.</summary>
    public readonly struct MapPoint : IEquatable<MapPoint>
    {
        public MapPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }

        public float Y { get; }

        public float DistanceTo(MapPoint other)
        {
            var dx = X - other.X;
            var dy = Y - other.Y;
            return (float)Math.Sqrt((dx * dx) + (dy * dy));
        }

        public bool Equals(MapPoint other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object? obj) => obj is MapPoint other && Equals(other);

        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();

        public override string ToString() => $"({X:0.##}, {Y:0.##})";
    }

    /// <summary>Everything the game needs to create one spawned party.</summary>
    public sealed class PartyOrder
    {
        public PartyOrder(string idBase, string clanId, string? name, IReadOnlyList<KeyValuePair<string, int>> troops, MapPoint position,
            bool tracked, double ignoredUntilDay, SpawnBehaviour behaviour)
        {
            IdBase = idBase;
            ClanId = clanId;
            Name = name;
            Troops = troops;
            Position = position;
            Tracked = tracked;
            IgnoredUntilDay = ignoredUntilDay;
            Behaviour = behaviour;
        }

        /// <summary>The start of the party's string id. The game adds a number to make it unique.</summary>
        public string IdBase { get; }

        public string ClanId { get; }

        public string? Name { get; }

        /// <summary>Troop ids and how many of each.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Troops { get; }

        public MapPoint Position { get; }

        public bool Tracked { get; }

        /// <summary>Other AI parties leave it alone until this day, so it lasts until its owner ends it.</summary>
        public double IgnoredUntilDay { get; }

        public SpawnBehaviour Behaviour { get; }
    }

    /// <summary>
    /// The game behind the PartySpawner: creating, moving and removing parties. The campaign version is
    /// Adapters/CampaignParties, as party creation and movement change between game versions. Tests use a fake.
    /// Party ids are the game's MobileParty string ids.
    /// </summary>
    public interface IPartyWorld
    {
        /// <summary>The player's party on the map, or null outside a campaign.</summary>
        MapPoint? PlayerPosition { get; }

        /// <summary>Everyone in the player's party, heroes and wounded included.</summary>
        int PlayerPartySize { get; }

        /// <summary>The player hero's character level, 0 outside a campaign.</summary>
        int PlayerLevel { get; }

        (int Ready, int TypicalTier) PlayerFightingForce { get; }

        string? NearestHostileTown(MapPoint point);

        /// <summary>The party template's troops, each weighted by its stack size, or null if the game has no such template.</summary>
        IReadOnlyList<SpawnTroop>? PartyTemplateTroops(string templateId);

        bool TroopExists(string troopId);

        int TroopTier(string troopId);

        IReadOnlyList<string> TroopUpgrades(string troopId);

        bool BanditClanExists(string clanId);

        /// <summary>The nearest point a party can stand on.</summary>
        MapPoint AccessiblePoint(MapPoint point);

        /// <summary>
        /// Batch 3: true when a land party can stand at the point and the player can ride to it. The accessible point
        /// near a coastal town can be on the sea's navigation mesh, where a land party sits out of reach.
        /// </summary>
        bool IsLand(MapPoint point);

        /// <summary>How far the point is from the centre of the nearest settlement of any kind, or float.MaxValue if there are none.</summary>
        float DistanceToNearestSettlement(MapPoint point);

        /// <summary>The nearest town's id, or null.</summary>
        string? NearestTown(MapPoint point);

        /// <summary>The settlement's gate, or null if there is no such settlement.</summary>
        MapPoint? SettlementPosition(string settlementId);

        /// <summary>Creates the party, locks its AI and returns its id, or null with the reason.</summary>
        string? CreateBanditParty(PartyOrder order, out string? error);

        /// <summary>
        /// Creates a party of the settlement owner clan's faction (C08), locks its AI and returns its id, or null with
        /// the reason, e.g. the settlement has no owner clan. The order's clan id is ignored.
        /// </summary>
        string? CreateFactionParty(PartyOrder order, string settlementId, out string? error);

        /// <summary>The settlement culture's basic troops, weighted, or null if there is no such settlement.</summary>
        IReadOnlyList<SpawnTroop>? SettlementCultureTroops(string settlementId);

        IReadOnlyList<SpawnTroop>? SettlementCaravanTroops(string settlementId);

        bool PartyExists(string partyId);

        MapPoint? PartyPosition(string partyId);

        /// <summary>True while the party is in a battle or a siege, when it mustn't be removed or given orders.</summary>
        bool IsInBattle(string partyId);

        void Patrol(string partyId, MapPoint point);

        void Hold(string partyId);

        void EngagePlayer(string partyId);

        /// <summary>
        /// Has the party fall on the player as soon as the map is free, starting the encounter at once instead of
        /// chasing (a failed travel dilemma). False if the attack can't be queued.
        /// </summary>
        bool AttackPlayerNow(string partyId);

        void EngageParty(string partyId, string targetPartyId);

        void GoTo(string partyId, MapPoint point);

        void GoToSettlement(string partyId, string settlementId);

        /// <summary>Removes the party from the map. Does nothing if it is already gone.</summary>
        void Destroy(string partyId);

        /// <summary>Every party on the map whose id starts with the prefix.</summary>
        IReadOnlyList<string> PartiesWithPrefix(string prefix);
    }
}
