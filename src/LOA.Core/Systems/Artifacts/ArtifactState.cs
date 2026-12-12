using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;

namespace LOA.Systems.Artifacts
{
    /// <summary>One line of an artifact's history: when it was found, broke or was repaired.</summary>
    public sealed class ArtifactEvent
    {
        public ArtifactEvent(double day, string kind, string detail)
        {
            Day = day;
            Kind = kind ?? string.Empty;
            Detail = detail ?? string.Empty;
        }

        public double Day { get; }

        /// <summary>One of the <see cref="ArtifactEvents"/> kinds.</summary>
        public string Kind { get; }

        /// <summary>Plain detail for the kind, such as the source's name. Not localized; the screen chooses the text.</summary>
        public string Detail { get; }
    }

    /// <summary>The history kinds an artifact records.</summary>
    public static class ArtifactEvents
    {
        public const string Found = "found";
        public const string Broken = "broken";
        public const string Repaired = "repaired";
        public const string Improved = "improved";
    }

    /// <summary>
    /// One artifact the player owns (C12). A generated one keeps its name's parts and its rolled bonuses, so a
    /// later change to the content doesn't rename or reroll it.
    /// </summary>
    public sealed class ArtifactInstance
    {
        /// <summary>Most history lines kept; the oldest go first, but the line it was found on stays.</summary>
        public const int MaxHistory = 12;

        public const float FullDurability = 100f;

        private double _durability = FullDurability;

        public ArtifactInstance(string id, string templateId, ArtifactRarity rarity, string typeId, string slot)
        {
            Id = id;
            TemplateId = templateId;
            Rarity = rarity;
            TypeId = typeId;
            Slot = slot;
        }

        public string Id { get; }

        public string TemplateId { get; }

        public string TypeId { get; }

        public ArtifactRarity Rarity { get; }

        /// <summary>The slot it goes in, from its type when it was made.</summary>
        public string Slot { get; }

        public string EquippedSlot => EquippedTrinketSlot ?? Slot;

        internal string? EquippedTrinketSlot { get; set; }

        /// <summary>A unique artifact's fixed name, with its text id.</summary>
        public string? FixedName { get; set; }

        /// <summary>A generated name's culture word, such as "{=..}Battanian", or null.</summary>
        public string? Adjective { get; set; }

        /// <summary>A generated name's dedication word, such as "{=..}Wolf", or null.</summary>
        public string? Word { get; set; }

        /// <summary>A generated name's item noun, from its type, such as "{=..}Helm".</summary>
        public string? Noun { get; set; }

        /// <summary>The first part of a modular name. Legacy generated artifacts have no quality prefix.</summary>
        public string? NameQuality { get; set; }

        public List<CampModifier> Bonuses { get; } = new List<CampModifier>();

        /// <summary>0 to 100. At 0 it is broken and gives nothing until repaired.</summary>
        public float Durability
        {
            get => (float)_durability;
            set => PreciseDurability = value;
        }

        // Keep enough precision for thousands of daily subtractions while retaining the public percentage.
        internal double PreciseDurability
        {
            get => _durability;
            set => _durability = double.IsNaN(value) || double.IsInfinity(value) ? 0d : Math.Max(0d, Math.Min(FullDurability, value));
        }

        public bool IsBroken => _durability <= 0f;

        /// <summary>How many times Prestige has improved it, 0 to <see cref="ArtifactService.MaxImprovements"/> (batch 2 note 9).</summary>
        public int Improvements { get; set; }

        /// <summary>True while it sits in its slot and gives its bonuses.</summary>
        public bool Equipped { get; set; }

        public double DayGained { get; set; }

        public List<ArtifactEvent> History { get; } = new List<ArtifactEvent>();

        public void Record(double day, string kind, string detail)
        {
            History.Add(new ArtifactEvent(day, kind, detail));
            while (History.Count > MaxHistory)
            {
                History.RemoveAt(History.Count > 1 && History[0].Kind == ArtifactEvents.Found ? 1 : 0);
            }
        }
    }

    /// <summary>
    /// The artifacts the player owns. Saved by ArtifactsBehavior under the loa_artifacts key
    /// (State/SaveIds.md) as one line each, every field escaped.
    /// </summary>
    public sealed class ArtifactState
    {
        private const char Separator = '|';
        private const char ListSeparator = ';';
        private const char PartSeparator = '~';

