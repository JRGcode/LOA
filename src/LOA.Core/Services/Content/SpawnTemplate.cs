using System;
using System.Collections.Generic;

namespace LOA.Services.Content
{
    /// <summary>What a spawned party does once it is on the map. Design: "Spawnable quest parties", Behaviour.</summary>
    public enum SpawnBehaviour
    {
        /// <summary>Wanders around the point it spawned at.</summary>
        Patrol,

        /// <summary>Waits where it spawned and attacks the player who comes within its radius.</summary>
        Ambush,

        /// <summary>Marches to a settlement and leaves the map when it gets there.</summary>
        Travel,

        /// <summary>Runs from the player who comes within its radius.</summary>
        Flee,

        /// <summary>Guards the spot it spawned at and doesn't move.</summary>
        Hold,

        /// <summary>Hunts the player wherever they go.</summary>
        Hunt,
    }

    /// <summary>Whose side a spawned party is on.</summary>
    public enum SpawnAllegiance
    {
        /// <summary>A bandit clan's party, hostile to everyone.</summary>
        Bandit,

        /// <summary>A party of the clan that owns a settlement (C08), e.g. a patrol a lord sends out after a contract.</summary>
        Faction,
    }

    /// <summary>One troop a spawn template can roll, and how likely it is against the others.</summary>
    public sealed class SpawnTroop
    {
        public SpawnTroop(string troopId, int weight)
        {
            TroopId = troopId;
            Weight = weight;
        }

        /// <summary>The game's troop id, without the "troop:" prefix.</summary>
        public string TroopId { get; }

        public int Weight { get; }
    }

    /// <summary>
    /// A party that contracts, events and chains put on the map through the PartySpawner. Its size scales with
    /// the player's party and the owner's tier, between a minimum and a maximum.
    /// Design: "Quests and story", Spawnable quest parties.
    /// </summary>
    public sealed class SpawnTemplate : ISettingTagged
    {
        public const string DefaultClan = "looters";
        public const int MinSizeLimit = 1;
        public const int MaxSizeLimit = 500;
        public const float DefaultStrength = 1f;
        public const float DefaultRadius = 4f;
        public const float DefaultDistance = 3f;
        public const float DefaultLifetimeDays = 5f;

        public SpawnTemplate(string id, string? name, SpawnAllegiance allegiance, string clanId, string? partyTemplateId,
            IReadOnlyList<SpawnTroop> troops, float strength, int minSize, int maxSize, SpawnBehaviour behaviour, float radius,
            float distance, float lifetimeDays, bool tracked, string? setting, string file, int line, string? artifact = null, float artifactChance = 1f)
        {
            Artifact = artifact;
            ArtifactChance = artifactChance;
            Id = id;
            Name = name;
            Allegiance = allegiance;
            ClanId = clanId;
            PartyTemplateId = partyTemplateId;
            Troops = troops ?? Array.Empty<SpawnTroop>();
            Strength = strength;
            MinSize = minSize;
            MaxSize = maxSize;
            Behaviour = behaviour;
            Radius = radius;
            Distance = distance;
            LifetimeDays = lifetimeDays;
            Tracked = tracked;
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>The artifact content id (C12) the player can take from the party when their party defeats it, or null.</summary>
        public string? Artifact { get; }

        /// <summary>The chance, 0 to 1, that defeating the party gives <see cref="Artifact"/>. Default 1.</summary>
        public float ArtifactChance { get; }

        /// <summary>The party's name on the map, as a localizable string, or null for the clan's own party name.</summary>
        public string? Name { get; }

        public SpawnAllegiance Allegiance { get; }

        /// <summary>The game's bandit clan id, without the "clan:" prefix. Unused by faction parties.</summary>
        public string ClanId { get; }

        /// <summary>The game's party template to roll troops from, without the prefix, or null.</summary>
        public string? PartyTemplateId { get; }

        /// <summary>Troops rolled alongside the party template's. At least one of the two is set, except for a faction party, which falls back to its settlement's culture troops.</summary>
        public IReadOnlyList<SpawnTroop> Troops { get; }

        /// <summary>Men per man in the player's party at tier 1.</summary>
        public float Strength { get; }

        public int MinSize { get; }

        public int MaxSize { get; }

        public SpawnBehaviour Behaviour { get; }

        /// <summary>How close the player comes before an ambush springs or a fleeing party runs, in map units.</summary>
        public float Radius { get; }

        /// <summary>How far from the point asked for the party spawns, in map units.</summary>
        public float Distance { get; }

        /// <summary>Days before the party leaves the map if its owner hasn't ended it first.</summary>
        public float LifetimeDays { get; }

        /// <summary>True to track the party on the map, as for quest-critical parties.</summary>
        public bool Tracked { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }
}
