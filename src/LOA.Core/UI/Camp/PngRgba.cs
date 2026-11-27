using System;
using System.IO;
using System.IO.Compression;

namespace LOA.UI.Camp
{
    /// <summary>
    /// U01: turns a 24-bit RGB PNG into a 32-bit RGBA one before the game loads it.
    /// The engine's Texture.CreateFromMemory draws 24-bit PNGs with red and blue swapped (a brown backdrop showed
    /// blue in game), while 32-bit PNGs draw right. Image tools often save opaque art as 24-bit, so the camp art
    /// loader converts it rather than asking every artist to re-save.
    /// Only 8-bit, non-interlaced, colour type 2 PNGs are converted. Anything else comes back unchanged.
    /// Plain .NET with no game types, so unit tests reach it.
    /// </summary>
    internal static class PngRgba
    {
        private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        /// <summary>The PNG as 32-bit RGBA if it was 24-bit RGB; otherwise the same bytes. Never throws.</summary>
        public static byte[] EnsureRgba(byte[] png) => TryConvert(png, out var rgba) ? rgba : png;

        /// <summary>True, with the converted file, when the PNG was 8-bit non-interlaced RGB.</summary>
        public static bool TryConvert(byte[] png, out byte[] rgba)
        {
            rgba = png;
            try
            {
                return Convert(png, ref rgba);
            }
            catch (Exception)
            {
                rgba = png;
                return false;
            }
        }

        private static bool Convert(byte[] png, ref byte[] result)
        {
            if (png == null || png.Length < 33 || !StartsWithSignature(png))
            {
                return false;
            }

            int width = 0, height = 0;
            byte[]? transparent = null;
            var idat = new MemoryStream();
            var pos = 8;
            var sawHeader = false;
            while (pos + 12 <= png.Length)
            {
                var length = ReadInt(png, pos);
                var type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
                var data = pos + 8;
                if (length < 0 || data + length + 4 > png.Length)
                {
                    return false;
                }

                if (type == "IHDR")
                {
                    width = ReadInt(png, data);
                    height = ReadInt(png, data + 4);
                    var bitDepth = png[data + 8];
                    var colourType = png[data + 9];
                    var interlace = png[data + 12];
                    if (colourType != 2 || bitDepth != 8 || interlace != 0 || width <= 0 || height <= 0)
                    {
                        return false;
                    }

                    sawHeader = true;
                }
                else if (type == "tRNS" && length == 6)
                {
                    // One colour that is fully transparent, as three 16-bit samples; for 8-bit images the low bytes.
                    transparent = new[] { png[data + 1], png[data + 3], png[data + 5] };
                }
                else if (type == "IDAT")
                {
                    idat.Write(png, data, length);
                }
                else if (type == "IEND")
                {
                    break;
                }

                pos = data + length + 4;
            }

            if (!sawHeader || idat.Length < 2)
            {
                return false;
            }

            var stride = width * 3;
            var raw = Inflate(idat.ToArray(), (stride + 1) * height);
            if (raw == null)
            {
                return false;
            }

            var pixels = Unfilter(raw, width, height, 3);
            var output = new byte[(width * 4 + 1) * height];
            for (var y = 0; y < height; y++)
            {
                var o = y * (width * 4 + 1);
                output[o++] = 0; // filter: none
                var i = y * stride;
                for (var x = 0; x < width; x++, i += 3)
                {
                    var r = pixels[i];
                    var g = pixels[i + 1];
                    var b = pixels[i + 2];
                    output[o++] = r;
                    output[o++] = g;
                    output[o++] = b;
                    output[o++] = transparent != null && r == transparent[0] && g == transparent[1] && b == transparent[2] ? (byte)0 : (byte)255;
                }
            }

            result = Encode(width, height, output);
            return true;
        }

        /// <summary>Writes an 8-bit RGBA PNG from already-filtered scanlines.</summary>
        internal static byte[] Encode(int width, int height, byte[] filteredRgba, byte colourType = 6)
        {
            var file = new MemoryStream();
            file.Write(Signature, 0, Signature.Length);

            var header = new byte[13];
            WriteInt(header, 0, width);
            WriteInt(header, 4, height);
            header[8] = 8;
            header[9] = colourType;
            WriteChunk(file, "IHDR", header);
            WriteChunk(file, "IDAT", Deflate(filteredRgba));
            WriteChunk(file, "IEND", new byte[0]);
            return file.ToArray();
        }

