using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Systems.Contracts
{
    /// <summary>One map icon: a town with work on offer, and the sprite for the kind of work.</summary>
    public sealed class ContractMarker
    {
        public ContractMarker(string townId, string offerId, string templateId, string sprite, string? art = null, int tier = 0)
        {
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
            var markers = new Dictionary<string, ContractMarker>(StringComparer.Ordinal);
            foreach (var offer in offers)
            {
                if (markers.ContainsKey(offer.TownId) || !(template(offer.TemplateId) is ContractTemplate t))
                {
                    continue;
                }

                markers[offer.TownId] = new ContractMarker(offer.TownId, offer.Id, t.Id, t.MapIcon, t.MapArt, offer.Tier);
            }

            return markers.Values.OrderBy(m => m.TownId, StringComparer.Ordinal).ToList();
        }

        /// <summary>True if the markers differ from the last ones shown, so the view rebuilds its list only then.</summary>
        public static bool Changed(IReadOnlyList<ContractMarker> before, IReadOnlyList<ContractMarker> after) =>
            before.Count != after.Count
            || before.Zip(after, (a, b) => a.OfferId != b.OfferId || a.Sprite != b.Sprite || a.Art != b.Art || a.Tier != b.Tier).Any(d => d);
    }
}
