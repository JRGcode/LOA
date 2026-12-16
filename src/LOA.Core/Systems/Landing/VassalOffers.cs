using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;

namespace LOA.Systems.Landing
{
    /// <summary>A kingdom as the vassal offer sees it: who rules it, and how they stand with the player.</summary>
    public sealed class KingdomOption
    {
        public KingdomOption(string kingdomId, string rulerId, bool atWarWithPlayer, float rulerRelation)
        {
            KingdomId = kingdomId;
            RulerId = rulerId;
            AtWarWithPlayer = atWarWithPlayer;
            RulerRelation = rulerRelation;
        }

        public string KingdomId { get; }

        public string RulerId { get; }

        public bool AtWarWithPlayer { get; }

        public float RulerRelation { get; }
    }

    /// <summary>
    /// Batch 7 note 3: an adventurer company isn't offered vassalage the vanilla way (the lord dialogue and the courier's
    /// notice need ClanTierModel.VassalEligibleTier, which LOA holds back for adventurers). Instead, once the company is
    /// clan tier 3, has finished 100 contracts and holds more than 5,000 Prestige, a ruler now and then sends word in the
    /// loa:vassal_offer dilemma. The kingdom the company serves as a mercenary asks first; otherwise a kingdom at peace
    /// with the player whose ruler doesn't hate them. Declining puts the dilemma on its cooldown. Plain C#.
    /// </summary>
    public static class VassalOffers
    {
        public const string EventId = "loa:vassal_offer";

        /// <summary>The hero scope the dilemma names the ruler with.</summary>
        public const string RulerScope = "ruler";

        public const int ClanTierNeeded = 3;

        public const int ContractsNeeded = 100;

        /// <summary>The company needs more than this much Prestige.</summary>
        public const float PrestigeNeeded = 5000f;

        /// <summary>A ruler below this relation with the player sends no offer.</summary>
        public const float MinRulerRelation = -10f;

        /// <summary>The chance each day that a qualified company is sent an offer, so it comes some days after qualifying.</summary>
        public const float DailyChance = 0.05f;

        public static bool Qualified(int clanTier, int contractsDone, float prestige) =>
            clanTier >= ClanTierNeeded && contractsDone >= ContractsNeeded && prestige > PrestigeNeeded;

        /// <summary>A kingdom that may make the offer: not at war with the player, and its ruler at -10 relation or better.</summary>
        public static bool CanOffer(KingdomOption kingdom) =>
            kingdom != null && !kingdom.AtWarWithPlayer && kingdom.RulerRelation >= MinRulerRelation && !string.IsNullOrEmpty(kingdom.RulerId);

        /// <summary>
        /// The kingdom that makes the offer: the one the player serves as a mercenary, if it can, or else one of the
        /// others that can, at random. Null when none can.
        /// </summary>
        public static KingdomOption? Pick(IReadOnlyList<KingdomOption> kingdoms, string? employerId, IRandom random)
        {
            if (kingdoms == null || random == null)
            {
                return null;
            }

            var open = kingdoms.Where(CanOffer).ToList();
            if (employerId != null && open.FirstOrDefault(k => k.KingdomId == employerId) is KingdomOption employer)
            {
                return employer;
            }

            return open.Count == 0 ? null : open[random.Next(open.Count)];
        }
    }
}
