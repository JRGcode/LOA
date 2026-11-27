using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using LOA.UI.Camp;
using Xunit;

namespace LOA.Tests
{
    /// <summary>U01: 24-bit camp art is turned into 32-bit RGBA, because the engine draws 24-bit PNGs with red and blue swapped.</summary>
    public class PngRgbaTests
    {
        private const int Width = 7;
        private const int Height = 5;

        private static (byte R, byte G, byte B) PixelAt(int x, int y) =>
            ((byte)(x * 37 + y * 11), (byte)(200 - x * 13 + y * 7), (byte)(x * y * 19 + 5));

        /// <summary>A 24-bit PNG whose rows use filters 0 to 4 in turn, so the converter must undo each one.</summary>
        private static byte[] RgbPng(int width = Width, int height = Height)
        {
            var stride = width * 3;
            var pixels = new byte[stride * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var (r, g, b) = PixelAt(x, y);
                    pixels[y * stride + x * 3] = r;
                    pixels[y * stride + x * 3 + 1] = g;
                    pixels[y * stride + x * 3 + 2] = b;
                }
            }

            var filtered = new byte[(stride + 1) * height];
            for (var y = 0; y < height; y++)
            {
                var filter = (byte)(y % 5);
                filtered[y * (stride + 1)] = filter;
                for (var i = 0; i < stride; i++)
                {
                    int a = i >= 3 ? pixels[y * stride + i - 3] : 0;
                    int b = y > 0 ? pixels[(y - 1) * stride + i] : 0;
                    int c = y > 0 && i >= 3 ? pixels[(y - 1) * stride + i - 3] : 0;
                    int predictor = filter == 1 ? a : filter == 2 ? b : filter == 3 ? (a + b) / 2 : filter == 4 ? Paeth(a, b, c) : 0;
                    filtered[y * (stride + 1) + 1 + i] = (byte)(pixels[y * stride + i] - predictor);
                }
            }

            return PngRgba.Encode(width, height, filtered, colourType: 2);
        }

        private static int Paeth(int a, int b, int c)
        {
            var p = a + b - c;
            int pa = System.Math.Abs(p - a), pb = System.Math.Abs(p - b), pc = System.Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        private static Bitmap Read(byte[] png) => new Bitmap(new MemoryStream(png));

        [Fact]
        public void TheTestImageIsA24BitPngThatDotNetCanRead()
        {
            var png = RgbPng();
            Assert.Equal(2, png[25]);
            using (var bitmap = Read(png))
            {
                Assert.Equal(PixelFormat.Format24bppRgb, bitmap.PixelFormat);
                var (r, g, b) = PixelAt(3, 4);
                Assert.Equal(Color.FromArgb(255, r, g, b), bitmap.GetPixel(3, 4));
            }
        }

        [Fact]
        public void A24BitPngBecomesRgbaWithTheSamePixels()
        {
            Assert.True(PngRgba.TryConvert(RgbPng(), out var rgba));

            Assert.Equal(6, rgba[25]);
            using (var bitmap = Read(rgba))
            {
                Assert.Equal(PixelFormat.Format32bppArgb, bitmap.PixelFormat);
                Assert.Equal(Width, bitmap.Width);
                Assert.Equal(Height, bitmap.Height);
                for (var y = 0; y < Height; y++)
                {
                    for (var x = 0; x < Width; x++)
                    {
                        var (r, g, b) = PixelAt(x, y);
                        Assert.Equal(Color.FromArgb(255, r, g, b), bitmap.GetPixel(x, y));
                    }
                }
            }
        }

        [Fact]
        public void AnRgbaPngComesBackUnchanged()
        {
            Assert.True(PngRgba.TryConvert(RgbPng(), out var rgba));

            Assert.False(PngRgba.TryConvert(rgba, out var again));
            Assert.Same(rgba, again);
            Assert.Same(rgba, PngRgba.EnsureRgba(rgba));
        }

        [Fact]
        public void BadDataComesBackUnchangedWithoutThrowing()
        {
            var notPng = new byte[] { 1, 2, 3, 4, 5 };
            Assert.Same(notPng, PngRgba.EnsureRgba(notPng));

            var cut = RgbPng();
            System.Array.Resize(ref cut, cut.Length - 20);
            Assert.Same(cut, PngRgba.EnsureRgba(cut));
        }

        [Fact]
        public void EveryShippedCampPictureIsReadableRgbaAfterLoading()
        {
            // The shipped backdrop is 24-bit; it must reach the engine as RGBA with its colours unchanged.
            var folder = Path.Combine(ShippedContent.LoaPack, "..", "..", "..", "LOA.Core", "_Module", "LoaArt", "camp");
            var files = Directory.GetFiles(folder, "*.png");
            Assert.NotEmpty(files);
            foreach (var file in files)
            {
                var original = File.ReadAllBytes(file);
                var loaded = PngRgba.EnsureRgba(original);
                Assert.True(loaded[25] == 6, $"{Path.GetFileName(file)} reaches the engine as colour type {loaded[25]}");
                if (original[25] == 2)
                {
                    using (var before = Read(original))
                    using (var after = Read(loaded))
                    {
                        Assert.Equal(before.Size, after.Size);
                        foreach (var (x, y) in new[] { (0, 0), (before.Width / 2, before.Height / 2), (before.Width - 1, before.Height - 1), (before.Width / 3, before.Height / 4) })
                        {
                            Assert.Equal(before.GetPixel(x, y), after.GetPixel(x, y));
                        }
                    }
                }
            }
        }
    }
}
