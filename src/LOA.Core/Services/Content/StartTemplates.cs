using System;
using System.Collections.Generic;

namespace LOA.Services.Content
{
    /// <summary>The three kinds of LOA start (Phase 6, Overview, Starting a game).</summary>
    public static class StartTypes
    {
        /// <summary>A hand-made character with an intro event and a story chain.</summary>
        public const string Featured = "featured";

        /// <summary>A generated character: culture, traits, skills, a band, a camp purpose and a minor artifact.</summary>
        public const string Random = "random";

        /// <summary>Bannerlord's own character creation, then LOA's picks from a points budget.</summary>
        public const string Custom = "custom";

        /// <summary>Every type, in the order the start screen lists them: the open starts, then the narrative campaigns.</summary>
        public static IReadOnlyList<string> All { get; } = new[] { Custom, Random, Featured };

        /// <summary>True for a start the screen lists under "Narrative campaigns": a hand-made character with a story.</summary>
        public static bool IsNarrative(string? type) => type == Featured;
    }

    /// <summary>How much story a start comes with, shown on its card the way Realms in Exile marks its characters.</summary>
    public static class StartStoryLevels
    {
        public const string Low = "low";
        public const string Medium = "medium";
        public const string High = "high";

        public static IReadOnlyList<string> All { get; } = new[] { Low, Medium, High };
    }

    /// <summary>A &lt;Skill id="OneHanded" value="80" [focus="2"]/&gt;: a starting skill level and focus points in it.</summary>
    public sealed class StartSkill
    {
        public StartSkill(string id, int value, int focus)
        {
            Id = id;
            Value = value;
            Focus = focus;
        }

        /// <summary>The game's skill id, e.g. "OneHanded" or "Leadership".</summary>
        public string Id { get; }

        public int Value { get; }

        public int Focus { get; }
    }

    /// <summary>A &lt;Trait id="valor" value="1"/&gt;: a starting trait level from -2 to 2.</summary>
    public sealed class StartTrait
    {
        public StartTrait(string id, int value)
        {
            Id = id;
            Value = value;
        }

        /// <summary>mercy, valor, honor, generosity or calculating.</summary>
        public string Id { get; }

        public int Value { get; }
    }

    /// <summary>A &lt;Band template="loa:..." count="1"/&gt;: bands the start gives.</summary>
    public sealed class StartBand
    {
        public StartBand(string templateId, int count)
        {
            TemplateId = templateId;
            Count = count;
        }

        public string TemplateId { get; }

        public int Count { get; }
    }

    /// <summary>
    /// A featured start's &lt;Hero&gt;: who the player is. Anything left out keeps what character creation gave.
    /// </summary>
    public sealed class StartHero
    {
        public StartHero(string? name, bool? female, int? age, string? face, string? equipment, int focusPoints, int attributePoints,
            IReadOnlyList<StartSkill> skills, IReadOnlyList<StartTrait> traits)
        {
            Name = name;
            Female = female;
            Age = age;
            Face = face;
            Equipment = equipment;
            FocusPoints = focusPoints;
            AttributePoints = attributePoints;
            Skills = skills;
            Traits = traits;
        }

        /// <summary>The hero's first name, a text id, e.g. "{=loa_start_varek_hero}Varek".</summary>
        public string? Name { get; }

        public bool? Female { get; }

        public int? Age { get; }

        /// <summary>A body properties key from the game's face generator. Null uses a face from the culture.</summary>
        public string? Face { get; }

        /// <summary>A troop id whose battle and civilian equipment the hero starts in, e.g. "sturgian_veteran_warrior".</summary>
        public string? Equipment { get; }

        /// <summary>Unspent focus points added on top of creation's.</summary>
        public int FocusPoints { get; }

        /// <summary>Unspent attribute points added on top of creation's.</summary>
        public int AttributePoints { get; }

        public IReadOnlyList<StartSkill> Skills { get; }

        public IReadOnlyList<StartTrait> Traits { get; }
    }

    /// <summary>
    /// A featured start's &lt;Companion scope="sworn" name="{=..}Ingrith" [female] [age] [culture] [template] [face]
    /// [equipment]&gt;: a wanderer made for the start, already in the player's clan and party. The scope names them to
    /// the start's intro event and chains.
    /// </summary>
    public sealed class StartCompanion
    {
        public StartCompanion(string scope, string name, bool? female, int? age, string? culture, string? template, string? face, string? equipment,
            IReadOnlyList<StartSkill> skills, IReadOnlyList<StartTrait> traits, int line)
        {
            Scope = scope;
            Name = name;
            Female = female;
            Age = age;
            Culture = culture;
            Template = template;
            Face = face;
            Equipment = equipment;
            Skills = skills;
            Traits = traits;
            Line = line;
        }

        /// <summary>The scope name the intro event and the start's chains know the companion by.</summary>
        public string Scope { get; }

        /// <summary>The companion's first name, a text id.</summary>
        public string Name { get; }

        public bool? Female { get; }

        public int? Age { get; }

        /// <summary>The game's culture id. Null uses the start's culture.</summary>
        public string? Culture { get; }

