using System;

namespace LOA.Services.Modifiers
{
    /// <summary>How a modifier's value combines with the stat.</summary>
    public enum ModifierKind
    {
        /// <summary>Added to the stat before percentages apply.</summary>
        Flat,

        /// <summary>A fraction (0.10 = +10%). All percents for a stat are summed and applied once.</summary>
        Percent,
    }

    /// <summary>
    /// One bonus or malus from one source, e.g. "party_speed +10% from the Banner of Pravend until day 830".
    /// </summary>
    public sealed class Modifier
    {
        public Modifier(string stat, float value, ModifierKind kind, string sourceId, string sourceName, double? endDay = null)
        {
            if (string.IsNullOrWhiteSpace(stat))
            {
                throw new ArgumentException("A modifier needs a stat key.", nameof(stat));
            }

            if (string.IsNullOrWhiteSpace(sourceId))
            {
                throw new ArgumentException("A modifier needs a source id.", nameof(sourceId));
            }

            Stat = stat;
            Value = value;
            Kind = kind;
            SourceId = sourceId;
            SourceName = sourceName ?? sourceId;
            EndDay = endDay;
        }

        /// <summary>The stat key, e.g. <see cref="StatKeys.PartySpeed"/>.</summary>
        public string Stat { get; }

        public float Value { get; }

        public ModifierKind Kind { get; }

        /// <summary>Stable id of whatever grants it, e.g. "loa:artifact_banner_of_pravend". One modifier per source and stat.</summary>
        public string SourceId { get; }

        /// <summary>The tooltip line, as a localizable string: "{=loa_...}Banner of Pravend".</summary>
        public string SourceName { get; }

        /// <summary>Campaign day the modifier stops applying, or null for one that lasts until removed.</summary>
        public double? EndDay { get; }

        public bool IsActiveAt(double day) => EndDay == null || day < EndDay.Value;

        public override string ToString()
        {
            var value = Kind == ModifierKind.Percent ? $"{Value * 100f:+0.##;-0.##}%" : $"{Value:+0.##;-0.##}";
            var end = EndDay == null ? string.Empty : $" until day {EndDay.Value:0.#}";
            return $"{Stat} {value} from {SourceId}{end}";
        }
    }
}
