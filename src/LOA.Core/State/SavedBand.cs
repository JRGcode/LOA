using System;
using System.Collections.Generic;
using LOA.Systems.Bands;
using TaleWorlds.SaveSystem;

namespace LOA.State
{
    /// <summary>
    /// One band as written to the save. Save id: base + 2 (State/SaveIds.md). Field ids 1 to 9 are fixed:
    /// never renumber or reuse one. A band's current size isn't saved: it is reconciled with the roster on
    /// load. Created with GetUninitializedObject on load, so every field may be its default.
    /// </summary>
    public sealed class SavedBand
    {
        [SaveableField(1)]
        private int _number;

        [SaveableField(2)]
        private string? _templateId;

        [SaveableField(3)]
        private string? _troopId;

        [SaveableField(4)]
        private int _fullSize;

        [SaveableField(5)]
        private double _acquiredDay;

        [SaveableField(6)]
        private string? _source;

        /// <summary>U01: the band's base size, one step of growth. 0 in saves from before growth: the full size then.</summary>
        [SaveableField(7)]
        private int _baseSize;

        /// <summary>The band's lifetime battles, its bond. 0 in older saves.</summary>
        [SaveableField(8)]
        private int _battles;

        /// <summary>The battles since its last promotion. 0 in older saves.</summary>
        [SaveableField(9)]
        private int _rankBattles;

        public SavedBand(int number, string? templateId, string? troopId, int fullSize, double acquiredDay, string? source, int baseSize = 0)
        {
            _baseSize = baseSize;
            _number = number;
            _templateId = templateId;
            _troopId = troopId;
            _fullSize = fullSize;
            _acquiredDay = acquiredDay;
            _source = source;
        }

        private SavedBand WithBond(int battles, int rankBattles)
        {
            _battles = battles;
            _rankBattles = rankBattles;
            return this;
        }

        public static SavedBand From(Band band)
        {
            if (band == null)
            {
                throw new ArgumentNullException(nameof(band));
            }

            return new SavedBand(band.Number, band.TemplateId, band.TroopId, band.FullSize, band.AcquiredDay, band.Source, band.BaseSize).WithBond(band.Battles, band.RankBattles);
        }

        /// <summary>Turns the record back into a band. Returns false, with a reason, for a record that can't be used.</summary>
        public bool TryRestore(out Band? band, out string error)
        {
            band = null;
            if (_number <= 0)
            {
                error = $"it has band number {_number}";
                return false;
            }

            if (string.IsNullOrWhiteSpace(_templateId) || string.IsNullOrWhiteSpace(_troopId))
            {
                error = $"band #{_number} has no template or troop id";
                return false;
            }

            if (_fullSize <= 0)
            {
                error = $"band #{_number} ({_templateId}) has full size {_fullSize}";
                return false;
            }

            var day = double.IsNaN(_acquiredDay) || double.IsInfinity(_acquiredDay) ? 0d : _acquiredDay;
            band = new Band(_number, _templateId!, _troopId!, _fullSize, day, _source ?? string.Empty, _baseSize);
            band.Battles = Math.Max(0, _battles);
            band.RankBattles = Math.Max(0, Math.Min(_rankBattles, band.Battles));
            error = string.Empty;
            return true;
        }

        /// <summary>Turns saved records back into bands, collecting a reason for each one skipped.</summary>
        public static List<Band> RestoreAll(IEnumerable<SavedBand?>? saved, out List<string> skipped)
        {
            var result = new List<Band>();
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
                else if (record.TryRestore(out var band, out var error))
                {
                    result.Add(band!);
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
