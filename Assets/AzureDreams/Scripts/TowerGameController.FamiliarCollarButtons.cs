using UnityEngine;
using UnityEngine.InputSystem;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    // Mobile AI coins, one per collar (owner request 2026-12-09): a quick tap toggles that familiar between
    // following (its own AI) and waiting; a double tap opens its AI menu (FamiliarAiQuickMenu.cs); holding opens the command list for that familiar only.
    public sealed partial class TowerGameController
    {
        private const float FamiliarCollarHoldSeconds = .45f;
        private InputAction _familiarRedTouch, _familiarBlueTouch;
        private readonly float[] _collarPressStart = { -1f, -1f, -1f };
        private readonly bool[] _collarHoldOpened = new bool[3];
        // Set when the command list was opened from one collar's coin: it then orders only that familiar.
        private bool _commandSingleCollar;

        private ActorRecord ActiveCollarFamiliar(int collar) => collar == 1
            ? (_familiar && _familiarActor is { Hp: > 0 } ? _familiarActor : null)
            : (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0 ? _blueCollarAlly.Actor : null);

        private bool CollarWaiting(ActorRecord actor) =>
            actor != null && _familiarOrders.TryGetValue(actor, out var orders) && orders.MovementOverride == 2;

        private void RefreshMobileFamiliarCollars()
        {
            if (!_mobileControls) return;
            bool tower = _area == Area.Tower;
            var red = tower ? ActiveCollarFamiliar(1) : null;
            var blue = tower ? ActiveCollarFamiliar(2) : null;
            _mobileControls.SetFamiliarCollars(red != null, CollarIconName(red), blue != null, CollarIconName(blue));
        }

        // The coin shows what the familiar is doing now: waiting (button or Stay AI) or its own AI.
        private string CollarIconName(ActorRecord actor)
        {
            if (actor == null) return "ai-follow";
            if (CollarWaiting(actor)) return "ai-wait";
            return OrdersFor(actor).Ai switch
            {
                FamiliarAi.Wait => "ai-wait",
                FamiliarAi.Direct => "ai-attack",
                FamiliarAi.Aggressive => "ai-aggressive",
                FamiliarAi.MixMagic => "ai-mix",
                FamiliarAi.Support => "ai-prefermagic",
                _ => "ai-follow"
            };
        }

        // The on-screen coin answers any mouse button; a right click on it asks for the commands, like the desktop coin.
        private int _rightMouseFrame = -10;

        private bool HandleFamiliarCollarTouch()
        {
            if (Mouse.current is { } mouse && !mouse.leftButton.isPressed &&
                (mouse.rightButton.isPressed || mouse.rightButton.wasReleasedThisFrame)) _rightMouseFrame = Time.frameCount;
            bool red = CollarTouch(1, _familiarRedTouch);
            bool blue = CollarTouch(2, _familiarBlueTouch);
            return red || blue;
        }

        private bool CollarTouch(int collar, InputAction action)
        {
            if (action == null) return false;
            if (action.WasPressedThisFrame())
            {
                _collarPressStart[collar] = Time.unscaledTime;
                _collarHoldOpened[collar] = false;
            }
            if (_collarPressStart[collar] < 0f) return false;
            if (KohIsAsleep || ActiveCollarFamiliar(collar) == null) { _collarPressStart[collar] = -1f; return false; }
            if (!_collarHoldOpened[collar] && (Time.frameCount - _rightMouseFrame <= 2 || action.IsPressed() &&
                Time.unscaledTime - _collarPressStart[collar] >= FamiliarCollarHoldSeconds))
            {
                _collarHoldOpened[collar] = true;
                OpenCollarCommands(collar);
                return true;
            }
            if (action.WasReleasedThisFrame() || !action.IsPressed())
            {
                bool held = _collarHoldOpened[collar];
                _collarPressStart[collar] = -1f;
                if (!held) ClickCollarCoin(collar);
                return true;
            }
            return true; // still deciding between tap and hold
        }

        private void ToggleCollarMovementOverride(int collar)
        {
            var actor = ActiveCollarFamiliar(collar);
            if (actor == null) return;
            var orders = OrdersFor(actor);
            int mode = StaysPut(actor) ? 0 : 2;
            ResumeOrStay(actor, mode);
            _pendingFamiliarCommands.Remove(actor);
            if (collar == 1) _familiarWaiting = false;
            string name = TowerCombatName(actor);
            _message = mode == 2 ? T($"{name}: Stay here.", $"{name}: Ficar aqui.") :
                FamiliarAiResumeMessage(name, orders.Ai);
            PlayRetailSound(RetailSfx.Confirm);
            RefreshMobileFamiliarCollars();
        }

        private void OpenCollarCommands(int collar)
        {
            if (_turnBusy || CommandableFamiliar(collar) == null)
            {
                PlayRetailSound(RetailSfx.Cancel);
                return;
            }
            _redOrderDraft = null;
            _commandSingleCollar = true;
            OpenManualOrderList(collar);
            PlayRetailSound(RetailSfx.Confirm);
        }
    }
}
