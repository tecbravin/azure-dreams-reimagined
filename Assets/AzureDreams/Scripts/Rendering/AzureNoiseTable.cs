using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>
    /// The table behind Shaders/AzureNoise.hlsl (cloud shadows, town ground, tower biomes). The shaders used to
    /// compute these hashes for every pixel of the supersampled picture; one small texture read replaces them.
    /// </summary>
    internal static class AzureNoiseTable
    {
        private const int Size = 256; // the shader divides by it
        private static readonly int TableId = Shader.PropertyToID("_AzureNoiseTable");
        private static Texture2D _table;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Install()
        {
            if (!_table) _table = Build();
            Shader.SetGlobalTexture(TableId, _table);
        }

        private static Texture2D Build()
        {
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = new Color32(ToByte(CloudHash(x, y)), ToByte(GroundHash(x, y)), 0, 255);
            var table = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true)
            {
                name = "Azure noise table", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
                anisoLevel = 0, hideFlags = HideFlags.HideAndDontSave,
            };
            table.SetPixels32(pixels);
            table.Apply(false, true);
            return table;
        }

        private static byte ToByte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        private static float Frac(float value) => value - Mathf.Floor(value);

        // AzureLightPools.hlsl, AzureCloudHash.
        private static float CloudHash(float x, float y)
        {
            x = Frac(x * 123.34f);
            y = Frac(y * 456.21f);
            float add = x * (x + 45.32f) + y * (y + 45.32f);
            return Frac((x + add) * (y + add));
        }

        // TownGroundDetail.cginc, TownGroundHash.
        private static float GroundHash(float px, float py)
        {
            float x = Frac(px * .1031f), y = Frac(py * .1030f), z = Frac(px * .0973f);
            float add = x * (y + 33.33f) + y * (z + 33.33f) + z * (x + 33.33f);
            x += add; y += add; z += add;
            return Frac((x + y) * z);
        }
    }
}