        /// <summary>A wanderer character id to make the companion from. Null picks one of the culture and sex.</summary>
        public string? Template { get; }

        public string? Face { get; }

        public string? Equipment { get; }

        public IReadOnlyList<StartSkill> Skills { get; }

        public IReadOnlyList<StartTrait> Traits { get; }

        public int Line { get; }
    }

    /// <summary>
    /// A random start's &lt;Culture id="sturgia" [equipment="troop"] bands="loa:a loa:b"/&gt;: a culture it can roll,
    /// the gear for it and the bands it can start with.
    /// </summary>
    public sealed class StartCultureOption
    {
        public StartCultureOption(string cultureId, string? equipment, IReadOnlyList<string> bands)
        {
            CultureId = cultureId;
            Equipment = equipment;
            Bands = bands;
        }

        /// <summary>The game's culture id, e.g. "sturgia".</summary>
        public string CultureId { get; }

        public string? Equipment { get; }

        public IReadOnlyList<string> Bands { get; internal set; }
    }

    /// <summary>
    /// A random start's &lt;Roll&gt;: how many skills and traits it rolls and how high, and the rarity of the minor
    /// artifact. Everything has a default, so the element can be left out.
    /// </summary>
    public sealed class StartRoll
    {
        /// <summary>The game's skills, for rolls that don't list their own.</summary>
        public static IReadOnlyList<string> DefaultSkills { get; } = new[]
        {
            "OneHanded", "TwoHanded", "Polearm", "Bow", "Crossbow", "Throwing", "Riding", "Athletics", "Crafting",
            "Scouting", "Tactics", "Roguery", "Charm", "Leadership", "Trade", "Steward", "Medicine", "Engineering",
            "Mariner", "Boatswain", "Shipmaster", // War Sails; a game without it leaves them out of rolls
        };

        /// <summary>The game's personality traits, for rolls that don't list their own.</summary>
        public static IReadOnlyList<string> DefaultTraits { get; } = new[] { "mercy", "valor", "honor", "generosity", "calculating" };

        public static StartRoll Default { get; } = new StartRoll(3, 30, 80, 1, 2, LOA.Services.Content.ArtifactRarity.Common, DefaultSkills, DefaultTraits);

        public StartRoll(int skillCount, int skillMin, int skillMax, int traitCount, int focus, LOA.Services.Content.ArtifactRarity? artifactRarity,
            IReadOnlyList<string> skills, IReadOnlyList<string> traits)
        {
            SkillCount = skillCount;
            SkillMin = skillMin;
            SkillMax = skillMax;
            TraitCount = traitCount;
            Focus = focus;
            ArtifactRarity = artifactRarity;
            Skills = skills;
            Traits = traits;
        }

        public int SkillCount { get; }

        public int SkillMin { get; }

        public int SkillMax { get; }

        public int TraitCount { get; }

        /// <summary>Focus points put in each rolled skill.</summary>
        public int Focus { get; }

        /// <summary>The rarity of the minor artifact. Null gives none.</summary>
        public LOA.Services.Content.ArtifactRarity? ArtifactRarity { get; }

        public IReadOnlyList<string> Skills { get; }

        public IReadOnlyList<string> Traits { get; }
    }

    /// <summary>What a custom start's &lt;Offer&gt; offers.</summary>
    public enum StartOfferKind
    {
        Purpose,
        Band,
        Artifact,
    }

    /// <summary>
    /// A custom start's &lt;Offer purpose|band|artifact="loa:..." cost="3" [count="1"]/&gt;: something the player can
    /// buy with the start's points. The player takes exactly one purpose and any bands and artifacts that fit.
    /// </summary>
    public sealed class StartOffer
    {
        public StartOffer(StartOfferKind kind, string id, int cost, int count, int line)
        {
            Kind = kind;
            Id = id;
            Cost = cost;
            Count = count;
            Line = line;
        }

        public StartOfferKind Kind { get; }

        public string Id { get; }

        public int Cost { get; }

        /// <summary>For a band, how many bands one pick gives.</summary>
        public int Count { get; }

        public int Line { get; }
    }

    /// <summary>
    /// A custom start's &lt;Power id="seasoned" points="15" name="{=...}Seasoned"/&gt;: a power level the player can
    /// pick in the creator, which sets the start's points. The first one listed is the default.
    /// </summary>
    public sealed class StartPowerLevel
    {
        public StartPowerLevel(string id, string name, int points)
        {
            Id = id;
            Name = name;
            Points = points;
        }

        /// <summary>A plain id, unique within its start, e.g. "humble".</summary>
        public string Id { get; }

        /// <summary>The level's name, a text id.</summary>
        public string Name { get; }

        public int Points { get; }
    }

    /// <summary>
    /// A custom start's &lt;StatRates focus="1" attribute="2" skillStep="10" skillStepCost="1"/&gt;: what the hero's
    /// stats cost in the start's points, once the age's free points are spent. skillStepCost="0" turns buying skill
    /// levels off.
    /// </summary>
    public sealed class StartStatRates
    {
        public StartStatRates(int focusCost, int attributeCost, int skillStep, int skillStepCost)
        {
            FocusCost = focusCost;
            AttributeCost = attributeCost;
            SkillStep = skillStep;
            SkillStepCost = skillStepCost;
        }

