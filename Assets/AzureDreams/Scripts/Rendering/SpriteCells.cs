using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>
    /// The full art cell of a sprite whose sheet was packed (Tools/pack_resident_atlases.py): its rectangle only holds the
    /// drawn part, but shadows, furniture depth and size comparisons were tuned with the whole cell. They ask here and
    /// get the same numbers as before; any other sprite answers with its own bounds.
    /// </summary>
    internal static class SpriteCells
    {
        private static readonly Dictionary<Sprite, Bounds> Cells = new();

        internal static int Count => Cells.Count;
        internal static void Add(Sprite sprite, Bounds cell) => Cells[sprite] = cell;

        internal static void Remove(Sprite sprite)
        {
            if (Cells.Count > 0 && sprite is not null) Cells.Remove(sprite);
        }

        /// <summary>Local bounds: Sprite.bounds of the unpacked cell.</summary>
        internal static Bounds Of(Sprite sprite) =>
            Cells.Count > 0 && Cells.TryGetValue(sprite, out var cell) ? cell : sprite.bounds;

        /// <summary>Sprite.pivot measured from the corner of the unpacked cell, in texels.</summary>
        internal static Vector2 Pivot(Sprite sprite) =>
            Cells.Count > 0 && Cells.TryGetValue(sprite, out var cell) ? (Vector2)cell.min * -sprite.pixelsPerUnit : sprite.pivot;

        /// <summary>Sprite.rect of the unpacked cell, in texels of the sheet (it may reach over other pictures).</summary>
        internal static Rect Texels(Sprite sprite)
        {
            var rect = sprite.rect;
            if (Cells.Count == 0 || !Cells.TryGetValue(sprite, out var cell)) return rect;
            float scale = sprite.pixelsPerUnit;
            return new Rect(rect.position + sprite.pivot + (Vector2)cell.min * scale, (Vector2)cell.size * scale);
        }

        /// <summary>World bounds: Renderer.bounds of the unpacked cell.</summary>
        internal static Bounds World(Renderer renderer)
        {
            if (Cells.Count == 0 || renderer is not SpriteRenderer view || !view.sprite || !Cells.TryGetValue(view.sprite, out var cell))
                return renderer.bounds;
            var matrix = view.transform.localToWorldMatrix;
            var centre = cell.center;
            if (view.flipX) centre.x = -centre.x;
            if (view.flipY) centre.y = -centre.y;
            var half = cell.extents;
            Vector3 x = matrix.GetColumn(0) * half.x, y = matrix.GetColumn(1) * half.y,
                z = matrix.GetColumn(2) * half.z;
            return new Bounds(matrix.MultiplyPoint3x4(centre), 2f * new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)));
        }
    }
}
