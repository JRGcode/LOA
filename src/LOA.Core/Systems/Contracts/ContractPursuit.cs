using System;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Spawning;

namespace LOA.Systems.Contracts
{
    public sealed partial class ContractService
    {
        private const float PursuitContactDistance = 2.5f;

        public bool RunAction(string owner, string action)
        {
            if (!owner.StartsWith(SpawnOwnerPrefix, StringComparison.Ordinal)
                || _state.Find(owner.Substring(SpawnOwnerPrefix.Length)) is not ActiveContract contract
                || Template(contract.TemplateId) is not ContractTemplate template)
            {
                return false;
            }

            switch (action)
            {
                case "start_pursuit":
                    return StartPursuit(contract, template);
                case "fight_pursuit" when contract.Pursuit == PursuitStage.Confronting:
                    var hunter = Pursuer(contract, template);
                    if (hunter != null && _spawner.AttackPlayerNow(hunter.PartyId))
                    {
                        contract.Pursuit = PursuitStage.Fighting;
                        return true;
                    }

                    return false;
                case "collect_stop":
                    return CollectStop(contract, template);
                case "learn_villa_entrance" when template.Type == ContractType.VillageRescue:
                    return LearnVillaEntrance(contract);
                case "retry_stop":
                    return QueueScholarStop(contract, template, 0.25);
                default:
                    return false;
            }
        }

        private bool StartPursuit(ActiveContract contract, ContractTemplate template)
        {
            if (template.PursuitSpawnId == null || contract.Pursuit != PursuitStage.None
                || _world.PlayerPosition is not MapPoint near || _clock.Now >= contract.DueDay
                || _scripts?.Invoke(template.Id) is not { EventsEnabled: true, Events: not null } scripts
                || template.PursuitEventId == null || !scripts.Events.Exists(template.PursuitEventId))
            {
                return false;
            }

            var result = _spawner.Spawn(new SpawnRequest(template.PursuitSpawnId, contract.SpawnOwner)
            {
                Near = near,
                Behaviour = SpawnBehaviour.Hold,
                Tier = contract.Tier,
                ContractOpponent = true,
                FactionSettlementId = contract.TownId,
                LifetimeDays = contract.DueDay - _clock.Now + PartyExtraDays,
            });
            if (!result.Ok || result.Record == null)
            {
                return false;
            }

            contract.PartyIds.Add(result.Record.PartyId);
            contract.Pursuit = PursuitStage.Following;
            return true;
        }

        private SpawnRecord? Pursuer(ActiveContract contract, ContractTemplate template) =>
            _spawner.Registry.OwnedBy(contract.SpawnOwner)
                .FirstOrDefault(record => record.TemplateId == template.PursuitSpawnId && !record.Releasing);

        public void TickPursuits()
        {
            if (_world.PlayerPosition is not MapPoint player)
            {
                return;
            }

            foreach (var contract in _state.Active.Where(c => c.Pursuit != PursuitStage.None).ToList())
            {
                var template = Template(contract.TemplateId);
                var hunter = template == null ? null : Pursuer(contract, template);
                if (hunter == null || template == null || _world.PartyPosition(hunter.PartyId) is not MapPoint position)
                {
                    contract.Pursuit = PursuitStage.None;
                    continue;
                }

                if (contract.Pursuit == PursuitStage.Fighting)
                {
                    _spawner.EngagePlayer(hunter.PartyId);
                }
                else if (contract.Pursuit == PursuitStage.Following)
                {
                    if (position.DistanceTo(player) > PursuitContactDistance)
                    {
                        _spawner.FollowPlayerPosition(hunter.PartyId);
                    }
                    else if (ScheduleContractScene(contract, template.PursuitEventId))
                    {
                        _spawner.HoldPosition(hunter.PartyId);
                        contract.Pursuit = PursuitStage.Confronting;
                    }
                }
            }
        }
    }
}
