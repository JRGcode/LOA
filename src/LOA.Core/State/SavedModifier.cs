using System;
using System.Collections.Generic;
using LOA.Services.Modifiers;
using TaleWorlds.SaveSystem;

namespace LOA.State
{
    /// <summary>
    /// One modifier as written to the save. Save id: base + 1 (State/SaveIds.md). Field ids 1 to 7 are
    /// fixed: never renumber or reuse one. Only base types are used, so no enum or Nullable definitions
    /// are needed. The save system creates this with GetUninitializedObject, so the constructor never
    /// runs on load (refs/1.5.7 ObjectHeaderLoadData.cs) and every field may be its default.
    /// </summary>
    public sealed class SavedModifier
    {
        [SaveableField(1)]
        private string? _stat;

        [SaveableField(2)]
        private float _value;

        [SaveableField(3)]
        private int _kind;

        [SaveableField(4)]
        private string? _sourceId;

        [SaveableField(5)]
        private string? _sourceName;

        [SaveableField(6)]
        private bool _hasEndDay;

        [SaveableField(7)]
        private double _endDay;

        public SavedModifier(string? stat, float value, int kind, string? sourceId, string? sourceName, bool hasEndDay, double endDay)
        {
            _stat = stat;
            _value = value;
            _kind = kind;
            _sourceId = sourceId;
            _sourceName = sourceName;
            _hasEndDay = hasEndDay;
            _endDay = endDay;
        }

        public static SavedModifier From(Modifier modifier)
        {
            if (modifier == null)
            {
                throw new ArgumentNullException(nameof(modifier));
            }

            return new SavedModifier(
                modifier.Stat,
                modifier.Value,
                (int)modifier.Kind,
                modifier.SourceId,
                modifier.SourceName,
                modifier.EndDay.HasValue,
                modifier.EndDay ?? 0d);
        }

        /// <summary>Turns the record back into a modifier. Returns false, with a reason, for a record that can't be used.</summary>
        public bool TryRestore(out Modifier? modifier, out string error)
        {
            modifier = null;
            if (string.IsNullOrWhiteSpace(_stat))
            {
                error = "it has no stat key";
                return false;
            }

            if (string.IsNullOrWhiteSpace(_sourceId))
            {
                error = $"the {_stat} modifier has no source id";
                return false;
            }

            if (!Enum.IsDefined(typeof(ModifierKind), _kind))
            {
                error = $"the {_stat} modifier from {_sourceId} has unknown kind {_kind}";
                return false;
            }

            if (float.IsNaN(_value) || float.IsInfinity(_value) || (_hasEndDay && (double.IsNaN(_endDay) || double.IsInfinity(_endDay))))
            {
                error = $"the {_stat} modifier from {_sourceId} has a value or end day that is not a number";
                return false;
            }

            modifier = new Modifier(_stat!, _value, (ModifierKind)_kind, _sourceId!, _sourceName ?? _sourceId!, _hasEndDay ? _endDay : (double?)null);
            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Turns saved records back into modifiers, collecting a reason for each one skipped. A null record is
        /// one the game could not resolve on load.
        /// </summary>
        public static List<Modifier> RestoreAll(IEnumerable<SavedModifier?>? saved, out List<string> skipped)
        {
            var result = new List<Modifier>();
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
                    continue;
                }

                if (record.TryRestore(out var modifier, out var error))
                {
                    result.Add(modifier!);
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
