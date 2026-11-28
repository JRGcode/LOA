using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Prestige;

namespace LOA.Systems.Artifacts
{
    /// <summary>The game calls the artifact rules need. CampaignArtifacts in Adapters is the game's one.</summary>
    public interface IArtifactWorld
    {
        /// <summary>True while the player's party is in a town, where artifacts can be repaired.</summary>
        bool InTown();

        /// <summary>Puts one of a game item in the player party's inventory. False if there's no such item.</summary>
        bool GiveItem(string itemId);
    }

    /// <summary>Turns an artifact's name parts into the name players see.</summary>
    public interface IArtifactNamer
    {
        string Name(ArtifactInstance artifact);
    }

    /// <summary>Why an artifact action didn't happen.</summary>
    public enum ArtifactFailure
    {
        None,

        /// <summary>Artifacts are switched off in the settings.</summary>
        Disabled,

        /// <summary>No artifact, or no artifact content, has that id.</summary>
        NotFound,

        /// <summary>The artifact is unique and the player already has it.</summary>
        AlreadyOwned,

        /// <summary>It has no fixed bonuses and its type has no rolls, or its type is gone.</summary>
        BrokenContent,

        AlreadyEquipped,

        NotEquipped,

        /// <summary>It is at full durability.</summary>
        NotDamaged,

        /// <summary>Repairs need a town's smiths.</summary>
        NotInTown,

        NotEnoughGold,
    }

    /// <summary>What an artifact action did.</summary>
    public sealed class ArtifactResult
    {
        private ArtifactResult(ArtifactFailure failure, ArtifactInstance? artifact, ArtifactInstance? replaced, int gold)
        {
            Failure = failure;
            Artifact = artifact;
            Replaced = replaced;
            Gold = gold;
        }

        public bool Ok => Failure == ArtifactFailure.None;

        public ArtifactFailure Failure { get; }

        public ArtifactInstance? Artifact { get; }

        /// <summary>For an equip, the artifact that was in the slot and went back to storage.</summary>
        public ArtifactInstance? Replaced { get; }

        /// <summary>Gold paid, for a repair.</summary>
        public int Gold { get; }

        public static ArtifactResult Fail(ArtifactFailure failure, ArtifactInstance? artifact = null) => new ArtifactResult(failure, artifact, null, 0);

        public static ArtifactResult Success(ArtifactInstance artifact, ArtifactInstance? replaced = null, int gold = 0) =>
            new ArtifactResult(ArtifactFailure.None, artifact, replaced, gold);
    }

    /// <summary>
    /// The artifact rules (C12), with no game code. Design: "Troops and rewards", Artifacts. Artifacts are
    /// granted by content (rewards, loot, events), go in one of nine slots, give their bonuses through the
    /// modifier service while equipped and not broken, wear down with use and are repaired in towns for gold.
    /// Famed and illustrious ones add Prestige each day while equipped and not broken.
    /// </summary>
    public sealed class ArtifactService
    {
        public const string SystemName = "Artifacts";

        /// <summary>Every artifact bonus's source id starts with this, so they can all be cleared at once.</summary>
        public const string SourcePrefix = "loa_artifact:";

        /// <summary>Durability an equipped artifact loses each day.</summary>
        public const float DailyWear = 0.25f;

        /// <summary>Durability each equipped artifact loses in a battle the player fights.</summary>
        public const float BattleWearAmount = 2f;

        private readonly ArtifactState _state;
        private readonly ContentRegistry<ArtifactTypeTemplate>? _types;
        private readonly ContentRegistry<ArtifactTemplate>? _templates;
        private readonly ContentRegistry<ArtifactNameList>? _names;
        private readonly IGameWorld _world;
        private readonly IArtifactWorld? _artifactWorld;
        private readonly ModifierService _modifiers;
        private readonly PrestigeStore? _prestige;
        private readonly IRandom _random;
        private readonly IGameClock _clock;
        private readonly IArtifactNamer _namer;
        private readonly bool _enabled;

        public ArtifactService(ArtifactState state, ContentRegistry<ArtifactTypeTemplate>? types, ContentRegistry<ArtifactTemplate>? templates,
            ContentRegistry<ArtifactNameList>? names, IGameWorld world, IArtifactWorld? artifactWorld, ModifierService modifiers, PrestigeStore? prestige,
            IRandom random, IGameClock clock, IArtifactNamer? namer = null, bool enabled = true)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _types = types;
            _templates = templates;
            _names = names;
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _artifactWorld = artifactWorld;
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _prestige = prestige;
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _namer = namer ?? PlainArtifactNamer.Instance;
            _enabled = enabled;
        }

        public ArtifactState State => _state;

        public bool Enabled => _enabled;

        public IReadOnlyList<ArtifactInstance> Owned => _state.Artifacts;

