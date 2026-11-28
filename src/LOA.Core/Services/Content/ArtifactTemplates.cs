using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Modifiers;

namespace LOA.Services.Content
{
    /// <summary>How rare an artifact is. Rarer artifacts roll more bonuses, and bigger ones (C12).</summary>
    public enum ArtifactRarity
    {
        /// <summary>One roll at its base size.</summary>
        Common,

        /// <summary>Two rolls at one and a half times the base size.</summary>
        Masterwork,

        /// <summary>Three rolls at twice the base size. It also adds to the company's fame: Prestige each day.</summary>
        Famed,

        /// <summary>Four rolls at three times the base size, and more fame than a famed one.</summary>
        Illustrious,
    }

    /// <summary>The slots artifacts go in: five on the adventurer and four in the camp. Design: "Troops and rewards", Artifacts.</summary>
    public static class ArtifactSlots
    {
        public const string Helmet = "helmet";
        public const string Armour = "armour";
        public const string Weapon = "weapon";
        public const string Regalia = "regalia";
        public const string Trinket = "trinket";
        public const string Banner = "banner";
        public const string WarTable = "war_table";
        public const string Reliquary = "reliquary";
        public const string TrophyRack = "trophy_rack";

        /// <summary>The adventurer's own slots, in the order the camp screen shows them.</summary>
        public static IReadOnlyList<string> Personal { get; } = new[] { Helmet, Armour, Weapon, Regalia, Trinket };

        /// <summary>The camp's slots, in the order the camp screen shows them.</summary>
        public static IReadOnlyList<string> Camp { get; } = new[] { Banner, WarTable, Reliquary, TrophyRack };

        public static IReadOnlyList<string> All { get; } = Personal.Concat(Camp).ToList();

        public static bool IsValid(string? slot) => slot != null && All.Contains(slot);

        public static bool IsCamp(string slot) => Camp.Contains(slot);
    }

    /// <summary>The number of rolls and their size for each rarity.</summary>
    public static class ArtifactRarities
    {
        public static IReadOnlyList<ArtifactRarity> All { get; } = new[] { ArtifactRarity.Common, ArtifactRarity.Masterwork, ArtifactRarity.Famed, ArtifactRarity.Illustrious };

        public static int Rolls(ArtifactRarity rarity) => (int)rarity + 1;

        public static float Size(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Masterwork: return 1.5f;
                case ArtifactRarity.Famed: return 2f;
                case ArtifactRarity.Illustrious: return 3f;
                default: return 1f;
            }
        }

        /// <summary>Prestige a day that owning one adds (the stat prestige_daily). Only famed and illustrious ones count.</summary>
        public static float Fame(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Famed: return 0.5f;
                case ArtifactRarity.Illustrious: return 1f;
                default: return 0f;
            }
        }

        /// <summary>The gold a full repair costs, from 0 durability to 100.</summary>
        public static int RepairGold(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Masterwork: return 600;
                case ArtifactRarity.Famed: return 1500;
                case ArtifactRarity.Illustrious: return 4000;
                default: return 250;
            }
        }

        public static string Name(ArtifactRarity rarity) => rarity.ToString().ToLowerInvariant();

        public static bool TryParse(string? text, out ArtifactRarity rarity)
        {
            foreach (var value in All)
            {
                if (string.Equals(Name(value), text, StringComparison.Ordinal))
                {
                    rarity = value;
                    return true;
                }
            }

            rarity = ArtifactRarity.Common;
            return false;
        }
    }

    /// <summary>One bonus an artifact type can roll: the stat, and the range at common rarity.</summary>
    public sealed class ArtifactRoll
    {
        public ArtifactRoll(string stat, float min, float max, ModifierKind kind)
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
    }

    /// <summary>
    /// A kind of artifact, such as a helm or a war banner: the slot it fills, the noun its generated names end
    /// with, and the bonuses it can roll.
    /// </summary>
    public sealed class ArtifactTypeTemplate
    {
        public ArtifactTypeTemplate(string id, string slot, string? name, string? noun, string? art, IReadOnlyList<ArtifactRoll> rolls, string? setting, string file, int line)
        {
            Id = id;
            Slot = slot;
            Name = name;
            Noun = noun;
            Art = art;
            Rolls = rolls;
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>One of <see cref="ArtifactSlots.All"/>.</summary>
        public string Slot { get; }

        /// <summary>"{=..}War banner": what the type is called in lists.</summary>
        public string? Name { get; }

        /// <summary>"{=..}Banner": the last word of a generated name.</summary>
        public string? Noun { get; }

        /// <summary>Its icon, a PNG path under the Modules folder without .png, or null for the slot's.</summary>
        public string? Art { get; }

        /// <summary>The pool a generated artifact rolls its bonuses from, sized for common rarity.</summary>
        public IReadOnlyList<ArtifactRoll> Rolls { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }

    /// <summary>
    /// An artifact content can hand out. With a name it is unique: the world holds at most one, and it keeps
    /// its own bonuses if it lists any. Without one, each grant makes a new artifact with a generated name and
    /// rolled bonuses.
    /// </summary>
    public sealed class ArtifactTemplate
    {
        public ArtifactTemplate(string id, string typeId, ArtifactRarity rarity, string? culture, string? name, string? description, string? item, string? art,
            IReadOnlyList<CampModifier> bonuses, string? setting, string file, int line)
        {
            Id = id;
            TypeId = typeId;
            Rarity = rarity;
            Culture = culture;
            Name = name;
            Description = description;
            Item = item;
            Art = art;
            Bonuses = bonuses;
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        public string TypeId { get; }

        public ArtifactRarity Rarity { get; }

        /// <summary>The game's culture id ("battania") its generated name draws from, or null for any.</summary>
        public string? Culture { get; }

        /// <summary>A fixed name: the artifact is unique.</summary>
        public string? Name { get; }

        public string? Description { get; }

        /// <summary>A game item id given with it to the party's inventory, such as a helmet to wear. Optional.</summary>
        public string? Item { get; }

        public string? Art { get; }

        /// <summary>Fixed bonuses. When there are none, they are rolled from the type.</summary>
        public IReadOnlyList<CampModifier> Bonuses { get; }

        public bool IsUnique => Name != null;

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }

    /// <summary>Words generated names are made from for one culture: "The {ADJECTIVE} {WORD}-{NOUN}".</summary>
    public sealed class ArtifactNameList
    {
        /// <summary>The culture value for words any culture's names can use.</summary>
        public const string AnyCulture = "any";

        public ArtifactNameList(string id, string culture, string? adjective, IReadOnlyList<string> words, string file, int line)
        {
            Id = id;
            Culture = culture;
            Adjective = adjective;
            Words = words;
            File = file;
            Line = line;
        }

        public string Id { get; }

        /// <summary>The game's culture id, or <see cref="AnyCulture"/>.</summary>
        public string Culture { get; }

        /// <summary>"{=..}Battanian", or null for a list of words only.</summary>
        public string? Adjective { get; }

        public IReadOnlyList<string> Words { get; }

        public string File { get; }

        public int Line { get; }

        /// <summary>Merge adds the second list's words; the first keeps its culture and adjective.</summary>
        public static ArtifactNameList Merge(ArtifactNameList existing, ArtifactNameList added) =>
            new ArtifactNameList(existing.Id, existing.Culture, existing.Adjective ?? added.Adjective,
                existing.Words.Concat(added.Words).Distinct().ToList(), existing.File, existing.Line);
    }
}
