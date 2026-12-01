using System;
using System.Collections.Generic;
using System.IO;
using LOA.Services;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ModuleManager;
using TaleWorlds.TwoDimension;

namespace LOA.UI.Camp
{
    /// <summary>
    /// U01: loads the camp screen's art, plain PNG files under a module folder, so content packs can ship building
    /// art without a sprite sheet. A path such as "LOA/LoaArt/camp/war_chest" is the module id, then a path inside
    /// that module, without ".png". Each file is read once with TaleWorlds.Engine.Texture.CreateFromMemory and kept
    /// for the session (checked in refs/1.5.7 TaleWorlds.Engine/Texture.cs and
    /// TaleWorlds.Engine.GauntletUI/EngineTexture.cs). A missing or bad file is logged once and drawn as nothing.
    /// The cache is UI-only state: it holds textures, never game state.
    /// </summary>
    internal static class LoaArtCache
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
            if (module == null)
            {
                return null;
            }

            return Path.Combine(module.FolderPath, path.Substring(slash + 1).Replace('/', Path.DirectorySeparatorChar) + ".png");
        }

        public static bool Exists(string? path)
        {
            if (path == null)
            {
                return false;
            }

            try
            {
                var file = FileOf(path);
                return file != null && File.Exists(file);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Loads every PNG under LOA's own LoaArt folder and has the engine upload it now, so the camp screen
        /// doesn't open with empty panels while its art streams in. Called while a save or new campaign loads
        /// (SubModule.OnGameInitializationFinished). The engine loads textures in the background and draws
        /// nothing until they arrive; PreloadTexture(blocking: true) waits for each one (refs/1.5.7
        /// TaleWorlds.Engine/Texture.cs). The cache lasts the whole session, so later loads skip what is done.
        /// </summary>
        public static void PreloadAll()
        {
            try
            {
                var module = ModuleHelper.GetModuleInfo(ModuleId);
                var root = module == null ? null : Path.Combine(module.FolderPath, ArtFolder);
                if (root == null || !Directory.Exists(root))
                {
                    LoaLog.Warn("Camp", $"No {ArtFolder} folder to preload art from");
                    return;
                }

                var watch = System.Diagnostics.Stopwatch.StartNew();
                var count = 0;
                foreach (var file in Directory.GetFiles(root, "*.png", SearchOption.AllDirectories))
                {
                    var relative = file.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    var path = ModuleId + "/" + ArtFolder + "/" + Path.ChangeExtension(relative, null).Replace(Path.DirectorySeparatorChar, '/');
                    if (Load(path, preload: true) != null)
                    {
                        count++;
                    }
                }

                LoaLog.Info("Camp", $"Preloaded {count} art files in {watch.ElapsedMilliseconds} ms");
            }
            catch (Exception ex)
            {
                LoaLog.Error("Camp", "Preloading the camp art failed; it will load when first shown", ex);
            }
        }

        /// <summary>The texture for a path, loading it the first time. Null if it can't be loaded.</summary>
        public static Texture? Get(string? path) => Load(path, preload: false);

        private const string ModuleId = "LOA";
        private const string ArtFolder = "LoaArt";

        private static Texture? Load(string? path, bool preload)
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
                    LoaLog.Warn("Camp", $"Camp art {path} not found{(file == null ? string.Empty : " at " + file)}");
                }
                else
                {
                    // 24-bit PNGs draw with red and blue swapped, so they go in as 32-bit (see PngRgba).
                    var bytes = File.ReadAllBytes(file);
                    if (PngRgba.TryConvert(bytes, out var rgba))
                    {
                        LoaLog.Info("Camp", $"Camp art {path} is a 24-bit PNG; loaded it as 32-bit RGBA");
                        bytes = rgba;
                    }

                    var engineTexture = TaleWorlds.Engine.Texture.CreateFromMemory(bytes);
                    if (engineTexture != null)
                    {
                        // Each texture needs its own name: the renderer keys materials by it, so unnamed
                        // textures all draw as the last one loaded. Vanilla's AvatarThumbnailCache names its own.
                        engineTexture.Name = "loa_art_" + path!.Replace('/', '_');
                        if (preload)
                        {
                            engineTexture.PreloadTexture(true);
                        }

                        texture = new Texture(new EngineTexture(engineTexture));
                    }
                    else
                    {
                        LoaLog.Warn("Camp", $"Camp art {file} could not be read as an image");
                    }
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error("Camp", $"Camp art {path} failed to load", ex);
                texture = null;
            }

            Textures[path!] = texture;
            return texture;
        }
    }

    /// <summary>
    /// The texture provider behind <see cref="LoaArtWidget"/>. Gauntlet makes providers by type name
    /// (TextureProviderFactory scans every loaded assembly, refs/1.5.7 TaleWorlds.GauntletUI), and sets
    /// properties on it by name, so <see cref="ImagePath"/> must stay public.
    /// </summary>
    public sealed class LoaArtTextureProvider : TextureProvider
    {
        public string? ImagePath { get; set; }

        protected override Texture? OnGetTextureForRender(TwoDimensionContext twoDimensionContext, string name)
        {
            return LoaArtCache.Get(ImagePath);
        }
    }

    /// <summary>
    /// An image widget that draws a PNG named by <see cref="ImagePath"/> (see <see cref="LoaArtCache"/>).
    /// Used in LoaCampScreen.xml as &lt;LoaArtWidget ImagePath="@Art" /&gt;. TextureWidget hands properties to
    /// its provider only through the protected SetTextureProviderProperty, hence the subclass.
    /// </summary>
    public class LoaArtWidget : TextureWidget
    {
        private string? _imagePath;

        public LoaArtWidget(UIContext context)
            : base(context)
        {
            TextureProviderName = nameof(LoaArtTextureProvider);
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
                    SetTextureProviderProperty(nameof(LoaArtTextureProvider.ImagePath), value);
                    OnPropertyChanged(value, nameof(ImagePath));
                }
            }
        }
    }
}
