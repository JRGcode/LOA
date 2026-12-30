using System;
using System.Collections.Generic;
using System.Linq;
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
    public sealed class CampUpgradeTemplate : ISettingTagged
    {
        public const int MaxTiers = 5;

        public CampUpgradeTemplate(string id, string? name, string? description, int order, IReadOnlyList<CampTier> tiers, string? setting, string file, int line,
            bool central = false, string? art = null, IReadOnlyList<CampAttachmentTemplate>? attachments = null)
        {
            Central = central;
            Art = art;
            Attachments = attachments ?? Array.Empty<CampAttachmentTemplate>();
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

        /// <summary>
        /// True for the camp's central building (U01). It sits in the middle of the camp scene, takes no
        /// building slot, and its tiers give the slots (camp_slots) the other buildings need.
        /// </summary>
        public bool Central { get; }

        /// <summary>
        /// The building's art for the camp screen: a path under the game's Modules folder, without ".png", such as
        /// "LOA/LoaArt/camp/war_chest". The screen also looks for "_building" after it for the art shown while
        /// it is being built. Null uses the screen's default art.
        /// </summary>
        public string? Art { get; }

        /// <summary>Tier 1 first. Never empty once loaded.</summary>
        public IReadOnlyList<CampTier> Tiers { get; }

        /// <summary>
        /// Its attachments (U01), in content order. The building's tier is how many it holds at once. Always
        /// empty for the central building.
        /// </summary>
        public IReadOnlyList<CampAttachmentTemplate> Attachments { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }

        /// <summary>The tier, 1 to <see cref="Tiers"/>.Count, or null.</summary>
        public CampTier? Tier(int tier) => tier >= 1 && tier <= Tiers.Count ? Tiers[tier - 1] : null;
    }

    /// <summary>
    /// Words for the company's first name, themed on the player's culture (the notes batch after C25): "The {first}
    /// {second}", such as "The Grey Wolves". Given once, when the company has no name yet, and replaced by a purpose's
    /// themed name later unless the player names the company themselves.
    /// </summary>
    public sealed class CampCultureNamesTemplate : ISettingTagged
    {
        public CampCultureNamesTemplate(string id, string culture, IReadOnlyList<string> firstWords, IReadOnlyList<string> secondWords,
            string? setting, string file, int line)
        {
            Id = id;
            Culture = culture;
            FirstWords = firstWords ?? Array.Empty<string>();
            SecondWords = secondWords ?? Array.Empty<string>();
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>The game's culture id, such as "sturgia", or "any" for every culture without words of its own.</summary>
        public string Culture { get; }

        public IReadOnlyList<string> FirstWords { get; }

        public IReadOnlyList<string> SecondWords { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }

    /// <summary>
    /// A band group a company purpose opens to camp recruitment (&lt;OpensBands group="caravan" culture="any|own"/&gt;).
    /// With culture="own", only the group's bands of the hero's own culture.
    /// </summary>
    public sealed class PurposeBands
    {
        public PurposeBands(string group, bool ownCulture)
        {
            Group = group ?? throw new ArgumentNullException(nameof(group));
            OwnCulture = ownCulture;
        }

        public string Group { get; }

        public bool OwnCulture { get; }
    }

    /// <summary>
    /// A company purpose: one standing bonus, and the contracts it favours. A purpose whose bonuses need a
    /// later system (contracts) is marked upcoming and grants nothing yet.
    /// Design: "Bands, camp and purpose", Company purpose.
    /// </summary>
    public sealed class CampPurposeTemplate : ISettingTagged
    {
        public CampPurposeTemplate(string id, string? name, string? description, string? contracts, bool upcoming, int order,
            IReadOnlyList<CampModifier> modifiers, string? setting, string file, int line, string? art = null,
            IReadOnlyList<string>? firstWords = null, IReadOnlyList<string>? secondWords = null, IReadOnlyList<PurposeBands>? opensBands = null)
        {
            Id = id;
            OpensBands = opensBands ?? Array.Empty<PurposeBands>();
            Art = art;
            FirstWords = firstWords ?? Array.Empty<string>();
            SecondWords = secondWords ?? Array.Empty<string>();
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

        /// <summary>The band groups this purpose opens to camp recruitment while it is the company's purpose.</summary>
        public IReadOnlyList<PurposeBands> OpensBands { get; }

        public string? Name { get; }

        public string? Description { get; }

        /// <summary>The contracts this purpose favours, as text for the tooltip.</summary>
        public string? Contracts { get; }

        /// <summary>True when its bonus comes with a later system, so the tooltip says so.</summary>
        public bool Upcoming { get; }

        /// <summary>Its icon on the camp screen: a PNG path, module id first, without ".png". Null for the default icon.</summary>
        public string? Art { get; }

        /// <summary>
        /// Words for a company name themed on the purpose: "The {first} {second}", such as "The Royal Banner".
        /// One is picked when the purpose is chosen and the player hasn't named the company. Texts with ids.
        /// </summary>
        public IReadOnlyList<string> FirstWords { get; }

        /// <summary>The second words of a themed name. See <see cref="FirstWords"/>.</summary>
        public IReadOnlyList<string> SecondWords { get; }

        public int Order { get; }

        public IReadOnlyList<CampModifier> Modifiers { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }

    /// <summary>
    /// A building attachment (U01): a one-level add-on to a camp building, with its own price, build time and
    /// bonus. It can need a purpose, and it can open an officer post.
    /// Design: "Troops and rewards", Building attachments.
    /// </summary>
    public sealed class CampAttachmentTemplate
    {
        public CampAttachmentTemplate(string id, string upgradeId, string? name, string? description, int gold, int days, string? purpose,
            string? officer, int order, IReadOnlyList<CampModifier> modifiers, string? art, string file, int line)
        {
            Id = id;
            UpgradeId = upgradeId;
            Name = name;
            Description = description;
            Gold = gold;
            Days = days;
            Purpose = purpose;
            Officer = officer;
            Order = order;
            Modifiers = modifiers ?? Array.Empty<CampModifier>();
            Art = art;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>The building it belongs to.</summary>
        public string UpgradeId { get; }

        public string? Name { get; }

        public string? Description { get; }

        public int Gold { get; }

        public int Days { get; }

        /// <summary>The purpose it needs, or null. Its bonus stops while the company has another purpose.</summary>
        public string? Purpose { get; }

        /// <summary>The officer post it opens, or null.</summary>
        public string? Officer { get; }

        public int Order { get; }

        public IReadOnlyList<CampModifier> Modifiers { get; }

        /// <summary>Its icon on the camp screen: a PNG path, module id first, without ".png". Null for the default icon.</summary>
        public string? Art { get; }

        public string File { get; }

        public int Line { get; }
    }

    /// <summary>A personality trait a post's aptitude counts: each level of it adds 5 points, or takes 5 for a reversed one.</summary>
    public sealed class CampOfficerTrait
    {
        public CampOfficerTrait(string trait, bool reversed)
        {
            Trait = trait;
            Reversed = reversed;
        }

        /// <summary>The game's trait id, such as "Valor".</summary>
        public string Trait { get; }

        /// <summary>True for "-Honor": the trait counts against the post.</summary>
        public bool Reversed { get; }
    }

    /// <summary>One bonus an officer post grants: Min at aptitude 0, Max at aptitude 100, straight between.</summary>
    public sealed class CampOfficerModifier
    {
        public CampOfficerModifier(string stat, float min, float max, ModifierKind kind)
        {
            Stat = stat;
            Min = min;
            Max = max;
            Kind = kind;
        }

        public string Stat { get; }

        public float Min { get; }

        public float Max { get; }

        public ModifierKind Kind { get; }

        /// <summary>The value at an aptitude from 0 to 100.</summary>
        public float At(int aptitude)
        {
            var share = Math.Max(0, Math.Min(100, aptitude)) / 100f;
            return Min + ((Max - Min) * share);
        }
    }

    /// <summary>
    /// A camp officer post (U01): a job for a hero in the party whose bonus scales with their aptitude, worked
    /// out from a main skill, a second skill and personality traits. It is opened by an attachment that names it
    /// (officer="..."), by a building reaching a tier, or is always open when nothing opens it.
    /// Design: "Troops and rewards", Camp officers.
    /// </summary>
    public sealed class CampOfficerTemplate : ISettingTagged
    {
        public CampOfficerTemplate(string id, string? name, string? description, string skill, string? secondSkill, IReadOnlyList<CampOfficerTrait> traits,
            string? upgradeId, int tier, int order, IReadOnlyList<CampOfficerModifier> modifiers, string? art, string? setting, string file, int line, bool sendsMessages = false,
            IReadOnlyList<string>? purposes = null, int xp = 0, int secondXp = 0,
            string? drillSkill = null, int drillXp = 0)
        {
            DrillSkill = drillSkill;
            DrillXp = drillXp;
            Xp = xp;
            SecondXp = secondXp;
            Purposes = purposes ?? Array.Empty<string>();
            Id = id;
            Name = name;
            Description = description;
            Skill = skill;
            SecondSkill = secondSkill;
            Traits = traits ?? Array.Empty<CampOfficerTrait>();
            UpgradeId = upgradeId;
            Tier = tier;
            Order = order;
            Modifiers = modifiers ?? Array.Empty<CampOfficerModifier>();
            SendsMessages = sendsMessages;
            Art = art;
            Setting = setting;
            File = file;
            Line = line;
        }

        /// <summary>XP the holder gains in the main skill each day.</summary>
        public int Xp { get; }

        /// <summary>XP the holder gains in the second skill each day.</summary>
        public int SecondXp { get; }

        /// <summary>A skill taught on top of the two that decide aptitude.</summary>
        public string? DrillSkill { get; }

        /// <summary>XP the holder gains in the drill skill each day.</summary>
        public int DrillXp { get; }

        public string Id { get; }

        public string? Name { get; }

        public string? Description { get; }

        /// <summary>The main skill's game id, such as "Leadership": 1 point per 5 skill, up to 60.</summary>
        public string Skill { get; }

        /// <summary>The second skill's game id, or null: 1 point per 10 skill, up to 20.</summary>
        public string? SecondSkill { get; }

        public IReadOnlyList<CampOfficerTrait> Traits { get; }

        /// <summary>The building whose tier opens the post, or null.</summary>
        public string? UpgradeId { get; }

        /// <summary>The tier of <see cref="UpgradeId"/> that opens it.</summary>
        public int Tier { get; }

        public int Order { get; }

        public IReadOnlyList<CampOfficerModifier> Modifiers { get; }
        public bool SendsMessages { get; }

        /// <summary>The purposes under which the post can be filled and counts. Empty for every purpose.</summary>
        public IReadOnlyList<string> Purposes { get; }

        /// <summary>True when the post works under this purpose: it names none, or names this one.</summary>
        public bool FitsPurpose(string? purposeId) => Purposes.Count == 0 || (purposeId != null && Purposes.Contains(purposeId));

        /// <summary>Its icon on the camp screen, or null for the default icon.</summary>
        public string? Art { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }
}
