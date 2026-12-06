using System;
using System.Collections.Generic;
using System.IO;
using CharacterCreator.Creation;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ModuleManager;
using TaleWorlds.TwoDimension;

namespace CharacterCreator.UI
{
    /// <summary>
    /// Loads option icons that other mods ship as plain PNG files (<see cref="Api.CreatorOption.ImagePath"/>), so a
    /// trait can have art without a sprite sheet. A path such as "MyMod/Art/traits/brave" is the module id, then a path
    /// inside that module, without ".png". Each file is read once with TaleWorlds.Engine.Texture.CreateFromMemory and
    /// kept for the session (refs/1.5.7 TaleWorlds.Engine/Texture.cs, TaleWorlds.Engine.GauntletUI/EngineTexture.cs).
    /// Use 32-bit RGBA PNGs: the engine draws 24-bit ones with red and blue swapped. A missing or bad file is logged
    /// once and drawn as nothing. The cache holds textures only, never game state.
    /// </summary>
    internal static class CreatorArtCache
    {
        private static readonly Dictionary<string, Texture?> Textures = new Dictionary<string, Texture?>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The file a path names, or null if its module is not loaded or the path is not safe.</summary>
        public static string? FileOf(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Contains("..") || path.Contains(":"))
            {
                return null;
            }

            var slash = path.IndexOf('/');
            if (slash <= 0 || slash == path.Length - 1)
            {
                return null;
            }

            var module = ModuleHelper.GetModuleInfo(path.Substring(0, slash));
            return module == null ? null
                : Path.Combine(module.FolderPath, path.Substring(slash + 1).Replace('/', Path.DirectorySeparatorChar) + ".png");
        }

        /// <summary>The texture for a path, loading it the first time. Null if it can't be loaded.</summary>
        public static Texture? Get(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (Textures.TryGetValue(path!, out var cached))
            {
                return cached;
            }

            Texture? texture = null;
            try
            {
                var file = FileOf(path!);
                if (file == null || !File.Exists(file))
                {
                    CreatorLog.Warn($"Option art {path} not found{(file == null ? string.Empty : " at " + file)}");
                }
                else
                {
                    var engineTexture = TaleWorlds.Engine.Texture.CreateFromMemory(File.ReadAllBytes(file));
                    if (engineTexture != null)
                    {
                        // Each texture needs its own name: the renderer keys materials by it, so unnamed textures all
                        // draw as the last one loaded (vanilla's AvatarThumbnailCache names its own).
                        engineTexture.Name = "cc_art_" + path!.Replace('/', '_');
                        texture = new Texture(new EngineTexture(engineTexture));
                    }
                    else
                    {
                        CreatorLog.Warn($"Option art {file} could not be read as an image");
                    }
                }
            }
            catch (Exception ex)
            {
                CreatorLog.Error($"Option art {path} failed to load", ex);
            }

            Textures[path!] = texture;
            return texture;
        }
    }

    /// <summary>
    /// The texture provider behind <see cref="CreatorArtWidget"/>. Gauntlet makes providers by type name
    /// (TextureProviderFactory scans every loaded assembly, refs/1.5.7 TaleWorlds.GauntletUI) and sets properties on
    /// it by name, so <see cref="ImagePath"/> must stay public.
    /// </summary>
    public sealed class CreatorArtTextureProvider : TextureProvider
    {
        public string? ImagePath { get; set; }

        protected override Texture? OnGetTextureForRender(TwoDimensionContext twoDimensionContext, string name) =>
            CreatorArtCache.Get(ImagePath);
    }

    /// <summary>
    /// An image widget that draws the PNG named by <see cref="ImagePath"/> (see <see cref="CreatorArtCache"/>).
    /// TextureWidget hands properties to its provider only through the protected SetTextureProviderProperty, hence
    /// the subclass.
    /// </summary>
    public class CreatorArtWidget : TextureWidget
    {
        private string? _imagePath;

        public CreatorArtWidget(UIContext context)
            : base(context)
        {
            TextureProviderName = nameof(CreatorArtTextureProvider);
        }

        [Editor(false)]
        public string? ImagePath
        {
            get => _imagePath;
            set
            {
                if (_imagePath != value)
                {
                    _imagePath = value;
                    SetTextureProviderProperty(nameof(CreatorArtTextureProvider.ImagePath), value);
                    OnPropertyChanged(value, nameof(ImagePath));
                }
            }
        }
    }

    /// <summary>
    /// A panel that slides along X when <see cref="IsOpen"/> changes: the trait blade. Open, it sits at offset 0;
    /// shut, at <see cref="ClosedOffset"/>, hidden once it gets there. Place it inside a widget with ClipContents so
    /// it slides out from under that widget's edge. Overriding OnUpdate registers the widget for per-frame updates
    /// (refs/1.5.7 TaleWorlds.GauntletUI WidgetInfo.cs GotCustomUpdate; Widget.cs OnUpdate, PositionXOffset).
    /// </summary>
    public class CreatorSlideWidget : Widget
    {
        private bool _isOpen;
        private float _closedOffset = 520f;
        private float _speed = 14f;

        public CreatorSlideWidget(UIContext context)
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

        /// <summary>The X offset when shut: negative slides it out to the left, positive to the right.</summary>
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
