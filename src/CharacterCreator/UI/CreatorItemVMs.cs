using System;
using System.Collections.Generic;
using System.Linq;
using CharacterCreator.Api;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Core.ViewModelCollection.Selector;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace CharacterCreator.UI
{
    /// <summary>A view model whose properties raise their change only when the value changes.</summary>
    public abstract class CreatorViewModel : ViewModel
    {
        protected void Set<T>(ref T field, T value, string name) where T : class?
        {
            if (!EqualityComparer<T>.Default.Equals(field, value))
            {
                field = value;
                OnPropertyChangedWithValue(value, name);
            }
        }

        protected void Set(ref bool field, bool value, string name)
        {
            if (field != value)
            {
                field = value;
                OnPropertyChangedWithValue(value, name);
            }
        }

        protected static HintViewModel MakeHint(string text) => new HintViewModel(new TextObject("{=!}" + text));
    }

    /// <summary>One rich-text line in the right column. Headers use the gold title brush.</summary>
    public sealed class CreatorLineVM : CreatorViewModel
    {
        private string _text;
        private bool _isHeader;

        public CreatorLineVM(string text, bool isHeader)
        {
            _text = text;
            _isHeader = isHeader;
        }

        [DataSourceProperty]
        public string Text { get => _text; set => Set(ref _text, value, nameof(Text)); }

        [DataSourceProperty]
        public bool IsHeader { get => _isHeader; set => Set(ref _isHeader, value, nameof(IsHeader)); }

        [DataSourceProperty]
        public bool IsBody => !_isHeader;
    }

    /// <summary>One pick from a mod's panel: a list row, a grid tile, or a row in a grid's "add" list.</summary>
    public sealed class CreatorOptionVM : CreatorViewModel
    {
        private readonly Action _onClick;
        private string _text;
        private string _labelText;
        private string _costText;
        private string _sprite;
        private string _imagePath;
        private bool _isSelected;
        private bool _isEnabled;
        private HintViewModel _hint;
        private CharacterImageIdentifierVM? _portrait;

        public CreatorOptionVM(CreatorOption option, Action onClick, bool isAddTile = false)
        {
            IsAddTile = isAddTile;
            _onClick = onClick;
            _text = option.Text;
            _labelText = option.Label;
            _costText = option.CostText;
            _sprite = option.Sprite;
            _imagePath = option.ImagePath;
            _isSelected = option.IsSelected;
            _isEnabled = option.IsEnabled || option.IsSelected;
            _hint = MakeHint(option.Hint);
            _portrait = MakePortrait(option.CharacterId);
        }

        [DataSourceProperty]
        public string Text { get => _text; set => Set(ref _text, value, nameof(Text)); }

        [DataSourceProperty]
        public string LabelText { get => _labelText; set => Set(ref _labelText, value, nameof(LabelText)); }

        [DataSourceProperty]
        public string CostText { get => _costText; set => Set(ref _costText, value, nameof(CostText)); }

        [DataSourceProperty]
        public bool HasCost => !string.IsNullOrEmpty(_costText);

        [DataSourceProperty]
        public string Sprite { get => _sprite; set => Set(ref _sprite, value, nameof(Sprite)); }

        [DataSourceProperty]
        public bool HasSprite => _portrait == null && !IsAddTile && !HasImage && !string.IsNullOrEmpty(_sprite);

        /// <summary>A PNG from a mod's folder (<see cref="CreatorOption.ImagePath"/>), drawn by CreatorArtWidget.</summary>
        [DataSourceProperty]
        public string ImagePath { get => _imagePath; set => Set(ref _imagePath, value, nameof(ImagePath)); }

        [DataSourceProperty]
        public bool HasImage => _portrait == null && !IsAddTile && !string.IsNullOrEmpty(_imagePath);

        /// <summary>Neither art nor sprite: the trait blade draws a plain marker instead.</summary>
        [DataSourceProperty]
        public bool HasNoArt => !HasImage && !HasSprite && _portrait == null && !IsAddTile;

        /// <summary>The option's words; a trait row shows them under its name.</summary>
        [DataSourceProperty]
        public bool HasText => !string.IsNullOrEmpty(_text) && _text != _labelText;

        /// <summary>The grid's last tile, a "+" that opens the options to add.</summary>
        [DataSourceProperty]
        public bool IsAddTile { get; }

        [DataSourceProperty]
        public CharacterImageIdentifierVM? Portrait { get => _portrait; set => Set(ref _portrait, value, nameof(Portrait)); }

        [DataSourceProperty]
        public bool HasPortrait => _portrait != null;

        [DataSourceProperty]
        public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value, nameof(IsSelected)); }

        [DataSourceProperty]
        public bool IsEnabled { get => _isEnabled; set => Set(ref _isEnabled, value, nameof(IsEnabled)); }

        [DataSourceProperty]
        public HintViewModel Hint { get => _hint; set => Set(ref _hint, value, nameof(Hint)); }

        public void ExecuteToggle()
        {
            if (_isEnabled)
            {
                _onClick();
            }
        }

        /// <summary>A troop's portrait in its equipment, for a grid tile (CharacterCode.CreateFrom, as the party screen does).</summary>
        private static CharacterImageIdentifierVM? MakePortrait(string characterId)
        {
            if (string.IsNullOrEmpty(characterId))
            {
                return null;
            }

            try
            {
                var character = MBObjectManager.Instance?.GetObject<BasicCharacterObject>(characterId);
                return character == null ? null : new CharacterImageIdentifierVM(CharacterCode.CreateFrom(character));
            }
            catch (Exception ex)
            {
                Creation.CreatorLog.Error($"No portrait for {characterId}", ex);
                return null;
            }
        }
    }

    /// <summary>
    /// A titled group of picks, drawn by its style: rows to click, a dropdown with arrows (SelectorVM, as the game's
    /// option screens use), or a grid of picked tiles with a "+" tile that opens the options to add.
    /// </summary>
    public sealed class CreatorSectionVM : CreatorViewModel
    {
        private readonly Action<string> _pick;
        private readonly Action _togglePicker;
        private readonly List<string> _dropdownIds = new List<string>();
        private string _titleText;
        private MBBindingList<CreatorOptionVM> _options;
        private MBBindingList<CreatorOptionVM> _tiles;
        private SelectorVM<SelectorItemVM>? _selector;
        private string _selectedText = string.Empty;
        private bool _isPickerOpen;

        /// <param name="pick">Called with the option id the player picked.</param>
        /// <param name="requestPick">Called with a dropdown's new option id; applied on the next tick, since the dropdown is mid-change.</param>
        internal CreatorSectionVM(CreatorSection section, Action<string> pick, Action<string> requestPick, bool isPickerOpen, Action togglePicker)
        {
            _pick = pick;
            _togglePicker = togglePicker;
            _titleText = section.Title;
            Style = section.Style;
            _isPickerOpen = isPickerOpen;

            var options = new MBBindingList<CreatorOptionVM>();
            var tiles = new MBBindingList<CreatorOptionVM>();
            foreach (var option in section.Options)
            {
                var id = option.Id;
                if (Style == CreatorSectionStyle.Grid && option.IsSelected)
                {
                    var hint = string.IsNullOrEmpty(option.Hint) ? CreatorTexts.RemoveTileHint : option.Hint + "\n" + CreatorTexts.RemoveTileHint;
                    var tile = new CreatorOptionVM(option, () => _pick(id)) { Hint = MakeHint(hint) };
                    tiles.Add(tile);
                    continue;
                }

                options.Add(new CreatorOptionVM(option, () => _pick(id)));
            }

            if (Style == CreatorSectionStyle.Grid)
            {
                tiles.Add(new CreatorOptionVM(new CreatorOption("+", "+", hint: CreatorTexts.AddTileHint, label: CreatorTexts.AddTileHint), _togglePicker, isAddTile: true));
            }

            _options = options;
            _tiles = tiles;
            if (Style == CreatorSectionStyle.Dropdown)
            {
                _selector = MakeSelector(section, requestPick);
            }
        }

        internal CreatorSectionStyle Style { get; }

        [DataSourceProperty]
        public string TitleText { get => _titleText; set => Set(ref _titleText, value, nameof(TitleText)); }

        [DataSourceProperty]
        public bool IsList => Style == CreatorSectionStyle.List;

        [DataSourceProperty]
        public bool IsDropdown => Style == CreatorSectionStyle.Dropdown;

        [DataSourceProperty]
        public bool IsGrid => Style == CreatorSectionStyle.Grid;

        /// <summary>List rows; for a grid, the options not yet picked, shown while the picker is open.</summary>
        [DataSourceProperty]
        public MBBindingList<CreatorOptionVM> Options { get => _options; set => Set(ref _options, value, nameof(Options)); }

        /// <summary>A grid's picked tiles.</summary>
        [DataSourceProperty]
        public MBBindingList<CreatorOptionVM> Tiles { get => _tiles; set => Set(ref _tiles, value, nameof(Tiles)); }

        [DataSourceProperty]
        public SelectorVM<SelectorItemVM>? Selector { get => _selector; set => Set(ref _selector, value, nameof(Selector)); }

        /// <summary>The dropdown's picked option in full, with its effects, under the dropdown.</summary>
        [DataSourceProperty]
        public string SelectedText { get => _selectedText; set => Set(ref _selectedText, value, nameof(SelectedText)); }

        [DataSourceProperty]
        public bool HasSelectedText => !string.IsNullOrEmpty(_selectedText);

        [DataSourceProperty]
        public bool IsPickerOpen { get => _isPickerOpen; set => Set(ref _isPickerOpen, value, nameof(IsPickerOpen)); }

        [DataSourceProperty]
        public bool ShowPicker => IsGrid && _isPickerOpen;

        [DataSourceProperty]
        public HintViewModel AddHint { get; } = MakeHint(CreatorTexts.AddTileHint);

        public void ExecuteTogglePicker() => _togglePicker();

        private SelectorVM<SelectorItemVM> MakeSelector(CreatorSection section, Action<string> requestPick)
        {
            var selected = section.Options.ToList().FindIndex(o => o.IsSelected);
            var items = new List<SelectorItemVM>();
            if (selected < 0)
            {
                // Nothing picked yet: a "Choose..." entry that can't be picked back once left.
                items.Add(new SelectorItemVM(CreatorTexts.PickPlaceholder) { CanBeSelected = false });
                _dropdownIds.Add(string.Empty);
            }

            foreach (var option in section.Options)
            {
                var hint = string.IsNullOrEmpty(option.Hint) ? new TextObject("{=!}" + option.Text) : new TextObject("{=!}" + option.Hint);
                items.Add(new SelectorItemVM(option.Label, hint) { CanBeSelected = option.IsEnabled || option.IsSelected });
                _dropdownIds.Add(option.Id);
            }

            var index = selected < 0 ? 0 : selected;
            var selector = new SelectorVM<SelectorItemVM>(index, null);
            selector.Refresh(items, index, null);
            selector.SetOnChangeAction(s =>
            {
                var at = s.SelectedIndex;
                if (at >= 0 && at < _dropdownIds.Count && _dropdownIds[at].Length > 0)
                {
                    requestPick(_dropdownIds[at]);
                }
            });

            if (selected >= 0)
            {
                var option = section.Options[selected];
                _selectedText = string.IsNullOrEmpty(option.Hint) ? option.Text : option.Hint;
            }

            return selector;
        }
    }

    /// <summary>A mod's block of picks under the hero's own choices.</summary>
    public sealed class CreatorPanelVM : CreatorViewModel
    {
        private string _titleText;
        private string _headerText;
        private bool _hasHeader;
        private MBBindingList<CreatorSectionVM> _sections;

        public CreatorPanelVM(string titleText, string headerText, MBBindingList<CreatorSectionVM> sections)
        {
            _titleText = titleText;
            _headerText = headerText;
            _hasHeader = !string.IsNullOrEmpty(headerText);
            _sections = sections;
        }

        [DataSourceProperty]
        public string TitleText { get => _titleText; set => Set(ref _titleText, value, nameof(TitleText)); }

        [DataSourceProperty]
        public string HeaderText { get => _headerText; set => Set(ref _headerText, value, nameof(HeaderText)); }

        [DataSourceProperty]
        public bool HasHeader { get => _hasHeader; set => Set(ref _hasHeader, value, nameof(HasHeader)); }

        [DataSourceProperty]
        public MBBindingList<CreatorSectionVM> Sections { get => _sections; set => Set(ref _sections, value, nameof(Sections)); }
    }

    /// <summary>A plus and minus pair on the right column's stat grid.</summary>
    public abstract class CreatorStatRowVM : CreatorViewModel
    {
        private string _nameText = string.Empty;
        private string _valueText = string.Empty;

        [DataSourceProperty]
        public string NameText { get => _nameText; set => Set(ref _nameText, value, nameof(NameText)); }

        /// <summary>The value with what's planned, such as 4 in gold or 5 in green when one is added.</summary>
        [DataSourceProperty]
        public string ValueText { get => _valueText; set => Set(ref _valueText, value, nameof(ValueText)); }
    }

    /// <summary>An attribute's row, with its skills under it.</summary>
    public sealed class CreatorAttributeVM : CreatorStatRowVM
    {
        private readonly Action _add;
        private readonly Action _remove;
        private bool _canAdd;
        private bool _canRemove;

        internal CreatorAttributeVM(string id, Action add, Action remove)
        {
            Id = id;
            _add = add;
            _remove = remove;
        }

        internal string Id { get; }

        [DataSourceProperty]
        public bool CanAdd { get => _canAdd; set => Set(ref _canAdd, value, nameof(CanAdd)); }

        [DataSourceProperty]
        public bool CanRemove { get => _canRemove; set => Set(ref _canRemove, value, nameof(CanRemove)); }

        [DataSourceProperty]
        public HintViewModel AddHint { get; } = MakeHint(CreatorTexts.AddAttributeHint);

        [DataSourceProperty]
        public HintViewModel RemoveHint { get; } = MakeHint(CreatorTexts.RemoveAttributeHint);

        [DataSourceProperty]
        public MBBindingList<CreatorSkillVM> Skills { get; } = new MBBindingList<CreatorSkillVM>();

        public void ExecuteAdd() => _add();

        public void ExecuteRemove() => _remove();
    }

    /// <summary>A skill's row: icon, name, level, then focus and bought levels with their buttons.</summary>
    public sealed class CreatorSkillVM : CreatorStatRowVM
    {
        private readonly Action<bool> _focus;
        private readonly Action<bool> _levels;
        private string _focusText = string.Empty;
        private string _levelsText = string.Empty;
        private bool _canAddFocus;
        private bool _canRemoveFocus;
        private bool _canAddLevels;
        private bool _canRemoveLevels;
        private bool _showLevels;
        private HintViewModel _addLevelsHint;

        internal CreatorSkillVM(string id, Action<bool> focus, Action<bool> levels)
        {
            Id = id;
            _focus = focus;
            _levels = levels;
            IconSprite = "SPGeneral\\Skills\\gui_skills_icon_" + id.ToLowerInvariant() + "_tiny";
            _addLevelsHint = MakeHint(string.Empty);
        }

        internal string Id { get; }

        [DataSourceProperty]
        public string IconSprite { get; }

        [DataSourceProperty]
        public string FocusText { get => _focusText; set => Set(ref _focusText, value, nameof(FocusText)); }

        [DataSourceProperty]
        public string LevelsText { get => _levelsText; set => Set(ref _levelsText, value, nameof(LevelsText)); }

        [DataSourceProperty]
        public bool CanAddFocus { get => _canAddFocus; set => Set(ref _canAddFocus, value, nameof(CanAddFocus)); }

        [DataSourceProperty]
        public bool CanRemoveFocus { get => _canRemoveFocus; set => Set(ref _canRemoveFocus, value, nameof(CanRemoveFocus)); }

        [DataSourceProperty]
        public bool CanAddLevels { get => _canAddLevels; set => Set(ref _canAddLevels, value, nameof(CanAddLevels)); }

        [DataSourceProperty]
        public bool CanRemoveLevels { get => _canRemoveLevels; set => Set(ref _canRemoveLevels, value, nameof(CanRemoveLevels)); }

        /// <summary>False when the stat panel sells no skill levels: the level buttons are hidden.</summary>
        [DataSourceProperty]
        public bool ShowLevels { get => _showLevels; set => Set(ref _showLevels, value, nameof(ShowLevels)); }

        [DataSourceProperty]
        public HintViewModel AddFocusHint { get; } = MakeHint(CreatorTexts.AddFocusHint);

        [DataSourceProperty]
        public HintViewModel RemoveFocusHint { get; } = MakeHint(CreatorTexts.RemoveFocusHint);

        [DataSourceProperty]
        public HintViewModel AddLevelsHint { get => _addLevelsHint; set => Set(ref _addLevelsHint, value, nameof(AddLevelsHint)); }

        [DataSourceProperty]
        public HintViewModel RemoveLevelsHint { get; } = MakeHint(CreatorTexts.RemoveLevelHint);

        public void ExecuteAddFocus() => _focus(true);

        public void ExecuteRemoveFocus() => _focus(false);

        public void ExecuteAddLevels() => _levels(true);

        public void ExecuteRemoveLevels() => _levels(false);

        internal void SetLevelStep(int step) => AddLevelsHint = MakeHint(CreatorTexts.AddLevelHint(step));
    }

    /// <summary>A town in the start picker, with its owner clan's banner so the player can tell its faction.</summary>
    public sealed class CreatorTownVM : CreatorViewModel
    {
        private readonly Action _select;
        private bool _isSelected;

        internal CreatorTownVM(string id, string nameText, string ownerText, BannerImageIdentifierVM? banner, string searchText, bool isSelected, Action select)
        {
            Id = id;
            NameText = nameText;
            OwnerText = ownerText;
            Banner = banner;
            SearchText = searchText;
            _isSelected = isSelected;
            _select = select;
        }

        /// <summary>The settlement's string id, or empty for the culture's own start.</summary>
        internal string Id { get; }

        /// <summary>Everything the search box matches, in lower case.</summary>
        internal string SearchText { get; }

        [DataSourceProperty]
        public string NameText { get; }

        [DataSourceProperty]
        public string OwnerText { get; }

        [DataSourceProperty]
        public BannerImageIdentifierVM? Banner { get; }

        [DataSourceProperty]
        public bool HasBanner => Banner != null;

        [DataSourceProperty]
        public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value, nameof(IsSelected)); }

        public void ExecuteSelect() => _select();
    }
}
