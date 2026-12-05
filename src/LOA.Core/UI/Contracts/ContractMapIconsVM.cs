using System;
using LOA.Systems.Contracts;
using LOA.UI.Camp;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LOA.UI.Contracts
{
    /// <summary>The map's contract icons (C09): one per town with work on offer. Bound by LoaContractMapIcons.xml.</summary>
    public sealed class ContractMapIconsVM : ViewModel
    {
        private MBBindingList<ContractMapIconVM> _icons = new MBBindingList<ContractMapIconVM>();

        [DataSourceProperty]
        public MBBindingList<ContractMapIconVM> Icons
        {
            get => _icons;
            set
            {
                if (value != _icons)
                {
                    _icons = value;
                    OnPropertyChangedWithValue(value, nameof(Icons));
                }
            }
        }
    }

    /// <summary>
    /// One town's icon: where it sits on screen, the work symbol (LOA's PNG, or the sprite if the PNG is missing),
    /// one star per tier, the hover badge and its hover text.
    /// </summary>
    public sealed class ContractMapIconVM : ViewModel
    {
        private readonly Func<string> _hint;
        private readonly Action _goTo;
        private float _x = -5000f;
        private float _y = -5000f;
        private bool _isVisible;
        private string _sprite;
        private bool _isHovered;

        public ContractMapIconVM(ContractMarker marker, Func<string> hint, Action goTo)
        {
            Marker = marker;
            _sprite = marker.Sprite;
            _hint = hint;
            _goTo = goTo;
            HasArt = LoaArtCache.Exists(marker.Art);
            Art = HasArt ? marker.Art! : string.Empty;
            for (var i = 0; i < marker.Tier; i++)
            {
                Stars.Add(new ContractMapStarVM());
            }

            HasMore = marker.Count > 1;
            CountText = HasMore ? marker.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
        }

        /// <summary>True when the town has 2 or more offers: a count shows on the badge's corner.</summary>
        [DataSourceProperty]
        public bool HasMore { get; }

        /// <summary>The number of offers in the town, when there are 2 or more.</summary>
        [DataSourceProperty]
        public string CountText { get; }

        public ContractMarker Marker { get; }

        /// <summary>The icon's pop-up, played forwards when it arrives and backwards when it leaves (batch 5).</summary>
        internal ContractIconPop Pop { get; } = new ContractIconPop();

        [DataSourceProperty]
        public float X
        {
            get => _x;
            set
            {
                if (!_x.ApproximatelyEqualsTo(value))
                {
                    _x = value;
                    OnPropertyChangedWithValue(value, nameof(X));
                }
            }
        }

        [DataSourceProperty]
        public float Y
        {
            get => _y;
            set
            {
                if (!_y.ApproximatelyEqualsTo(value))
                {
                    _y = value;
                    OnPropertyChangedWithValue(value, nameof(Y));
                }
            }
        }

        [DataSourceProperty]
        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (value != _isVisible)
                {
                    _isVisible = value;
                    OnPropertyChangedWithValue(value, nameof(IsVisible));
                }
            }
        }

        [DataSourceProperty]
        public string Sprite
        {
            get => _sprite;
            set
            {
                if (value != _sprite)
                {
                    _sprite = value;
                    OnPropertyChangedWithValue(value, nameof(Sprite));
                }
            }
        }

        /// <summary>The work symbol PNG path, empty when it is missing.</summary>
        [DataSourceProperty]
        public string Art { get; }

        /// <summary>True when the PNG is there; false draws <see cref="Sprite"/> instead.</summary>
        [DataSourceProperty]
        public bool HasArt { get; }

        /// <summary>One star per tier of the offer.</summary>
        [DataSourceProperty]
        public MBBindingList<ContractMapStarVM> Stars { get; } = new MBBindingList<ContractMapStarVM>();

        /// <summary>True while the cursor is over the icon: the badge brightens.</summary>
        [DataSourceProperty]
        public bool IsHovered
        {
            get => _isHovered;
            set
            {
                if (value != _isHovered)
                {
                    _isHovered = value;
                    OnPropertyChangedWithValue(value, nameof(IsHovered));
                }
            }
        }

        public void ExecuteBeginHint()
        {
            IsHovered = true;
            var text = _hint();
            if (!string.IsNullOrEmpty(text))
            {
                MBInformationManager.ShowHint(text);
            }
        }

        public void ExecuteEndHint()
        {
            IsHovered = false;
            MBInformationManager.HideInformations();
        }

        public void ExecuteGoTo() => _goTo();
    }

    /// <summary>One star of a map icon's tier row. It has nothing to bind: the prefab draws the star.</summary>
    public sealed class ContractMapStarVM : ViewModel
    {
    }
}
