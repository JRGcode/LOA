using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Systems.Contracts
{
    /// <summary>One map icon: a town with work on offer, and the sprite for the kind of work.</summary>
    public sealed class ContractMarker
    {
        public ContractMarker(string townId, string offerId, string templateId, string sprite, string? art = null, int tier = 0, int count = 1)
        {
            Count = Math.Max(1, count);
            TownId = townId;
            OfferId = offerId;
            TemplateId = templateId;
            Sprite = sprite;
            Art = art;
            Tier = Math.Max(0, Math.Min(MaxStars, tier));
        }

        /// <summary>The most stars an icon shows, however many tiers a pack gives a contract.</summary>
        public const int MaxStars = 5;

        public string TownId { get; }

        public string OfferId { get; }

        public string TemplateId { get; }

        /// <summary>The fallback sprite, drawn when <see cref="Art"/> is missing.</summary>
        public string Sprite { get; }

        /// <summary>The work symbol PNG path, or null to draw the sprite.</summary>
        public string? Art { get; }

        /// <summary>The offer's tier, shown as that many stars (at most <see cref="MaxStars"/>).</summary>
        public int Tier { get; }

        /// <summary>How many offers the town has (batch 2 note 11): 2 or more shows a count on the icon.</summary>
        public int Count { get; }
    }

    /// <summary>
    /// Decides which towns get a contract icon on the map (C09). Plain logic so tests reach it; the Gauntlet view in
    /// LOA.UI.Contracts only places what this returns.
    /// </summary>
    public static class ContractMapMarkers
    {
        /// <summary>
        /// One marker per town with an offer whose content is still loaded, using the first such offer, in the
        /// offers' order. Towns come out sorted by id so the list is stable from one call to the next.
        /// </summary>
        public static IReadOnlyList<ContractMarker> Build(IEnumerable<ContractOffer> offers, Func<string, ContractTemplate?> template)
        {
            var first = new Dictionary<string, (ContractOffer Offer, ContractTemplate Template)>(StringComparer.Ordinal);
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var offer in offers)
            {
                if (!(template(offer.TemplateId) is ContractTemplate t))
                {
                    continue;
                }

                counts[offer.TownId] = counts.TryGetValue(offer.TownId, out var n) ? n + 1 : 1;
                if (!first.ContainsKey(offer.TownId))
                {
                    first[offer.TownId] = (offer, t);
                }
            }

            return first
                .Select(p => new ContractMarker(p.Key, p.Value.Offer.Id, p.Value.Template.Id, p.Value.Template.MapIcon, p.Value.Template.MapArt, p.Value.Offer.Tier, counts[p.Key]))
                .OrderBy(m => m.TownId, StringComparer.Ordinal).ToList();
        }

        /// <summary>True if the markers differ from the last ones shown, so the view rebuilds its list only then.</summary>
        public static bool Changed(IReadOnlyList<ContractMarker> before, IReadOnlyList<ContractMarker> after) =>
            before.Count != after.Count
            || before.Zip(after, (a, b) => a.OfferId != b.OfferId || a.Sprite != b.Sprite || a.Art != b.Art || a.Tier != b.Tier || a.Count != b.Count).Any(d => d);
    }
}
