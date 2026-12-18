using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Systems.Contracts
{
    /// <summary>The game behind trade profit runs, army scouting, disguised contacts and house jobs.</summary>
    public interface IContractQuietWork
    {
        /// <summary>Lords who lead a party of a kingdom at war with the town's owner, nearest first.</summary>
        IReadOnlyList<string> ArmyLeaders(string townId);

        /// <summary>The lord leads a party of a kingdom at war with the town's owner.</summary>
        bool IsArmyLeader(string townId, string heroId);

        /// <summary>The lord's party is on the map, outside any settlement, and within the player's sight.</summary>
        bool PlayerShadows(string heroId);

        /// <summary>The game can run disguised visits here: its record of contacts can be read.</summary>
        bool DisguiseAvailable { get; }

        /// <summary>The player has set up a contact in the town, the game's own way.</summary>
        bool ContactSet(string townId);

        /// <summary>The town has a house that can be reserved for a job.</summary>
        bool HouseFree(string townId);

        /// <summary>Reserves a free house in the town for the giver's job. Returns its location id, or null if none is free.</summary>
        string? ReserveHouse(string townId, string giverId);

        /// <summary>Gives the house back to the town and sends its occupant away.</summary>
        void ReleaseHouse(string townId, string houseId);
    }

    /// <summary>
    /// Trade profit runs, army scouting, disguised contacts, house jobs and quiet hideout clearings. Each keeps its
    /// progress in the contract's own saved fields: profit and hours in <see cref="ActiveContract.Defeated"/>, the
    /// reserved house in <see cref="ActiveContract.Extra"/> after <see cref="HousePrefix"/>.
    /// </summary>
    public sealed partial class ContractService
    {
        /// <summary>The prefix of a house job's <see cref="ActiveContract.Extra"/>, before the house's location id.</summary>
        public const string HousePrefix = "house:";

        private IContractQuietWork? QuietWork => _world as IContractQuietWork;

        /// <summary>True when a contract's extra names a reserved house, not an escorted person or a war.</summary>
        public static bool IsHouseExtra(string? extra) => extra != null && extra.StartsWith(HousePrefix, StringComparison.Ordinal);

        /// <summary>The reserved house's location id of a house job, or null.</summary>
        public static string? HouseOf(ActiveContract contract) =>
            IsHouseExtra(contract.Extra) ? contract.Extra!.Substring(HousePrefix.Length) : null;

        /// <summary>The player made trading profit. Trade profit runs count it, and succeed once they have enough.</summary>
        public int OnTradeProfit(int profit)
        {
            if (profit <= 0)
            {
                return 0;
            }

            var counted = 0;
            foreach (var contract in _state.Active.Where(c => Template(c.TemplateId)?.Type == ContractType.TradeProfit).ToList())
            {
                contract.Defeated = Math.Min(contract.Parties, contract.Defeated + profit);
                _journal.Progress(contract);
                counted++;
                if (contract.Defeated >= contract.Parties)
                {
                    Succeed(contract, "the trading profit was made");
                }
            }

            return counted;
        }

        /// <summary>
        /// Run every hour. A scouting contract counts an hour while its lord's party is in sight, succeeds once it has
        /// enough, and is called off when the lord no longer leads a party at war with the giver's town.
        /// </summary>
        public void OnScoutHour()
        {
            var world = QuietWork;
            if (world == null)
            {
                return;
            }

            foreach (var contract in _state.Active.Where(c => Template(c.TemplateId)?.Type == ContractType.ScoutArmy).ToList())
            {
                if (!_world.HeroAlive(contract.TargetId) || !world.IsArmyLeader(contract.TownId, contract.TargetId))
                {
                    Cancel(contract, "the army broke up or made peace");
                    continue;
                }

                if (!world.PlayerShadows(contract.TargetId))
                {
                    continue;
                }

                contract.Defeated++;
                _journal.Progress(contract);
                if (contract.Defeated >= contract.Parties)
                {
                    Succeed(contract, "the army was shadowed long enough");
                }
            }
        }

        /// <summary>The player fought the parties of these lords: a scouting contract on any of them was caught out, and fails.</summary>
        public int OnFoughtLords(IEnumerable<string> heroIds)
        {
            var fought = new HashSet<string>(heroIds, StringComparer.Ordinal);
            var failed = 0;
            foreach (var contract in _state.Active.Where(c => fought.Contains(c.TargetId) && Template(c.TemplateId)?.Type == ContractType.ScoutArmy).ToList())
            {
                Fail(contract, "the scouts were caught and fought");
                failed++;
            }

            return failed;
        }

        /// <summary>The disguised contract open for the town the player is in, or null.</summary>
        public ActiveContract? DisguiseAt(string townId) =>
            _state.Active.FirstOrDefault(c => c.TargetId == townId && Template(c.TemplateId)?.Type == ContractType.Disguise);

        /// <summary>A disguised visit ended. Each disguised contract whose town now has the player's contact succeeds.</summary>
        public int OnDisguiseOver()
        {
            var world = QuietWork;
            if (world == null)
            {
                return 0;
            }

            var done = 0;
            foreach (var contract in _state.Active.Where(c => Template(c.TemplateId)?.Type == ContractType.Disguise && world.ContactSet(c.TargetId)).ToList())
            {
                contract.Defeated = contract.Parties;
                _journal.Progress(contract);
                Succeed(contract, "the contact was set up");
                done++;
            }

            return done;
        }

        /// <summary>The house jobs waiting in a town, with their reserved houses, so the occupant can be placed.</summary>
        public IReadOnlyList<(ActiveContract Contract, string House)> HouseJobsIn(string townId) =>
            _state.Active.Where(c => c.TargetId == townId && Template(c.TemplateId)?.Type == ContractType.HouseJob && HouseOf(c) != null)
                .Select(c => (c, HouseOf(c)!)).ToList();

        /// <summary>The house job running in this town's house, visited or not, or null: its occupant has the job's lines.</summary>
        public ActiveContract? HouseJobIn(string townId, string houseId) =>
            _state.Active.FirstOrDefault(c => c.TargetId == townId && HouseOf(c) == houseId
                && Template(c.TemplateId)?.Type == ContractType.HouseJob);

        /// <summary>The house job in this town's house that hasn't been settled yet, or null.</summary>
        public ActiveContract? HouseJobWaiting(string townId, string houseId) =>
            _state.Active.FirstOrDefault(c => c.TargetId == townId && HouseOf(c) == houseId && c.Defeated == 0
                && Template(c.TemplateId)?.Type == ContractType.HouseJob);

        /// <summary>
        /// The player went into a house in the town. A house job reserved there queues its scene event; the event's
        /// end_contract settles it. A visit already counted whose scene is no longer queued (lost before this version,
        /// or dropped) queues it again. Returns true when an event was queued.
        /// </summary>
        public bool OnHouseVisited(string townId, string houseId)
        {
            var contract = HouseJobIn(townId, houseId);
            var template = contract == null ? null : Template(contract.TemplateId);
            if (contract == null || template?.StopEventId == null)
            {
                return false;
            }

            if (contract.Defeated > 0 && _scripts?.Invoke(contract.TemplateId)?.Events?.IsQueued(template.StopEventId, contract.SpawnOwner) != false)
            {
                return false;
            }

            if (!ScheduleContractScene(contract, template.StopEventId))
            {
                return false;
            }

            contract.Defeated = 1;
            return true;
        }

        /// <summary>Reserves the house for a house job when it is taken. False when no house is free.</summary>
        private bool ReserveHouse(ActiveContract contract)
        {
            var house = QuietWork?.ReserveHouse(contract.TargetId, contract.GiverId);
            if (house == null || !ContractState.IsSaveableId(HousePrefix + house))
            {
                return false;
            }

            contract.Extra = HousePrefix + house;
            return true;
        }

        /// <summary>Whether a new contract of a quiet type can go on the board for this offer.</summary>
        private bool QuietOfferable(ContractTemplate template, string townId, string targetId)
        {
            switch (template.Type)
            {
                case ContractType.ScoutArmy:
                    return QuietWork?.IsArmyLeader(townId, targetId) == true
                        && _state.Active.All(c => c.TargetId != targetId || Template(c.TemplateId)?.Type != ContractType.ScoutArmy);
                case ContractType.Disguise:
                    return QuietWork is { DisguiseAvailable: true } world && !world.ContactSet(targetId)
                        && _state.Active.All(c => c.TargetId != targetId || Template(c.TemplateId)?.Type != ContractType.Disguise);
                case ContractType.HouseJob:
                    return QuietWork?.HouseFree(townId) == true
                        && _state.Active.All(c => c.TargetId != townId || Template(c.TemplateId)?.Type != ContractType.HouseJob);
                default:
                    return true;
            }
        }

        /// <summary>A scouting target near the town, nearer for low tiers. Null when no enemy lord leads a party.</summary>
        private string? PickArmy(string townId, int tier)
        {
            var leaders = QuietWork?.ArmyLeaders(townId).Where(ContractState.IsSaveableId).Take(NearbyLordCount).ToList();
            return leaders == null || leaders.Count == 0 ? null : PickByDistance(leaders, tier);
        }
    }
}
