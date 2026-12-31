using System;
using System.Collections.Generic;
using AzureDreamsReimagined.Rendering;
using UnityEngine;

namespace AzureDreamsReimagined
{
    internal enum MonsterPaletteVariant { Enemy = 0, Fire = 4, Water = 8, Wind = 12 }

    internal static class MonsterPalettes
    {
        [Serializable] private sealed class Catalog { public Entry[] entries; }
        [Serializable] private sealed class Entry
        {
            public int species;
            public int[] enemy, fire, water, wind, rgbIndices;

            public int[] Colors(MonsterPaletteVariant variant) => variant switch
            {
                MonsterPaletteVariant.Fire => fire,
                MonsterPaletteVariant.Water => water,
                MonsterPaletteVariant.Wind => wind,
                _ => enemy
            };
        }

        private static Dictionary<int, Entry> _entries;
        private static readonly Dictionary<(Texture2D, int, MonsterPaletteVariant, bool), Texture2D> Atlases = new();
        private static readonly Dictionary<(Sprite, Texture2D), Sprite> Sprites = new();
        // Recolored atlases are RGBA32 copies of 2560x640 sheets (6.5 MB each). Views retain the
        // atlas their frames are built from and release it when rebuilt or destroyed, so a species
        // no longer on screen gives its memory back instead of staying cached for the whole session.
        private static readonly Dictionary<Texture2D, (Texture2D, int, MonsterPaletteVariant, bool)> Keys = new();
        private static readonly Dictionary<Texture2D, int> References = new();
        // 64x4 palette LUT per species (1 KB) for the shader path; see AzureMonsterPalette.hlsl.
        private static readonly Dictionary<int, Texture2D> Luts = new();
        internal static readonly int IndexedId = Shader.PropertyToID("_MonsterIndexed");
        internal static readonly int PaletteRowId = Shader.PropertyToID("_MonsterPaletteRow");
        internal static readonly int PaletteLutId = Shader.PropertyToID("_MonsterPaletteLut");

        internal static MonsterPaletteVariant ForElement(int element) => element switch
        {
            1 => MonsterPaletteVariant.Fire,
            2 => MonsterPaletteVariant.Water,
            4 => MonsterPaletteVariant.Wind,
            _ => MonsterPaletteVariant.Enemy
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _entries = null;
            Atlases.Clear();
            Sprites.Clear();
            Keys.Clear();
            References.Clear();
            Luts.Clear();
        }

        internal static bool HasPalette(int species) => Find(species) != null;

        /// <summary>LUT row for a genus: 0 enemy, 1 fire, 2 water, 3 wind.</summary>
        internal static int PaletteRow(MonsterPaletteVariant variant) => (int)variant / 4;

        /// <summary>
        /// Palette LUT for the shader path: texel (index, row) is the colour the CPU recolour writes for
        /// that index and genus (missing genus colours fall back to the enemy palette); alpha 0 keeps the
        /// raw texel. sRGB like the recoloured atlases it replaces, so both paths give the same colours.
        /// </summary>
        /// <summary>Black Nyuel (remake colours; same list as Tools/build_nyuel_black_palette.py). Index 0 is unused.</summary>
        internal static readonly int[] NyuelBlack =
        {
            0, 0xA8A8B4, 0x7C7E8C, 0x4A4C58, 0x2C2D36, 0x191A20, 0x0C0C10, 0x040406,
            0xC8404C, 0x962232, 0x641422, 0x3C0A14, 0x20060C, 0x8C8C98, 0x62626E, 0x2E2E36
        };

