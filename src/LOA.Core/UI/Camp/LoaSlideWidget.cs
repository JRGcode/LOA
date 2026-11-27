using System;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace LOA.UI.Camp
{
    /// <summary>
    /// U01: a panel that slides along X when <see cref="IsOpen"/> changes, for the camp screen's attachment picker.
    /// Open, it sits at offset 0; shut, at <see cref="ClosedOffset"/>, hidden once it gets there. Place it inside a
    /// widget with ClipContents so it slides out from under that widget's edge.
    /// Overriding OnUpdate registers the widget for per-frame updates (refs/1.5.7 TaleWorlds.GauntletUI
    /// WidgetInfo.cs GotCustomUpdate, EventManager.cs RegisterWidgetForEvent; Widget.cs OnUpdate, PositionXOffset).
    /// UI-only state: it moves a widget, never touches the game.
    /// </summary>
    public class LoaSlideWidget : Widget
    {
        private bool _isOpen;
        private float _closedOffset = 520f;
        private float _speed = 14f;

        public LoaSlideWidget(UIContext context)
            : base(context)
        {
        }

        /// <summary>True slides the panel in; false slides it out and hides it.</summary>
        [Editor(false)]
        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (_isOpen != value)
                {
                    _isOpen = value;
                    if (value)
                    {
                        IsVisible = true;
                    }

                    OnPropertyChanged(value, nameof(IsOpen));
                }
            }
        }

        /// <summary>The X offset when shut: the panel's width, so it sits wholly past the clip edge.</summary>
        [Editor(false)]
        public float ClosedOffset
        {
            get => _closedOffset;
            set
            {
                if (Math.Abs(_closedOffset - value) > 0.01f)
                {
                    _closedOffset = value;
                    OnPropertyChanged(value, nameof(ClosedOffset));
                }
            }
        }

        /// <summary>How fast it eases toward its place; higher is quicker. About a fifth of a second at 14.</summary>
        [Editor(false)]
        public float Speed
        {
            get => _speed;
            set
            {
                if (Math.Abs(_speed - value) > 0.01f)
                {
                    _speed = value;
                    OnPropertyChanged(value, nameof(Speed));
                }
            }
        }

        protected override void OnUpdate(float dt)
        {
            base.OnUpdate(dt);
            var target = _isOpen ? 0f : _closedOffset;
            var offset = PositionXOffset;
            if (Math.Abs(offset - target) < 0.5f)
            {
                if (offset != target)
                {
                    PositionXOffset = target;
                }

                if (!_isOpen && IsVisible)
                {
                    IsVisible = false;
                }

                return;
            }

            // Ease out: cover a share of what is left each frame, capped so a long frame doesn't overshoot.
            var step = Math.Min(1f, Math.Max(0f, dt) * _speed);
            PositionXOffset = offset + (target - offset) * step;
        }
    }
}
