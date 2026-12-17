using System.Collections.Generic;

namespace LOA.Services.Scripting
{
    /// <summary>
    /// Facts about heroes that events, decisions and chains read and change (C15): personality traits, relations
    /// and the heroes a scope can be picked from. The game version is Adapters/CampaignHeroes; tests use a fake.
    /// </summary>
    public interface IHeroWorld
    {
        /// <summary>A hero's level in a trait: mercy, valor, honor, generosity or calculating. 0 for an unknown hero or trait.</summary>
        int GetTraitLevel(string heroId, string trait);

        /// <summary>Gives the player trait XP, the way vanilla incidents do. A negative amount moves the trait down.</summary>
        void AddPlayerTraitXp(string trait, int xp);

        /// <summary>The player's relation with a hero, -100 to 100.</summary>
        int GetRelationWithPlayer(string heroId);

        /// <summary>Changes the player's relation with a hero.</summary>
        void ChangeRelationWithPlayer(string heroId, int amount);

        /// <summary>
        /// Heroes a scope may be picked from, best first is not promised. <paramref name="pick"/> is one of
        /// <see cref="HeroPicks"/>. <paramref name="settlementId"/> is the settlement the event or chain is about,
        /// or null.
        /// </summary>
        IReadOnlyList<string> Candidates(string pick, string? settlementId);
    }

    public interface IEncounterHeroWorld
    {
        int? WandererHirePrice(string heroId);
        bool RecruitWanderer(string heroId, bool paid);
        bool WoundPartyCompanion(string heroId);
    }

    public interface IHeroFamilyWorld
    {
        bool IsFamilyOfPlayer(string heroId);
    }

    public interface IHeroAgeWorld
    {
        int? AgeInYears(string heroId);
    }

    public interface IHeroTraitWorld
    {
        bool ShiftPlayerTraitLevel(string trait, int direction);
    }

    /// <summary>Clan leaders, for conditions on the player's standing with a whole clan.</summary>
    public interface IClanLeaderWorld
    {
        /// <summary>The living leader of a clan by its id ("ghilman"), or null if the clan is gone or has none.</summary>
        string? ClanLeaderId(string clanId);
    }

    /// <summary>The names content uses for the heroes a scope can be picked from.</summary>
    public static class HeroPicks
    {
        /// <summary>A notable of the settlement in play, or of the settlement the player is in.</summary>
        public const string NotableHere = "notable_here";

        /// <summary>The lord who owns the settlement in play, or of the settlement the player is in.</summary>
        public const string LordHere = "lord_here";

        /// <summary>A companion in the player's clan.</summary>
        public const string Companion = "companion";
        public const string PartyCompanion = "party_companion";
        public const string WandererHere = "wanderer_here";

        /// <summary>A lord or lady of another clan who is in, or whose clan holds or is based at, the settlement in play.</summary>
        public const string NobleHere = "noble_here";

        /// <summary>Any living adult lord who is not in the player's clan.</summary>
        public const string RandomLord = "random_lord";

        /// <summary>Any living notable.</summary>
        public const string RandomNotable = "random_notable";

        public const string Mother = "mother";
        public const string Father = "father";
        public const string Brother = "brother";
        public const string Sister = "sister";
        public const string Daughter = "daughter";
        public const string Son = "son";
        public const string Grandson = "grandson";
        public const string Granddaughter = "granddaughter";

        /// <summary>Not a hero: a random band the camp would offer now. Read it with can_recruit_picked_band and recruit_picked_band.</summary>
        public const string RecruitableBand = "recruitable_band";

        public static readonly IReadOnlyList<string> All = new[]
        {
            RecruitableBand, NotableHere, LordHere, Companion, PartyCompanion, WandererHere, NobleHere, RandomLord, RandomNotable,
            Mother, Father, Brother, Sister, Daughter, Son, Grandson, Granddaughter,
        };
    }

    /// <summary>The trait names content uses, matching vanilla's personality traits (refs/1.5.7 DefaultTraits).</summary>
    public static class TraitNames
    {
        public const string Mercy = "mercy";
        public const string Valor = "valor";
        public const string Honor = "honor";
        public const string Generosity = "generosity";
        public const string Calculating = "calculating";

        public static readonly IReadOnlyList<string> All = new[] { Mercy, Valor, Honor, Generosity, Calculating };

        public static bool IsKnown(string? trait) => trait != null && System.Array.IndexOf((string[])All, trait) >= 0;
    }
}
