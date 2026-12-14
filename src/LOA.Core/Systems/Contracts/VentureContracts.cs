using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Systems.Contracts
{
    /// <summary>The game behind smithing orders and alley contracts.</summary>
    public interface IContractVentures
    {
        /// <summary>The party carries a weapon the player forged of that kind and at least that tier (1 to 6).</summary>
        bool HasForgedWeapon(string kind, int minTier);

        /// <summary>Hands over the least valuable such weapon. False if there is none.</summary>
        bool TakeForgedWeapon(string kind, int minTier);

        /// <summary>A gang holds an alley in the town and the player owns none there.</summary>
        bool AlleyForTaking(string townId);
    }

    /// <summary>
    /// What a smithing order asks for. The weapon is rolled with the offer and kept as its party count (1 to the number
    /// of kinds), so it needs no save data of its own; the tier rises with the contract's tier.
    /// </summary>
    public static class SmithOrder
    {
        public static IReadOnlyList<string> Kinds { get; } = new[] { "sword", "great_sword", "axe", "polearm" };

        public static string Kind(int parties) => Kinds[Math.Max(1, Math.Min(parties, Kinds.Count)) - 1];

        public static int MinTier(int level) => Math.Min(6, level + 1);
    }

    public sealed partial class ContractService
    {
        private IContractVentures? Ventures => _world as IContractVentures;

        /// <summary>The player's active smithing orders handed over in this town.</summary>
        public IReadOnlyList<ActiveContract> SmithOrdersIn(string townId) =>
            _state.Active.Where(c => c.TownId == townId && Template(c.TemplateId)?.Type == ContractType.Smith).ToList();

        public bool CanHandOverSmithOrder(ActiveContract contract) =>
            Ventures?.HasForgedWeapon(SmithOrder.Kind(contract.Parties), SmithOrder.MinTier(contract.Tier)) == true;

        /// <summary>Takes the forged weapon and succeeds. The caller checks the player is in the town. Null on success.</summary>
        public string? HandOverSmithOrder(string contractId)
        {
            var contract = _state.Find(contractId);
            if (contract == null || Template(contract.TemplateId)?.Type != ContractType.Smith)
            {
                return $"{contractId} is not a smithing order";
            }

            if (Ventures?.TakeForgedWeapon(SmithOrder.Kind(contract.Parties), SmithOrder.MinTier(contract.Tier)) != true)
            {
                return "the party carries no weapon that meets the order";
            }

            contract.Defeated = 1;
            Succeed(contract, "the weapon was handed over");
            return null;
        }

        /// <summary>A tavern or keep board game ended. The first decided game in the town settles its contracts.</summary>
        public void OnBoardGameOver(string townId, bool playerWon)
        {
            foreach (var contract in _state.Active.Where(c => c.TargetId == townId && Template(c.TemplateId)?.Type == ContractType.BoardGame).ToList())
            {
                if (playerWon)
                {
                    Succeed(contract, "the player won the game");
                }
                else
                {
                    Fail(contract, "the player lost the game");
                }
            }
        }

        /// <summary>The player took an alley: contracts for one in that town succeed.</summary>
        public void OnAlleyTaken(string townId)
        {
            foreach (var contract in _state.Active.Where(c => c.TargetId == townId && Template(c.TemplateId)?.Type == ContractType.TakeAlley).ToList())
            {
                Succeed(contract, "the alley was taken");
            }
        }
    }
}
