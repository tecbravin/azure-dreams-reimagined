using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Left click = Confirm, right click = Cancel in menus and dialogues (owner request).
    /// A click on a GUI control (row, button, slider, text field) is left to that control: only clicks
    /// that no control used (the GUI event stayed unused on both mouse down and mouse up) become a
    /// one-frame press of the Interact/Cancel actions through <see cref="MouseMenuInputDevice"/>, so
    /// every menu that reads those actions answers without its own mouse code and nothing fires twice.
    /// The decision waits one frame for that frame's OnGUI. Not in free play (left click does not talk,
    /// right click does not jump), videos, input capture, or on touch devices.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private MouseMenuInputDevice _mouseMenuDevice;
        private readonly int[] _mouseDownFrame = { -1, -1 }, _mouseReleaseFrame = { -1, -1 }, _guiMouseUsedFrame = { -1, -1 };
        private int _mouseMenuPressFrame = -1;

        private void InitializeMouseMenu()
        {
            if (_mouseMenuDevice != null) return;
            MouseMenuInputDevice.EnsureRegistered();
            _mouseMenuDevice = InputSystem.AddDevice<MouseMenuInputDevice>();
            AddMouseMenuBinding(_interact, "confirm");
            AddMouseMenuBinding(_cancel, "cancel");
        }

        private static void AddMouseMenuBinding(InputAction action, string control)
        {
            if (action == null) return;
            string path = "<" + MouseMenuInputDevice.LayoutName + ">/" + control;
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].path == path) return;
            bool enabled = action.enabled;
            if (enabled) action.Disable();
            action.AddBinding(path);
            if (enabled) action.Enable();
        }

        private void ReleaseMouseMenu()
        {
            if (_mouseMenuDevice != null && _mouseMenuDevice.added) InputSystem.RemoveDevice(_mouseMenuDevice);
            _mouseMenuDevice = null;
            _mouseMenuPressFrame = -1;
        }

        private bool MouseMenuContext
        {
            get
            {
                if (_mobileControls || _rebindingRow >= 0) return false;
                if (_titlePage == TitlePage.StyleChoice) return false; // two settings and a button: a click beside them does nothing
                bool video = _titlePage == TitlePage.Opening ||
                    _prologue is Prologue.BirthFilm or Prologue.StormFilm or Prologue.TowerFilm or Prologue.TimeSkipFilm ||
                    _homecomingScene == HomecomingScene.Credits || _towerMoviePlaying ||
                    (_titlePage == TitlePage.Main && Time.unscaledTime - _titleMainStarted < TitleMenuArrivalSeconds);
                if (video && !_settingsOpen) return false; // single/double clicks there skip the clip
                return _settingsOpen || _titlePage != TitlePage.Closed || ListMenuOpen || IsDialogueWindowActive ||
                       _checkpointMenu != CheckpointMenu.Closed || _prologue != Prologue.Off;
            }
        }

        /// <summary>Update, after TickMappedInput: releases last frame's press and turns finished clicks into presses.</summary>
        private void TickMouseMenu()
        {
            if (_mouseMenuDevice == null) return;
            int frame = Time.frameCount;
            if (_mouseMenuPressFrame >= 0 && frame > _mouseMenuPressFrame + 1)
            {
                InputSystem.QueueStateEvent(_mouseMenuDevice, new MouseMenuInputState());
                _mouseMenuPressFrame = -1;
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            uint press = 0;
            for (int b = 0; b < 2; b++)
            {
                var button = b == 0 ? mouse.leftButton : mouse.rightButton;
                // A release seen on an earlier frame: that frame's OnGUI has run, so we know if a control used it.
                if (_mouseReleaseFrame[b] >= 0 && _mouseReleaseFrame[b] < frame)
                {
                    bool usedByGui = _mouseDownFrame[b] >= 0 && _guiMouseUsedFrame[b] >= _mouseDownFrame[b];
                    if (!usedByGui && _mouseDownFrame[b] >= 0 && MouseMenuContext) press |= 1u << b;
                    _mouseReleaseFrame[b] = _mouseDownFrame[b] = -1;
                }
                if (button.wasPressedThisFrame) _mouseDownFrame[b] = frame;
                if (button.wasReleasedThisFrame && _mouseDownFrame[b] >= 0) _mouseReleaseFrame[b] = frame;
            }
            if (press != 0 && _mouseMenuPressFrame < 0)
            {
                InputSystem.QueueStateEvent(_mouseMenuDevice, new MouseMenuInputState { buttons = press });
                _mouseMenuPressFrame = frame;
            }
        }

        /// <summary>Called around OnGUI: a mouse down/up that a control used (Event.Use) is not a menu click.</summary>
        private void NoteGuiMouseUse(EventType before, int button, Event current)
        {
            if (button is < 0 or > 1 || before is not (EventType.MouseDown or EventType.MouseUp)) return;
            if (current.type == EventType.Used) _guiMouseUsedFrame[button] = Time.frameCount;
        }
    }
}
