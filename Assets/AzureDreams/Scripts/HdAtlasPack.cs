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

    /// <summary>
    /// The same for the townspeople (&lt;sheet path&gt;_Pack, Tools/pack_resident_atlases.py): every frame keeps only its
    /// drawn part, and its place inside the cell. The bank JSON is untouched; a sheet of the grid size needs no pack.
    /// </summary>
    internal sealed class ResidentAtlasPack
    {
        internal Rect[] Frames;     // in the packed sheet
        internal Vector2[] Offsets; // bottom-left corner of the picture inside its cell
        internal int Cell;

        internal static ResidentAtlasPack Load(string path, Texture2D sheet, int cell, int columns, int frames)
        {
            if (path == null || !sheet || cell <= 0 || columns <= 0 || frames <= 0 ||
                sheet.width >= columns * cell && sheet.height >= (frames + columns - 1) / columns * cell) return null;
            var pack = Load(path, sheet);
            return pack != null && pack.Cell == cell && pack.Frames.Length == frames ? pack : null;
        }

        /// <summary>The pack written for a sheet of exactly this size; the file itself says the cell and the number of frames.</summary>
        internal static ResidentAtlasPack Load(string path, Texture2D sheet)
        {
            var asset = AssetMode.Load<TextAsset>(path + "_Pack");
            if (!asset) return null;
            var numbers = asset.text.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            var values = new int[numbers.Length];
            for (int i = 0; i < numbers.Length; i++)
                if (!int.TryParse(numbers[i], out values[i])) return null;
            int frames = (values.Length - 3) / 6;
            if (frames <= 0 || values.Length != 3 + frames * 6 || values[0] != sheet.width || values[1] != sheet.height || values[2] <= 0) return null;
            var pack = new ResidentAtlasPack { Cell = values[2], Frames = new Rect[frames], Offsets = new Vector2[frames] };
            for (int i = 0, n = 3; i < frames; i++, n += 6)
            {
                pack.Frames[i] = new Rect(values[n], values[n + 1], values[n + 2], values[n + 3]);
                pack.Offsets[i] = new Vector2(values[n + 4], values[n + 5]);
            }
            return pack;
        }

        /// <summary>One cell of a sheet as a sprite; with a pack only its drawn part, in the same place.</summary>
        internal static Sprite Cut(Texture2D sheet, ResidentAtlasPack pack, int index, Rect cell, Vector2 pivot, float pixelsPerUnit)
        {
            if (pack == null) return Sprite.Create(sheet, cell, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            var texels = Vector2.Scale(pivot, cell.size);
            var rect = pack.Frames[index];
            var sprite = Sprite.Create(sheet, rect, (texels - pack.Offsets[index]) / rect.size, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            Rendering.SpriteCells.Add(sprite, new Bounds((cell.size * .5f - texels) / pixelsPerUnit,
                new Vector3(cell.width / pixelsPerUnit, cell.height / pixelsPerUnit, sprite.bounds.size.z)));
            return sprite;
        }
    }
}
