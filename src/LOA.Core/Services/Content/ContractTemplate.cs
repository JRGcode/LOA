using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Services.Content
{
    /// <summary>
    /// What a contract asks of the player. Each type is C# logic; content picks one and fills in the numbers.
    /// Only Clear the road is built (C07); the others in the design come with C08 and later.
    /// </summary>
    public enum ContractType
    {
        /// <summary>Beat every raider party the contract spawns near a village of the giver's town.</summary>
        ClearTheRoad,
    }

    /// <summary>One tier of a contract: who can take it, how hard it is and what it pays.</summary>
    public sealed class ContractTier
    {
        public ContractTier(int level, int renown, int gold, int prestige, int relation, int failRelation, int minParties, int maxParties)
        {
            Level = level;
            Renown = renown;
            Gold = gold;
            Prestige = prestige;
            Relation = relation;
            FailRelation = failRelation;
            MinParties = minParties;
            MaxParties = maxParties;
        }

        /// <summary>1 or more. Spawned parties grow a quarter for each level above 1.</summary>
        public int Level { get; }

        /// <summary>The clan renown the player needs before the board offers this tier.</summary>
        public int Renown { get; }

        /// <summary>Gold on success, before the contract_gold bonus.</summary>
        public int Gold { get; }

        /// <summary>Prestige on success, before the prestige_gain bonus.</summary>
        public int Prestige { get; }

        /// <summary>Relation with the giver on success.</summary>
        public int Relation { get; }

        /// <summary>Relation with the giver on failure or abandoning, zero or less.</summary>
        public int FailRelation { get; }

        public int MinParties { get; }

        public int MaxParties { get; }
    }

    /// <summary>
    /// A contract the town board can offer: its type, its texts, how often it comes up and its tiers.
    /// Design: "Quests and story", Contracts.
    /// </summary>
    public sealed class ContractTemplate
    {
        public const int MaxTierLevel = 5;
        public const int MaxParties = 6;
        public const int DefaultWeight = 10;
        public const float DefaultDays = 12f;

        public ContractTemplate(string id, ContractType type, string title, string description, string spawnId, int weight, float days,
            IReadOnlyList<string> purposes, IReadOnlyList<ContractTier> tiers, string? setting, string file, int line)
        {
            Id = id;
            Type = type;
            Title = title;
            Description = description;
            SpawnId = spawnId;
            Weight = weight;
            Days = days;
            Purposes = purposes ?? Array.Empty<string>();
            Tiers = (tiers ?? Array.Empty<ContractTier>()).OrderBy(t => t.Level).ToList();
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        public ContractType Type { get; }

        /// <summary>The quest title, a localizable string. It can use {VILLAGE}, {TOWN} and {GIVER}.</summary>
        public string Title { get; }

        /// <summary>The board and quest log text, a localizable string. It can use {VILLAGE}, {TOWN}, {GIVER} and {PARTIES}.</summary>
        public string Description { get; }

        /// <summary>The spawn template the contract's parties come from.</summary>
        public string SpawnId { get; }

        /// <summary>How likely the board is to pick it against the other contracts, before the camp purpose.</summary>
        public int Weight { get; }

        /// <summary>Days the player has to finish it once accepted.</summary>
        public float Days { get; }

        /// <summary>Camp purposes that see it more often on the board.</summary>
        public IReadOnlyList<string> Purposes { get; }

        /// <summary>Its tiers, lowest first. Always at least one.</summary>
        public IReadOnlyList<ContractTier> Tiers { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }

        public ContractTier? Tier(int level) => Tiers.FirstOrDefault(t => t.Level == level);
    }
}
