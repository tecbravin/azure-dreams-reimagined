using System;
using System.Diagnostics;
using Unity.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Decodes the streamed DXT1/DXT5 (BC1/BC3) mip chains to RGBA32 on GPUs without S3TC, which is
    /// most phones in a browser (they offer ETC2/ASTC instead). Blocks are written in the same row
    /// order as Unity's raw data, so the result has the same orientation, size and mip layout as the
    /// compressed texture; only the memory grows (4x DXT5, 8x DXT1). A <see cref="Job"/> can be run in
    /// slices over several frames (StreamedTextures does, so a big atlas does not stall one frame).
    /// </summary>
    public static class DxtSoftwareDecoder
    {
        private static bool? _native;

        /// <summary>True when the GPU samples DXT directly (desktop): no software decode needed.</summary>
        internal static bool NativeSupport => _native ??=
            SystemInfo.SupportsTextureFormat(TextureFormat.DXT5) && SystemInfo.SupportsTextureFormat(TextureFormat.DXT1);

        /// <summary>Whole decode in one call (synchronous loading paths and tests).</summary>
        public static Texture2D Decode(byte[] raw, int width, int height, int levels, bool dxt1, bool linear)
        {
            var job = new Job(raw, width, height, levels, dxt1, linear);
            job.Step(double.PositiveInfinity);
            return job.Texture;
        }

        /// <summary>
        /// How many of red, green, blue a data texture really uses: a channel that is 0 in every block endpoint is 0
        /// in every texel. 4 means all of them (no three-channel format on the GPU).
        /// </summary>
        internal static int UsedChannels(byte[] raw, long length, bool dxt1)
        {
            int step = dxt1 ? 8 : 16, at = dxt1 ? 0 : 8;
            bool green = false;
            for (long i = at; i < length; i += step)
            {
                int ends = raw[i] | raw[i + 1] << 8 | raw[i + 2] | raw[i + 3] << 8;
                if ((ends & 0x1F) != 0) return 4;
                green |= (ends & 0x7E0) != 0;
            }
            return green ? 2 : 1;
        }

        public sealed class Job
        {
            private readonly byte[] _raw;
            private readonly int _width, _height, _levels;
            private readonly bool _dxt1;
            private readonly int _channels;
            private int _level, _blockRow, _offset;
            private readonly Stopwatch _clock = new();
            public Texture2D Texture { get; }
            public bool Done => _level >= _levels;

            /// <param name="channels">4, or 1 (red) / 2 (red, green) for data textures whose other channels are empty.</param>
            public Job(byte[] raw, int width, int height, int levels, bool dxt1, bool linear, int channels = 4)
            {
                _channels = channels;
                _raw = raw; _width = width; _height = height; _levels = levels; _dxt1 = dxt1;
                Texture = new Texture2D(width, height, channels switch
                {
                    1 => TextureFormat.R8, 2 => TextureFormat.RG16, _ => TextureFormat.RGBA32
                }, levels, linear);
            }

            /// <summary>Decodes block rows until the time budget runs out. Returns true when finished.</summary>
            public bool Step(double budgetMilliseconds)
            {
                var clock = _clock;
                clock.Restart();
                while (!Done)
                {
                    int w = Math.Max(1, _width >> _level), h = Math.Max(1, _height >> _level);
                    int blocksY = (h + 3) / 4;
                    var pixels = Texture.GetPixelData<byte>(_level);
                    while (_blockRow < blocksY)
                    {
                        _offset = DecodeBlockRow(_raw, _offset, w, h, _blockRow++, _dxt1, pixels, _channels);
                        if (clock.Elapsed.TotalMilliseconds >= budgetMilliseconds) return Done;
                    }
                    _level++;
                    _blockRow = 0;
                }
                return true;
            }
        }

        private static int DecodeBlockRow(byte[] raw, int offset, int w, int h, int by, bool dxt1, NativeArray<byte> output, int channels)
        {
            int blocksX = (w + 3) / 4;
            Span<byte> palette = stackalloc byte[16];     // 4 colours x RGBA
            Span<byte> alphas = stackalloc byte[8];
            for (int bx = 0; bx < blocksX; bx++)
            {
                ulong alphaBits = 0;
                if (!dxt1)
                {
                    byte a0 = raw[offset], a1 = raw[offset + 1];
                    alphas[0] = a0; alphas[1] = a1;
                    if (a0 > a1)
                        for (int i = 1; i < 7; i++) alphas[i + 1] = (byte)(((7 - i) * a0 + i * a1) / 7);
                    else
                    {
                        for (int i = 1; i < 5; i++) alphas[i + 1] = (byte)(((5 - i) * a0 + i * a1) / 5);
                        alphas[6] = 0; alphas[7] = 255;
                    }
                    for (int i = 0; i < 6; i++) alphaBits |= (ulong)raw[offset + 2 + i] << (8 * i);
                    offset += 8;
                }
                int c0 = raw[offset] | raw[offset + 1] << 8, c1 = raw[offset + 2] | raw[offset + 3] << 8;
                uint indices = (uint)(raw[offset + 4] | raw[offset + 5] << 8 | raw[offset + 6] << 16 | raw[offset + 7] << 24);
                offset += 8;
                Rgb565(c0, palette, 0); Rgb565(c1, palette, 4);
                // BC1 has a 3-colour + transparent mode when c0 <= c1; BC3's colour block is always 4-colour.
                if (!dxt1 || c0 > c1)
                    for (int k = 0; k < 3; k++)
                    {
                        palette[8 + k] = (byte)((2 * palette[k] + palette[4 + k]) / 3);
                        palette[12 + k] = (byte)((palette[k] + 2 * palette[4 + k]) / 3);
                    }
                else
                    for (int k = 0; k < 3; k++)
                    {
                        palette[8 + k] = (byte)((palette[k] + palette[4 + k]) / 2);
                        palette[12 + k] = 0;
                    }
                palette[3] = palette[7] = palette[11] = 255;
                palette[15] = (byte)(dxt1 && c0 <= c1 ? 0 : 255);
                for (int ty = 0; ty < 4; ty++)
                {
                    int y = by * 4 + ty;
                    if (y >= h) break;
                    for (int tx = 0; tx < 4; tx++)
                    {
                        int x = bx * 4 + tx;
                        if (x >= w) continue;
                        int texel = ty * 4 + tx;
                        int p = (int)(indices >> (2 * texel) & 3) * 4;
                        int o = (y * w + x) * channels;
                        output[o] = palette[p];
                        if (channels == 1) continue;
                        output[o + 1] = palette[p + 1];
                        if (channels == 2) continue;
                        output[o + 2] = palette[p + 2];
                        output[o + 3] = dxt1 ? palette[p + 3] : alphas[(int)(alphaBits >> (3 * texel) & 7)];
                    }
                }
            }
            return offset;
        }

        private static void Rgb565(int c, Span<byte> palette, int at)
        {
            int r = c >> 11 & 31, g = c >> 5 & 63, b = c & 31;
            palette[at] = (byte)(r << 3 | r >> 2);
            palette[at + 1] = (byte)(g << 2 | g >> 4);
            palette[at + 2] = (byte)(b << 3 | b >> 2);
        }
    }
}
