using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Systems.Contracts
{
    public sealed partial class ContractService
    {
        public void OnBattleResult(IReadOnlyCollection<string> opponents, bool won)
        {
            foreach (var contract in _state.Active.Where(c => c.PartyIds.Any(opponents.Contains)).ToList())
            {
                var template = Template(contract.TemplateId);
                if (template?.Type == ContractType.DefendRaid)
                {
                    if (won)
                    {
                        WinRaid(contract);
                    }
                    else
                    {
                        Fail(contract, "the company was defeated by the raiders");
                    }
                }
                else if (template?.PursuitSpawnId != null && Pursuer(contract, template) is { } hunter
                    && opponents.Contains(hunter.PartyId))
                {
                    if (won)
                    {
                        contract.Pursuit = PursuitStage.None;
                        _spawner.ReleaseParty(hunter.PartyId);
                    }
                    else
                    {
                        Fail(contract, "the company was defeated by the bounty hunters");
                    }
                }
            }
        }

        public bool IsVillageRaider(string partyId) => _state.Active.Any(c => c.PartyIds.Contains(partyId)
            && Template(c.TemplateId)?.Type == ContractType.DefendRaid);

        private void WinRaid(ActiveContract contract)
        {
            contract.Defeated = contract.Parties;
            _journal.Progress(contract);
            Succeed(contract, "the village was defended");
        }

        private void CloseRaid(ActiveContract contract, bool looted)
        {
            if (Template(contract.TemplateId)?.Type == ContractType.DefendRaid && _world is IContractVillageRaids raids)
            {
                raids.EndRaid(contract.TargetId, contract.PartyIds.FirstOrDefault(), looted);
            }
        }
    }
}
