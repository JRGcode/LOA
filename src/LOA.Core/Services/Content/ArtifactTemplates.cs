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

    /// <summary>The slots artifacts go in. Helmet and armour retain their original serialized keys.</summary>
    public static class ArtifactSlots
    {
        public const string Helmet = "helmet";
        public const string Armour = "armour";
        public const string Shoulders = "shoulders";
        public const string Arms = "arms";
        public const string Legs = "legs";
        public const string Weapon = "weapon";
        public const string Regalia = "regalia";
        public const string Trinket = "trinket";
        public const string SecondTrinket = "trinket_2";
        public const string ThirdTrinket = "trinket_3";
        public const string FourthTrinket = "trinket_4";
        public const string Banner = "banner";
        public const string WarTable = "war_table";
        public const string Reliquary = "reliquary";
        public const string TrophyRack = "trophy_rack";

        /// <summary>War Sails: the carving at the company's prow.</summary>
        public const string Figurehead = "figurehead";

        /// <summary>The adventurer's own slots, in the order the camp screen shows them.</summary>
        public static IReadOnlyList<string> Personal { get; } = new[] { Helmet, Shoulders, Armour, Arms, Legs, Weapon, Regalia, Trinket };

        public static IReadOnlyList<string> Trinkets { get; } = new[] { Trinket, SecondTrinket, ThirdTrinket, FourthTrinket };

        public static IReadOnlyList<string> CarriedPositions { get; } =
            Personal.Where(slot => slot != Trinket).Concat(Trinkets).ToList();

        /// <summary>The camp's slots, in the order the camp screen shows them.</summary>
        public static IReadOnlyList<string> Camp { get; } = new[] { Banner, WarTable, Reliquary, TrophyRack, Figurehead };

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

        /// <summary>
        /// What a town pays for an intact artifact. Type values from 0.75 to 1.5 span each rarity's price range.
        /// </summary>
        public static int SellGold(ArtifactRarity rarity, float typeValue)
        {
            var (low, high) = rarity switch
            {
                ArtifactRarity.Masterwork => (10000, 25000),
                ArtifactRarity.Famed => (35000, 65000),
                ArtifactRarity.Illustrious => (75000, 150000),
                _ => (250, 1000),
            };
            var share = Math.Max(0d, Math.Min(1d, (typeValue - 0.75d) / 0.75d));
            return (int)Math.Round(low + (high - low) * share, MidpointRounding.AwayFromZero);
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

        /// <summary>The Prestige the first improvement costs (batch 2 note 9); each later one costs that again times its number.</summary>
        public static int ImprovePrestige(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Masterwork: return 80;
                case ArtifactRarity.Famed: return 160;
                case ArtifactRarity.Illustrious: return 300;
                default: return 40;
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
    public sealed class ArtifactTypeTemplate : ISettingTagged
    {
        public ArtifactTypeTemplate(string id, string slot, string? name, string? noun, string? art, IReadOnlyList<ArtifactRoll> rolls, string? setting, string file, int line,
            float value = 1f, string? illustriousDescription = null, IReadOnlyList<ArtifactLore>? illustriousLore = null)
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
            Value = value;
            _illustriousDescription = illustriousDescription;
            _illustriousLore = illustriousLore ?? Array.Empty<ArtifactLore>();
        }

        private readonly string? _illustriousDescription;
        private readonly IReadOnlyList<ArtifactLore> _illustriousLore;

        internal string? IllustriousDescription(string? adjective, string? word)
        {
            var adjectiveId = TextId(adjective);
            var wordId = TextId(word);
            return _illustriousLore.FirstOrDefault(lore => lore.Adjective == adjectiveId && lore.Word == wordId)?.Text
                ?? _illustriousDescription;
        }

        private static string? TextId(string? text)
        {
            if (text == null || !text.StartsWith("{=", StringComparison.Ordinal))
            {
                return null;
            }

            var end = text.IndexOf('}');
            return end > 2 ? text.Substring(2, end - 2) : null;
        }

        /// <summary>
        /// How much a merchant pays for this type against the rarity's price (the notes batch after C25): 1 for the
        /// usual, more for mail or a blade, less for a charm. From the XML's <c>value</c>.
        /// </summary>
        public float Value { get; }
        public IReadOnlyList<string> ForgeItems { get; internal init; } = Array.Empty<string>();

        /// <summary>
        /// False keeps the type out of give_random_artifact's draw and the smith's stock, for types only one system hands out, such as
        /// hunt trophies. From the XML's <c>randomFinds</c>; true by default.
        /// </summary>
        public bool RandomFinds { get; internal init; } = true;

        public string? WeaponFamily { get; internal init; }

        public string Id { get; }

        /// <summary>One of <see cref="ArtifactSlots.All"/>.</summary>
        public string Slot { get; }

        /// <summary>"{=..}War banner": what the type is called in lists.</summary>
        public string? Name { get; }

        /// <summary>The item noun in a generated name, such as "{=..}Banner".</summary>
        public string? Noun { get; }

        /// <summary>Its icon, a PNG path under the Modules folder without .png, or null for the slot's.</summary>
        public string? Art { get; }

        /// <summary>The pool a generated artifact rolls its bonuses from, sized for common rarity.</summary>
        public IReadOnlyList<ArtifactRoll> Rolls { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }

    public sealed class ArtifactLore
    {
        internal ArtifactLore(string adjective, string word, string text)
        {
            Adjective = adjective;
            Word = word;
            Text = text;
        }

        internal string Adjective { get; }
        internal string Word { get; }
        internal string Text { get; }
    }

    /// <summary>
    /// An artifact content can hand out. With a name it is unique: the world holds at most one, and it keeps
    /// its own bonuses if it lists any. Without one, each grant makes a new artifact with a generated name and
    /// rolled bonuses.
    /// </summary>
    public sealed class ArtifactTemplate : ISettingTagged
    {
        public ArtifactTemplate(string id, string typeId, ArtifactRarity rarity, string? culture, string? name, string? description, string? item, string? art,
            IReadOnlyList<CampModifier> bonuses, string? setting, string file, int line, string? story = null)
        {
            Id = id;
            TypeId = typeId;
            Story = story;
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

        /// <summary>Batch 4 note 3: a few lines of its past, shown in "Its story" under when it was found. Optional.</summary>
        public string? Story { get; }

        /// <summary>A game item id given with it to the party's inventory, such as a helmet to wear. Optional.</summary>
        public string? Item { get; }
        public IReadOnlyList<string> ForgeItems { get; internal init; } = Array.Empty<string>();

        public string? Art { get; }
        public string? FallbackArt { get; internal init; }

        /// <summary>Fixed bonuses. When there are none, they are rolled from the type.</summary>
        public IReadOnlyList<CampModifier> Bonuses { get; }

        public bool IsUnique => Name != null;

        /// <summary>True for a type's rarity artifact made at load ("loa:helm_famed"), not written in XML.</summary>
        public bool IsGenerated { get; internal init; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }
    }

    /// <summary>Culture adjectives, dedication words and quality prefixes for generated artifact names.</summary>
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

        internal IReadOnlyList<(ArtifactRarity Rarity, string Text)> Qualities { get; init; } =
            Array.Empty<(ArtifactRarity, string)>();

        public string File { get; }

        public int Line { get; }

        /// <summary>Merge adds the second list's words; the first keeps its culture and adjective.</summary>
        public static ArtifactNameList Merge(ArtifactNameList existing, ArtifactNameList added) =>
            new ArtifactNameList(existing.Id, existing.Culture, existing.Adjective ?? added.Adjective,
                existing.Words.Concat(added.Words).Distinct().ToList(), existing.File, existing.Line)
            {
                Qualities = existing.Qualities.Concat(added.Qualities).Distinct().ToList(),
            };
    }
}
