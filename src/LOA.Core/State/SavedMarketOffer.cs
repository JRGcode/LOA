using System;
using System.Collections.Generic;
using LOA.Systems.Bands;
using TaleWorlds.SaveSystem;

namespace LOA.State
{
    /// <summary>
    /// One market offer as written to the save. Save id: base + 3 (State/SaveIds.md). Field ids 1 to 5 are
    /// fixed. Only the current week's offers are saved; older ones are dropped on load.
    /// </summary>
    public sealed class SavedMarketOffer
    {
        [SaveableField(1)]
        private string? _townId;

        [SaveableField(2)]
        private int _week;

        [SaveableField(3)]
        private int _slot;

        [SaveableField(4)]
        private string? _templateId;

        [SaveableField(5)]
        private bool _sold;

        public SavedMarketOffer(string? townId, int week, int slot, string? templateId, bool sold)
        {
            _townId = townId;
            _week = week;
            _slot = slot;
            _templateId = templateId;
            _sold = sold;
        }

        public static SavedMarketOffer From(MarketOffer offer)
        {
            if (offer == null)
            {
                throw new ArgumentNullException(nameof(offer));
            }

            return new SavedMarketOffer(offer.TownId, offer.Week, offer.Slot, offer.TemplateId, offer.Sold);
        }

        public bool TryRestore(out MarketOffer? offer, out string error)
        {
            offer = null;
            if (string.IsNullOrWhiteSpace(_townId) || string.IsNullOrWhiteSpace(_templateId))
            {
                error = "an offer has no town or template id";
                return false;
            }

            if (_slot < 0 || _week < 0)
            {
                error = $"the offer in {_townId} has slot {_slot} and week {_week}";
                return false;
            }

            offer = new MarketOffer(_townId!, _week, _slot, _templateId!, _sold);
            error = string.Empty;
            return true;
        }

        public static List<MarketOffer> RestoreAll(IEnumerable<SavedMarketOffer?>? saved, out List<string> skipped)
        {
            var result = new List<MarketOffer>();
            skipped = new List<string>();
            if (saved == null)
            {
                return result;
            }

            foreach (var record in saved)
            {
                if (record == null)
                {
                    skipped.Add("the record could not be read");
                }
                else if (record.TryRestore(out var offer, out var error))
                {
                    result.Add(offer!);
                }
                else
                {
                    skipped.Add(error);
                }
            }

            return result;
        }
    }
}
