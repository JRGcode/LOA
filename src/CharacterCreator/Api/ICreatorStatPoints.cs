using System;

namespace CharacterCreator.Api
{
    /// <summary>
    /// A panel that lets its points buy the hero's stats. The creator spends the age's free focus and attribute points
    /// first; anything more costs the panel's points at these rates. Implement this on the same class as
    /// <see cref="ICreatorPanel"/>. Only the first panel that implements it is used.
    /// </summary>
    public interface ICreatorStatPoints
    {
        /// <summary>What a focus point, an attribute point and a step of skill levels cost.</summary>
        CreatorStatRates StatRates { get; }

        /// <summary>The panel's points that stats may use: its total less what its own picks cost.</summary>
        int StatBudget { get; }

        /// <summary>The creator's stats now cost this many of the panel's points. Count them as spent.</summary>
        void SetStatSpend(int points);
    }

    /// <summary>The prices of stats in a panel's points.</summary>
    public sealed class CreatorStatRates
    {
        public CreatorStatRates(int focusCost = 1, int attributeCost = 2, int skillStep = 10, int skillStepCost = 1)
        {
            FocusCost = Math.Max(0, focusCost);
            AttributeCost = Math.Max(0, attributeCost);
            SkillStep = Math.Max(1, skillStep);
            SkillStepCost = Math.Max(0, skillStepCost);
        }

        /// <summary>One focus point.</summary>
        public int FocusCost { get; }

        /// <summary>One attribute point.</summary>
        public int AttributeCost { get; }

        /// <summary>The skill levels one step adds, such as 10.</summary>
        public int SkillStep { get; }

        /// <summary>One step of skill levels. 0 turns buying skill levels off.</summary>
        public int SkillStepCost { get; }

        public static CreatorStatRates Default { get; } = new CreatorStatRates();
    }
}
