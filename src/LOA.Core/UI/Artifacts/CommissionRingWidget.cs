using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using LOA.Services;
using LOA.UI.Camp;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.TwoDimension;
using UiTexture = TaleWorlds.TwoDimension.Texture;

namespace LOA.UI.Artifacts
{
    /// <summary>Masks the ring fill clockwise from twelve o'clock. Draws an arc when the painted art is absent.</summary>
    public sealed class LoaCommissionRingProvider : TextureProvider
    {
        internal const int Steps = 60;
        private const int Size = 160;
        private readonly Dictionary<int, UiTexture?> _frames = new Dictionary<int, UiTexture?>();
        private Color[]? _track;
        private Color[]? _fill;

        public int RemainingSteps { get; set; }

        protected override UiTexture? OnGetTextureForRender(TwoDimensionContext twoDimensionContext, string name)
        {
            var steps = Math.Max(0, Math.Min(Steps, RemainingSteps));
            if (_frames.TryGetValue(steps, out var cached))
            {
                return cached;
            }

            UiTexture? texture = null;
            try
            {
                _track ??= ReadLayer("ring_track", Color.FromArgb(255, 104, 79, 45));
                _fill ??= ReadLayer("ring_fill", Color.FromArgb(255, 243, 206, 117));
                using var bitmap = new Bitmap(Size, Size, PixelFormat.Format32bppArgb);
                using var stream = new MemoryStream();
                var limit = steps * (2 * Math.PI / Steps);
                for (var y = 0; y < Size; y++)
                {
                    for (var x = 0; x < Size; x++)
                    {
                        var index = y * Size + x;
                        var angle = Math.Atan2(x + 0.5 - Size / 2.0, Size / 2.0 - y - 0.5);
                        if (angle < 0)
                        {
                            angle += 2 * Math.PI;
                        }

                        var color = angle < limit && _fill[index].A > 0 ? _fill[index] : _track[index];
                        bitmap.SetPixel(x, y, color);
                    }
                }

                bitmap.Save(stream, ImageFormat.Png);
                var engineTexture = TaleWorlds.Engine.Texture.CreateFromMemory(stream.ToArray());
                if (engineTexture != null)
                {
                    engineTexture.Name = "loa_commission_ring_" + steps;
                    texture = new UiTexture(new EngineTexture(engineTexture));
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error("Artifacts", "Could not render the artifact expedition ring", ex);
            }

            _frames.Add(steps, texture);
            return texture;
        }

        private static Color[] ReadLayer(string fileName, Color fallback)
        {
            var result = new Color[Size * Size];
            var path = LoaArtCache.FileOf("LOA/LoaArt/commission/" + fileName);
            try
            {
                if (path != null && File.Exists(path))
                {
                    using var bitmap = new Bitmap(path);
                    if (bitmap.Width == Size && bitmap.Height == Size)
                    {
                        for (var y = 0; y < Size; y++)
                        {
                            for (var x = 0; x < Size; x++)
                            {
                                result[y * Size + x] = bitmap.GetPixel(x, y);
                            }
                        }

                        return result;
                    }
                }
            }
            catch (ArgumentException ex)
            {
                LoaLog.Warn("Artifacts", $"Could not read expedition ring layer {fileName}: {ex.Message}");
            }

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var dx = x + 0.5 - Size / 2.0;
                    var dy = y + 0.5 - Size / 2.0;
                    var radius = Math.Sqrt(dx * dx + dy * dy);
                    var alpha = Math.Min(1, Math.Min(radius - 67, 78 - radius));
                    if (alpha > 0)
                    {
                        result[y * Size + x] = Color.FromArgb((int)(255 * alpha), fallback);
                    }
                }
            }

            return result;
        }
    }

    public sealed class LoaCommissionRingWidget : TextureWidget
    {
        private int _remainingSteps;

        public LoaCommissionRingWidget(UIContext context) : base(context)
        {
            TextureProviderName = nameof(LoaCommissionRingProvider);
        }

        [Editor(false)]
        public int RemainingSteps
        {
            get => _remainingSteps;
            set
            {
                if (_remainingSteps != value)
                {
                    _remainingSteps = value;
                    SetTextureProviderProperty(nameof(LoaCommissionRingProvider.RemainingSteps), value);
                    OnPropertyChanged(value, nameof(RemainingSteps));
                }
            }
        }
    }
}