        /// <summary>The darker green of the Pulunpa that jacks collars (original: CLUT row 1 of its bank, level 10 and up).
        /// The common poses use indices 1-15 and the leap 16-31, so the row is listed twice.</summary>
        internal static readonly int[] PulunpaJack =
        {
            0, 0xE7E7EF, 0xCECECE, 0x948C8C, 0x524A4A, 0x312929, 0xCEFFCE, 0x8CFFB5,
            0x52E794, 0x39CE7B, 0x31A563, 0x217B4A, 0x185242, 0x103921, 0xF71021, 0x081008,
            0, 0xE7E7EF, 0xCECECE, 0x948C8C, 0x524A4A, 0x312929, 0xCEFFCE, 0x8CFFB5,
            0x52E794, 0x39CE7B, 0x31A563, 0x217B4A, 0x185242, 0x103921, 0xF71021, 0x081008
        };

        /// <summary>Boss Mandara in the blue of the Oleem Fruit; gold trim and staff stay (Redesigned: Tools/build_mandara_oleem_palette.py).</summary>
        internal static readonly int[] MandaraOleem =
        {
            0, 0xD8D8D8, 0xE0D890, 0xC8B030, 0xB08800, 0x806008, 0x705000, 0x403000,
            0x181000, 0x1F97F8, 0xA8F0FF, 0x0C75F2, 0x0A47E2, 0x022896, 0x010B3C, 0x080808
        };

        private static readonly Dictionary<int[], Texture2D> CustomLuts = new();