        private static bool StartsWithSignature(byte[] png)
        {
            for (var i = 0; i < Signature.Length; i++)
            {
                if (png[i] != Signature[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static byte[]? Inflate(byte[] zlib, int expected)
        {
            // A zlib stream is a 2-byte header, raw deflate data, then an Adler-32. DeflateStream reads only the middle.
            if ((zlib[0] & 0x0F) != 8 || (zlib[1] & 0x20) != 0)
            {
                return null;
            }

            var raw = new byte[expected];
            using (var input = new DeflateStream(new MemoryStream(zlib, 2, zlib.Length - 2), CompressionMode.Decompress))
            {
                var read = 0;
                while (read < expected)
                {
                    var n = input.Read(raw, read, expected - read);
                    if (n <= 0)
                    {
                        return null;
                    }

                    read += n;
                }
            }

            return raw;
        }

        private static byte[] Deflate(byte[] data)
        {
            var output = new MemoryStream();
            output.WriteByte(0x78);
            output.WriteByte(0x9C);
            using (var deflate = new DeflateStream(output, CompressionMode.Compress, leaveOpen: true))
            {
                deflate.Write(data, 0, data.Length);
            }

            var adler = Adler32(data);
            output.WriteByte((byte)(adler >> 24));
            output.WriteByte((byte)(adler >> 16));
            output.WriteByte((byte)(adler >> 8));
            output.WriteByte((byte)adler);
            return output.ToArray();
        }

        /// <summary>Undoes the PNG row filters (none, sub, up, average, Paeth) and returns the bare pixels.</summary>
        private static byte[] Unfilter(byte[] raw, int width, int height, int bytesPerPixel)
        {
            var stride = width * bytesPerPixel;
            var pixels = new byte[stride * height];
            for (var y = 0; y < height; y++)
            {
                var filter = raw[y * (stride + 1)];
                var src = y * (stride + 1) + 1;
                var row = y * stride;
                var prior = row - stride;
                for (var x = 0; x < stride; x++)
                {
                    int a = x >= bytesPerPixel ? pixels[row + x - bytesPerPixel] : 0;
                    int b = y > 0 ? pixels[prior + x] : 0;
                    int c = y > 0 && x >= bytesPerPixel ? pixels[prior + x - bytesPerPixel] : 0;
                    int value = raw[src + x];
                    switch (filter)
                    {
                        case 1: value += a; break;
                        case 2: value += b; break;
                        case 3: value += (a + b) / 2; break;
                        case 4: value += Paeth(a, b, c); break;
                    }

                    pixels[row + x] = (byte)value;
                }
            }

            return pixels;
        }

        private static int Paeth(int a, int b, int c)
        {
            var p = a + b - c;
            var pa = Math.Abs(p - a);
            var pb = Math.Abs(p - b);
            var pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        private static void WriteChunk(Stream file, string type, byte[] data)
        {
            var length = new byte[4];
            WriteInt(length, 0, data.Length);
            file.Write(length, 0, 4);
            var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
            file.Write(typeBytes, 0, 4);
            file.Write(data, 0, data.Length);

            var crc = Crc32(typeBytes, 0xFFFFFFFFu);
            crc = Crc32(data, crc) ^ 0xFFFFFFFFu;
            var crcBytes = new byte[4];
            WriteInt(crcBytes, 0, unchecked((int)crc));
            file.Write(crcBytes, 0, 4);
        }

        private static uint[]? _crcTable;

        private static uint Crc32(byte[] data, uint crc)
        {
            var table = _crcTable ?? (_crcTable = MakeCrcTable());
            foreach (var b in data)
            {
                crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            }

            return crc;
        }

        private static uint[] MakeCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                }

                table[n] = c;
            }

            return table;
        }

        private static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            foreach (var d in data)
            {
                a = (a + d) % 65521;
                b = (b + a) % 65521;
            }

            return (b << 16) | a;
        }

        private static int ReadInt(byte[] data, int offset) =>
            (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

        private static void WriteInt(byte[] data, int offset, int value)
        {
            data[offset] = (byte)(value >> 24);
            data[offset + 1] = (byte)(value >> 16);
            data[offset + 2] = (byte)(value >> 8);
            data[offset + 3] = (byte)value;
        }
    }
}
