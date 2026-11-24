using System;
using System.Collections.Generic;
using LOA.Services.Modifiers;

namespace LOA.Services.Content
{
    /// <summary>One bonus a camp upgrade tier or a purpose grants, as content writes it.</summary>
    public sealed class CampModifier
    {
        public CampModifier(string stat, float value, ModifierKind kind)
        {
            Stat = stat;
            Value = value;
            Kind = kind;
        }

        public string Stat { get; }

        public float Value { get; }

        public ModifierKind Kind { get; }
    }

    /// <summary>One tier of a camp upgrade: its price, how long it takes to build, and its whole effect.</summary>
    public sealed class CampTier
    {
        public CampTier(int gold, int days, IReadOnlyList<CampModifier> modifiers)
        {
            Gold = gold;
            Days = days;
            Modifiers = modifiers ?? Array.Empty<CampModifier>();
        }

        public int Gold { get; }

        public int Days { get; }

        /// <summary>The upgrade's total effect once this tier is built. It replaces the tier before, so it isn't added to it.</summary>
        public IReadOnlyList<CampModifier> Modifiers { get; }
    }

    /// <summary>
    /// A camp upgrade a pack defines, built tier by tier with gold and days.
    /// Design: "Bands, camp and purpose", The camp.
    /// </summary>
    public sealed class CampUpgradeTemplate
    {
        public const int MaxTiers = 5;

        public CampUpgradeTemplate(string id, string? name, string? description, int order, IReadOnlyList<CampTier> tiers, string? setting, string file, int line)
        {
            Id = id;
            Name = name;
            Description = description;
            Order = order;
            Tiers = tiers ?? Array.Empty<CampTier>();
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>The display name, as a localizable string, or null to show the id.</summary>
        public string? Name { get; }

        public string? Description { get; }

        /// <summary>Where it sits in the camp's list: lower first, then by id.</summary>
        public int Order { get; }

        /// <summary>Tier 1 first. Never empty once loaded.</summary>
        public IReadOnlyList<CampTier> Tiers { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }

        /// <summary>The tier, 1 to <see cref="Tiers"/>.Count, or null.</summary>
        public CampTier? Tier(int tier) => tier >= 1 && tier <= Tiers.Count ? Tiers[tier - 1] : null;
    }

    /// <summary>
    /// A company purpose: one standing bonus, and the contracts it favours. A purpose whose bonuses need a
    /// later system (contracts) is marked upcoming and grants nothing yet.
    /// Design: "Bands, camp and purpose", Company purpose.
    /// </summary>
    public sealed class CampPurposeTemplate
    {
        public CampPurposeTemplate(string id, string? name, string? description, string? contracts, bool upcoming, int order,
            IReadOnlyList<CampModifier> modifiers, string? setting, string file, int line)
        {
            Id = id;
            Name = name;
            Description = description;
            Contracts = contracts;
            Upcoming = upcoming;
            Order = order;
            Modifiers = modifiers ?? Array.Empty<CampModifier>();
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        public string? Name { get; }

        public string? Description { get; }

        /// <summary>The contracts this purpose favours, as text for the tooltip.</summary>
        public string? Contracts { get; }

        /// <summary>True when its bonus comes with a later system, so the tooltip says so.</summary>
        public bool Upcoming { get; }

        public int Order { get; }

        public IReadOnlyList<CampModifier> Modifiers { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }
}