        private readonly List<ArtifactInstance> _artifacts = new List<ArtifactInstance>();
        private int _next = 1;

        public IReadOnlyList<ArtifactInstance> Artifacts => _artifacts;

        /// <summary>Artifacts gained since ArtifactsBehavior last told the player. Not saved.</summary>
        public List<ArtifactInstance> NewlyFound { get; } = new List<ArtifactInstance>();

        public IEnumerable<ArtifactInstance> Equipped => _artifacts.Where(a => a.Equipped);

        public ArtifactInstance? Find(string id) => _artifacts.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));

        /// <summary>The artifact in a slot, or null.</summary>
        public ArtifactInstance? InSlot(string slot) => _artifacts.FirstOrDefault(a => a.Equipped && a.EquippedSlot == slot);

        public string NewId() => "artifact_" + (_next++).ToString(CultureInfo.InvariantCulture);

        public void Add(ArtifactInstance artifact) => _artifacts.Add(artifact ?? throw new ArgumentNullException(nameof(artifact)));

        public bool Remove(ArtifactInstance artifact) => _artifacts.Remove(artifact);

        public void Clear()
        {
            _artifacts.Clear();
            NewlyFound.Clear();
            _next = 1;
        }

        public List<string> Save()
        {
            var lines = new List<string> { "N" + Separator + _next.ToString(CultureInfo.InvariantCulture) };
            foreach (var a in _artifacts)
            {
                lines.Add(SaveArtifact(a));
            }

            return lines;
        }

        internal static string SaveArtifact(ArtifactInstance a)
        {
            var bonuses = string.Join(ListSeparator.ToString(), a.Bonuses.Select(b => Escape(string.Join(PartSeparator.ToString(),
                Escape(b.Stat), b.Value.ToString("R", CultureInfo.InvariantCulture), b.Kind == ModifierKind.Flat ? "flat" : "percent"))));
            var history = string.Join(ListSeparator.ToString(), a.History.Select(h => Escape(string.Join(PartSeparator.ToString(),
                h.Day.ToString("R", CultureInfo.InvariantCulture), Escape(h.Kind), Escape(h.Detail)))));
            return string.Join(Separator.ToString(), "A", Escape(a.Id), Escape(a.TemplateId), ArtifactRarities.Name(a.Rarity), Escape(a.TypeId), Escape(a.Slot),
                Escape(a.FixedName), Escape(a.Adjective), Escape(a.Word), Escape(a.Noun),
                a.PreciseDurability.ToString("R", CultureInfo.InvariantCulture), a.Equipped ? "1" : "0", a.DayGained.ToString("R", CultureInfo.InvariantCulture),
                Escape(bonuses), Escape(history), a.Improvements.ToString(CultureInfo.InvariantCulture), Escape(a.NameQuality),
                Escape(a.EquippedTrinketSlot));
        }

        /// <summary>Puts saved artifacts back. A missing list (an old save) is no artifacts. Returns lines skipped.</summary>
        public int Load(IEnumerable<string>? lines)
        {
            Clear();
            var skipped = 0;
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                try
                {
                    var p = (line ?? string.Empty).Split(Separator);
                    if (p.Length == 2 && p[0] == "N" && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var next))
                    {
                        _next = Math.Max(_next, next);
                        continue;
                    }

                    if (p.Length < 15 || p[0] != "A" || !ArtifactRarities.TryParse(p[3], out var rarity))
                    {
                        skipped++;
                        continue;
                    }

                    var template = Unescape(p[2])!;
                    var savedType = Unescape(p[4])!;
                    var slot = Unescape(p[5])!;
                    var type = (template, savedType) switch
                    {
                        ("loa:varek_axe", "loa:blade") => "loa:axe",
                        ("loa:steppe_bow", "loa:blade") => "loa:bow",
                        ("loa:wolfskin_mantle", "loa:armour") => "loa:shoulder_mantle",
                        _ => savedType,
                    };
                    if (type == "loa:shoulder_mantle" && savedType == "loa:armour")
                    {
                        slot = ArtifactSlots.Shoulders;
                    }

                    var artifact = new ArtifactInstance(Unescape(p[1])!, template, rarity, type, slot)
                    {
                        FixedName = Unescape(p[6]),
                        Adjective = Unescape(p[7]),
                        Word = Unescape(p[8]),
                        Noun = Unescape(p[9]),
                        NameQuality = p.Length > 16 ? Unescape(p[16]) : null,
                        PreciseDurability = Double(p[10]),
                        Equipped = p[11] == "1",
                        DayGained = Double(p[12]),
                        // Batch 2 note 9: improvements were added as a 16th field; older saves have none.
                        Improvements = p.Length > 15 && int.TryParse(p[15], NumberStyles.Integer, CultureInfo.InvariantCulture, out var improved)
                            ? Math.Max(0, Math.Min(ArtifactService.MaxImprovements, improved)) : 0,
                    };
                    foreach (var item in Items(Unescape(p[13])))
                    {
                        var b = item.Split(PartSeparator);
                        if (b.Length == 3)
                        {
                            artifact.Bonuses.Add(new CampModifier(Unescape(b[0])!, Float(b[1]), b[2] == "flat" ? ModifierKind.Flat : ModifierKind.Percent));
                        }
                    }

                    if (p.Length < 17 && savedType == "loa:blade")
                    {
                        MigrateBladeBonuses(artifact);
                    }

                    foreach (var item in Items(Unescape(p[14])))
                    {
                        var h = item.Split(PartSeparator);
                        if (h.Length == 3)
                        {
                            artifact.History.Add(new ArtifactEvent(Double(h[0]), Unescape(h[1])!, Unescape(h[2])!));
                        }
                    }

                    if (string.IsNullOrEmpty(artifact.Id) || Find(artifact.Id) != null)
                    {
                        skipped++;
                        continue;
                    }

                    if (artifact.Equipped && slot == ArtifactSlots.Trinket && p.Length > 17
                        && Unescape(p[17]) is string position && ArtifactSlots.Trinkets.Contains(position))
                    {
                        artifact.EquippedTrinketSlot = position;
                    }

                    // A legacy trinket with no position occupies the first trinket slot.
                    if (artifact.Equipped && InSlot(artifact.EquippedSlot) != null)
                    {
                        artifact.Equipped = false;
                        artifact.EquippedTrinketSlot = null;
                    }

                    _artifacts.Add(artifact);
                }
                catch (FormatException)
                {
                    skipped++;
                }
                catch (OverflowException)
                {
                    skipped++;
                }
            }

            // Never hand out an id a loaded artifact has.
            foreach (var a in _artifacts)
            {
                if (a.Id.StartsWith("artifact_", StringComparison.Ordinal)
                    && int.TryParse(a.Id.Substring("artifact_".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= _next)
                {
                    _next = n + 1;
                }
            }

            return skipped;
        }

        private static void MigrateBladeBonuses(ArtifactInstance artifact)
        {
            var family = artifact.TypeId == "loa:axe" ? "axe" : artifact.TypeId == "loa:bow" ? "bow" : "sword";
            var bonuses = artifact.Bonuses.Select(b =>
                {
                    var effect = ArtifactWeapons.LegacyEffect(b.Stat);
                    // Legacy melee blades could roll ranged accuracy. Give them a handling bonus instead.
                    if (effect == "accuracy" && family != "bow")
                    {
                        effect = "speed";
                    }
                    if (b.Stat == StatKeys.PersonalSneakDamage || b.Stat == StatKeys.PersonalRangedDamage)
                    {
                        effect = "damage";
                    }
                    return effect == null ? b : new CampModifier(ArtifactWeapons.Stat(family, effect), b.Value, b.Kind);
                })
                .GroupBy(b => b.Stat)
                .Select(group => group.OrderByDescending(b => Math.Abs(b.Value)).First())
                .ToList();
            artifact.Bonuses.Clear();
            artifact.Bonuses.AddRange(bonuses);
        }

        private static IEnumerable<string> Items(string? text) =>
            string.IsNullOrEmpty(text) ? Enumerable.Empty<string>() : text!.Split(ListSeparator).Select(i => Unescape(i) ?? string.Empty);

        // "-" is null and "=" is empty, so a text that is just "-" is written as %2D (EscapeDataString leaves "-" alone).
        // EscapeDataString also leaves "~" alone, and "~" splits a list item's parts, so it is written as %7E.
        private static string Escape(string? text) => text == null ? "-" : text.Length == 0 ? "=" : text == "-" ? "%2D"
            : Uri.EscapeDataString(text).Replace("~", "%7E");

        private static string? Unescape(string text) => text == "-" ? null : text == "=" ? string.Empty : Uri.UnescapeDataString(text);

        private static float Float(string text) => float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        private static double Double(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
