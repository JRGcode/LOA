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
        /// <param name="baseSize">The template's size when the band was made. 0 or less means the full size, as for
        /// a band that has never grown.</param>
        public Band(int number, string templateId, string troopId, int fullSize, double acquiredDay, string source, int baseSize = 0)
        {
            if (number <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(number), "A band number starts at 1.");
            }

            Number = number;
            TemplateId = templateId ?? throw new ArgumentNullException(nameof(templateId));
            TroopId = troopId ?? throw new ArgumentNullException(nameof(troopId));
            FullSize = Math.Max(1, fullSize);
            BaseSize = baseSize <= 0 ? FullSize : Math.Min(baseSize, FullSize);
            AcquiredDay = acquiredDay;
            Source = source ?? string.Empty;
        }

        /// <summary>
        /// The band's place in the company, from 1. Numbers close up when a band leaves, so they always run 1 to n.
        /// </summary>
        public int Number { get; internal set; }

        /// <summary>The template it was made from, e.g. "loa:imperial_legionaries".</summary>
        public string TemplateId { get; }

        /// <summary>
        /// The game's troop id, copied from the template when the band was made. A promotion (BandPromotion) moves the
        /// whole band to the next troop type, so it can change; the template id stays as it was.
        /// </summary>
        public string TroopId { get; internal set; }

        /// <summary>
        /// How many men the band has when full: the base size when it was made, and one base size more each
        /// time it grows (BandService.Grow).
        /// </summary>
        public int FullSize { get; internal set; }

        /// <summary>The template's size when the band was made: one step of growth.</summary>
        public int BaseSize { get; }

        /// <summary>How many base sizes the band holds when full: 1 for a band that has never grown.</summary>
        public int SizeLevel => Math.Max(1, FullSize / BaseSize);

        /// <summary>The campaign day the band joined.</summary>
        public double AcquiredDay { get; }

        /// <summary>Where it came from: "camp", "console", an event or reward id.</summary>
        public string Source { get; }

        /// <summary>The battles the band has fought in your company, for good: its bond (<see cref="BandBond"/>).</summary>
        public int Battles { get; internal set; }

        /// <summary>The battles it has fought since it last changed rank. A promotion asks for enough of them and resets it.</summary>
        public int RankBattles { get; internal set; }

        /// <summary>How many of its men are in the roster, as of the last reconcile. Not saved.</summary>
        public int Current { get; internal set; }

        public int Missing => Math.Max(0, FullSize - Current);

        public bool IsEmpty => Current <= 0;

        public bool IsFull => Current >= FullSize;

        public override string ToString() => $"#{Number} {TemplateId} ({TroopId}) {Current}/{FullSize}";
    }
}
