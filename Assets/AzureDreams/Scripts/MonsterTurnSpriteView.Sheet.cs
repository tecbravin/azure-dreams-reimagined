using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Shape of a Classic indexed sheet: 5 rows of 20 or 21 cells of 96 or 128 px, either as a grid or with the empty
    /// part of the cells removed (Tools/pack_sheets.py, &lt;sheet&gt;_Pack.txt). Everything else keeps thinking in cells.
    /// </summary>
    public sealed partial class MonsterTurnSpriteView
    {
        private readonly struct SheetShape
        {
            internal readonly int Cell, Columns; // 0 when the texture is not one of these sheets
            internal readonly ResidentAtlasPack Pack;
            internal SheetShape(int cell, int columns, ResidentAtlasPack pack) { Cell = cell; Columns = columns; Pack = pack; }
        }

        // By name, never by texture: a static reference would keep the sheet loaded for the whole session.
        private static readonly Dictionary<string, (int Width, int Height, SheetShape Shape)> SheetShapes = new(StringComparer.Ordinal);
        private Texture2D _shapeAtlas;
        private SheetShape _shape;

        private SheetShape Sheet
        {
            get
            {
                if (!ReferenceEquals(_shapeAtlas, _atlas)) { _shapeAtlas = _atlas; _shape = ShapeOf(_atlas); }
                return _shape;
            }
        }

        private static SheetShape ShapeOf(Texture2D atlas)
        {
            if (!atlas) return default;
            int width = atlas.width, height = atlas.height, cell = height / Rows;
            if ((height == Rows * IndexedCellSize || height == Rows * 128) &&
                (width == IndexedHitColumn * cell || width == (IndexedHitColumn + 1) * cell))
                return new SheetShape(cell, width / cell, null);
            string name = atlas.name;
            bool racing = name == "NyuelIndexed";
            bool authored = name is "FrogActions" or "BeldoActions" or "GhoshActions";
            if (!racing && !authored && !name.StartsWith("monster_", StringComparison.Ordinal)) return default;
            if (SheetShapes.TryGetValue(name, out var known) && known.Width == width && known.Height == height) return known.Shape;
            var pack = racing ? ResidentAtlasPack.Load("Town/Racetrack/" + name, atlas)
                : authored ? ResidentAtlasPack.Load("Monsters/Authored/" + name, atlas)
                : ResidentAtlasPack.Load("Monsters/RetailActions/" + name, atlas) ?? ResidentAtlasPack.Load("Monsters/Community/" + name, atlas);
            var shape = pack == null ? default : new SheetShape(pack.Cell, pack.Frames.Length / Rows, pack);
            if (pack != null) SheetShapes[name] = (width, height, shape);
            return shape;
        }
    }
}
