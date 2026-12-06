using System;
using System.Collections.Generic;

namespace CharacterCreator.Api
{
    /// <summary>How a section's options are drawn.</summary>
    public enum CreatorSectionStyle
    {
        /// <summary>One row per option; click to pick or unpick.</summary>
        List,

        /// <summary>One pick from a dropdown with arrows, such as a purpose or a power level.</summary>
        Dropdown,

        /// <summary>A grid of picked tiles and a "+" tile that opens the options to add. Click a tile to remove it.</summary>
        Grid,
    }

    /// <summary>A titled group of options in a panel, such as "Purpose" or "Bands".</summary>
    public sealed class CreatorSection
    {
        public CreatorSection(string id, string title, IReadOnlyList<CreatorOption> options, CreatorSectionStyle style = CreatorSectionStyle.List)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? string.Empty;
            Options = options ?? Array.Empty<CreatorOption>();
            Style = style;
        }

        public string Id { get; }

        public string Title { get; }

        public IReadOnlyList<CreatorOption> Options { get; }

        public CreatorSectionStyle Style { get; }
    }

    /// <summary>One clickable pick.</summary>
    public sealed class CreatorOption
    {
        public CreatorOption(string id, string text, string costText = "", string hint = "", bool isSelected = false, bool isEnabled = true,
            string label = "", string sprite = "", string characterId = "", string imagePath = "")
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Text = text ?? string.Empty;
            CostText = costText ?? string.Empty;
            Hint = hint ?? string.Empty;
            IsSelected = isSelected;
            IsEnabled = isEnabled;
            Label = string.IsNullOrEmpty(label) ? Text : label;
            Sprite = sprite ?? string.Empty;
            CharacterId = characterId ?? string.Empty;
            ImagePath = imagePath ?? string.Empty;
        }

        public string Id { get; }

        /// <summary>The option's words in a list row, left of its cost. May hold rich text.</summary>
        public string Text { get; }

        /// <summary>A short cost at the right, such as "2". Empty for none.</summary>
        public string CostText { get; }

        /// <summary>The tooltip. Empty for none.</summary>
        public string Hint { get; }

        public bool IsSelected { get; }

        /// <summary>False greys it out and clicking it does nothing. A selected option stays clickable, to unpick it.</summary>
        public bool IsEnabled { get; }

        /// <summary>A short name for a dropdown entry or a grid tile. Defaults to <see cref="Text"/>.</summary>
        public string Label { get; }

        /// <summary>A sprite for the option's grid tile, such as General\Icons\Party@2x. Empty for none.</summary>
        public string Sprite { get; }

        /// <summary>A character's string id; its portrait fills the grid tile in place of the sprite. Empty for none.</summary>
        public string CharacterId { get; }

        /// <summary>
        /// A 32-bit RGBA PNG in a loaded module for the option's icon, drawn in place of the sprite: the module id,
        /// then the path inside its folder without ".png", such as "MyMod/Art/traits/brave". Used by trait options.
        /// Empty for none.
        /// </summary>
        public string ImagePath { get; }
    }
}
