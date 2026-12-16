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

        /// <summary>Clear a bandit hideout near the town. Content writes clear_hideout. The hideout is shown on the map when it is taken.</summary>
        Hideout,

        /// <summary>
        /// Mercenary work for the town's faction against a kingdom it is at war with: capture its lords, beat its
        /// parties or raid its villages, as the contract's goal says. Content writes war.
        /// </summary>
        War,

        /// <summary>Carry a sealed package to a town of the same faction, anywhere in its lands. Content writes transport.</summary>
        Transport,

        /// <summary>
        /// A person joins the player's party and must be brought to a town of the same faction. They can't die and
        /// heal after each battle. Content writes escort_person.
        /// </summary>
        Vip,

        /// <summary>
        /// A job done at a settlement and resolved by a dilemma. Its OnAccept queues the dilemma
        /// event, and the event's end_contract effect wins or loses it. Content writes task.
        /// </summary>
        Task,
        DefendRaid,
        ScholarTour,
        PrisonBreak,
        VillageRescue,
        PirateBounty,

        /// <summary>
        /// A bounty on a bandit or deserter party that is already on the map near the town, found and defeated in the field.
        /// No party is spawned. Content writes party_bounty.
        /// </summary>
        PartyBounty,

        /// <summary>Win the tournament running in the giver's town or one nearby. Content writes win_tournament.</summary>
        Tournament,

        /// <summary>Win a board game in the town's tavern or keep. Content writes win_board_game.</summary>
        BoardGame,

        /// <summary>Take a town alley from its gang, the game's own way. Content writes take_alley.</summary>
        TakeAlley,

        /// <summary>Forge a weapon to order and hand it over in town. Content writes smith_weapon.</summary>
        Smith,

        /// <summary>Make a set amount of trading profit before the deadline, anywhere. Content writes trade_profit.</summary>
        TradeProfit,

        /// <summary>
        /// Shadow a lord's party at war with the giver's kingdom, keeping it in sight for a set number of hours.
        /// Fighting that party fails it. Content writes scout_army.
        /// </summary>
        ScoutArmy,

        /// <summary>Slip into a nearby town in disguise and set up a contact there, the game's own way. Content writes disguise_contact.</summary>
        Disguise,

        /// <summary>
        /// A town house is reserved for the job. Going inside queues the contract's scene event, which settles it.
        /// Content writes house_job.
        /// </summary>
        HouseJob,
    }

    /// <summary>What a war contract counts.</summary>
    public enum WarGoal
    {
        /// <summary>Lords of the enemy kingdom the player's party takes prisoner.</summary>
        CaptureLords,

        /// <summary>Field battles the player's side wins against the enemy kingdom.</summary>
        WinBattles,

        /// <summary>Villages of the enemy kingdom the player raids to the end.</summary>
        RaidVillages,

        /// <summary>
        /// War score against the enemy kingdom (batch 2 note 12): every deed counts, a captured lord for 3, a field battle won
        /// for 2 and a raided village for 1. Score contracts are never posted on a board; a clan leader offers them by letter.
        /// </summary>
        Score,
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

        /// <summary>
        /// Batch 3: the town's underworld, for criminal work. Gang leaders, and notables of bad character (devious or
        /// cruel: Honor or Mercy below 0). Their power sets the pay, as for any notable.
        /// </summary>
        Criminal = 4,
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

        /// <summary>An infested bandit hideout near the town. Implied by the clear_hideout type.</summary>
        Hideout,

        /// <summary>A kingdom at war with the town's faction. Implied by the war type. The target id is the kingdom's id.</summary>
        Faction,

        /// <summary>Another town of the town's faction, anywhere in its lands. Implied by transport and escort_person.</summary>
        FactionTown,

        /// <summary>A nearby friendly castle that can be visited.</summary>
        Castle,
        PirateParty,

        /// <summary>The giver's town or one nearby that is holding a tournament.</summary>
        TournamentTown,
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
        public float ArtifactChance { get; internal set; }
        public float FamedChance { get; internal set; }
        public float MasterworkChance { get; internal set; }

        public string? RewardTableId { get; internal set; }

        /// <summary>The tier of the random piece of equipment given on success, 1 to 6, or 0 for none.</summary>
        public int GearTier { get; internal set; }

        /// <summary>Clan renown on success. Content sets it with renownGain; left out, <see cref="DefaultRenownGain"/>.</summary>
        public int RenownGain { get; internal set; }

        /// <summary>Renown a tier pays when its content doesn't say: nothing below 3 stars, then 5, 10 and 15.</summary>
        public static int DefaultRenownGain(int level) => level >= 3 ? 5 * (level - 2) : 0;

        /// <summary>
        /// A roll for the contract's size: the party count (deeds for a war contract), the amount for a delivery, or 1 for
        /// a single job such as an escort or missive.
        /// </summary>
        internal int Size(ContractType type, IRandom random) =>
            ContractTemplate.UsesAmount(type) ? Amount
            : type == ContractType.ScholarTour ? 3
            : type == ContractType.Smith ? random.Next(1, LOA.Systems.Contracts.SmithOrder.Kinds.Count + 1)
            : type == ContractType.VillageRescue ? 2
            : ContractTemplate.IsSingleJob(type) ? 1
            : random.Next(MinParties, MaxParties + 1);
    }

    /// <summary>
    /// A contract the town board can offer: its type, its texts, how often it comes up and its tiers.
    /// Design: "Quests and story", Contracts.
    /// </summary>
    public sealed class ContractTemplate : ISettingTagged
    {
        public const int MaxTierLevel = 5;
        public const int MaxParties = 6;

        /// <summary>The most war score a score contract's tier can ask for (batch 2 note 12); parties caps every other kind at 6.</summary>
        public const int MaxScore = 40;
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
            OnAccept = Array.Empty<IEffect>();
            OnSuccess = Array.Empty<IEffect>();
            OnFail = Array.Empty<IEffect>();
            OnExceptional = Array.Empty<IEffect>();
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

        /// <summary>Effects run once after the contract has been accepted.</summary>
        public IReadOnlyList<IEffect> OnAccept { get; internal set; }

        public IReadOnlyList<ScriptReference> References { get; internal set; } = Array.Empty<ScriptReference>();

        /// <summary>What doing it does for the town, for the offer's tooltip, a localizable string. Null: nothing shown.</summary>
        public string? Outcome { get; internal set; }

        /// <summary>Who may give it. Notables by default.</summary>
        public ContractGivers Givers { get; internal set; }

        /// <summary>What it is about. A village by default.</summary>
        public ContractTarget Target { get; internal set; }

        /// <summary>Lets caravan, escort and transport work choose longer land routes across friendly borders.</summary>
        public bool LongRoutes { get; internal set; }

        /// <summary>For beat_parties: only bands the player beats count. One beaten by anyone else ends the contract.</summary>
        public bool OwnKills { get; internal set; }

        /// <summary>For a delivery, the game item id to bring, without the "item:" prefix.</summary>
        public string? ItemId { get; internal set; }

        /// <summary>
        /// The sprite of its map icon (C09), e.g. "General\\Icons\\Food", or null for its type's default. Drawn only
        /// when its <see cref="MapArt"/> PNG is missing.
        /// </summary>
        public string? Icon { get; internal set; }

        /// <summary>
        /// The PNG of its map icon's work symbol, a path under the Modules folder without ".png", such as
        /// "LOA/LoaArt/contracts/bounty_hunt", or null for its type's default.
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
                case ContractType.Missive:
                case ContractType.ScholarTour: return "LOA/LoaArt/contracts/missive";
                case ContractType.Transport: return "LOA/LoaArt/contracts/delivery";
                case ContractType.Vip: return "LOA/LoaArt/contracts/escort";
                case ContractType.Task:
                case ContractType.BoardGame:
                case ContractType.Disguise:
                case ContractType.HouseJob:
                case ContractType.Smith: return "LOA/LoaArt/contracts/task";
                case ContractType.TradeProfit: return "LOA/LoaArt/contracts/delivery";
                case ContractType.ScoutArmy: return "LOA/LoaArt/contracts/missive";
                default: return "LOA/LoaArt/contracts/fight";
            }
        }

        /// <summary>True for types whose tiers take neither parties nor an amount: the job is done once.</summary>
        public static bool IsSingleJob(ContractType type) =>
            type == ContractType.Escort || type == ContractType.Missive || type == ContractType.Hideout
            || type == ContractType.Transport || type == ContractType.Vip || type == ContractType.Task || type == ContractType.ScholarTour || type == ContractType.DefendRaid
            || type == ContractType.PrisonBreak || type == ContractType.VillageRescue || type == ContractType.PirateBounty || type == ContractType.PartyBounty || type == ContractType.Tournament
            || type == ContractType.BoardGame || type == ContractType.TakeAlley || type == ContractType.Smith
            || type == ContractType.Disguise || type == ContractType.HouseJob;

        /// <summary>True for types whose tiers set an amount: goods for a delivery, denars of profit, or hours of scouting.</summary>
        public static bool UsesAmount(ContractType type) =>
            type == ContractType.Deliver || type == ContractType.TradeProfit || type == ContractType.ScoutArmy;

        /// <summary>True for types that take no spawn: their foes are the game's own, or there are none.</summary>
        public static bool TakesNoSpawn(ContractType type) =>
            type == ContractType.Deliver || type == ContractType.Missive || type == ContractType.Hideout
            || type == ContractType.War || type == ContractType.Transport || type == ContractType.Vip || type == ContractType.Task || type == ContractType.ScholarTour
            || type == ContractType.PrisonBreak || type == ContractType.VillageRescue || type == ContractType.PirateBounty || type == ContractType.PartyBounty || type == ContractType.Tournament
            || type == ContractType.BoardGame || type == ContractType.TakeAlley || type == ContractType.Smith
            || type == ContractType.TradeProfit || type == ContractType.ScoutArmy || type == ContractType.Disguise || type == ContractType.HouseJob;

        /// <summary>
        /// For a clear_hideout contract: true when it pays half again only for a quiet night approach (the game's
        /// ambush at the hideout), not for a direct assault or a fast clearing.
        /// </summary>
        public bool Quiet { get; internal set; }

        /// <summary>A transport's trade goods, without the "item:" prefix. One is picked and put in the player's inventory.</summary>
        public IReadOnlyList<string> Cargo { get; internal set; } = System.Array.Empty<string>();

        /// <summary>Units of the cargo for each tier level.</summary>
        public int CargoAmount { get; internal set; }

        /// <summary>For a war contract, what it counts.</summary>
        public WarGoal Goal { get; internal set; }

        /// <summary>The highest tier level it has, for its map icon's stars. 0 with no tiers.</summary>
        public int TopTier => Tiers.Count == 0 ? 0 : Tiers.Max(t => t.Level);

        /// <summary>The map icon to show: <see cref="Icon"/>, or the type's default.</summary>
        public string MapIcon => Icon ?? DefaultIcon(Type);

        /// <summary>The fallback map sprite of a contract type, drawn when its PNG is missing.</summary>
        public static string DefaultIcon(ContractType type)
        {
            switch (type)
            {
                case ContractType.Deliver:
                case ContractType.TradeProfit: return "General\\Icons\\Coin@2x";
                case ContractType.Escort: return "General\\TroopTypeIcons\\icon_troop_type_cavalry";
                case ContractType.Transport:
                case ContractType.Vip:
                case ContractType.Task:
                case ContractType.ScoutArmy:
                case ContractType.Disguise:
                case ContractType.HouseJob:
                case ContractType.Missive: return "General\\Icons\\quest_target_icon";
                default: return "General\\TroopTypeIcons\\icon_troop_type_infantry";
            }
        }

        /// <summary>True for types whose main spawn must be beaten to win: beat_parties.</summary>
        public bool BeatsParties => Type == ContractType.BeatParties || Type == ContractType.DefendRaid;

        /// <summary>True for types that spawn main parties when taken: beat_parties and escort.</summary>
        public bool SpawnsParties => BeatsParties || Type == ContractType.Escort;

        /// <summary>
        /// C10: a spawn template that may waylay the player while the contract runs, or null. It never counts towards
        /// success. Each day without a live ambush party, <see cref="AmbushChance"/> is rolled.
        /// </summary>
        public string? AmbushSpawnId { get; internal set; }
        public string? PursuitSpawnId { get; internal set; }
        public string? PursuitEventId { get; internal set; }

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

        public IReadOnlyList<IEffect> OnExceptional { get; internal set; }

        public string? StopEventId { get; internal set; }

        /// <summary>A tour's own journal task, with {FIRST}, {SECOND}, {THIRD}, {TOWN} and {GIVER}; null for the scholar's keepsake wording.</summary>
        public string? TourTask { get; internal set; }

        /// <summary>A tour's own progress name in the journal; null for "Keepsakes collected".</summary>
        public string? TourProgress { get; internal set; }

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
