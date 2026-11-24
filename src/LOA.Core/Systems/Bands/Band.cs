using System;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// One band in the player's party: a template's troop type and full size, and how many of its men are
    /// still in the roster. The men themselves are ordinary troops in the party roster; this is LOA's ledger
    /// over them. Design: "Troops and rewards", Unit acquisition.
    /// </summary>
    public sealed class Band
    {
        public Band(int number, string templateId, string troopId, int fullSize, double acquiredDay, string source)
        {
            if (number <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(number), "A band number starts at 1.");
            }

            Number = number;
            TemplateId = templateId ?? throw new ArgumentNullException(nameof(templateId));
            TroopId = troopId ?? throw new ArgumentNullException(nameof(troopId));
            FullSize = Math.Max(1, fullSize);
            AcquiredDay = acquiredDay;
            Source = source ?? string.Empty;
        }

        /// <summary>
        /// The band's place in the company, from 1. Numbers close up when a band leaves, so they always run 1 to n.
        /// </summary>
        public int Number { get; internal set; }

        /// <summary>The template it was made from, e.g. "loa:imperial_legionaries".</summary>
        public string TemplateId { get; }

        /// <summary>The game's troop id, copied from the template when the band was made.</summary>
        public string TroopId { get; }

        /// <summary>How many men the band has when full, copied from the template when the band was made.</summary>
        public int FullSize { get; }

        /// <summary>The campaign day the band joined.</summary>
        public double AcquiredDay { get; }

        /// <summary>Where it came from: "camp", "console", an event or reward id.</summary>
        public string Source { get; }

        /// <summary>How many of its men are in the roster, as of the last reconcile. Not saved.</summary>
        public int Current { get; internal set; }

        public int Missing => Math.Max(0, FullSize - Current);

        public bool IsEmpty => Current <= 0;

        public bool IsFull => Current >= FullSize;

        public override string ToString() => $"#{Number} {TemplateId} ({TroopId}) {Current}/{FullSize}";
    }
}
