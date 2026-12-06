using System.Collections.Generic;

namespace CharacterCreator.Api
{
    /// <summary>
    /// A panel that offers traits for the hero, drawn in the creator's Traits section in the right column. When any
    /// panel implements this, a "+" by the Traits heading opens a blade listing every panel's trait options; clicking
    /// one calls <see cref="ToggleTrait"/>, and the picked ones show as icons under the heading. Implement it on the
    /// same class as <see cref="ICreatorPanel"/>; the panel keeps the picks, prices them in its own points and gives
    /// them to the hero in <see cref="ICreatorPanel.OnFinish"/>.
    /// </summary>
    public interface ICreatorTraits
    {
        /// <summary>
        /// Every trait on offer, picked or not. Use <see cref="CreatorOption.Label"/> for the name,
        /// <see cref="CreatorOption.CostText"/> for the price, <see cref="CreatorOption.ImagePath"/> or
        /// <see cref="CreatorOption.Sprite"/> for the icon and <see cref="CreatorOption.IsEnabled"/> false for one
        /// that can't be afforded.
        /// </summary>
        IReadOnlyList<CreatorOption> GetTraitOptions();

        /// <summary>The player clicked a trait in the blade, or a picked trait's icon to take it off.</summary>
        void ToggleTrait(string optionId);
    }
}
