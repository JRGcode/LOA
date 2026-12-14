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
                else if (template?.OwnKills == true)
                {
                    // The game destroys beaten parties after this, sometimes naming an ally as the destroyer.
                    foreach (var id in contract.PartyIds.Where(opponents.Contains))
                    {
                        if (won)
                        {
                            _state.BeatenByPlayer.Add(id);
                        }
                        else
                        {
                            _state.BeatenByPlayer.Remove(id);
                        }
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

        internal static int RaidHeadcount(int ordinary, int tier)
        {
            var steps = System.Math.Max(0, tier - 1);
            return System.Math.Max(ordinary + steps * 16, 18 + steps * 18);
        }

        public void OnContractVillageLooted(string villageId, string? raiderId)
        {
            var contract = _state.Active.FirstOrDefault(c => c.TargetId == villageId && raiderId != null
                && c.PartyIds.Contains(raiderId) && Template(c.TemplateId)?.Type == ContractType.DefendRaid);
            if (contract != null)
            {
                Fail(contract, "the raiders finished looting the village");
            }
        }

        private int? PreviewContractPartySize(ContractTemplate template, int tier, string? targetId)
        {
            var ordinary = _spawner.PreviewSize(template.SpawnId, tier);
            if (template.Type != ContractType.DefendRaid || !(ordinary is int count))
            {
                return ordinary;
            }

            // Raiders at least match the village's defenders, so the village can't see them off on its own.
            var defenders = targetId != null && _world is IContractVillageRaids raids ? raids.VillageDefenders(targetId) : 0;
            return System.Math.Max(RaidHeadcount(count, tier), defenders);
        }

        /// <summary>True if the party's contract needs to know whether the player destroyed it.</summary>
        public bool TracksPlayerKill(string partyId) => _state.Active.Any(c => c.PartyIds.Contains(partyId)
            && Template(c.TemplateId) is { } template && (template.Type == ContractType.DefendRaid || template.OwnKills));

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
