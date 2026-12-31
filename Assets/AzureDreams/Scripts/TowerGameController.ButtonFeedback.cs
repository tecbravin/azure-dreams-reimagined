using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Invisible button of an icon that draws its own round highlight: no square one over it.
        private static readonly GUIStyle RoundIconButton = new();

        private static void DrawPointerButtonFeedback(Rect rect, GUIStyle style)
        {
            if (!GUI.enabled || Event.current.type != EventType.Repaint || style != GUIStyle.none || ListDragSuppressesClick) return;
            Vector2 pointer = Event.current.mousePosition;
            bool pressed = Mouse.current?.leftButton.isPressed == true;
            var touch = Touchscreen.current?.primaryTouch;
            if (touch != null && touch.press.isPressed)
            {
                Vector2 screen = touch.position.ReadValue();
                pointer = GUI.matrix.inverse.MultiplyPoint3x4(new Vector3(screen.x, UnityEngine.Device.Screen.height - screen.y));
                pressed = true;
            }
            if (!rect.Contains(pointer)) return;
            DrawButtonFeedback(rect, pressed);
        }

        private static void DrawButtonFeedback(Rect rect, bool pressed)
        {
            DrawHudFill(rect, pressed ? new Color(.70f, .48f, .12f, .35f) : new Color(1f, .85f, .40f, .16f));
            DrawHudBorder(rect, new Color(1f, .85f, .40f, pressed ? .95f : .6f), pressed ? 2f : 1f);
            if (pressed) DrawHudFill(new Rect(rect.x + 2f, rect.y + 2f, Mathf.Max(0f, rect.width - 4f), 2f), new Color(0f, 0f, 0f, .55f));
        }

        /// <summary>A trade that went through and one that was refused must not sound alike.</summary>
        private void PlayTradeSound(bool accepted) => PlayRetailSound(accepted ? RetailSfx.CoinPickup : RetailSfx.LiftFail);

        private void ReportNoAppropriateEquipment()
        {
            _message = T("No appropriate equipment.", "Nenhum equipamento apropriado.");
            PlayRetailSound(RetailSfx.LiftFail);
        }
    }
}
