using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// What a contract asks of the player. Each type is C# logic; content picks one and fills in the numbers.
    /// </summary>
    public enum ContractType
    {
        /// <summary>Beat every party the contract spawns near its target. Content writes beat_parties, or clear_the_road (C07).</summary>
        BeatParties,

        /// <summary>Bring goods to the giver's town and hand them over there (C08).</summary>
        Deliver,
    }

    /// <summary>Who may give a contract.</summary>
    [Flags]
    public enum ContractGivers
    {
        None = 0,

        /// <summary>The town's notables. Their power sets the pay.</summary>
        Notable = 1,

        /// <summary>The lord who owns the town. Their clan's wealth sets the pay.</summary>
        Lord = 2,
    }

    /// <summary>What a contract is about: where its parties spawn and what its effects change.</summary>
    public enum ContractTarget
    {
        /// <summary>One of the town's villages that isn't raided.</summary>
        Village,

        /// <summary>The town itself.</summary>
        Town,
    }

    /// <summary>One tier of a contract: who can take it, how hard it is and what it pays.</summary>
    public sealed class ContractTier
    {
        public ContractTier(int level, int renown, int gold, int prestige, int relation, int failRelation, int minParties, int maxParties, int amount = 0)
        {
            Amount = amount;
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

        /// <summary>For a delivery, how many of the item to bring. Zero for other types.</summary>
        public int Amount { get; }

        /// <summary>A roll for the contract's size: the party count, or the amount for a delivery.</summary>
        internal int Size(ContractType type, IRandom random) =>
            type == ContractType.Deliver ? Amount : random.Next(MinParties, MaxParties + 1);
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

        /// <summary>The daily chance a town without an offer posts this contract, when it has no &lt;Post&gt;.</summary>
        public const float DefaultPostChance = 0.02f;

        public ContractTemplate(string id, ContractType type, string title, string description, string spawnId, int weight, float days,
            IReadOnlyList<string> purposes, IReadOnlyList<ContractTier> tiers, string? setting, string file, int line)
        {
            Givers = ContractGivers.Notable;
            Target = ContractTarget.Village;
            PostChance = DefaultPostChance;
            OnSuccess = Array.Empty<IEffect>();
            OnFail = Array.Empty<IEffect>();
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

        /// <summary>The spawn template the contract's parties come from. Empty for a delivery.</summary>
        public string SpawnId { get; }

        /// <summary>What doing it does for the town, for the offer's tooltip, a localizable string. Null: nothing shown.</summary>
        public string? Outcome { get; internal set; }

        /// <summary>Who may give it. Notables by default.</summary>
        public ContractGivers Givers { get; internal set; }

        /// <summary>What it is about. A village by default.</summary>
        public ContractTarget Target { get; internal set; }

        /// <summary>For a delivery, the game item id to bring, without the "item:" prefix.</summary>
        public string? ItemId { get; internal set; }

        /// <summary>
        /// The sprite of its map icon (C09), e.g. "General\\Icons\\Food", or null for its type's default. Placeholder
        /// art until LOA ships its own sprite sheet: see docs/art-needed.md.
        /// </summary>
        public string? Icon { get; internal set; }

        /// <summary>The map icon to show: <see cref="Icon"/>, or the type's default.</summary>
        public string MapIcon => Icon ?? DefaultIcon(Type);

        /// <summary>The placeholder map icon of a contract type: vanilla sprites until LOA's own art lands.</summary>
        public static string DefaultIcon(ContractType type) =>
            type == ContractType.Deliver ? "General\\Icons\\Coin@2x" : "General\\TroopTypeIcons\\icon_troop_type_infantry";

        /// <summary>The daily chance a town without an offer posts it, once its post condition passes.</summary>
        public float PostChance { get; internal set; }

        /// <summary>What the town needs before it posts this, checked with the town as the "town" settlement. Null: no need.</summary>
        public ICondition? PostCondition { get; internal set; }

        /// <summary>Run when the player succeeds. Scopes: giver (hero), town and target (settlements).</summary>
        public IReadOnlyList<IEffect> OnSuccess { get; internal set; }

        /// <summary>Run when the player fails or abandons it. The same scopes.</summary>
        public IReadOnlyList<IEffect> OnFail { get; internal set; }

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
