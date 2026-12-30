using System;
using System.Collections.Generic;
using LOA.Services.Content;

namespace LOA.Systems.Camp
{
    /// <summary>How a post's aptitude reads, in steps of 20.</summary>
    public enum AptitudeStep
    {
        Terrible,
        Poor,
        Average,
        Good,
        Excellent,
    }

    /// <summary>
    /// A hero's aptitude for an officer post (U01), 0 to 100, and the parts it is made of: 1 point per 5 in the
    /// main skill (up to 60), 1 per 10 in the second skill (up to 20), and 5 per level of each of the post's
    /// traits, against it for a reversed trait (up to 20 either way).
    /// Design: "Troops and rewards", Camp officers.
    /// </summary>
    public sealed class OfficerAptitude
    {
        public const int MainMax = 60;
        public const int SecondMax = 20;
        public const int TraitMax = 20;
        public const int PointsPerTraitLevel = 5;
        public const int SkillPerMainPoint = 5;
        public const int SkillPerSecondPoint = 10;

        private OfficerAptitude(int main, int second, int traits)
        {
            Main = main;
            Second = second;
            Traits = traits;
            Total = Math.Max(0, Math.Min(100, main + second + traits));
        }

        /// <summary>Points from the main skill, 0 to 60.</summary>
        public int Main { get; }

        /// <summary>Points from the second skill, 0 to 20.</summary>
        public int Second { get; }

        /// <summary>Points from traits, -20 to 20.</summary>
        public int Traits { get; }

        /// <summary>The aptitude, 0 to 100.</summary>
        public int Total { get; }

        public AptitudeStep Step => StepOf(Total);

        /// <summary>Works out a hero's aptitude. skill and trait give the hero's level for a game id; unknown ids give 0.</summary>
        public static OfficerAptitude Of(CampOfficerTemplate post, Func<string, int> skill, Func<string, int> trait)
        {
            if (post == null)
            {
                throw new ArgumentNullException(nameof(post));
            }

            var main = post.Skill.Length == 0 ? 0 : Math.Max(0, Math.Min(MainMax, skill(post.Skill) / SkillPerMainPoint));
            var second = post.SecondSkill == null ? 0 : Math.Max(0, Math.Min(SecondMax, skill(post.SecondSkill) / SkillPerSecondPoint));
            var traits = 0;
            foreach (var t in post.Traits ?? Array.Empty<CampOfficerTrait>())
            {
                var level = trait(t.Trait);
                traits += (t.Reversed ? -level : level) * PointsPerTraitLevel;
            }

            return new OfficerAptitude(main, second, Math.Max(-TraitMax, Math.Min(TraitMax, traits)));
        }

        public static AptitudeStep StepOf(int aptitude)
        {
            if (aptitude < 20)
            {
                return AptitudeStep.Terrible;
            }

            if (aptitude < 40)
            {
                return AptitudeStep.Poor;
            }

            if (aptitude < 60)
            {
                return AptitudeStep.Average;
            }

            return aptitude < 80 ? AptitudeStep.Good : AptitudeStep.Excellent;
        }
    }

    /// <summary>
    /// The heroes in the player's party who can hold officer posts, behind an interface so the camp's rules can
    /// be tested without the game. The game side is Adapters/CampaignPartyHeroes.
    /// </summary>
    public interface IPartyHeroes
    {
        /// <summary>Heroes in the main party other than the player: companions and family, not prisoners.</summary>
        IReadOnlyList<string> HeroIds();

        /// <summary>True while the hero is in the main party and free to serve.</summary>
        bool IsAvailable(string heroId);

        /// <summary>The hero's display name, or the id if there is no such hero.</summary>
        string NameOf(string heroId);

        /// <summary>The hero's level in a skill, by the game's skill id. 0 for an unknown skill or hero.</summary>
        int SkillOf(string heroId, string skillId);

        /// <summary>The hero's level in a trait, by the game's trait id, -2 to 2. 0 for an unknown trait or hero.</summary>
        int TraitOf(string heroId, string traitId);

        /// <summary>The skill's display name, or the id.</summary>
        string SkillName(string skillId);

        /// <summary>True if the game has the skill. The War Sails skills need the DLC.</summary>
        bool HasSkill(string skillId);

        /// <summary>Gives a hero XP in a skill, scaled by their focus and attributes. False if there is no such hero or skill.</summary>
        bool TrainSkill(string heroId, string skillId, int xp);

        /// <summary>The trait's display name, or the id.</summary>
        string TraitName(string traitId);

        /// <summary>The bonus's source name for tooltips, "Paymaster: Ulric". postName is a localizable string.</summary>
        string SourceName(string postName, string heroId);
    }

    /// <summary>XP one post gave its holder in one skill.</summary>
    public sealed class OfficerTraining
    {
        public OfficerTraining(string postId, string heroId, string skillId, int xp)
        {
            PostId = postId;
            HeroId = heroId;
            SkillId = skillId;
            Xp = xp;
        }

        public string PostId { get; }

        public string HeroId { get; }

        public string SkillId { get; }

        public int Xp { get; }
    }

    /// <summary>One hero as the officer list offers them for a post.</summary>
    public sealed class OfficerCandidate
    {
        public OfficerCandidate(string heroId, OfficerAptitude aptitude, string? postHeld)
        {
            HeroId = heroId;
            Aptitude = aptitude;
            PostHeld = postHeld;
        }

        public string HeroId { get; }

        public OfficerAptitude Aptitude { get; }

        /// <summary>The post the hero holds now, or null.</summary>
        public string? PostHeld { get; }
    }
}
