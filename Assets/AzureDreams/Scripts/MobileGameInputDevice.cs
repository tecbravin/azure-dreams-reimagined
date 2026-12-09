using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Dedicated virtual input device for the game's touch controls. It intentionally
    /// does not derive from Gamepad, so mobile button bindings cannot trigger gamepad
    /// bindings or physical controller remapping.
    /// </summary>
    [InputControlLayout(stateType = typeof(MobileGameInputDeviceState))]
    public sealed class MobileGameInputDevice : InputDevice
    {
        public const string LayoutName = "AzureMobileControls";

        public StickControl stick { get; private set; }
        public ButtonControl confirm { get; private set; }
        public ButtonControl cancel { get; private set; }
        public ButtonControl attack { get; private set; }
        public ButtonControl inventory { get; private set; }
        public ButtonControl lift { get; private set; }
        public ButtonControl run { get; private set; }
        public ButtonControl face { get; private set; }
        public ButtonControl waitTurn { get; private set; }
        public ButtonControl familiar { get; private set; }
        public ButtonControl familiarBlue { get; private set; }
        public ButtonControl map { get; private set; }
        public ButtonControl settings { get; private set; }
        public ButtonControl cameraLeft { get; private set; }
        public ButtonControl cameraRight { get; private set; }
        public ButtonControl zoomIn { get; private set; }
        public ButtonControl zoomOut { get; private set; }

        protected override void FinishSetup()
        {
            base.FinishSetup();

            stick = GetChildControl<StickControl>("stick");
            confirm = GetChildControl<ButtonControl>("confirm");
            cancel = GetChildControl<ButtonControl>("cancel");
            attack = GetChildControl<ButtonControl>("attack");
            inventory = GetChildControl<ButtonControl>("inventory");
            lift = GetChildControl<ButtonControl>("lift");
            run = GetChildControl<ButtonControl>("run");
            face = GetChildControl<ButtonControl>("face");
            waitTurn = GetChildControl<ButtonControl>("waitTurn");
            familiar = GetChildControl<ButtonControl>("familiar");
            familiarBlue = GetChildControl<ButtonControl>("familiarBlue");
            map = GetChildControl<ButtonControl>("map");
            settings = GetChildControl<ButtonControl>("settings");
            cameraLeft = GetChildControl<ButtonControl>("cameraLeft");
            cameraRight = GetChildControl<ButtonControl>("cameraRight");
            zoomIn = GetChildControl<ButtonControl>("zoomIn");
            zoomOut = GetChildControl<ButtonControl>("zoomOut");
        }

        /// <summary>
        /// Registers the layout once per Input System runtime. The layout is registered
        /// here only; callers decide whether and when to add the device (for example,
        /// only after detecting a mobile platform).
        /// </summary>
        public static void EnsureRegistered()
        {
            var layouts = InputSystem.ListLayouts();
            foreach (var layout in layouts)
            {
                if (string.Equals(layout, LayoutName, StringComparison.OrdinalIgnoreCase))
                    return;
            }

            InputSystem.RegisterLayout<MobileGameInputDevice>(LayoutName);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterLayoutAtRuntime()
        {
            EnsureRegistered();
        }
    }

    /// <summary>
    /// Input state consumed by OnScreenStick and OnScreenButton. Each action occupies
    /// one bit so button controls can be addressed as standard Input System controls.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 12)]
    public struct MobileGameInputDeviceState : IInputStateTypeInfo
    {
        public FourCC format => new FourCC('A', 'M', 'C', '1');

        [FieldOffset(0)]
        [InputControl(name = "stick", layout = "Stick")]
        public Vector2 stick;

        [FieldOffset(8)]
        [InputControl(name = "confirm", layout = "Button", bit = 0)]
        [InputControl(name = "cancel", layout = "Button", bit = 1)]
        [InputControl(name = "attack", layout = "Button", bit = 2)]
        [InputControl(name = "inventory", layout = "Button", bit = 3)]
        [InputControl(name = "lift", layout = "Button", bit = 4)]
        [InputControl(name = "run", layout = "Button", bit = 5)]
        [InputControl(name = "face", layout = "Button", bit = 6)]
        [InputControl(name = "waitTurn", layout = "Button", bit = 7)]
        [InputControl(name = "familiar", layout = "Button", bit = 8)]
        [InputControl(name = "map", layout = "Button", bit = 9)]
        [InputControl(name = "settings", layout = "Button", bit = 10)]
        [InputControl(name = "cameraLeft", layout = "Button", bit = 11)]
        [InputControl(name = "cameraRight", layout = "Button", bit = 12)]
        [InputControl(name = "zoomIn", layout = "Button", bit = 13)]
        [InputControl(name = "zoomOut", layout = "Button", bit = 14)]
        [InputControl(name = "familiarBlue", layout = "Button", bit = 15)]
        public uint buttons;
    }
}
