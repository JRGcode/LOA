using System.Collections.Generic;

namespace CharacterCreator.Api
{
    /// <summary>
    /// A block of picks in the creator's left column, under the name, culture and appearance. The creator draws the
    /// sections and options it returns and calls <see cref="Toggle"/> when one is clicked, then reads everything
    /// again. Text may use the rich-text tags in <see cref="CreatorText"/>.
    /// </summary>
    public interface ICreatorPanel
    {
        /// <summary>The panel's heading, such as "Your start".</summary>
        string Title { get; }

        /// <summary>A line under the heading, such as the points left. Empty for none.</summary>
        string HeaderText { get; }

        /// <summary>The sections to draw, in order.</summary>
        IReadOnlyList<CreatorSection> GetSections();

        /// <summary>The player clicked an option.</summary>
        void Toggle(string sectionId, string optionId);

        /// <summary>Lines for the right column, under the hero's stats: what the picks will give.</summary>
        IReadOnlyList<string> GetSummaryLines();

        /// <summary>The culture, sex or age changed. Re-offer what depends on them.</summary>
        void OnHeroChanged(CreatorHero hero);

        /// <summary>False, with a reason to show, while the picks can't be finished.</summary>
        bool CanFinish(out string reason);

        /// <summary>The player pressed Done and every panel could finish. Keep the picks; the game starts next.</summary>
        void OnFinish(CreatorHero hero);

        /// <summary>The player went back to the main menu. Forget the picks.</summary>
        void OnCancel();
    }
}
