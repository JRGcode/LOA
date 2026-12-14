using System.Collections.Generic;

namespace LOA.Services.Content
{
    /// <summary>What a reward entry gives. Design: "Troops and rewards", Reward picks.</summary>
    public enum RewardKind
    {
        /// <summary>Gold, rolled between min and max.</summary>
        Gold,

        /// <summary>Prestige, rolled between min and max, raised by prestige_gain.</summary>
        Prestige,

        /// <summary>A full band from a band template.</summary>
        Band,

        /// <summary>A timed bonus through the modifier service, so it shows in the stat's tooltip.</summary>
        Bonus,

        /// <summary>Skill levels through the game's HeroDeveloper. Not a modifier.</summary>
        Skill,

        /// <summary>Unspent attribute points.</summary>
        Attribute,

        /// <summary>Unspent focus points.</summary>
        Focus,

        /// <summary>An artifact (C12), from its content id. Saved by name, so new kinds go at the end.</summary>
        Artifact,

        /// <summary>A random piece of equipment of a slot, between the min and max tier.</summary>
        Gear,

        /// <summary>A named game item, min to max of it.</summary>
        Item,
    }

    /// <summary>One line of a reward table. Which fields matter depends on <see cref="Kind"/>.</summary>
    public sealed class RewardEntry
    {
        /// <summary>skill="any" picks a random skill when the pick is drawn.</summary>
        public const string AnySkill = "any";

        public RewardEntry(RewardKind kind, int weight, int min, int max, string? id, float value, bool percent, float days, int line)
        {
            Kind = kind;
            Weight = weight;
            Min = min;
            Max = max;
            Id = id;
            Value = value;
            Percent = percent;
            Days = days;
            Line = line;
        }

        public RewardKind Kind { get; }

        /// <summary>How often the entry is drawn against the others in its table, 1 or more.</summary>
        public int Weight { get; }

        /// <summary>The amount's low end: gold, Prestige, skill levels or points.</summary>
        public int Min { get; }

        /// <summary>The amount's high end, at least <see cref="Min"/>.</summary>
        public int Max { get; }

        /// <summary>The band template id, the skill id (or "any") or the bonus's stat key. Null for the rest.</summary>
        public string? Id { get; }

        /// <summary>A bonus's size: a fraction when <see cref="Percent"/>, else flat.</summary>
        public float Value { get; }

        public bool Percent { get; }

        /// <summary>How long a bonus lasts, in days.</summary>
        public float Days { get; }

        public int Line { get; }
    }

    /// <summary>
    /// A weighted reward table that contracts (and later events and decisions) name. A pick draws three
    /// different entries from it. Higher contract tiers name better tables.
    /// </summary>
    public sealed class RewardTable : ISettingTagged
    {
        public RewardTable(string id, IReadOnlyList<RewardEntry> entries, string? setting, string file, int line)
        {
            Id = id;
            Entries = entries;
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>The entries. A switched-off setting removes those naming a band or artifact it dropped.</summary>
        public IReadOnlyList<RewardEntry> Entries { get; internal set; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }
}
