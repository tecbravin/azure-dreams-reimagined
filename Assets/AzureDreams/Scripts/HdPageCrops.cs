using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The rooms and the town use a small part of each HD page, so the files only hold that box
    /// (Tools/crop_interior_pages.py). UVs stay those of the whole page; the shaders (InteriorObjectSurface,
    /// TownCaptured) map them with this scale and offset.
    /// </summary>
    internal static class HdPageCrops
    {
        internal static readonly int Id = Shader.PropertyToID("_PageCrop");
        internal static readonly Vector4 Whole = new(1f, 1f, 0f, 0f);
        private static Dictionary<string, (Vector4 box, Vector2Int size)> _crops;

        /// <summary>False: the box of this texture is not known (list not loaded yet), so the page must not be shown.</summary>
        internal static bool TryGet(string path, Texture2D page, out Vector4 crop)
        {
            crop = Whole;
            if (_crops == null)
            {
                var list = AssetMode.Load<TextAsset>("Town/page_crops");
                if (!list) return false;
                _crops = new Dictionary<string, (Vector4, Vector2Int)>(1600);
                foreach (var line in list.text.Split('\n'))
                {
                    var field = line.Split('\t'); // page, x, y, width, height of the box, side of the whole page
                    if (field.Length < 6) continue;
                    float Number(int i) => int.Parse(field[i], CultureInfo.InvariantCulture);
                    float width = Number(3), height = Number(4), side = Number(5);
                    _crops[field[0]] = (new Vector4(side / width, side / height, -Number(1) / width, -Number(2) / height),
                        new Vector2Int((int)width, (int)height));
                }
            }
            // A whole page put there again by an art tool is larger than its box.
            if (_crops.TryGetValue(path, out var entry) && entry.size == new Vector2Int(page.width, page.height)) crop = entry.box;
            return true;
        }
    }
}