        /// <summary>The species' enemy colours with the first ones replaced, on every row.</summary>
        internal static Texture2D CustomPaletteLut(int species, int[] colors)
        {
            if (CustomLuts.TryGetValue(colors, out var cached) && cached) return cached;
            if (Find(species) is not { } entry) return null;
            var pixels = new Color32[64 * 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                int index = i & 63;
                int color = index > 0 && index < colors.Length ? colors[index] :
                    entry.enemy != null && index < entry.enemy.Length ? entry.enemy[index] : -1;
                pixels[i] = color >= 0 ? PalettePixel(color, 255) : new Color32(0, 0, 0, 0);
            }
            var lut = new Texture2D(64, 4, TextureFormat.RGBA32, false)
            {
                name = $"Custom monster palette {species}", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            lut.SetPixels32(pixels);
            lut.Apply(false, true);
            return CustomLuts[colors] = lut;
        }

        internal static Texture2D PaletteLut(int species)
        {
            if (Luts.TryGetValue(species, out var cached) && cached) return cached;
            var entry = Find(species);
            if (entry == null) return null;
            var pixels = new Color32[64 * 4];
            var variants = new[] { MonsterPaletteVariant.Enemy, MonsterPaletteVariant.Fire,
                MonsterPaletteVariant.Water, MonsterPaletteVariant.Wind };
            for (int row = 0; row < 4; row++)
            {
                var colors = entry.Colors(variants[row]);
                for (int index = 0; index < 64; index++)
                {
                    // Pulunpa's leap is drawn with 16-31; a genus or the boss keeps its usual colours (same ramp as 0-15).
                    int from = species == 21 && row > 0 && index is > 15 and < 32 ? index - 16 : index;
                    int color = colors != null && from < colors.Length ? colors[from] : -1;
                    if (color < 0 && entry.enemy != null && index < entry.enemy.Length) color = entry.enemy[index];
                    pixels[row * 64 + index] = color >= 0 ? PalettePixel(color, 255) : new Color32(0, 0, 0, 0);
                }
            }
            var lut = new Texture2D(64, 4, TextureFormat.RGBA32, false)
            {
                name = $"Monster palette {species}",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            lut.SetPixels32(pixels);
            lut.Apply(false, true);
            Luts[species] = lut;
            return lut;
        }

        /// <summary>Indexed sheet stored as one byte per texel (palette index; 0 = empty).</summary>
        internal static bool IsSingleChannel(Texture texture) =>
            texture is Texture2D { format: TextureFormat.R8 };

        // Callers expect the RGBA layout of the source PNGs: coverage in alpha.
        private static Color32[] WithCoverage(Texture2D source, Color32[] pixels)
        {
            if (!IsSingleChannel(source)) return pixels;
            for (int i = 0; i < pixels.Length; i++)
            {
                byte index = pixels[i].r;
                pixels[i] = new Color32(index, 0, 0, index == 0 ? (byte)0 : (byte)255);
            }
            return pixels;
        }

        /// <summary>
        /// Pixels of a texture whether or not it keeps a CPU copy. The indexed monster sheets are imported
        /// without Read/Write (the shader path never reads them), so the rare CPU users read them back
        /// from the GPU. The sheets are uncompressed, linear and point-sampled, so the copy is exact.
        /// </summary>
        /// <summary>Pixels of one region (texture space, origin bottom-left) of a texture, CPU copy or not.</summary>
        internal static Color32[] ReadPixels(Texture2D source, RectInt region)
        {
            if (source.isReadable)
            {
                var all = source.GetPixels32();
                var cut = new Color32[region.width * region.height];
                for (int y = 0; y < region.height; y++)
                    System.Array.Copy(all, (region.y + y) * source.width + region.x, cut, y * region.width, region.width);
                return WithCoverage(source, cut);
            }
            var target = RenderTexture.GetTemporary(region.width, region.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            var copy = new Texture2D(region.width, region.height, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(source, target,
                    new Vector2((float)region.width / source.width, (float)region.height / source.height),
                    new Vector2((float)region.x / source.width, (float)region.y / source.height));
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, region.width, region.height), 0, 0, false);
                return WithCoverage(source, copy.GetPixels32());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying) UnityEngine.Object.Destroy(copy);
                else UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        internal static Color32[] ReadPixels(Texture2D source)
        {
            if (source.isReadable) return WithCoverage(source, source.GetPixels32());
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                return WithCoverage(source, copy.GetPixels32());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying) UnityEngine.Object.Destroy(copy);
                else UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        /// <summary>Marks a recolored atlas as used by a view. Textures this class did not create are ignored.</summary>
        internal static void Retain(Texture2D texture)
        {
            if (!texture || !Keys.ContainsKey(texture)) return;
            References.TryGetValue(texture, out int count);
            References[texture] = count + 1;
        }

        /// <summary>Releases a view's hold on a recolored atlas. The last release only marks it unused: it
        /// stays cached until TrimUnreferenced (area change), so the next monster of the same species and
        /// genus reuses it. Destroying it at once made every respawn redo the GPU readback and recolour
        /// (TrollEquipmentView 35 ms, KewneSpriteView 44 ms in the 2026-12-09 profiler capture).</summary>
        internal static void Release(Texture2D texture)
        {
            if (texture is null || !References.TryGetValue(texture, out int count)) return;
            if (count > 1) { References[texture] = count - 1; return; }
            References.Remove(texture);
        }

        /// <summary>Destroys recolored atlases that no view holds (built but never shown, e.g. a view without a renderer).</summary>
        internal static int TrimUnreferenced()
        {
            List<Texture2D> unused = null;
            foreach (var texture in Keys.Keys)
                if (!References.ContainsKey(texture)) (unused ??= new List<Texture2D>()).Add(texture);
            if (unused == null) return 0;
            foreach (var texture in unused) Evict(texture);
            return unused.Count;
        }

        private static void Evict(Texture2D texture)
        {
            if (!Keys.TryGetValue(texture, out var key)) return;
            Keys.Remove(texture);
            if (Atlases.TryGetValue(key, out var current) && ReferenceEquals(current, texture)) Atlases.Remove(key);
            if (!texture) return; // already destroyed (leaving Play without a domain reload)
            if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture);
        }

        private static Entry Find(int species)
        {
            if (_entries == null)
            {
                _entries = new Dictionary<int, Entry>();
                var asset = AssetMode.Load<TextAsset>("Town/Retail/monster_palettes");
                if (asset && JsonUtility.FromJson<Catalog>(asset.text)?.entries is { } entries)
                    foreach (var entry in entries) _entries[entry.species] = entry;
            }
            return _entries.TryGetValue(species, out var palette) ? palette : null;
        }

        internal static void Apply(GameObject view, int species, MonsterPaletteVariant variant)
        {
            if (Find(species) == null) return;
            if (view.TryGetComponent<KewneSpriteView>(out var kewne))
            {
                kewne.SetPalette(species, variant);
                return;
            }
            if (view.GetComponentInChildren<MonsterTurnSpriteView>() is { } animated)
            {
                animated.SetPalette(species, variant);
                return;
            }

            MaterialPropertyBlock properties = null;
            foreach (var renderer in view.GetComponentsInChildren<MeshRenderer>())
            {
                var material = renderer.sharedMaterial;
                if (!material || !material.HasProperty(PsxIndexedMaterial.PaletteRow)) continue;
                properties ??= new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetFloat(PsxIndexedMaterial.PaletteRow, (int)variant);
                AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(renderer, properties);
            }
            foreach (var renderer in view.GetComponentsInChildren<SpriteRenderer>())
            {
                var sprite = renderer.sprite;
                // Generic sprites: only CPU-readable sheets (no GPU readback of arbitrary textures).
                if (!sprite || !sprite.texture || !sprite.texture.isReadable) continue;
                var texture = Recolor(sprite.texture, species, variant);
                if (texture == sprite.texture) continue;
                var key = (sprite, texture);
                if (!Sprites.TryGetValue(key, out var replacement))
                {
                    var rect = sprite.rect;
                    var pivot = new Vector2(sprite.pivot.x / rect.width, sprite.pivot.y / rect.height);
                    replacement = Sprite.Create(texture, rect, pivot, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect, sprite.border);
                    Sprites.Add(key, replacement);
                    Retain(texture); // these shared sprites live for the session
                }
                renderer.sprite = replacement;
            }
        }

        internal static Texture2D Recolor(Texture2D source, int species, MonsterPaletteVariant variant, bool indexed = false)
        {
            // Sheets without Read/Write (indexed and RGB alike) are read back from the GPU by ReadPixels.
            if (!source) return source;
            var key = (source, species, variant, indexed);
            // With domain reload disabled, leaving Play can destroy cached Unity textures.
            if (Atlases.TryGetValue(key, out var cached) && cached) return cached;
            var entry = Find(species);
            if (entry == null || (!indexed && entry.rgbIndices is not { Length: > 0 })) return source;
            var colors = entry.Colors(variant);
            var pixels = ReadPixels(source);
            if (indexed)
            {
                // Red stores the texel's palette subrow and index. Keep the baked coverage mask.
                var enemy = entry.enemy;
                for (int i = 0; i < pixels.Length; i++)
                {
                    var pixel = pixels[i];
                    if (pixel.a == 0 || pixel.r >= colors.Length) continue;
                    int color = colors[pixel.r];
                    if (color < 0) color = enemy[pixel.r];
                    if (color >= 0) pixels[i] = PalettePixel(color, pixel.a);
                }
            }
            else
            {
                var indices = entry.rgbIndices;
                var lookup = new Dictionary<int, int>();
                for (int i = 0; i < indices.Length; i += 2)
                {
                    int color = colors[indices[i + 1]];
                    if (color >= 0) lookup.Add(indices[i], color);
                }
                for (int i = 0; i < pixels.Length; i++)
                {
                    var pixel = pixels[i];
                    int rgb = pixel.r << 16 | pixel.g << 8 | pixel.b;
                    if (pixel.a != 0 && lookup.TryGetValue(rgb, out int color)) pixels[i] = PalettePixel(color, pixel.a);
                }
            }
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                name = $"{source.name} ({variant})",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Atlases[key] = texture;
            Keys[texture] = key;
            return texture;
        }

        private static Color32 PalettePixel(int rgb, byte alpha) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, alpha);
    }
}
