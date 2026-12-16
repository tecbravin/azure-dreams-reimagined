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

        private static int NextFamiliarMenuRow(int current, int vertical, int count, int fuseRow, bool fuseEnabled)
        {
            int next = Mathf.Clamp(current + vertical, 0, count - 1);
            if (vertical != 0 && !fuseEnabled && next == fuseRow)
                next = Mathf.Clamp(next + (vertical > 0 ? 1 : -1), 0, count - 1);
            return next;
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
