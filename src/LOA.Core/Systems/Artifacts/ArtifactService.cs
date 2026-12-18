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

    public interface IArtifactLocation
    {
        string? LocalCultureId { get; }
    }

    public interface IArtifactSmithWorld
    {
        string? AvailableSmithTown { get; }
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

        /// <summary>Sales need a town's merchants (the notes batch after C25).</summary>
        NotInTownToSell,

        NotEnoughGold,

        /// <summary>It has been improved as far as it goes (batch 2 note 9).</summary>
        FullyImproved,

        NotEnoughPrestige,

        InvalidSlot,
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

        /// <summary>Gold paid, for a repair, or gold received, for a sale.</summary>
        public int Gold { get; }

        public static ArtifactResult Fail(ArtifactFailure failure, ArtifactInstance? artifact = null) => new ArtifactResult(failure, artifact, null, 0);

        public static ArtifactResult Success(ArtifactInstance artifact, ArtifactInstance? replaced = null, int gold = 0) =>
            new ArtifactResult(ArtifactFailure.None, artifact, replaced, gold);
    }

    /// <summary>What a repair of every damaged artifact did.</summary>
    public sealed class ArtifactRepairAllResult
    {
        internal ArtifactRepairAllResult(ArtifactFailure failure, int count, int gold)
        {
            Failure = failure;
            Count = count;
            Gold = gold;
        }

        public bool Ok => Failure == ArtifactFailure.None;

        public ArtifactFailure Failure { get; }

        public int Count { get; }

        public int Gold { get; }
    }

    /// <summary>
    /// The artifact rules (C12), with no game code. Design: "Troops and rewards", Artifacts. Artifacts are
    /// granted by content (rewards, loot, events), go in one carried or camp slot, give their bonuses through the
    /// modifier service while equipped and not broken, wear down with use and are repaired in towns for gold.
    /// Famed and illustrious ones add Prestige each day while equipped and not broken.
    /// </summary>
    public sealed partial class ArtifactService
    {
        public const string SystemName = "Artifacts";

        /// <summary>Every artifact bonus's source id starts with this, so they can all be cleared at once.</summary>
        public const string SourcePrefix = "loa_artifact:";

        /// <summary>Durability each equipped artifact loses in a battle the player fights.</summary>
        public const float BattleWearAmount = 2f;

        // A fraction of one day's wear. Keeps rounding from adding a day after thousands of daily ticks.
        private const double WearTolerance = 1e-7;

        /// <summary>How many times Prestige can improve one artifact (batch 2 note 9).</summary>
        public const int MaxImprovements = 3;

        /// <summary>Each improvement raises every bonus by this share of its rolled size.</summary>
        public const float ImprovementStep = 0.15f;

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
            IRandom random, IGameClock clock, IArtifactNamer? namer = null, bool enabled = true, double daysInYear = LoaServices.DefaultDaysInYear)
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
            DaysInYear = daysInYear > 0d && !double.IsInfinity(daysInYear) ? daysInYear : LoaServices.DefaultDaysInYear;
        }

        public ArtifactState State => _state;

        public bool Enabled => _enabled;

        public double DaysInYear { get; }

        public IReadOnlyList<ArtifactInstance> Owned => _state.Artifacts;

        /// <summary>Every loaded artifact content, by id.</summary>
        public IEnumerable<ArtifactTemplate> Templates => _templates?.Entries.Select(e => e.Value) ?? Enumerable.Empty<ArtifactTemplate>();

        public ArtifactTemplate? FindTemplate(string id) => _templates?.Find(id);

        public ArtifactTypeTemplate? FindType(string id) => _types?.Find(id);

        public ArtifactInstance? Find(string id) => _state.Find(id);

        public ArtifactInstance? InSlot(string slot) => _state.InSlot(slot);

        public string EquipDestination(ArtifactInstance artifact) => artifact.Slot == ArtifactSlots.Trinket
            ? ArtifactSlots.Trinkets.FirstOrDefault(slot => _state.InSlot(slot) == null) ?? ArtifactSlots.Trinket
            : artifact.Slot;

        public string NameOf(ArtifactInstance artifact) => _namer.Name(artifact);

        /// <summary>The artifact's description from its content, or null.</summary>
        public string? DescriptionOf(ArtifactInstance artifact) => FindTemplate(artifact.TemplateId)?.Description
            ?? (artifact.Rarity == ArtifactRarity.Illustrious && artifact.FixedName == null
                ? FindType(artifact.TypeId)?.IllustriousDescription(artifact.Adjective, artifact.Word) : null);

        /// <summary>Batch 4 note 3: a unique's own story from its <c>story=</c> attribute, shown under when it was found. Null when it has none.</summary>
        public string? StoryOf(ArtifactInstance artifact) => FindTemplate(artifact.TemplateId)?.Story;

        /// <summary>The art shown when nothing better exists.</summary>
        public const string DefaultArt = OwnArt + "default";

        /// <summary>LOA's own artifact art. Its rarity rings are in <c>frame/</c>.</summary>
        private const string OwnArt = "LOA/LoaArt/artifact/";

        /// <summary>
        /// The art to try for it, best first; the screen shows the first file that exists, else its default.
        /// An artifact's own <c>art=</c> comes first (a unique's portrait), then its <c>fallbackArt=</c>. Then its
        /// type's art for its rarity, <c>&lt;type art&gt;_&lt;rarity&gt;</c>, which a content pack may supply, then
        /// the type's art. LOA ships one picture per type and draws the rarity as a ring over it (<see cref="RingOf"/>).
        /// </summary>
        public IReadOnlyList<string> ArtOf(ArtifactInstance artifact)
        {
            var list = new List<string>();
            var template = FindTemplate(artifact.TemplateId);
            if (template?.Art != null)
            {
                list.Add(template.Art);
            }

            if (template?.FallbackArt != null)
            {
                list.Add(template.FallbackArt);
            }

            var type = FindType(artifact.TypeId)?.Art;
            if (type != null)
            {
                list.Add(type + "_" + RarityId(artifact.Rarity));
                list.Add(type);
            }

            return list;
        }

        /// <summary>
        /// The rarity ring drawn over <paramref name="shownArt"/>, the art the screen shows for it, or null for none.
        /// LOA's type pictures and its default serve every rarity, so the ring tells a famed helm from a common one.
        /// A common artifact gets none, and nor does art drawn for one artifact or a pack's own art, which carry their
        /// own frames.
        /// </summary>
        public string? RingOf(ArtifactInstance artifact, string shownArt)
        {
            if (artifact.Rarity == ArtifactRarity.Common || !shownArt.StartsWith(OwnArt, StringComparison.Ordinal))
            {
                return null;
            }

            return shownArt == DefaultArt || shownArt == FindType(artifact.TypeId)?.Art
                ? OwnArt + "frame/" + RarityId(artifact.Rarity)
                : null;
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

            return Grant(template, source);
        }

        /// <summary>
        /// Makes a new artifact of a random type that rolls its bonuses and gives it to the player, stored: famed or
        /// masterwork by the given chances, otherwise common. For finds and bargains in events.
        /// </summary>
        public ArtifactResult GrantRandom(float famedChance, float masterworkChance, string source)
        {
            if (!_enabled)
            {
                return ArtifactResult.Fail(ArtifactFailure.Disabled);
            }

            var types = _types?.Entries.Select(entry => entry.Value).Where(Findable)
                .OrderBy(type => type.Id, StringComparer.Ordinal).ToList();
            if (types == null || types.Count == 0)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            var picked = types[_random.Next(types.Count)];
            var roll = _random.NextFloat();
            var rarity = roll < masterworkChance ? ArtifactRarity.Masterwork
                : roll < masterworkChance + famedChance ? ArtifactRarity.Famed : ArtifactRarity.Common;
            var template = new ArtifactTemplate(picked.Id, picked.Id, rarity, null, null, null, null, null,
                Array.Empty<CampModifier>(), null, string.Empty, 0);
            return Grant(template, source);
        }

        /// <summary>Which slots' artifacts can turn up: figureheads need War Sails.</summary>
        public Func<string, bool> SlotAvailable { get; set; } = _ => true;

        private bool Findable(ArtifactTypeTemplate type) => type.Rolls.Count > 0 && type.RandomFinds && SlotAvailable(type.Slot);

        internal string? SmithTown => _enabled && _artifactWorld is IArtifactSmithWorld smith ? smith.AvailableSmithTown : null;

        internal bool HasSmithStock => _types?.Entries.Any(entry => entry.Value.Rolls.Count > 0 && entry.Value.RandomFinds) == true;

        internal IReadOnlyList<ArtifactInstance> RollSmithStock(string source, float famedChance, float masterworkChance)
        {
            if (SmithTown == null || !HasSmithStock)
            {
                return Array.Empty<ArtifactInstance>();
            }

            var types = _types!.Entries.Select(entry => entry.Value).Where(Findable).ToList();
            var available = new List<ArtifactTypeTemplate>(types);
            var offers = new List<ArtifactInstance>(3);
            for (var index = 0; index < 3; index++)
            {
                if (available.Count == 0)
                {
                    available.AddRange(types);
                }

                var pick = _random.Next(available.Count);
                var type = available[pick];
                available.RemoveAt(pick);
                var roll = _random.NextFloat();
                var rarity = roll < masterworkChance ? ArtifactRarity.Masterwork
                    : roll < masterworkChance + famedChance ? ArtifactRarity.Famed : ArtifactRarity.Common;
                var artifact = RollCommission(type.Id, rarity, source).Artifact;
                if (artifact != null)
                {
                    offers.Add(artifact);
                }
            }

            return offers;
        }

        internal int SmithPrice(ArtifactInstance artifact)
        {
            // Price above the town's buyback quote.
            var value = SellPrice(artifact);
            return value + (value + 1) / 2;
        }

        internal bool CanBuyFromSmith(ArtifactInstance artifact, int price, string town) =>
            SmithTown == town && Find(artifact.Id) == null && price > 0
            && _world.MainHeroId is string hero && _world.GetGold(hero) >= price;

        internal bool BuyFromSmith(ArtifactInstance artifact, int price, string town)
        {
            if (!CanBuyFromSmith(artifact, price, town) || _world.MainHeroId is not string hero)
            {
                return false;
            }

            _world.ChangeGold(hero, -price);
            _state.Add(artifact);
            return true;
        }

        internal ArtifactResult RollCommission(string typeId, ArtifactRarity rarity, string source)
        {
            if (!_enabled)
            {
                return ArtifactResult.Fail(ArtifactFailure.Disabled);
            }

            var template = new ArtifactTemplate(typeId, typeId, rarity, null, null, null, null, null,
                Array.Empty<CampModifier>(), null, string.Empty, 0);
            return RollArtifact(template, source);
        }

        internal ArtifactResult KeepCommission(ArtifactInstance artifact)
        {
            if (!_enabled || Find(artifact.Id) != null)
            {
                return ArtifactResult.Fail(!_enabled ? ArtifactFailure.Disabled : ArtifactFailure.AlreadyOwned);
            }

            _state.Add(artifact);
            return ArtifactResult.Success(artifact);
        }

        internal ArtifactResult SellCommission(ArtifactInstance artifact, int quotedPrice)
        {
            if (!_enabled || _world.MainHeroId == null || quotedPrice <= 0 || Find(artifact.Id) != null)
            {
                return ArtifactResult.Fail(!_enabled ? ArtifactFailure.Disabled : ArtifactFailure.NotFound);
            }

            _world.ChangeGold(_world.MainHeroId, quotedPrice);
            return ArtifactResult.Success(artifact, gold: quotedPrice);
        }

        private ArtifactResult Grant(ArtifactTemplate template, string source)
        {
            var result = RollArtifact(template, source);
            if (result.Artifact == null)
            {
                return result;
            }

            _state.Add(result.Artifact);
            _state.NewlyFound.Add(result.Artifact);
            if (template.Item != null)
            {
                _artifactWorld?.GiveItem(template.Item);
            }

            Refresh();
            return result;
        }

        private ArtifactResult RollArtifact(ArtifactTemplate template, string source)
        {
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
                var common = template.Rarity == ArtifactRarity.Common;
                var culture = template.Culture ?? (common ? (_artifactWorld as IArtifactLocation)?.LocalCultureId
                    : _world.MainHeroId == null ? null : _world.GetCultureId(_world.MainHeroId));
                NameParts(culture, template.Rarity, common && template.Culture == null, out var adjective, out var word, out var quality);
                artifact.Adjective = adjective;
                artifact.Word = word;
                artifact.NameQuality = quality;
            }

            artifact.Bonuses.AddRange(template.Bonuses.Count > 0 ? template.Bonuses : Roll(type, template.Rarity));
            artifact.Record(_clock.Now, ArtifactEvents.Found, source ?? string.Empty);
            return ArtifactResult.Success(artifact);
        }

        /// <summary>Puts an artifact in its slot. Whatever was there goes back to storage.</summary>
        public ArtifactResult Equip(string id, string? position = null)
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

            if (position != null && position != artifact.Slot
                && (artifact.Slot != ArtifactSlots.Trinket || !ArtifactSlots.Trinkets.Contains(position)))
            {
                return ArtifactResult.Fail(ArtifactFailure.InvalidSlot, artifact);
            }

            var destination = position ?? EquipDestination(artifact);
            var replaced = _state.InSlot(destination);
            if (replaced != null)
            {
                replaced.Equipped = false;
                replaced.EquippedTrinketSlot = null;
            }

            artifact.EquippedTrinketSlot = destination == artifact.Slot ? null : destination;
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
            artifact.EquippedTrinketSlot = null;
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
            Refresh();
            return ArtifactResult.Success(artifact, gold: cost);
        }

        /// <summary>Every owned artifact that isn't at full durability, stored ones too.</summary>
        public IReadOnlyList<ArtifactInstance> Damaged => _state.Artifacts.Where(a => a.Durability < ArtifactInstance.FullDurability).ToList();

        /// <summary>The gold to repair every damaged artifact now.</summary>
        public int RepairAllCost() => Damaged.Sum(RepairCost);

        /// <summary>
        /// Repairs every damaged artifact. It needs a town and the gold for all of them; short of that, nothing is
        /// repaired. The price is the one quoted: a repaired artifact's own discount doesn't change it midway.
        /// </summary>
        public ArtifactRepairAllResult RepairAll()
        {
            var damaged = Damaged;
            if (damaged.Count == 0)
            {
                return new ArtifactRepairAllResult(ArtifactFailure.NotDamaged, 0, 0);
            }

            if (_artifactWorld == null || !_artifactWorld.InTown())
            {
                return new ArtifactRepairAllResult(ArtifactFailure.NotInTown, 0, 0);
            }

            var cost = RepairAllCost();
            var hero = _world.MainHeroId;
            if (hero == null || _world.GetGold(hero) < cost)
            {
                return new ArtifactRepairAllResult(ArtifactFailure.NotEnoughGold, 0, 0);
            }

            _world.ChangeGold(hero, -cost);
            foreach (var artifact in damaged)
            {
                artifact.Durability = ArtifactInstance.FullDurability;
            }

            Refresh();
            return new ArtifactRepairAllResult(ArtifactFailure.None, damaged.Count, cost);
        }

        /// <summary>Its bonuses as they apply now: the rolled values, raised by its improvements.</summary>
        public static List<CampModifier> BonusesOf(ArtifactInstance artifact)
        {
            var factor = 1f + ImprovementStep * Math.Max(0, Math.Min(MaxImprovements, artifact.Improvements));
            // Bands and unit caps are whole numbers however much an improvement raises them (2 x 1.45 is 3, not 2.9).
            return artifact.Bonuses.Select(b => new CampModifier(b.Stat,
                StatKeys.IsWholeNumber(b.Stat) ? (float)Math.Round(b.Value * factor, MidpointRounding.AwayFromZero) : b.Value * factor, b.Kind)).ToList();
        }

        /// <summary>
        /// The Prestige the next improvement costs (batch 2 note 9, a use for Prestige as in CK3): the rarity's base
        /// times the improvement's number, so the third costs three times the first. 0 when it can't be improved.
        /// </summary>
        public static int ImproveCost(ArtifactInstance artifact)
        {
            if (artifact.Improvements >= MaxImprovements)
            {
                return 0;
            }

            return ArtifactRarities.ImprovePrestige(artifact.Rarity) * (artifact.Improvements + 1);
        }

        /// <summary>
        /// Spends Prestige to improve an artifact, raising its bonuses. Like a repair it needs a town's smiths, unless
        /// <paramref name="force"/> (the console), which also skips the cost.
        /// </summary>
        public ArtifactResult Improve(string id, bool force = false)
        {
            if (!_enabled && !force)
            {
                return ArtifactResult.Fail(ArtifactFailure.Disabled);
            }

            var artifact = _state.Find(id);
            if (artifact == null)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            if (artifact.Improvements >= MaxImprovements)
            {
                return ArtifactResult.Fail(ArtifactFailure.FullyImproved, artifact);
            }

            var cost = force ? 0 : ImproveCost(artifact);
            if (!force)
            {
                if (_artifactWorld == null || !_artifactWorld.InTown())
                {
                    return ArtifactResult.Fail(ArtifactFailure.NotInTown, artifact);
                }

                if (_prestige == null || !_prestige.TrySpend(cost))
                {
                    return ArtifactResult.Fail(ArtifactFailure.NotEnoughPrestige, artifact);
                }
            }

            artifact.Improvements++;
            Refresh();
            return ArtifactResult.Success(artifact, gold: cost);
        }

        /// <summary>
        /// What a town's merchants pay by rarity and type, raised by <see cref="ImprovementStep"/> for each
        /// improvement, as its bonuses are, with half paid for a broken artifact.
        /// </summary>
        public int SellPrice(ArtifactInstance artifact)
        {
            var price = ArtifactRarities.SellGold(artifact.Rarity, FindType(artifact.TypeId)?.Value ?? 1f);
            var improvements = Math.Max(0, Math.Min(MaxImprovements, artifact.Improvements));
            price = (int)Math.Round(price * (1d + Math.Round(ImprovementStep, 4) * improvements), MidpointRounding.AwayFromZero);
            return artifact.IsBroken ? (price + 1) / 2 : price;
        }

        /// <summary>Sells an artifact to a town's merchants for <see cref="SellPrice"/>. It is gone for good.</summary>
        public ArtifactResult Sell(string id)
        {
            var artifact = _state.Find(id);
            if (artifact == null)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            if (_artifactWorld == null || !_artifactWorld.InTown())
            {
                return ArtifactResult.Fail(ArtifactFailure.NotInTownToSell, artifact);
            }

            var hero = _world.MainHeroId;
            if (hero == null)
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound, artifact);
            }

            var price = SellPrice(artifact);
            _state.Remove(artifact);
            _world.ChangeGold(hero, price);
            Refresh();
            return ArtifactResult.Success(artifact, gold: price);
        }

        /// <summary>How much durability wear takes now for each point of base wear, from artifact_wear.</summary>
        public float WearFactor => Math.Max(0f, _modifiers.Calculate(StatKeys.ArtifactWear).ApplyTo(1f));

        private static double BattleWearFactor(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Masterwork: return 0.5f;
                case ArtifactRarity.Famed: return 0.25f;
                case ArtifactRarity.Illustrious: return 0.1f;
                default: return 1f;
            }
        }

        private double DailyWear(ArtifactRarity rarity)
        {
            var serviceYears = rarity switch
            {
                ArtifactRarity.Masterwork => 5,
                ArtifactRarity.Famed => 20,
                ArtifactRarity.Illustrious => 50,
                _ => 1,
            };
            return ArtifactInstance.FullDurability / (DaysInYear * serviceYears);
        }

        /// <summary>Days of equipped use left at the current passive wear rate. Battles add separate wear.</summary>
        public double RemainingServiceDays(ArtifactInstance artifact)
        {
            if (artifact.IsBroken)
            {
                return 0;
            }

            var dailyLoss = DailyWear(artifact.Rarity) * WearFactor;
            return dailyLoss > 0d
                ? Math.Max(1d, Math.Ceiling(artifact.PreciseDurability / dailyLoss - WearTolerance))
                : double.PositiveInfinity;
        }

        /// <summary>The day's wear on equipped artifacts. Returns those it broke.</summary>
        public IReadOnlyList<ArtifactInstance> DailyTick() => ApplyWear(DailyWear);

        /// <summary>A battle's wear on equipped artifacts. Returns those it broke.</summary>
        public IReadOnlyList<ArtifactInstance> BattleWear() => Wear(BattleWearAmount);

        /// <summary>Takes durability from every equipped, unbroken artifact, changed by artifact_wear. Returns those it broke.</summary>
        public IReadOnlyList<ArtifactInstance> Wear(float amount) =>
            amount > 0f ? ApplyWear(rarity => amount * BattleWearFactor(rarity)) : Array.Empty<ArtifactInstance>();

        private IReadOnlyList<ArtifactInstance> ApplyWear(Func<ArtifactRarity, double> baseWear)
        {
            var broken = new List<ArtifactInstance>();
            if (!_enabled)
            {
                return broken;
            }

            var factor = WearFactor;
            if (factor == 0f)
            {
                return broken;
            }

            foreach (var artifact in _state.Equipped.Where(a => !a.IsBroken).ToList())
            {
                var loss = baseWear(artifact.Rarity) * factor;
                var remaining = artifact.PreciseDurability - loss;
                artifact.PreciseDurability = remaining <= loss * WearTolerance ? 0d : remaining;
                if (artifact.IsBroken)
                {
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
                foreach (var m in BonusesOf(artifact))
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

        private void NameParts(string? culture, ArtifactRarity rarity, bool regional, out string? adjective, out string? word, out string quality)
        {
            var lists = _names?.Entries.Select(e => e.Value).ToList() ?? new List<ArtifactNameList>();
            var cultureLists = lists.Where(l => l.Culture != ArtifactNameList.AnyCulture).ToList();
            var own = cultureLists.Where(l => l.Culture == culture).ToList();
            // Common finds mostly match the region. Merchants and travellers also carry imports.
            var imports = regional && own.Count > 0 && cultureLists.Any(list => list.Culture != culture) && _random.Next(4) == 0;
            if (own.Count == 0 || imports)
            {
                var cultures = cultureLists.Where(list => !imports || list.Culture != culture).Select(l => l.Culture).Distinct().ToList();
                if (cultures.Count > 0)
                {
                    var pick = cultures[_random.Next(cultures.Count)];
                    own = cultureLists.Where(l => l.Culture == pick).ToList();
                }
            }

            var adjectives = own.Where(l => l.Adjective != null).Select(l => l.Adjective!).ToList();
            adjective = adjectives.Count == 0 ? null : adjectives[_random.Next(adjectives.Count)];
            var nameLists = own.Concat(lists.Where(l => l.Culture == ArtifactNameList.AnyCulture)).ToList();
            var words = nameLists.SelectMany(l => l.Words).Distinct().ToList();
            word = words.Count == 0 ? null : words[_random.Next(words.Count)];
            var qualities = nameLists.SelectMany(l => l.Qualities).Where(q => q.Rarity == rarity).Select(q => q.Text).Distinct().ToList();
            quality = qualities.Count > 0 ? qualities[_random.Next(qualities.Count)] : rarity switch
            {
                ArtifactRarity.Masterwork => "{=loa_artifact_name_quality_masterwork}Masterforged",
                ArtifactRarity.Famed => "{=loa_artifact_name_quality_famed}Storied",
                ArtifactRarity.Illustrious => "{=loa_artifact_name_quality_illustrious}Peerless",
                _ => "{=loa_artifact_name_quality_common}Fine",
            };
        }

        private List<CampModifier> Roll(ArtifactTypeTemplate type, ArtifactRarity rarity)
        {
            // An extra band is too strong for a common artifact to carry.
            var pool = type.Rolls.Where(r => rarity != ArtifactRarity.Common || r.Stat != StatKeys.RosterCapacity).ToList();
            var size = ArtifactRarities.Size(rarity);
            var bonuses = new List<CampModifier>();
            for (var i = 0; i < ArtifactRarities.Rolls(rarity) && pool.Count > 0; i++)
            {
                var matching = i == 0 && type.WeaponFamily is string family
                    ? pool.Where(candidate => ArtifactWeapons.Matches(family, candidate.Stat)).ToList()
                    : pool;
                var choices = matching.Count > 0 ? matching : pool;
                var roll = choices[_random.Next(choices.Count)];
                pool.Remove(roll);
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
            if (artifact.NameQuality != null)
            {
                var title = string.Join(" ", new[] { Strip(artifact.NameQuality), adjective, noun }.Where(part => part.Length > 0));
                return word.Length > 0 ? $"{title} of the {word}" : title;
            }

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
