using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;

namespace LOA.Systems.Starts
{
    /// <summary>
    /// A custom start's picks while the hero is being made: a power level (the points), one camp purpose, then bands
    /// and artifacts within the points. Points the picks leave can buy the hero's stats in the creator, which reports
    /// what they cost through <see cref="SetStatSpend"/>. Plain C# so tests can reach it; the creator's LOA panel draws
    /// it. Changing culture re-offers the picks (bands follow the culture) and drops the ones no longer on offer.
    /// Finishing goes through <see cref="StartService.TryCustom"/>, the same check the popups use.
    /// </summary>
    public sealed class CustomStartPicks
    {
        private readonly StartService _service;
        private readonly List<StartOffer> _picks = new List<StartOffer>();
        private IReadOnlyList<StartOffer> _offers;

        public CustomStartPicks(StartService service, StartTemplate template, string? cultureId)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            Template = template ?? throw new ArgumentNullException(nameof(template));
            CultureId = cultureId;
            _offers = _service.Offers(template, cultureId);
            PowerLevel = template.PowerLevels.Count > 0 ? template.PowerLevels[0] : null;
        }

        public StartTemplate Template { get; }

        /// <summary>The power level picked, or null when the start has none.</summary>
        public StartPowerLevel? PowerLevel { get; private set; }

        /// <summary>The points to spend: the power level's, or the start's own.</summary>
        public int Points => PowerLevel?.Points ?? Template.Points;

        /// <summary>The points the creator's stats cost.</summary>
        public int StatSpend { get; private set; }

        public string? CultureId { get; private set; }

        /// <summary>Everything the points can buy for this culture, in the start's order.</summary>
        public IReadOnlyList<StartOffer> Offers => _offers;

        /// <summary>The picks so far, purpose first.</summary>
        public IReadOnlyList<StartOffer> Picks => _picks;

        public StartOffer? Purpose => _picks.FirstOrDefault(p => p.Kind == StartOfferKind.Purpose);

        /// <summary>What the picks cost, not counting stats.</summary>
        public int Spent => StartService.Cost(_picks);

        /// <summary>The points the stats may use: what the picks leave.</summary>
        public int StatBudget => Points - Spent;

        /// <summary>The points left after the picks and the stats. Below 0 when a lower power level left too few.</summary>
        public int Remaining => Points - Spent - StatSpend;

        /// <summary>Picks a power level by id. Returns false when the start has no such level or it is already picked.</summary>
        public bool SetPowerLevel(string id)
        {
            var level = Template.PowerLevels.FirstOrDefault(p => p.Id == id);
            if (level == null || level == PowerLevel)
            {
                return false;
            }

            PowerLevel = level;
            return true;
        }

        /// <summary>The creator's stats now cost this many points.</summary>
        public void SetStatSpend(int points) => StatSpend = Math.Max(0, points);

        /// <summary>A key for an offer that stays the same when the culture changes.</summary>
        public static string Key(StartOffer offer) => offer.Kind + ":" + offer.Id + ":" + offer.Count;

        public StartOffer? Find(string key) => _offers.FirstOrDefault(o => Key(o) == key);

        public bool IsPicked(StartOffer offer) => _picks.Any(p => Same(p, offer));

        /// <summary>True when picking this offer now stays within the points. A purpose replaces the current one.</summary>
        public bool CanPick(StartOffer offer)
        {
            if (IsPicked(offer))
            {
                return true;
            }

            var freed = offer.Kind == StartOfferKind.Purpose ? Purpose?.Cost ?? 0 : 0;
            return offer.Cost <= Remaining + freed;
        }

        /// <summary>
        /// Picks or unpicks an offer. A purpose replaces the current one and clicking the picked purpose keeps it,
        /// since the start needs one. Returns false when nothing changed.
        /// </summary>
        public bool Toggle(string key)
        {
            var offer = Find(key);
            if (offer == null)
            {
                return false;
            }

            if (offer.Kind == StartOfferKind.Purpose)
            {
                if (IsPicked(offer) || !CanPick(offer))
                {
                    return false;
                }

                _picks.RemoveAll(p => p.Kind == StartOfferKind.Purpose);
                _picks.Insert(0, offer);
                return true;
            }

            if (IsPicked(offer))
            {
                _picks.RemoveAll(p => Same(p, offer));
                return true;
            }

            if (!CanPick(offer))
            {
                return false;
            }

            _picks.Add(offer);
            return true;
        }

        /// <summary>The hero's culture changed: re-offer, and drop the picks this culture can't have.</summary>
        public void SetCulture(string? cultureId)
        {
            if (cultureId == CultureId)
            {
                return;
            }

            CultureId = cultureId;
            _offers = _service.Offers(Template, cultureId);
            var kept = _picks.Select(p => _offers.FirstOrDefault(o => Same(o, p))).Where(o => o != null).Select(o => o!).ToList();
            _picks.Clear();
            _picks.AddRange(kept);
        }

        public void Clear()
        {
            _picks.Clear();
            StatSpend = 0;
            PowerLevel = Template.PowerLevels.Count > 0 ? Template.PowerLevels[0] : null;
        }

        /// <summary>The start these picks make, or false with the reason they can't be taken yet.</summary>
        public bool TryFinish(out StartChoice? choice, out string reason) =>
            // The points the stats use are gone, so the picks get what is left.
            _service.TryCustom(Template, CultureId, _picks, Points - StatSpend, out choice, out reason);

        private static bool Same(StartOffer a, StartOffer b) => a.Kind == b.Kind && a.Id == b.Id && a.Count == b.Count;
    }
}
