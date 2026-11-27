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

        /// <summary>Ride with a caravan from the giver's town to a nearby town; it must arrive with the player near (C10).</summary>
        Escort,

        /// <summary>Carry a letter to a lord and hand it over in conversation (C10).</summary>
        Missive,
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

        /// <summary>A nearby town that isn't hostile to the player, for an escort (C10). Implied by the escort type.</summary>
        OtherTown,

        /// <summary>A lord to carry a missive to (C10). Implied by the missive type. The target id is a hero id.</summary>
        Lord,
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

        /// <summary>The reward table the player picks one of three rewards from on success (C11), or null for none.</summary>
        public string? RewardTableId { get; internal set; }

        /// <summary>A roll for the contract's size: the party count, the amount for a delivery, or 1 for an escort or missive.</summary>
        internal int Size(ContractType type, IRandom random) =>
            type == ContractType.Deliver ? Amount
            : type == ContractType.Escort || type == ContractType.Missive ? 1
            : random.Next(MinParties, MaxParties + 1);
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
        /// The sprite of its map icon (C09), e.g. "General\\Icons\\Food", or null for its type's default. Drawn only
        /// when its <see cref="MapArt"/> PNG is missing.
        /// </summary>
        public string? Icon { get; internal set; }

        /// <summary>
        /// The PNG of its map icon's work symbol, a path under the Modules folder without ".png", such as
        /// "LOA/LoaArt/contracts/supply_run", or null for its type's default.
        /// </summary>
        public string? Art { get; internal set; }

        /// <summary>The work symbol PNG to show: <see cref="Art"/>, or the type's default.</summary>
        public string MapArt => Art ?? DefaultArt(Type);

        /// <summary>LOA's work symbol PNG for a contract type (docs/art-needed.md rows 5 to 16).</summary>
        public static string DefaultArt(ContractType type)
        {
            switch (type)
            {
                case ContractType.Deliver: return "LOA/LoaArt/contracts/delivery";
                case ContractType.Escort: return "LOA/LoaArt/contracts/escort";
                case ContractType.Missive: return "LOA/LoaArt/contracts/missive";
                default: return "LOA/LoaArt/contracts/fight";
            }
        }

        /// <summary>The highest tier level it has, for its map icon's stars. 0 with no tiers.</summary>
        public int TopTier => Tiers.Count == 0 ? 0 : Tiers.Max(t => t.Level);

        /// <summary>The map icon to show: <see cref="Icon"/>, or the type's default.</summary>
        public string MapIcon => Icon ?? DefaultIcon(Type);

        /// <summary>The fallback map sprite of a contract type, drawn when its PNG is missing.</summary>
        public static string DefaultIcon(ContractType type)
        {
            switch (type)
            {
                case ContractType.Deliver: return "General\\Icons\\Coin@2x";
                case ContractType.Escort: return "General\\TroopTypeIcons\\icon_troop_type_cavalry";
                case ContractType.Missive: return "General\\Icons\\quest_target_icon";
                default: return "General\\TroopTypeIcons\\icon_troop_type_infantry";
            }
        }

        /// <summary>True for types whose main spawn must be beaten to win: beat_parties.</summary>
        public bool BeatsParties => Type == ContractType.BeatParties;

        /// <summary>True for types that spawn main parties when taken: beat_parties and escort.</summary>
        public bool SpawnsParties => Type == ContractType.BeatParties || Type == ContractType.Escort;

        /// <summary>
        /// C10: a spawn template that may waylay the player while the contract runs, or null. It never counts towards
        /// success. Each day without a live ambush party, <see cref="AmbushChance"/> is rolled.
        /// </summary>
        public string? AmbushSpawnId { get; internal set; }

        /// <summary>The daily chance of an ambush, 0 to 1.</summary>
        public float AmbushChance { get; internal set; }

        /// <summary>C10: every this many days the quest log says where the contract's quarry was last seen. 0: no reports.</summary>
        public int ReportDays { get; internal set; }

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
