using System;
using System.Runtime.InteropServices;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Virtual two-button device: a mouse click that no GUI control used becomes a short Confirm
    /// (left) or Cancel (right) press through the regular Interact/Cancel actions (MouseConfirm.cs).
    /// </summary>
    [InputControlLayout(stateType = typeof(MouseMenuInputState))]
    public sealed class MouseMenuInputDevice : InputDevice
    {
        public const string LayoutName = "AzureMouseMenu";
        public ButtonControl confirm { get; private set; }
        public ButtonControl cancel { get; private set; }

        protected override void FinishSetup()
        {
            base.FinishSetup();
            confirm = GetChildControl<ButtonControl>("confirm");
            cancel = GetChildControl<ButtonControl>("cancel");
        }

        public static void EnsureRegistered()
        {
            foreach (var layout in InputSystem.ListLayouts())
                if (string.Equals(layout, LayoutName, StringComparison.OrdinalIgnoreCase)) return;
            InputSystem.RegisterLayout<MouseMenuInputDevice>(LayoutName);
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 4)]
    public struct MouseMenuInputState : IInputStateTypeInfo
    {
        public FourCC format => new FourCC('A', 'M', 'M', '1');

        [FieldOffset(0)]
        [InputControl(name = "confirm", layout = "Button", bit = 0)]
        [InputControl(name = "cancel", layout = "Button", bit = 1)]
        public uint buttons;
    }
}
