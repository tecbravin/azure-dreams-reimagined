using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private float _familiarMenuHeight = 480f;

        private static bool FormationSlotAvailable(int direction, int otherDirection, bool hasBlueCollar) =>
            !hasBlueCollar || direction != otherDirection;

        private bool FamiliarFusionAvailable => HasBlueCollar && _familiar && _blueCollarAlly?.View &&
            !IsFamiliarLost(_familiarActor) && !IsFamiliarLost(_blueCollarAlly.Actor);

        private bool IsMainMenuRowEnabled(int row)
        {
            if (RootFamiliar is { } familiar)
            {
                int commandRow = TrollCanUnequip(familiar) ? 1 : 0;
                int fuseRow = TrollCanUnequip(familiar) ? 3 : 2;
                if (row == commandRow) return FirstCommandCollar != 0;
                return !IsFamiliarLost(familiar) && (row != fuseRow || FamiliarFusionAvailable);
            }
            return row != 1 || FirstCommandCollar != 0;
        }

        private int FirstEnabledMainMenuRow()
        {
            int count = InventoryMenuRowCount();
            for (int row = 0; row < count; row++)
                if (IsMainMenuRowEnabled(row)) return row;
            return 0;
        }

        private int NextMainMenuRow(int current, int vertical, int count)
        {
            if (count <= 0) return 0;
            int clamped = Mathf.Clamp(current, 0, count - 1);
            if (vertical == 0) return IsMainMenuRowEnabled(clamped) ? clamped : FirstEnabledMainMenuRow();
            int dir = vertical > 0 ? 1 : -1;
            for (int next = clamped + dir; next >= 0 && next < count; next += dir)
                if (IsMainMenuRowEnabled(next)) return next;
            return IsMainMenuRowEnabled(clamped) ? clamped : FirstEnabledMainMenuRow();
        }

        private string FamiliarControlsHelp => _familiarOrderPicker == FamiliarOrderPicker.None
            ? InventoryCharacterHint
            : WithInteractHint("Confirm", "Confirmar") + "   " + WithCancelHint("Back", "Voltar");

        private float FamiliarMenuHelpHeight(string text, float width)
        {
            var style = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), true);
            return Mathf.Ceil(CachedTextHeight(style, text, Mathf.Max(1f, width))) + 4f;
        }

        private void DrawFamiliarMenuHelp(Rect rect, string text)
        {
            if (rect.width <= 0f || rect.height <= 0f) return;
            var style = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), true);
            DrawInventoryText(rect, text, style);
        }
    }
}
