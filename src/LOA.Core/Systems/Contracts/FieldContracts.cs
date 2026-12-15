using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Systems.Contracts
{
    public sealed partial class ContractService
    {
        private IContractFieldTargets? FieldWorld => _world as IContractFieldTargets;

        private static bool IsFieldWork(ContractType type) =>
            type == ContractType.PrisonBreak || type == ContractType.VillageRescue || type == ContractType.PirateBounty || type == ContractType.PartyBounty;

        private static bool IsBounty(ContractType? type) => type == ContractType.PirateBounty || type == ContractType.PartyBounty;

        public bool NeedsBoat(ContractTemplate template) =>
            template.Type == ContractType.PirateBounty && FieldWorld?.HasBoat != true;

        private string? PickPirate(string townId, ContractType type = ContractType.PirateBounty, int tier = 1)
        {
            var excluded = _state.Active.Where(c => IsBounty(Template(c.TemplateId)?.Type)).Select(c => c.TargetId)
                .Concat(_state.Offers.Where(o => IsBounty(Template(o.TemplateId)?.Type)).Select(o => o.TargetId)).ToList();
            return type == ContractType.PartyBounty ? FieldWorld?.BountyPartyNear(townId, tier, excluded) : FieldWorld?.PirateNear(townId, excluded);
        }

        private string? PickBreakoutKeep(string townId, int tier)
        {
            var keeps = FieldWorld?.CaptivesNear(townId).Where(c => CaptiveAvailable(c.Prisoner)).Select(c => c.Keep).Distinct().ToList();
            return keeps == null ? null : PickByDistance(keeps, tier);
        }

        private bool CaptiveAvailable(string prisoner) => _state.Active.All(c => c.FieldObjective != prisoner);

        public ActiveContract? VillageRescueAt(string village) => _state.Active.FirstOrDefault(c => c.TargetId == village
            && c.Defeated == 1 && _clock.Now < c.DueDay && Template(c.TemplateId)?.Type == ContractType.VillageRescue);

        public void CompleteVilla(string contractId, bool won)
        {
            var contract = _state.Find(contractId);
            if (contract != null && Template(contract.TemplateId)?.Type == ContractType.VillageRescue)
            {
                if (won)
                {
                    FinishFieldObjective(contract, "freed the hostage in the villa");
                }
                else
                {
                    Fail(contract, "the company left the villa without freeing the hostage");
                }
            }
        }

        /// <summary>
        /// The captive a breakout from this keep is for. Not rolled, so the board names the one the contract takes.
        /// </summary>
        public string? PrisonerFor(string townId, string keepId) =>
            FieldWorld?.CaptivesNear(townId).Where(c => c.Keep == keepId && CaptiveAvailable(c.Prisoner))
                .Select(c => c.Prisoner).OrderBy(id => id, System.StringComparer.Ordinal).FirstOrDefault();

        private string? PrepareFieldObjective(ContractTemplate template, string townId, string target)
        {
            switch (template.Type)
            {
                case ContractType.PrisonBreak:
                    return PrisonerFor(townId, target);
                case ContractType.VillageRescue:
                    return FieldWorld?.VillaTutorialAvailable == true && _state.Active.All(c => c.FieldObjective != target) ? target : null;
                case ContractType.PirateBounty:
                    return FieldWorld?.CanHuntPirate(target) == true && _state.Active.All(c => c.TargetId != target) ? target : null;
                case ContractType.PartyBounty:
                    return FieldWorld?.CanHuntParty(target) == true && _state.Active.All(c => c.TargetId != target) ? target : null;
                default:
                    return null;
            }
        }

        private bool FieldObjectiveAvailable(ActiveContract contract, ContractTemplate template) => template.Type switch
        {
            ContractType.PrisonBreak => contract.FieldObjective != null && FieldWorld?.CaptiveHeld(contract.TargetId, contract.FieldObjective) == true,
            ContractType.VillageRescue => FieldWorld?.VillaTutorialAvailable == true,
            ContractType.PirateBounty => FieldWorld?.CanHuntPirate(contract.TargetId) == true,
            ContractType.PartyBounty => FieldWorld?.CanHuntParty(contract.TargetId) == true,
            _ => true,
        };

        private bool LearnVillaEntrance(ActiveContract contract)
        {
            if (contract.FieldObjective == null || contract.Defeated != 0
                || (_world as IContractCultureRoutes)?.PlayerSettlementId != contract.TargetId)
            {
                return false;
            }

            contract.Defeated = 1;
            _journal.Progress(contract);
            return true;
        }

        private bool QueueVillageClue(ActiveContract contract, ContractTemplate template) =>
            ScheduleContractScene(contract, template.StopEventId, contract.TargetId);

        public bool HasBreakoutContract(string prisoner) =>
            _state.Active.Any(c => c.FieldObjective == prisoner && Template(c.TemplateId)?.Type == ContractType.PrisonBreak);

        public void OnBreakoutReleased(string prisoner, bool nativeEscape)
        {
            var contract = _state.Active.FirstOrDefault(c => c.FieldObjective == prisoner
                && Template(c.TemplateId)?.Type == ContractType.PrisonBreak);
            if (contract == null)
            {
                return;
            }

            if (nativeEscape)
            {
                FinishFieldObjective(contract, "freed the prisoner in a prison break");
            }
            else
            {
                Cancel(contract, "the prisoner was released by other means");
            }
        }

        public void OnPirateDefeated(string partyId)
        {
            var contract = _state.Active.FirstOrDefault(c => c.TargetId == partyId && IsBounty(Template(c.TemplateId)?.Type));
            if (contract != null)
            {
                FinishFieldObjective(contract, Template(contract.TemplateId)?.Type == ContractType.PartyBounty ? "defeated the outlaw party" : "defeated the pirate crew");
            }
        }

        private void FinishFieldObjective(ActiveContract contract, string outcome)
        {
            if (_clock.Now >= contract.DueDay)
            {
                Fail(contract, "time ran out");
                return;
            }

            contract.Defeated = contract.Parties;
            _journal.Progress(contract);
            Succeed(contract, outcome);
        }

        /// <summary>The game's items, for tiers with gear. Null without the game.</summary>
        public LOA.Systems.Rewards.IGearWorld? Gear { get; set; }

        private void GrantTierGear(ActiveContract contract)
        {
            var tier = Template(contract.TemplateId)?.Tier(contract.Tier)?.GearTier ?? 0;
            if (tier > 0 && Gear != null && LOA.Systems.Rewards.GearSlots.RollAny(Gear, _random, tier) is string item)
            {
                Gear.GiveItem(item, 1);
            }
        }

        private void GrantTierArtifact(ActiveContract contract)
        {
            var tier = Template(contract.TemplateId)?.Tier(contract.Tier);
            if (tier == null || tier.ArtifactChance <= 0f || _scripts?.Invoke(contract.TemplateId)?.Artifacts is not { Enabled: true } artifacts
                || _random.NextFloat() >= tier.ArtifactChance)
            {
                return;
            }

            artifacts.GrantRandom(tier.FamedChance, tier.MasterworkChance, _journal.Title(contract));
        }
    }
}