        public static StartStatRates Default { get; } = new StartStatRates(1, 2, 10, 1);

        public int FocusCost { get; }

        public int AttributeCost { get; }

        public int SkillStep { get; }

        public int SkillStepCost { get; }
    }

    /// <summary>
    /// A &lt;Start&gt; (Phase 6): one of the choices on LOA's start screen. A featured start describes a whole
    /// character; a random one describes what can be rolled; a custom one, what the points can buy.
    /// </summary>
    public sealed class StartTemplate : ISettingTagged
    {
        public StartTemplate(
            string id,
            string type,
            string name,
            string text,
            string? storyLevel,
            string? culture,
            string? suggestedTown,
            string? art,
            string? setting,
            int order,
            int? gold,
            StartHero? hero,
            IReadOnlyList<StartBand> bands,
            IReadOnlyList<string> artifacts,
            string? purpose,
            string? introEvent,
            int introDelayDays,
            IReadOnlyList<string> chains,
            IReadOnlyList<StartCultureOption> cultures,
            StartRoll? roll,
            int points,
            IReadOnlyList<StartOffer> offers,
            IReadOnlyList<LOA.Services.Scripting.ScriptReference> references,
            string file,
            int line,
            IReadOnlyList<StartPowerLevel>? powerLevels = null,
            StartStatRates? statRates = null,
            IReadOnlyList<StartCompanion>? companions = null)
        {
            Id = id;
            Type = type;
            Name = name;
            Text = text;
            StoryLevel = storyLevel;
            Culture = culture;
            SuggestedTown = suggestedTown;
            Art = art;
            Setting = setting;
            Order = order;
            Gold = gold;
            Hero = hero;
            Bands = bands;
            Artifacts = artifacts;
            Purpose = purpose;
            IntroEvent = introEvent;
            IntroDelayDays = introDelayDays;
            Chains = chains;
            Cultures = cultures;
            Roll = roll;
            Points = points;
            Offers = offers;
            References = references;
            File = file;
            Line = line;
            PowerLevels = powerLevels ?? Array.Empty<StartPowerLevel>();
            StatRates = statRates ?? StartStatRates.Default;
            Companions = companions ?? Array.Empty<StartCompanion>();
        }

        public string Id { get; }

        /// <summary>One of <see cref="StartTypes"/>.</summary>
        public string Type { get; }

        public bool IsFeatured => Type == StartTypes.Featured;

        public bool IsRandom => Type == StartTypes.Random;

        public bool IsCustom => Type == StartTypes.Custom;

        public string Name { get; }

        public string Text { get; }

        /// <summary>One of <see cref="StartStoryLevels"/>, or null for none shown.</summary>
        public string? StoryLevel { get; }

        /// <summary>A featured start's culture id, e.g. "sturgia".</summary>
        public string? Culture { get; }

        /// <summary>A featured start's suggested town, e.g. "town:town_S5". The player can still start anywhere.</summary>
        public string? SuggestedTown { get; }

        public string? Art { get; }

        public string? Setting { get; }

        /// <summary>Where the start screen lists it; lower comes first.</summary>
        public int Order { get; }

        /// <summary>The gold the hero starts with. Null keeps the game's.</summary>
        public int? Gold { get; }

        public StartHero? Hero { get; }

        /// <summary>A featured start's companions, made when the start is applied, in the order listed.</summary>
        public IReadOnlyList<StartCompanion> Companions { get; }

        public IReadOnlyList<StartBand> Bands { get; }

        public IReadOnlyList<string> Artifacts { get; }

        public string? Purpose { get; }

        /// <summary>An event fired once the game has started, wherever the player is.</summary>
        public string? IntroEvent { get; }

        public int IntroDelayDays { get; }

        /// <summary>Chains the start begins, on top of chains whose &lt;Entry type="start"&gt; names it.</summary>
        public IReadOnlyList<string> Chains { get; }

        public IReadOnlyList<StartCultureOption> Cultures { get; internal set; }

        public StartRoll? Roll { get; }

        /// <summary>A custom start's points budget, used when it lists no power levels.</summary>
        public int Points { get; }

        /// <summary>A custom start's power levels, the default first. Empty when it has just its points.</summary>
        public IReadOnlyList<StartPowerLevel> PowerLevels { get; }

        /// <summary>The points a custom start has unless the player picks another power level.</summary>
        public int DefaultPoints => PowerLevels.Count > 0 ? PowerLevels[0].Points : Points;

        /// <summary>What the hero's stats cost in a custom start's points.</summary>
        public StartStatRates StatRates { get; }

        public IReadOnlyList<StartOffer> Offers { get; internal set; }

        public IReadOnlyList<LOA.Services.Scripting.ScriptReference> References { get; }

        public string File { get; }

        public int Line { get; }
    }
}
