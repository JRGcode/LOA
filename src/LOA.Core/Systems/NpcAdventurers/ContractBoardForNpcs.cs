using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Systems.Contracts;

namespace LOA.Systems.NpcAdventurers
{
    /// <summary>
    /// The player's contract board as NPC companies see it (C25): the same offers, priced without the player's own
    /// bonuses, and marked when the player has seen them. Taking one removes it from the board, so the player can't.
    /// </summary>
    public sealed class ContractBoardForNpcs : INpcBoard
    {
        private readonly ContractService _contracts;
        private readonly Func<ContractOffer, string>? _name;

        /// <param name="name">The offer's title for messages, or null to use its template id.</param>
        public ContractBoardForNpcs(ContractService contracts, Func<ContractOffer, string>? name = null)
        {
            _contracts = contracts ?? throw new ArgumentNullException(nameof(contracts));
            _name = name;
        }

        public IReadOnlyList<NpcOffer> Offers() =>
            _contracts.PostedOffers().Select(ToNpc).Where(o => o != null).Select(o => o!).ToList();

        public NpcOffer? Take(string offerId)
        {
            var offer = _contracts.State.FindOffer(offerId);
            var npc = offer == null ? null : ToNpc(offer);
            return npc != null && _contracts.TakeByRival(offerId) ? npc : null;
        }

        private NpcOffer? ToNpc(ContractOffer offer)
        {
            var terms = _contracts.BaseTerms(offer);
            if (terms == null)
            {
                return null;
            }

            string name;
            try
            {
                name = _name?.Invoke(offer) ?? offer.TemplateId;
            }
            catch (Exception)
            {
                name = offer.TemplateId;
            }

            return new NpcOffer(offer.Id, offer.TownId, offer.TemplateId, offer.Tier, terms.Value.Gold, terms.Value.Prestige, terms.Value.EnemyMen,
                _contracts.State.WasSeen(offer.Id), name);
        }
    }
}
