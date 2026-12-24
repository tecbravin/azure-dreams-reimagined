using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Where the frames of a packed HD monster sheet went (Monsters/HD/&lt;Name&gt;_Pack, written by
    /// Tools/pack_monster_atlases.py). The layout JSON keeps the grid the art tools use; a sheet that still has
    /// the grid size needs no pack. The pictures are the same, only the empty space between them is gone.
    /// </summary>
    internal static class HdAtlasPack
    {
        /// <summary>Bottom-left corner of every frame in the packed sheet, or null when this sheet has no matching pack.</summary>
        internal static Vector2Int[] Load(string name, Texture2D sheet, int frames)
        {
            var asset = AssetMode.Load<TextAsset>("Monsters/HD/" + name + "_Pack");
            if (!asset) return null;
            var numbers = asset.text.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (numbers.Length != 2 + frames * 2 || !int.TryParse(numbers[0], out int width) || !int.TryParse(numbers[1], out int height) ||
                width != sheet.width || height != sheet.height) return null;
            var corners = new Vector2Int[frames];
            for (int i = 0; i < frames; i++)
            {
                if (!int.TryParse(numbers[2 + i * 2], out int x) || !int.TryParse(numbers[3 + i * 2], out int y)) return null;
                corners[i] = new Vector2Int(x, y);
            }
            return corners;
        }
    }
}
