using System;
using LOA.Systems.Contracts;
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

    /// <summary>One town's icon: where it sits on screen, the sprite for the kind of work, and its hover text.</summary>
    public sealed class ContractMapIconVM : ViewModel
    {
        private readonly Func<string> _hint;
        private readonly Action _goTo;
        private float _x = -5000f;
        private float _y = -5000f;
        private bool _isVisible;
        private string _sprite;

        public ContractMapIconVM(ContractMarker marker, Func<string> hint, Action goTo)
        {
            Marker = marker;
            _sprite = marker.Sprite;
            _hint = hint;
            _goTo = goTo;
        }

        public ContractMarker Marker { get; }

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

        public void ExecuteBeginHint()
        {
            var text = _hint();
            if (!string.IsNullOrEmpty(text))
            {
                MBInformationManager.ShowHint(text);
            }
        }

        public void ExecuteEndHint() => MBInformationManager.HideInformations();

        public void ExecuteGoTo() => _goTo();
    }
}
