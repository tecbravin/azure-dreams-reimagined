using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private PlayerInputMapping _inputMapping;
        private PlayerInputMapping.Device _mappingDevice;
        private InputAction _settingsAction, _zoomInAction, _zoomOutAction;
        private bool _usingGamepad, _bindingCaptureArmed;
        private int _mappingSlot, _rebindingSlot, _menuHeldX, _menuHeldY, _menuPressedX, _menuPressedY;
        private float _menuRepeatX, _menuRepeatY, _bindingCaptureDeadline;

        private bool ConfirmPressed => _interact?.WasPressedThisFrame() == true;
        private bool InputAvailable => Keyboard.current != null || Gamepad.current != null || _mobileControls && _mobileControls.Ready;

        private void InitializeDualInput()
        {
            _inputMapping = new PlayerInputMapping(
                key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null,
                (key, value) => PlayerPrefs.SetString(key, value),
                key => PlayerPrefs.DeleteKey(key));
            _inputMapping.AddMovement(_move);
            _inputMapping.AddButton(_interact, "Interact / confirm / face", "Interagir / confirmar / virar", "<Gamepad>/buttonSouth", defaultKeyboard2: "<Keyboard>/enter");
            _inputMapping.AddButton(_cancel, "Cancel / town jump", "Cancelar / pular na cidade", "<Gamepad>/buttonEast", defaultKeyboard2: "<Keyboard>/space");
            _inputMapping.AddButton(_runAction, "Run", "Correr", "<Gamepad>/leftShoulder");
            _inputMapping.AddButton(_liftAction, "Lift / sort / arcade jump", "Levantar / ordenar / salto no arcade", "<Gamepad>/rightShoulder");
            _inputMapping.AddButton(_attackAction, "Attack / throw / race jump", "Atacar / arremessar / salto na corrida", "<Gamepad>/buttonWest");
            _inputMapping.AddButton(_inventoryAction, "Inventory", "Inventário", "<Gamepad>/buttonNorth");
            _inputMapping.AddButton(_familiarCommand, "Familiar follow / wait", "Familiar seguir / esperar", "<Gamepad>/leftStickPress");
            _inputMapping.AddButton(_mapAction, "Map", "Mapa", "<Gamepad>/select");
            _inputMapping.AddButton(_faceAction, "Face without moving", "Virar sem andar", "<Gamepad>/leftTrigger");
            _inputMapping.AddButton(_skipAction, "Pass turn / summon AuraBike", "Passar turno / chamar AuraBike", "<Gamepad>/rightTrigger");
            _inputMapping.AddButton(_rotateLeftAction, "Rotate camera left", "Girar câmera à esquerda", "<Gamepad>/rightStick/left");
            _inputMapping.AddButton(_rotateRightAction, "Rotate camera right", "Girar câmera à direita", "<Gamepad>/rightStick/right");
            _inputMapping.AddButton(_settingsAction, "Settings", "Configurações", "<Gamepad>/start", defaultKeyboard2: "<Keyboard>/escape");
            _inputMapping.AddButton(_zoomInAction, "Zoom in", "Aproximar câmera", "<Gamepad>/rightStick/up");
            _inputMapping.AddButton(_zoomOutAction, "Zoom out", "Afastar câmera", "<Gamepad>/rightStick/down");
        }

        private void TickMappedInput()
        {
            TrackCursorDevice();
            Vector2 move = DigitalStick(ReadMove());
            // One step at a time: a stick pushed slightly off an axis must not move both ways.
            if (_moveFromStick) move = Mathf.Abs(move.x) > Mathf.Abs(move.y) ? new Vector2(move.x, 0f) : new Vector2(0f, move.y);
            TrackMessageLogInput(move);
            _menuPressedX = MenuAxisPress(move.x, ref _menuHeldX, ref _menuRepeatX);
            _menuPressedY = MenuAxisPress(move.y, ref _menuHeldY, ref _menuRepeatY);
            ApplyMenuWheel();
        }

        private bool _cursorHiddenByPad;
        private Vector2 _lastLeftStick, _lastRightStick, _lastTriggers;

        private void SetPadCursorHidden(bool hidden)
        {
            if (_cursorHiddenByPad == hidden) return;
            _cursorHiddenByPad = hidden;
            UnityEngine.Cursor.visible = !hidden;
        }

        // Held controls and resting stick noise must not reclaim the cursor after a mouse move.
        private static bool PadMoved(ref Vector2 previous, Vector2 current)
        {
            if (current.sqrMagnitude < .01f) { previous = Vector2.zero; return false; }
            if ((current - previous).sqrMagnitude < .01f) return false;
            bool moved = Vector2.Dot(current, current - previous) > 0f;
            previous = current;
            return moved;
        }

        private void TrackCursorDevice()
        {
            if (_applicationUnfocused) return;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            bool desktop = Keyboard.current?.anyKey.wasPressedThisFrame == true ||
                mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0f ||
                    mouse.scroll.ReadValue().sqrMagnitude > 0f || mouse.leftButton.wasPressedThisFrame ||
                    mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame ||
                    mouse.forwardButton.wasPressedThisFrame || mouse.backButton.wasPressedThisFrame);
            if (pad == null || desktop)
            {
                _usingGamepad = false;
                SetPadCursorHidden(false);
                _lastLeftStick = pad?.leftStick.ReadValue() ?? Vector2.zero;
                _lastRightStick = pad?.rightStick.ReadValue() ?? Vector2.zero;
                _lastTriggers = pad == null ? Vector2.zero : new Vector2(pad.leftTrigger.ReadValue(), pad.rightTrigger.ReadValue());
                return;
            }
            bool moved = PadMoved(ref _lastLeftStick, pad.leftStick.ReadValue()) |
                PadMoved(ref _lastRightStick, pad.rightStick.ReadValue()) |
                PadMoved(ref _lastTriggers, new Vector2(pad.leftTrigger.ReadValue(), pad.rightTrigger.ReadValue()));
            if (moved ||
                pad.buttonSouth.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                pad.buttonWest.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
                pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame ||
                pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame ||
                pad.rightTrigger.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame ||
                pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame)
            {
                _usingGamepad = true;
                SetPadCursorHidden(true);
            }
            if (Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true) _usingGamepad = false;
        }

        private static int MenuAxisPress(float value, ref int held, ref float next)
        {
            int direction = value > .5f ? 1 : value < -.5f ? -1 : 0;
            if (direction == 0) { held = 0; return 0; }
            float now = Time.unscaledTime;
            if (held != direction) { held = direction; next = now + .35f; return direction; }
            if (now < next) return 0;
            next = now + .12f;
            return direction;
        }

        private string BindingLabel(InputAction action, string fallback = "", int direction = 0)
        {
            if (action == null) return fallback;
            if (_mobileControls && !_usingGamepad && TryMobileBindingLabel(action, out string touchLabel)) return touchLabel;
            if (_inputMapping == null) return direction > 0 ? action.GetBindingDisplayString(direction) : action.GetBindingDisplayString();
            foreach (var entry in _inputMapping.Entries)
            {
                if (entry.Action != action || direction > 0 && entry.BindingIndex(PlayerInputMapping.Device.KeyboardMouse, 0) != direction) continue;
                var device = _usingGamepad ? PlayerInputMapping.Device.Gamepad : PlayerInputMapping.Device.KeyboardMouse;
                string first = _inputMapping.Display(entry, device, 0);
                string second = _inputMapping.Display(entry, device, 1);
                if (string.IsNullOrEmpty(first) || first == "—") return second;
                return string.IsNullOrEmpty(second) || second == "—" || first == second ? first : first + " / " + second;
            }
            return fallback;
        }

        private bool CaptureDeviceHeld()
        {
            var device = _mappingDevice == PlayerInputMapping.Device.Gamepad ? (InputDevice)Gamepad.current : Keyboard.current;
            if (device != null)
                foreach (var control in device.allControls)
                    if (control is ButtonControl button && button.isPressed) return true;
            return false;
        }

        private bool HandleBindingCapture()
        {
            if (_rebindingRow < 0) return false;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) { _rebindingRow = -1; PlayRetailSound(RetailSfx.Cancel); return true; }
            if (Time.unscaledTime >= _bindingCaptureDeadline) { _rebindingRow = -1; PlayRetailSound(RetailSfx.Cancel); return true; }
            if (Time.frameCount <= _rebindStartFrame) return true;
            if (!_bindingCaptureArmed) { _bindingCaptureArmed = !CaptureDeviceHeld(); return true; }
            InputControl candidate = null;
            InputDevice device = _mappingDevice == PlayerInputMapping.Device.Gamepad ? (InputDevice)Gamepad.current : Keyboard.current;
            if (device != null)
                foreach (var control in device.allControls)
                    if (control is ButtonControl button && button.wasPressedThisFrame) { candidate = control; break; }
            var mouse = Mouse.current;
            if (candidate == null && _mappingDevice == PlayerInputMapping.Device.KeyboardMouse && mouse != null)
                foreach (var control in mouse.allControls)
                    if (control is ButtonControl button && button.wasPressedThisFrame) { candidate = control; break; }
            if (candidate == null && _mappingDevice == PlayerInputMapping.Device.KeyboardMouse && mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > .1f) AssignMappedControl(wheel > 0 ? "<Mouse>/scroll/up" : "<Mouse>/scroll/down");
            }
            if (candidate == null) return true;
            string path = "<" + candidate.device.layout + ">/" + candidate.path.Substring(candidate.device.path.Length + 1);
            if (candidate.device is Gamepad) path = "<Gamepad>/" + candidate.path.Substring(candidate.device.path.Length + 1);
            AssignMappedControl(path);
            return true;
        }

        private void AssignMappedControl(string path)
        {
            var entry = _inputMapping.Entries[_rebindingRow];
            if (!_inputMapping.TryAssign(entry, _mappingDevice, _rebindingSlot, path, out string error))
            {
                _mappingNotice = T(error, error == "That key is reserved for debugging."
                    ? "Essa tecla é reservada para depuração."
                    : "Esse botão já está em uso por outra ação ou não pertence ao dispositivo selecionado.");
                return;
            }
            PlayerPrefs.Save();
            _rebindingRow = -1;
            _mappingNotice = null;
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void ClearMappedSlot(int row, int slot)
        {
            var entry = _inputMapping.Entries[row];
            if ((entry.Action == _interact || entry.Action == _cancel || entry.Action == _settingsAction) &&
                _inputMapping.Display(entry, _mappingDevice, 1 - slot) == "—")
            {
                _mappingNotice = T("Keep one button for this action.", "Mantenha um botão para esta ação.");
                return;
            }
            _inputMapping.ClearBinding(entry, _mappingDevice, slot);
            PlayerPrefs.Save();
        }
    }
}
