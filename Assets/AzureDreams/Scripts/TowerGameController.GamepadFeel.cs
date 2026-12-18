using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// How the gamepad stick becomes movement, and an inventory press that is never lost.
    /// The four remappable directions read the stick one axis at a time, each with its own dead zone: the
    /// direction came out bent, and a worn stick that stops at 60-70% of one side could not move Koh at all in
    /// the tower (it asked for 71%). With the default mapping the stick is read as one vector instead.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float StickDeadZone = 0.2f, StickFullAt = 0.8f;
        private const float StickStepThreshold = 0.35f; // tower steps and menus are on/off
        private const float InventoryQueueSeconds = 1.5f;

        private bool _moveFromStick;
        private bool _inventoryQueued;
        private float _inventoryQueuedUntil;

        private Vector2 ReadMove()
        {
            Vector2 mapped = _move?.ReadValue<Vector2>() ?? Vector2.zero;
            _moveFromStick = false;
            var pad = Gamepad.current;
            if (pad == null || _move == null || !_move.enabled || !StickMovesKoh()) return mapped;
            Vector2 raw = pad.leftStick.ReadUnprocessedValue();
            Vector2 stick = ShapeStick(raw);
            if (stick == Vector2.zero)
                // Stick at rest: keyboard, d-pad or the on-screen stick may be moving Koh. A stick resting inside
                // the dead zone must not leak its small value through the mapped action.
                return raw.sqrMagnitude > .0001f && pad.dpad.ReadValue().sqrMagnitude < .01f && !KeyboardMoving() ? Vector2.zero : mapped;
            _moveFromStick = true;
            return stick;
        }

        private static bool KeyboardMoving()
        {
            var keys = Keyboard.current;
            return keys != null && (keys.wKey.isPressed || keys.aKey.isPressed || keys.sKey.isPressed || keys.dKey.isPressed ||
                keys.upArrowKey.isPressed || keys.downArrowKey.isPressed || keys.leftArrowKey.isPressed || keys.rightArrowKey.isPressed);
        }

        /// <summary>Round dead zone, full speed before the physical limit, and a small pull towards the straight directions.</summary>
        internal static Vector2 ShapeStick(Vector2 raw)
        {
            float magnitude = raw.magnitude;
            if (magnitude <= StickDeadZone) return Vector2.zero;
            Vector2 direction = raw / magnitude;
            if (Mathf.Abs(direction.x) < .12f) direction = new Vector2(0f, Mathf.Sign(direction.y));
            else if (Mathf.Abs(direction.y) < .12f) direction = new Vector2(Mathf.Sign(direction.x), 0f);
            return direction * Mathf.Clamp01((magnitude - StickDeadZone) / (StickFullAt - StickDeadZone));
        }

        // False when the player mapped the directions to something else.
        private bool StickMovesKoh()
        {
            if (_inputMapping == null) return false;
            int found = 0;
            foreach (var entry in _inputMapping.Entries)
            {
                if (entry.Action != _move) continue;
                int index = entry.BindingIndex(PlayerInputMapping.Device.Gamepad, 1);
                if ((uint)index >= (uint)_move.bindings.Count) return false;
                string path = _move.bindings[index].effectivePath;
                string side = entry.English switch { "Move Up" => "up", "Move Down" => "down", "Move Left" => "left", _ => "right" };
                if (path == null || !path.StartsWith("<Gamepad>/leftStick/", System.StringComparison.Ordinal) ||
                    !path.EndsWith(side, System.StringComparison.Ordinal)) return false;
                found++;
            }
            return found == 4;
        }

        private Vector2 DigitalStick(Vector2 move) =>
            _moveFromStick && move.magnitude >= StickStepThreshold ? move.normalized : move;

        // Alt+Tab can leave Alt marked as held, which is why Alt blocks the inventory KEY. A gamepad or a
        // touch button has nothing to do with it: it made the inventory impossible to open with a controller.
        private bool InventoryPressed(bool switchingWindows)
        {
            if (_inventoryAction == null) return false;
            if (_inventoryAction.WasPressedThisFrame() &&
                (!switchingWindows || _inventoryAction.activeControl?.device is not Keyboard)) return true;
            return _inventoryQueued && Time.unscaledTime <= _inventoryQueuedUntil;
        }

        // Pressed in the middle of a step (or with the full map open): opens as soon as the step ends.
        private void QueueInventoryPress()
        {
            if (_inventoryAction?.WasPressedThisFrame() != true) return;
            if (_mapView == MapView.Full) CloseMinimap();
            else if (!_turnBusy) return;
            _inventoryQueued = true;
            _inventoryQueuedUntil = Time.unscaledTime + InventoryQueueSeconds;
        }
    }
}
