using System;
using LOA.UI.Camp;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LOA.UI.Activities
{
    /// <summary>
    /// The map's activity overlay: the icon over the site of the outing under way, and the planning screen with its
    /// dimmed map, grounds and header. Bound by LoaActivityMap.xml.
    /// </summary>
    public sealed class ActivityMapVM : ViewModel
    {
        private readonly Action _confirm;
        private readonly Action _cancel;
        private MBBindingList<ActivityMarkerVM> _grounds = new MBBindingList<ActivityMarkerVM>();
        private bool _isPlanning;
        private string _titleText = string.Empty;
        private string _helpText = string.Empty;
        private string _costText = string.Empty;
        private string _selectedText = string.Empty;
        private string _confirmText = string.Empty;
        private string _cancelText = string.Empty;
        private bool _canConfirm;

        public ActivityMapVM(Action confirm, Action cancel)
        {
            _confirm = confirm;
            _cancel = cancel;
        }

        [DataSourceProperty]
        public MBBindingList<ActivityMarkerVM> Grounds
        {
            get => _grounds;
            set
            {
                if (value != _grounds)
                {
                    _grounds = value;
                    OnPropertyChangedWithValue(value, nameof(Grounds));
                }
            }
        }

        [DataSourceProperty]
        public bool IsPlanning
        {
            get => _isPlanning;
            set
            {
                if (value != _isPlanning)
                {
                    _isPlanning = value;
                    OnPropertyChangedWithValue(value, nameof(IsPlanning));
                }
            }
        }

        [DataSourceProperty]
        public string TitleText
        {
            get => _titleText;
            set => SetText(ref _titleText, value, nameof(TitleText));
        }

        [DataSourceProperty]
        public string HelpText
        {
            get => _helpText;
            set => SetText(ref _helpText, value, nameof(HelpText));
        }

        [DataSourceProperty]
        public string CostText
        {
            get => _costText;
            set => SetText(ref _costText, value, nameof(CostText));
        }

        [DataSourceProperty]
        public string SelectedText
        {
            get => _selectedText;
            set => SetText(ref _selectedText, value, nameof(SelectedText));
        }

        [DataSourceProperty]
        public string ConfirmText
        {
            get => _confirmText;
            set => SetText(ref _confirmText, value, nameof(ConfirmText));
        }

        [DataSourceProperty]
        public string CancelText
        {
            get => _cancelText;
            set => SetText(ref _cancelText, value, nameof(CancelText));
        }

        [DataSourceProperty]
        public bool CanConfirm
        {
            get => _canConfirm;
            set
            {
                if (value != _canConfirm)
                {
                    _canConfirm = value;
                    OnPropertyChangedWithValue(value, nameof(CanConfirm));
                }
            }
        }

        public void ExecuteConfirm()
        {
            if (CanConfirm)
            {
                _confirm();
            }
        }

        public void ExecuteCancel() => _cancel();

        private void SetText(ref string field, string value, string name)
        {
            if (value != field)
            {
                field = value;
                OnPropertyChangedWithValue(value, name);
            }
        }
    }

    /// <summary>One marker on the map: the site of the outing, or grounds on the planning screen.</summary>
    public sealed class ActivityMarkerVM : ViewModel
    {
        private const string FallbackSprite = "General\\Icons\\quest_target_icon";

        private Func<string>? _hint;
        private Action? _click;
        private float _x = -5000f;
        private float _y = -5000f;
        private bool _isVisible;
        private bool _isHovered;
        private bool _isSelected;
        private string _name = string.Empty;
        private string _art = string.Empty;
        private bool _hasArt;

        public ActivityMarkerVM()
        {
        }

        public ActivityMarkerVM(string key, string name, string? art, Func<string> hint, Action click)
        {
            Key = key;
            Set(name, art, hint, click);
        }

        /// <summary>The grounds' village id, or the activity id for the site.</summary>
        public string Key { get; private set; } = string.Empty;

        /// <summary>Points the marker at new content: its label, art and what hovering and clicking do.</summary>
        public void Set(string name, string? art, Func<string> hint, Action click)
        {
            Name = name;
            HasArt = art != null && LoaArtCache.Exists(art);
            Art = HasArt ? art! : string.Empty;
            _hint = hint;
            _click = click;
        }

        public void Retarget(string key) => Key = key;

        [DataSourceProperty]
        public string Sprite => FallbackSprite;

        [DataSourceProperty]
        public float X
        {
            get => _x;
            set
            {
                if (Math.Abs(value - _x) > 0.01f)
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
                if (Math.Abs(value - _y) > 0.01f)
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

        [DataSourceProperty]
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (value != _isSelected)
                {
                    _isSelected = value;
                    OnPropertyChangedWithValue(value, nameof(IsSelected));
                }
            }
        }

        [DataSourceProperty]
        public string Name
        {
            get => _name;
            set
            {
                if (value != _name)
                {
                    _name = value;
                    OnPropertyChangedWithValue(value, nameof(Name));
                }
            }
        }

        [DataSourceProperty]
        public string Art
        {
            get => _art;
            set
            {
                if (value != _art)
                {
                    _art = value;
                    OnPropertyChangedWithValue(value, nameof(Art));
                }
            }
        }

        [DataSourceProperty]
        public bool HasArt
        {
            get => _hasArt;
            set
            {
                if (value != _hasArt)
                {
                    _hasArt = value;
                    OnPropertyChangedWithValue(value, nameof(HasArt));
                }
            }
        }

        public void ExecuteBeginHint()
        {
            IsHovered = true;
            var text = _hint?.Invoke();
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

        public void ExecuteClick() => _click?.Invoke();
    }
}