        /// <summary>Every loaded artifact content, by id.</summary>
        public IEnumerable<ArtifactTemplate> Templates => _templates?.Entries.Select(e => e.Value) ?? Enumerable.Empty<ArtifactTemplate>();

        public ArtifactTemplate? FindTemplate(string id) => _templates?.Find(id);

        public ArtifactTypeTemplate? FindType(string id) => _types?.Find(id);

        public ArtifactInstance? Find(string id) => _state.Find(id);

        public ArtifactInstance? InSlot(string slot) => _state.InSlot(slot);

        public string NameOf(ArtifactInstance artifact) => _namer.Name(artifact);

        /// <summary>The artifact's description from its content, or null.</summary>
        public string? DescriptionOf(ArtifactInstance artifact) => FindTemplate(artifact.TemplateId)?.Description;

        /// <summary>
        /// The art to try for it, best first; the screen shows the first file that exists, else its default.
        /// An artifact's own <c>art=</c> comes first (a unique's portrait). Then its type's art for its rarity,
        /// <c>&lt;type art&gt;_&lt;rarity&gt;</c> (for example <c>LOA/LoaArt/artifact/helm_famed</c>), then the type's art.
        /// </summary>
        public IReadOnlyList<string> ArtOf(ArtifactInstance artifact)
        {
            var list = new List<string>();
            var own = FindTemplate(artifact.TemplateId)?.Art;
            if (own != null)
            {
                list.Add(own);
            }

            var type = FindType(artifact.TypeId)?.Art;
            if (type != null)
            {
                list.Add(type + "_" + RarityId(artifact.Rarity));
                list.Add(type);
            }

            return list;
        }

        /// <summary>The rarity's id as content writes it: common, masterwork, famed or illustrious.</summary>
        public static string RarityId(ArtifactRarity rarity) => rarity.ToString().ToLowerInvariant();

        /// <summary>True when the player holds the unique artifact made from this content.</summary>
        public bool OwnsTemplate(string templateId) => _state.Artifacts.Any(a => a.TemplateId == templateId);

        /// <summary>
        /// Makes a new artifact from content and gives it to the player, stored. A unique one keeps its name and
        /// fixed bonuses; otherwise the name is generated from the culture's words and the bonuses rolled from
        /// the type, more and bigger the rarer it is. <paramref name="source"/> goes in its history.
        /// </summary>
        public ArtifactResult Grant(string templateId, string source)
        {
            if (!_enabled)
            {
                return ArtifactResult.Fail(ArtifactFailure.Disabled);
            }

            var template = FindTemplate(templateId);
            if (template == null)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            if (template.IsUnique && OwnsTemplate(templateId))
            {
                return ArtifactResult.Fail(ArtifactFailure.AlreadyOwned);
            }

            var type = FindType(template.TypeId);
            if (type == null || (template.Bonuses.Count == 0 && type.Rolls.Count == 0))
            {
                return ArtifactResult.Fail(ArtifactFailure.BrokenContent);
            }

            var artifact = new ArtifactInstance(_state.NewId(), template.Id, template.Rarity, type.Id, type.Slot)
            {
                DayGained = _clock.Now,
                Noun = type.Noun ?? type.Name,
            };
            if (template.IsUnique)
            {
                artifact.FixedName = template.Name;
            }
            else
            {
                NameParts(template.Culture, out var adjective, out var word);
                artifact.Adjective = adjective;
                artifact.Word = word;
            }

            artifact.Bonuses.AddRange(template.Bonuses.Count > 0 ? template.Bonuses : Roll(type, template.Rarity));
            artifact.Record(_clock.Now, ArtifactEvents.Found, source ?? string.Empty);
            _state.Add(artifact);
            _state.NewlyFound.Add(artifact);
            if (template.Item != null)
            {
                _artifactWorld?.GiveItem(template.Item);
            }

            Refresh();
            return ArtifactResult.Success(artifact);
        }

        /// <summary>Puts an artifact in its slot. Whatever was there goes back to storage.</summary>
        public ArtifactResult Equip(string id)
        {
            var artifact = _state.Find(id);
            if (artifact == null)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            if (artifact.Equipped)
            {
                return ArtifactResult.Fail(ArtifactFailure.AlreadyEquipped, artifact);
            }

            var replaced = _state.InSlot(artifact.Slot);
            if (replaced != null)
            {
                replaced.Equipped = false;
            }

            artifact.Equipped = true;
            Refresh();
            return ArtifactResult.Success(artifact, replaced);
        }

