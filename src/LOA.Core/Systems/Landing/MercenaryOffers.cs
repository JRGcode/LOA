using System;

namespace LOA.Systems.Landing
{
    /// <summary>
    /// Batch 4 note 5: when an adventurer company may be offered mercenary service. Vanilla offers it as soon as the clan
    /// reaches the mercenary tier (tier 1), which comes far too early for an adventurer. LOA holds the offers back until
    /// the company has finished 50 contracts or holds more than 10,000 Prestige. Plain C#; LoaClanTierModel applies it.
    /// </summary>
    public static class MercenaryOffers
    {
        /// <summary>Contracts finished with a success before kingdoms take notice.</summary>
        public const int ContractsNeeded = 50;

        /// <summary>Prestige the company must hold more than before kingdoms take notice.</summary>
        public const float PrestigeNeeded = 10000f;

        /// <summary>A tier no clan reaches, so vanilla's "tier == eligible tier" check never passes.</summary>
        public const int NeverTier = 99;

        /// <summary>True when the company's name is big enough for kingdoms to offer it mercenary service.</summary>
        public static bool Qualified(int contractsSucceeded, float prestige) => contractsSucceeded >= ContractsNeeded || prestige > PrestigeNeeded;

        /// <summary>
        /// The mercenary tier the game should see. Not an adventurer (landed, or the switch off): the base model's tier.
        /// An adventurer not yet qualified: a tier no clan reaches. A qualified adventurer: the clan's own tier when it is
        /// at or above the base tier, because vanilla's daily offer check asks for the clan's tier to equal it exactly,
        /// which would otherwise leave a company past tier 1 with no offers at all.
        /// </summary>
        public static int EligibleTier(bool adventurer, bool qualified, int baseTier, int clanTier)
        {
            if (!adventurer)
            {
                return baseTier;
            }

            return qualified ? Math.Max(baseTier, clanTier) : NeverTier;
        }
    }
}
