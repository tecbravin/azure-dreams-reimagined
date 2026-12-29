using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        /// <summary>
        /// Where Tools/pack_tower_tiles.py put each used piece of a tile sheet. The sheets were whole PS1 texture pages
        /// (16 MB each in memory); the floors only ever read about 1 MB of them. Coordinates are native texels.
        /// </summary>
        private sealed class RetailTilePack
        {
            public int Width, Height;
            private readonly List<(int x0, int y0, int x1, int y1, int px, int py)> _pieces = new();

            /// <summary>Turns the page cell origin into the origin that makes the same u, v land on the packed piece.</summary>
            public bool TryPlace(ref int originX, ref int originY, int minU, int minV, int maxU, int maxV)
            {
                int x0 = originX + minU, y0 = originY + minV, x1 = originX + maxU, y1 = originY + maxV;
                foreach (var piece in _pieces)
                {
                    if (x0 < piece.x0 || y0 < piece.y0 || x1 > piece.x1 || y1 > piece.y1) continue;
                    originX += piece.px - piece.x0;
                    originY += piece.py - piece.y0;
                    return true;
                }
                return false;
            }

            /// <summary>"set width height x0,y0,x1,y1,packedX,packedY ..."; null when the set is not listed.</summary>
            public static RetailTilePack Read(string table, string set)
            {
                foreach (string line in table.Split('\n'))
                {
                    if (!line.StartsWith(set + " ", StringComparison.Ordinal)) continue;
                    var parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    static int Int(string text) => int.Parse(text, CultureInfo.InvariantCulture);
                    var pack = new RetailTilePack { Width = Int(parts[1]), Height = Int(parts[2]) };
                    for (int i = 3; i < parts.Length; i++)
                    {
                        var n = parts[i].Split(',');
                        pack._pieces.Add((Int(n[0]), Int(n[1]), Int(n[2]), Int(n[3]), Int(n[4]), Int(n[5])));
                    }
                    return pack;
                }
                return null;
            }
        }

        private RetailTilePack _retailFacesPack;

        // The unpacked Classic grid also has width 1024, but always contains whole 256px pages.
        private static bool IsPackedHdTileSheet(Texture texture) =>
            texture.width == 1024 && texture.height % 256 != 0;
        private static bool IsHdTileSheet(Texture texture) =>
            texture.width is 2048 or 512 || IsPackedHdTileSheet(texture);

        /// <summary>The piece table of a packed sheet, or null for a sheet that still is the page grid.</summary>
        private RetailTilePack RetailTilePackOf(string set)
        {
            var material = RetailTileMaterial(set, false);
            var sheet = material ? material.mainTexture : null;
            if (!sheet || (sheet.width > 512 && !IsPackedHdTileSheet(sheet))) return null;
            var table = AssetMode.Load<TextAsset>("Tower/Retail/tile_pack");
            var pack = table ? RetailTilePack.Read(table.text, set) : null;
            if (pack != null && sheet.width * pack.Height == sheet.height * pack.Width) return pack;
            Debug.LogError($"Tower tile sheet '{set}' does not match tile_pack.txt: run Tools/pack_tower_tiles.py --install.");
            return null;
        }
    }
}