        /// <summary>Takes an artifact out of its slot and into storage.</summary>
        public ArtifactResult Unequip(string id)
        {
            var artifact = _state.Find(id);
            if (artifact == null)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            if (!artifact.Equipped)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotEquipped, artifact);
            }

            artifact.Equipped = false;
            Refresh();
            return ArtifactResult.Success(artifact);
        }

        /// <summary>Takes an artifact from the player for good: a script's take_artifact or the console.</summary>
        public ArtifactResult Remove(string id)
        {
            var artifact = _state.Find(id);
            if (artifact == null)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            _state.Remove(artifact);
            Refresh();
            return ArtifactResult.Success(artifact);
        }

        /// <summary>
        /// The gold a repair to full costs now: the rarity's full price for the share of durability missing,
        /// changed by artifact_repair_cost. 0 when it isn't damaged.
        /// </summary>
        public int RepairCost(ArtifactInstance artifact)
        {
            var missing = ArtifactInstance.FullDurability - artifact.Durability;
            if (missing <= 0f)
            {
                return 0;
            }

            var basePrice = ArtifactRarities.RepairGold(artifact.Rarity) * missing / ArtifactInstance.FullDurability;
            var price = _modifiers.Calculate(StatKeys.ArtifactRepairCost).ApplyTo(basePrice);
            return Math.Max(0, (int)Math.Ceiling(price - 0.0001f));
        }

        /// <summary>Repairs an artifact to full. It needs a town and the gold, unless <paramref name="force"/> (the console).</summary>
        public ArtifactResult Repair(string id, bool force = false)
        {
            var artifact = _state.Find(id);
            if (artifact == null)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            if (artifact.Durability >= ArtifactInstance.FullDurability)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotDamaged, artifact);
            }

            var cost = force ? 0 : RepairCost(artifact);
            if (!force)
            {
                if (_artifactWorld == null || !_artifactWorld.InTown())
                {
                    return ArtifactResult.Fail(ArtifactFailure.NotInTown, artifact);
                }

                var hero = _world.MainHeroId;
                if (hero == null || _world.GetGold(hero) < cost)
                {
                    return ArtifactResult.Fail(ArtifactFailure.NotEnoughGold, artifact);
                }

                _world.ChangeGold(hero, -cost);
            }

            artifact.Durability = ArtifactInstance.FullDurability;
            artifact.Record(_clock.Now, ArtifactEvents.Repaired, cost.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Refresh();
            return ArtifactResult.Success(artifact, gold: cost);
        }

        /// <summary>How much durability wear takes now for each point of base wear, from artifact_wear.</summary>
        public float WearFactor => Math.Max(0f, _modifiers.Calculate(StatKeys.ArtifactWear).ApplyTo(1f));

        /// <summary>The day's wear on equipped artifacts. Returns those it broke.</summary>
        public IReadOnlyList<ArtifactInstance> DailyTick() => Wear(DailyWear);

        /// <summary>A battle's wear on equipped artifacts. Returns those it broke.</summary>
        public IReadOnlyList<ArtifactInstance> BattleWear() => Wear(BattleWearAmount);

        /// <summary>Takes durability from every equipped, unbroken artifact, changed by artifact_wear. Returns those it broke.</summary>
        public IReadOnlyList<ArtifactInstance> Wear(float amount)
        {
            var broken = new List<ArtifactInstance>();
            if (!_enabled || amount <= 0f)
            {
                return broken;
            }

            var loss = amount * WearFactor;
            foreach (var artifact in _state.Equipped.Where(a => !a.IsBroken).ToList())
            {
                artifact.Durability -= loss;
                if (artifact.IsBroken)
                {
                    artifact.Record(_clock.Now, ArtifactEvents.Broken, string.Empty);
                    broken.Add(artifact);
                }
            }

            if (broken.Count > 0)
            {
                Refresh();
            }

            return broken;
        }

        /// <summary>The Prestige a day the company's fame brings now: prestige_daily.</summary>
        public float DailyPrestige => PrestigeStore.Daily(_modifiers);

        /// <summary>Pays the day's Prestige from fame. Returns the amount paid.</summary>
        public float PayDailyPrestige()
        {
            if (!_enabled || _prestige == null)
            {
                return 0f;
            }

            // Not raised by prestige_gain: prestige_daily is its own stat, and a fraction a day must not round away.
            return _prestige.Gain(DailyPrestige, null);
        }

        /// <summary>
        /// Puts the artifacts' bonuses in the modifier service to match the state: each equipped, unbroken
        /// artifact's bonuses and, for a famed or illustrious one, its fame. A stored or broken artifact gives nothing.
        /// Clears the old ones first.
        /// </summary>
        public void Refresh()
        {
            ClearModifiers();
            if (!_enabled)
            {
                return;
            }

            foreach (var artifact in _state.Artifacts)
            {
                var name = _namer.Name(artifact);
                if (!artifact.Equipped || artifact.IsBroken)
                {
                    continue;
                }

                var source = BonusSource(artifact.Id);
                foreach (var m in artifact.Bonuses)
                {
                    _modifiers.Add(new Modifier(m.Stat, m.Value, m.Kind, source, name));
                }

                var fame = ArtifactRarities.Fame(artifact.Rarity);
                if (fame > 0f)
                {
                    _modifiers.Add(new Modifier(StatKeys.PrestigeDaily, fame, ModifierKind.Flat, FameSource(artifact.Id), name));
                }
            }
        }

        /// <summary>Takes every artifact bonus out of the modifier service, e.g. when Artifacts is switched off.</summary>
        public int ClearModifiers() => _modifiers.RemoveSourcesStartingWith(SourcePrefix);

        public static string BonusSource(string artifactId) => SourcePrefix + artifactId;

        public static string FameSource(string artifactId) => SourcePrefix + artifactId + ":fame";

        private void NameParts(string? culture, out string? adjective, out string? word)
        {
            var lists = _names?.Entries.Select(e => e.Value).ToList() ?? new List<ArtifactNameList>();
            var cultureLists = lists.Where(l => l.Culture != ArtifactNameList.AnyCulture).ToList();
            var wanted = culture ?? (_world.MainHeroId == null ? null : _world.GetCultureId(_world.MainHeroId));
            var own = cultureLists.Where(l => l.Culture == wanted).ToList();
            if (own.Count == 0)
            {
                // No words for that culture (a bandit, or an overhaul's culture): borrow a random culture's.
                var cultures = cultureLists.Select(l => l.Culture).Distinct().ToList();
                if (cultures.Count > 0)
                {
                    var pick = cultures[_random.Next(cultures.Count)];
                    own = cultureLists.Where(l => l.Culture == pick).ToList();
                }
            }

            var adjectives = own.Where(l => l.Adjective != null).Select(l => l.Adjective!).ToList();
            adjective = adjectives.Count == 0 ? null : adjectives[_random.Next(adjectives.Count)];
            var words = own.Concat(lists.Where(l => l.Culture == ArtifactNameList.AnyCulture)).SelectMany(l => l.Words).Distinct().ToList();
            word = words.Count == 0 ? null : words[_random.Next(words.Count)];
        }

        private List<CampModifier> Roll(ArtifactTypeTemplate type, ArtifactRarity rarity)
        {
            var pool = type.Rolls.ToList();
            var size = ArtifactRarities.Size(rarity);
            var bonuses = new List<CampModifier>();
            for (var i = 0; i < ArtifactRarities.Rolls(rarity) && pool.Count > 0; i++)
            {
                var index = _random.Next(pool.Count);
                var roll = pool[index];
                pool.RemoveAt(index);
                bonuses.Add(new CampModifier(roll.Stat, RollValue(roll, size, _random.NextFloat()), roll.Kind));
            }

            return bonuses;
        }

        /// <summary>
        /// A roll's value: uniform between its min and max, times the rarity's size. Percent values keep three
        /// decimals (0.1%); flat ones are whole and never 0.
        /// </summary>
        public static float RollValue(ArtifactRoll roll, float size, float random)
        {
            var low = Math.Min(roll.Min, roll.Max);
            var high = Math.Max(roll.Min, roll.Max);
            var value = (low + ((high - low) * random)) * size;
            if (roll.Kind == ModifierKind.Percent)
            {
                return (float)Math.Round(value, 3);
            }

            var whole = (float)Math.Round(value);
            if (whole == 0f)
            {
                whole = value < 0f || (value == 0f && high < 0f) ? -1f : 1f;
            }

            return whole;
        }
    }

    /// <summary>Names artifacts with the text ids taken out. Tests and the log use it; the game uses ArtifactTexts.</summary>
    public sealed class PlainArtifactNamer : IArtifactNamer
    {
        public static readonly PlainArtifactNamer Instance = new PlainArtifactNamer();

        public string Name(ArtifactInstance artifact)
        {
            if (artifact.FixedName != null)
            {
                return Strip(artifact.FixedName);
            }

            var noun = Strip(artifact.Noun) is { Length: > 0 } n ? n : "Artifact";
            var adjective = Strip(artifact.Adjective);
            var word = Strip(artifact.Word);
            if (adjective.Length > 0 && word.Length > 0)
            {
                return $"The {adjective} {word}-{noun}";
            }

            if (word.Length > 0)
            {
                return $"The {word}-{noun}";
            }

            return adjective.Length > 0 ? $"The {adjective} {noun}" : $"The {noun}";
        }

        /// <summary>Takes a leading {=id} off a text.</summary>
        public static string Strip(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            if (text!.StartsWith("{=", StringComparison.Ordinal))
            {
                var end = text.IndexOf('}');
                if (end >= 0)
                {
                    return text.Substring(end + 1);
                }
            }

            return text;
        }
    }
}
