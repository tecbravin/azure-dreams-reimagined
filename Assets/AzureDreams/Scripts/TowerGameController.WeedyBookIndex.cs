using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Index of Weedy's book: the fifty original pages on the first sheet and the monsters of
    /// Tao's Adventure (added by the remake) on the second, both by genus.</summary>
    public sealed partial class TowerGameController
    {
        private const int WeedyBookLastPage = 74, WeedyRetailPages = 50, WeedyIndexColumns = 6, WeedyIndexRows = 8;
        // First page and number of pages of each genus on the second sheet; the last page belongs to none.
        private static readonly int[] GuestGenusFirstPage = { 51, 60, 66 }, GuestGenusPages = { 9, 6, 8 };

        private const float WeedyPictureSize = 240f;
        private static Rect WeedyPageRect(float width, float height)
        {
            float w = Mathf.Min(700f, width - 20f), h = Mathf.Min(420f, height - 20f);
            return new Rect((width - w) * .5f, (height - h) * .5f, w, h);
        }

        private int WeedyIndexSheet => _weedyBook.pages[_weedyPage].number > WeedyRetailPages ? 1 : 0;

        /// <summary>Page shown at a cell of the index, 0 when it is empty. Row 8 holds the wide entries.</summary>
        private static int WeedyIndexNumber(int sheet, int column, int row)
        {
            if (column is < 0 or >= WeedyIndexColumns || row is < 0 or > WeedyIndexRows) return 0;
            int group = column / 2;
            if (row == WeedyIndexRows) return sheet == 0 ? group < 2 ? 49 + group : 0 : group == 0 ? WeedyBookLastPage : 0;
            int slot = column % 2 * WeedyIndexRows + row;
            if (sheet == 0) return 1 + group * 16 + slot;
            return slot < GuestGenusPages[group] ? GuestGenusFirstPage[group] + slot : 0;
        }

        /// <summary>Index in the book of the next entry in a direction, going from one sheet to the other sideways; -1 if none.</summary>
        private int WeedyIndexNeighbour(int horizontal, int vertical)
        {
            int number = _weedyBook.pages[_weedyPage].number, sheet = WeedyIndexSheet, column = 0, row = 0;
            for (int cell = 0; cell < WeedyIndexColumns * (WeedyIndexRows + 1); cell++)
            {
                column = cell % WeedyIndexColumns;
                row = cell / WeedyIndexColumns;
                if (WeedyIndexNumber(sheet, column, row) == number) break;
            }
            for (int step = 0; step < WeedyIndexColumns * 2; step++)
            {
                column += horizontal;
                row += vertical;
                if (row is < 0 or > WeedyIndexRows) return -1;
                if (column < 0 && sheet == 1) { sheet = 0; column = WeedyIndexColumns - 1; }
                else if (column >= WeedyIndexColumns && sheet == 0) { sheet = 1; column = 0; }
                else if (column is < 0 or >= WeedyIndexColumns) return -1;
                int found = WeedyIndexNumber(sheet, column, row);
                if (found > 0 && found != number && _weedyPageByNumber[found] >= 0) return _weedyPageByNumber[found];
            }
            return -1;
        }

        private void DrawWeedyIndexSheet(Rect panel)
        {
            float groupStride = (panel.width - 20f) / 3f, groupWidth = groupStride - 8f, columnWidth = (groupWidth - 4f) * .5f;
            float rowStride = Mathf.Min(31f, (panel.height - 162f) / WeedyIndexRows), cellHeight = rowStride - 3f;
            int sheet = WeedyIndexSheet;
            float left = panel.x + 14f, top = panel.y + 66f, specialY = top + WeedyIndexRows * rowStride;
            for (int group = 0; group < 3; group++)
            {
                float x = left + group * groupStride;
                string heading = group switch { 0 => T("Fire", "Fogo"), 1 => T("Water", "Água"), _ => T("Wind", "Vento") };
                DrawInventoryText(new Rect(x, top - 28f, groupWidth, 24f), heading, _weedyIndexHeadingStyle);
                if (Event.current.type == EventType.Repaint)
                    DrawHudFill(new Rect(x, top - 4f, groupWidth, 1f), WeedyGenusBorderColor(group));
                for (int slot = 0; slot < WeedyIndexRows * 2; slot++)
                {
                    int number = WeedyIndexNumber(sheet, group * 2 + slot / WeedyIndexRows, slot % WeedyIndexRows);
                    // With nothing beside it, an entry takes both columns (longer names).
                    bool wide = slot < WeedyIndexRows && WeedyIndexNumber(sheet, group * 2 + 1, slot) == 0;
                    if (number > 0)
                        DrawWeedyIndexEntry(new Rect(x + slot / WeedyIndexRows * (columnWidth + 4f), top + slot % WeedyIndexRows * rowStride,
                            wide ? groupWidth : columnWidth, cellHeight), number);
                }
                int special = WeedyIndexNumber(sheet, group * 2, WeedyIndexRows);
                if (special == 0) continue;
                DrawInventoryText(new Rect(x, specialY, groupWidth, 24f),
                    group == 0 ? T("All", "Todos") : T("Water", "Água"), _weedyIndexHeadingStyle);
                if (Event.current.type == EventType.Repaint)
                    DrawHudFill(new Rect(x, specialY + 23f, groupWidth, 1f), group == 0 ? HudGold : WeedyGenusBorderColor(1));
                DrawWeedyIndexEntry(new Rect(x, specialY + 25f, groupWidth, cellHeight), special);
            }
            var turn = new Rect(panel.xMax - 14f - groupWidth, specialY + 25f, groupWidth, cellHeight);
            if (_weedyPageByNumber[WeedyRetailPages + 1] >= 0 && DrawInventoryButton(turn,
                    sheet == 0 ? T("More monsters", "Mais monstros") + " >" : "< " + T("First monsters", "Primeiros monstros")))
            {
                SelectWeedyPage(_weedyPageByNumber[sheet == 0 ? WeedyRetailPages + 1 : 1]);
                PlayRetailSound(RetailSfx.Cursor);
            }
        }

        private static Color WeedyGenusBorderColor(int genus) => genus switch
        {
            0 => new Color(0.95f, 0.42f, 0.28f, 0.85f),
            1 => new Color(0.36f, 0.76f, 0.98f, 0.85f),
            _ => new Color(0.38f, 0.86f, 0.48f, 0.85f),
        };

        /// <summary>The three genera under the picture, as the monster looks on the status screen.</summary>
        private void DrawWeedyGenusPortraits(MonsterBookPage page, Rect detail)
        {
            if (page.species <= 0) return;
            for (int genus = 0; genus < 3; genus++)
            {
                var portrait = MonsterStatusPortrait((byte)page.species, genus);
                if (!portrait) continue;
                var box = new Rect(detail.x + 28f + genus * 92f, detail.y + 60f + WeedyPictureSize, 56f, 56f);
                if (Event.current.type == EventType.Repaint)
                {
                    DrawHudFill(box, new Color(0.04f, 0.06f, 0.14f, 0.65f));
                    GUI.DrawTexture(new Rect(box.x + 2f, box.y + 2f, box.width - 4f, box.height - 4f), portrait, ScaleMode.ScaleToFit);
                    DrawHudBorder(box, WeedyGenusBorderColor(genus), 1f);
                }
            }
        }
    }
}
