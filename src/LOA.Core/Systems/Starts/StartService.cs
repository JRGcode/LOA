using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Systems.Starts
{
    /// <summary>
    /// One concrete start: what the player will be once the game begins. A featured start copies its template;
    /// a random start is a roll of one; a custom start is the player's picks. Plain data, so the start screen can
    /// show it and tests can check it.
    /// </summary>
    public sealed class StartChoice
    {
        public StartChoice(
            StartTemplate template,
            string? cultureId,
            bool? female,
            int? age,
            string? heroName,
            string? face,
            string? equipment,
            int? gold,
            IReadOnlyList<StartSkill> skills,
            IReadOnlyList<StartTrait> traits,
            int focusPoints,
            int attributePoints,
            IReadOnlyList<StartBand> bands,
            IReadOnlyList<string> artifacts,
            string? purpose)
        {
            Template = template;
            CultureId = cultureId;
            Female = female;
            Age = age;
            HeroName = heroName;
            Face = face;
            Equipment = equipment;
            Gold = gold;
            Skills = skills;
            Traits = traits;
            FocusPoints = focusPoints;
            AttributePoints = attributePoints;
            Bands = bands;
            Artifacts = artifacts;
            Purpose = purpose;
        }

        public StartTemplate Template { get; }

        public string StartId => Template.Id;

        /// <summary>The culture LOA picks in character creation. Null for a custom start, where the player picks it.</summary>
        public string? CultureId { get; }

        /// <summary>Null keeps creation's choice, or rolls one for a random start in the game.</summary>
        public bool? Female { get; }

        public int? Age { get; }

        /// <summary>A text id first name. Null keeps creation's name, or for a random start the game makes one for the culture.</summary>
        public string? HeroName { get; }

        public string? Face { get; }

        public string? Equipment { get; }

        public int? Gold { get; internal set; }

        public IReadOnlyList<StartSkill> Skills { get; }

        public IReadOnlyList<StartTrait> Traits { get; }

        public int FocusPoints { get; }

        public int AttributePoints { get; }

        public IReadOnlyList<StartBand> Bands { get; }

        public IReadOnlyList<string> Artifacts { get; }

        public string? Purpose { get; }

        /// <summary>The leveled traits the hero starts owning, at 0 XP. Only a custom start picked in the creator has any.</summary>
        public IReadOnlyList<string> LeveledTraits { get; internal set; } = Array.Empty<string>();

        /// <summary>True when LOA skips the game's culture, face and background stages.</summary>
        public bool SkipsCreation => CultureId != null;
    }

    /// <summary>The player's hero, for applying a start. The game adapter sets these on Hero.MainHero.</summary>
    public interface IStartWorld
    {
        void SetGold(int gold);

        /// <summary>Sets a skill's level. False when the game has no such skill.</summary>
        bool SetSkill(string skillId, int value);

        /// <summary>Adds focus points to a skill, up to the game's limit. False when the game has no such skill.</summary>
        bool AddFocus(string skillId, int amount);

        /// <summary>Sets a trait's level. False when the game has no such trait.</summary>
        bool SetTrait(string traitId, int value);

        void AddUnspentPoints(int focus, int attributes);

        void SetAge(int age);

        /// <summary>Sets the hero's first name from a text id string.</summary>
        void SetFirstName(string name);

        /// <summary>Dresses the hero in a troop's battle and civilian equipment. False when the troop isn't found.</summary>
        bool CopyEquipment(string troopId);

        /// <summary>
        /// Makes a start's companion of this culture and puts them in the player's clan and party, with their
        /// skills, traits and equipment. Returns the new hero's id, or null with the reason it failed.
        /// </summary>
        string? AddCompanion(StartCompanion companion, string? cultureId, out string? reason);
    }

    /// <summary>The LOA systems a start hands things out through. The game build calls the services; tests fake it.</summary>
    public interface IStartActions
    {
        /// <summary>Gives one band. Returns why it failed, or null.</summary>
        string? GiveBand(string templateId, string source);

        /// <summary>Grants an artifact and equips it if its slot is free. Returns why it failed, or null.</summary>
        string? GrantArtifact(string templateId, string source);

        /// <summary>Makes the player own a leveled trait at 0 XP. Returns why it failed, or null.</summary>
        string? GrantLeveledTrait(string traitId);

        /// <summary>Sets the camp purpose. Returns why it failed, or null.</summary>
        string? ChoosePurpose(string purposeId);

        /// <summary>
        /// Schedules an event some days from now, with the start's companions as hero scopes (scope name to hero
        /// id). Returns why it failed, or null.
        /// </summary>
        string? ScheduleEvent(string eventId, int days, IReadOnlyDictionary<string, string> heroes);

        /// <summary>Starts chains whose &lt;Entry type="start"&gt; names this start, with the start's companions as hero scopes.</summary>
        void OnStartChosen(string startId, IReadOnlyDictionary<string, string> heroes);

        bool IsChainRunning(string chainId);

        /// <summary>Starts a chain with the start's companions as hero scopes. Returns why it failed, or null.</summary>
        string? StartChain(string chainId, IReadOnlyDictionary<string, string> heroes);
    }

    /// <summary>
    /// Phase 6: the start screen's logic. Lists the starts, rolls random ones, prices custom picks and applies a
    /// choice to the hero and LOA's systems. Holds no state and never touches the game directly.
    /// </summary>
    public sealed class StartService
    {
        public const string SystemName = "Starts";
        public const string Source = "start";

        private readonly ContentRegistry<StartTemplate>? _starts;
        private readonly ContentRegistry<BandTemplate>? _bands;
        private readonly ContentRegistry<ArtifactTemplate>? _artifacts;
        private readonly ContentRegistry<CampPurposeTemplate>? _purposes;
        private readonly Func<string, string?>? _troopCulture;
        private readonly Func<string, bool>? _skillExists;

        /// <param name="content">The loaded content.</param>
        /// <param name="troopCulture">
        /// A troop's culture id from its troop id, or null when the game isn't there. A band with no cultures of its own
        /// is offered only to its troop's culture, as the camp recruits it; with no lookup it is offered to every culture.
        /// </param>
        /// <param name="skillExists">
        /// Whether the game has a skill, so a roll never picks one of War Sails' skills without War Sails; with no
        /// lookup every listed skill can come up.
        /// </param>
        public StartService(ContentSet? content, Func<string, string?>? troopCulture = null, Func<string, bool>? skillExists = null)
            : this(content?.Starts, content?.Bands, content?.Artifacts, content?.CampPurposes, troopCulture, skillExists)
        {
        }

        public StartService(ContentRegistry<StartTemplate>? starts, ContentRegistry<BandTemplate>? bands,
            ContentRegistry<ArtifactTemplate>? artifacts, ContentRegistry<CampPurposeTemplate>? purposes,
            Func<string, string?>? troopCulture = null, Func<string, bool>? skillExists = null)
        {
            _skillExists = skillExists;
            _starts = starts;
            _bands = bands;
            _artifacts = artifacts;
            _purposes = purposes;
            _troopCulture = troopCulture;
        }

        /// <summary>Every start, in the order the screen lists them: custom, random, then featured, each by order and id.</summary>
        public IReadOnlyList<StartTemplate> All() =>
            _starts == null ? Array.Empty<StartTemplate>()
                : _starts.Entries.Select(e => e.Value)
                    .OrderBy(s => StartTypes.All.ToList().IndexOf(s.Type))
                    .ThenBy(s => s.Order)
                    .ThenBy(s => s.Id, StringComparer.Ordinal)
                    .ToList();

        public StartTemplate? Find(string id) => _starts?.Find(id);

        /// <summary>A featured start exactly as written.</summary>
        public StartChoice Featured(StartTemplate template)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            var hero = template.Hero;
            return new StartChoice(template, template.Culture, hero?.Female, hero?.Age, hero?.Name, hero?.Face, hero?.Equipment, template.Gold,
                hero?.Skills ?? Array.Empty<StartSkill>(), hero?.Traits ?? Array.Empty<StartTrait>(), hero?.FocusPoints ?? 0,
                hero?.AttributePoints ?? 0, template.Bands.ToList(), template.Artifacts.ToList(), template.Purpose);
        }

        /// <summary>
        /// Rolls a random start: a culture, its gear, one of its bands, a camp purpose, a minor artifact, some skills
        /// and traits, the hero's sex and age. Anything content doesn't have is left out rather than failing.
        /// </summary>
        public StartChoice Roll(StartTemplate template, IRandom random)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var roll = template.Roll ?? StartRoll.Default;
            var culture = template.Cultures.Count == 0 ? null : template.Cultures[random.Next(template.Cultures.Count)];
            var cultureId = culture?.CultureId ?? template.Culture;

            var bands = new List<StartBand>();
            var bandIds = culture?.Bands.Where(b => _bands?.Contains(b) ?? false).ToList() ?? new List<string>();
            if (bandIds.Count > 0)
            {
                bands.Add(new StartBand(bandIds[random.Next(bandIds.Count)], 1));
            }

            var purposes = Purposes().ToList();
            var purpose = purposes.Count == 0 ? null : purposes[random.Next(purposes.Count)].Id;

            var artifacts = new List<string>();
            if (roll.ArtifactRarity != null && _artifacts != null)
            {
                var pool = _artifacts.Entries.Select(e => e.Value)
                    .Where(a => a.Rarity == roll.ArtifactRarity && !a.IsUnique && (a.Culture == null || a.Culture == cultureId))
                    .OrderBy(a => a.Id, StringComparer.Ordinal)
                    .ToList();
                if (pool.Count > 0)
                {
                    artifacts.Add(pool[random.Next(pool.Count)].Id);
                }
            }

            var rollable = _skillExists == null ? roll.Skills : roll.Skills.Where(_skillExists).ToList();
            var skills = Pick(rollable, roll.SkillCount, random)
                .Select(s => new StartSkill(s, random.Next(roll.SkillMin, roll.SkillMax + 1), roll.Focus))
                .ToList();
            var traits = Pick(roll.Traits, roll.TraitCount, random)
                .Select(t => new StartTrait(t, random.Next(3) == 0 ? -1 : 1))
                .ToList();
            var female = random.Next(2) == 1;
            var age = random.Next(20, 36);
            return new StartChoice(template, cultureId, female, age, null, null, culture?.Equipment, template.Gold, skills, traits, 0, 0,
                bands, artifacts, purpose);
        }

        /// <summary>
        /// What a custom start's points can buy for a hero of this culture: its offers whose content exists, with
        /// band offers limited to bands of the culture (or of none). With no purpose offers, every purpose is free.
        /// </summary>
        public IReadOnlyList<StartOffer> Offers(StartTemplate template, string? cultureId)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            var offers = template.Offers.Where(o => Exists(o) && (o.Kind != StartOfferKind.Band || FitsCulture(o.Id, cultureId))).ToList();
            if (offers.All(o => o.Kind != StartOfferKind.Purpose))
            {
                offers.InsertRange(0, Purposes().Select(p => new StartOffer(StartOfferKind.Purpose, p.Id, 0, 1, template.Line)));
            }

            return offers;
        }

        /// <summary>The points these picks cost.</summary>
        public static int Cost(IEnumerable<StartOffer> picks) => picks?.Sum(p => p.Cost) ?? 0;

        /// <summary>
        /// Checks a custom start's picks: exactly one purpose, every pick on offer, and the total within the
        /// points. On success <paramref name="choice"/> holds the start; otherwise <paramref name="reason"/> says why.
        /// </summary>
        public bool TryCustom(StartTemplate template, string? cultureId, IReadOnlyList<StartOffer> picks, out StartChoice? choice, out string reason) =>
            TryCustom(template, cultureId, picks, null, out choice, out reason);

        /// <summary>As above, with the points of the power level the player picked; null uses the start's default.</summary>
        public bool TryCustom(StartTemplate template, string? cultureId, IReadOnlyList<StartOffer> picks, int? points, out StartChoice? choice, out string reason)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            choice = null;
            picks ??= Array.Empty<StartOffer>();
            var offers = Offers(template, cultureId);
            foreach (var pick in picks)
            {
                if (!offers.Any(o => o.Kind == pick.Kind && o.Id == pick.Id))
                {
                    reason = $"{pick.Id} is not on offer for this start";
                    return false;
                }
            }

            var purposes = picks.Where(p => p.Kind == StartOfferKind.Purpose).ToList();
            if (purposes.Count != 1)
            {
                reason = "pick exactly one camp purpose";
                return false;
            }

            var cost = Cost(picks);
            var budget = points ?? template.DefaultPoints;
            if (cost > budget)
            {
                reason = $"the picks cost {cost} points and the start has {budget}";
                return false;
            }

            var bands = picks.Where(p => p.Kind == StartOfferKind.Band).Select(p => new StartBand(p.Id, p.Count)).ToList();
            var artifacts = picks.Where(p => p.Kind == StartOfferKind.Artifact).Select(p => p.Id).ToList();
            choice = new StartChoice(template, null, null, null, null, null, null, template.Gold, Array.Empty<StartSkill>(),
                Array.Empty<StartTrait>(), 0, 0, bands, artifacts, purposes[0].Id);
            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Applies a start once the game has begun: the hero's gold, age, name, gear, skills and traits, then the
        /// camp purpose, bands and artifacts, the intro event and the start's chains. Anything that fails is
        /// skipped and listed in the result, so one bad line never stops the rest.
        /// </summary>
        public static IReadOnlyList<string> Apply(StartChoice choice, IStartWorld world, IStartActions actions)
        {
            if (choice == null)
            {
                throw new ArgumentNullException(nameof(choice));
            }

            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            if (actions == null)
            {
                throw new ArgumentNullException(nameof(actions));
            }

            var problems = new List<string>();
            var source = Source + ":" + choice.StartId;
            Try(problems, "gold", () =>
            {
                if (choice.Gold != null)
                {
                    world.SetGold(choice.Gold.Value);
                }
            });

            Try(problems, "age", () =>
            {
                if (choice.Age != null)
                {
                    world.SetAge(choice.Age.Value);
                }
            });

            Try(problems, "name", () =>
            {
                if (choice.HeroName != null)
                {
                    world.SetFirstName(choice.HeroName);
                }
            });

            if (choice.Equipment != null)
            {
                Try(problems, "equipment", () =>
                {
                    if (!world.CopyEquipment(choice.Equipment))
                    {
                        problems.Add($"there is no troop \"{choice.Equipment}\" to copy equipment from");
                    }
                });
            }

            foreach (var skill in choice.Skills)
            {
                Try(problems, "skill " + skill.Id, () =>
                {
                    if (!world.SetSkill(skill.Id, skill.Value))
                    {
                        problems.Add($"there is no skill \"{skill.Id}\"");
                    }
                    else if (skill.Focus > 0)
                    {
                        world.AddFocus(skill.Id, skill.Focus);
                    }
                });
            }

            foreach (var trait in choice.Traits)
            {
                Try(problems, "trait " + trait.Id, () =>
                {
                    if (!world.SetTrait(trait.Id, trait.Value))
                    {
                        problems.Add($"there is no trait \"{trait.Id}\"");
                    }
                });
            }

            if (choice.FocusPoints > 0 || choice.AttributePoints > 0)
            {
                Try(problems, "points", () => world.AddUnspentPoints(choice.FocusPoints, choice.AttributePoints));
            }

            if (choice.Purpose != null)
            {
                Report(problems, "purpose " + choice.Purpose, () => actions.ChoosePurpose(choice.Purpose));
            }

            foreach (var band in choice.Bands)
            {
                for (var i = 0; i < band.Count; i++)
                {
                    Report(problems, "band " + band.TemplateId, () => actions.GiveBand(band.TemplateId, source));
                }
            }

            foreach (var artifact in choice.Artifacts)
            {
                Report(problems, "artifact " + artifact, () => actions.GrantArtifact(artifact, source));
            }

            foreach (var trait in choice.LeveledTraits)
            {
                Report(problems, "leveled trait " + trait, () => actions.GrantLeveledTrait(trait));
            }

            var template = choice.Template;

            // Companions come before the intro and chains, which know them by their scope names.
            var heroes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var companion in template.Companions)
            {
                Try(problems, "companion " + companion.Scope, () =>
                {
                    var heroId = world.AddCompanion(companion, companion.Culture ?? choice.CultureId ?? template.Culture, out var reason);
                    if (heroId == null)
                    {
                        problems.Add($"companion \"{companion.Scope}\" was not made: {reason ?? "unknown reason"}");
                    }
                    else
                    {
                        heroes[companion.Scope] = heroId;
                    }
                });
            }

            if (template.IntroEvent != null)
            {
                Report(problems, "intro " + template.IntroEvent, () => actions.ScheduleEvent(template.IntroEvent, template.IntroDelayDays, heroes));
            }

            Try(problems, "start chains", () => actions.OnStartChosen(choice.StartId, heroes));
            foreach (var chain in template.Chains)
            {
                Report(problems, "chain " + chain, () => actions.IsChainRunning(chain) ? null : actions.StartChain(chain, heroes));
            }

            return problems;
        }

        private IEnumerable<CampPurposeTemplate> Purposes() =>
            _purposes == null ? Enumerable.Empty<CampPurposeTemplate>()
                : _purposes.Entries.Select(e => e.Value).Where(p => !p.Upcoming).OrderBy(p => p.Order).ThenBy(p => p.Id, StringComparer.Ordinal);

        private bool Exists(StartOffer offer)
        {
            switch (offer.Kind)
            {
                case StartOfferKind.Band:
                    return _bands?.Contains(offer.Id) ?? false;
                case StartOfferKind.Artifact:
                    return _artifacts?.Contains(offer.Id) ?? false;
                default:
                    return _purposes?.Find(offer.Id) is CampPurposeTemplate purpose && !purpose.Upcoming;
            }
        }

        private bool FitsCulture(string bandId, string? cultureId)
        {
            var band = _bands?.Find(bandId);
            if (band == null)
            {
                return false;
            }

            if (cultureId == null || (band.Cultures.Count == 0 && _troopCulture == null))
            {
                return true;
            }

            string? troopCulture = null;
            if (band.Cultures.Count == 0)
            {
                try
                {
                    troopCulture = _troopCulture!(band.TroopId);
                }
                catch (Exception)
                {
                    return true;
                }
            }

            return band.IsForCulture(cultureId, troopCulture);
        }

        private static List<string> Pick(IReadOnlyList<string> pool, int count, IRandom random)
        {
            var left = pool.Distinct().ToList();
            var picked = new List<string>();
            while (picked.Count < count && left.Count > 0)
            {
                var index = random.Next(left.Count);
                picked.Add(left[index]);
                left.RemoveAt(index);
            }

            return picked;
        }

        private static void Try(List<string> problems, string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                problems.Add($"{what}: {ex.Message}");
            }
        }

        private static void Report(List<string> problems, string what, Func<string?> action)
        {
            try
            {
                var failure = action();
                if (failure != null)
                {
                    problems.Add($"{what}: {failure}");
                }
            }
            catch (Exception ex)
            {
                problems.Add($"{what}: {ex.Message}");
            }
        }
    }
}
