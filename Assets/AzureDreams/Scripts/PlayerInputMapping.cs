using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Owns the binding layout and explicit user overrides for keyboard/mouse and gamepad input.
    /// Persistence is delegated to the caller so this class never commits PlayerPrefs itself.
    /// </summary>
    public sealed class PlayerInputMapping
    {
        public enum Device
        {
            KeyboardMouse,
            Gamepad
        }

        public sealed class Entry
        {
            private readonly int[] _keyboardIndices;
            private readonly int[] _gamepadIndices;
            private readonly string _preferenceToken;
            internal readonly (string path, string language, int revision, string text)[] Labels =
                new (string, string, int, string)[4];

            public InputAction Action { get; }
            public string English { get; }
            public string Portuguese { get; }

            internal Entry(InputAction action, string english, string portuguese,
                int keyboard0, int keyboard1, int gamepad0, int gamepad1)
            {
                Action = action ?? throw new ArgumentNullException(nameof(action));
                English = english ?? string.Empty;
                Portuguese = portuguese ?? string.Empty;
                _keyboardIndices = new[] { keyboard0, keyboard1 };
                _gamepadIndices = new[] { gamepad0, gamepad1 };
                _preferenceToken = MakeToken(english);
            }

            public int BindingIndex(Device device, int slot)
            {
                if ((uint)slot > 1u)
                    throw new ArgumentOutOfRangeException(nameof(slot), "Binding slots are 0 or 1.");

                return device == Device.KeyboardMouse ? _keyboardIndices[slot] : _gamepadIndices[slot];
            }

            internal string PreferenceToken => _preferenceToken;

            private static string MakeToken(string value)
            {
                var builder = new StringBuilder(value == null ? 0 : value.Length);
                if (value != null)
                {
                    for (int i = 0; i < value.Length; i++)
                    {
                        char c = value[i];
                        if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                            builder.Append(char.ToLowerInvariant(c));
                    }
                }

                return builder.Length == 0 ? "binding" : builder.ToString();
            }
        }

        private const string ClearedBindingMarker = "-";
        private readonly Func<string, string> _readPreference;
        private readonly Action<string, string> _writePreference;
        private readonly Action<string> _deletePreference;
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly ReadOnlyCollection<Entry> _readOnlyEntries;

        public IReadOnlyList<Entry> Entries => _readOnlyEntries;

        public PlayerInputMapping(Func<string, string> readPreference,
            Action<string, string> writePreference, Action<string> deletePreference)
        {
            _readPreference = readPreference ?? throw new ArgumentNullException(nameof(readPreference));
            _writePreference = writePreference ?? throw new ArgumentNullException(nameof(writePreference));
            _deletePreference = deletePreference ?? throw new ArgumentNullException(nameof(deletePreference));
            _readOnlyEntries = _entries.AsReadOnly();
        }

        /// <summary>Adds the two existing keyboard movement composites and two gamepad composites.</summary>
        public void AddMovement(InputAction move)
        {
            if (move == null) throw new ArgumentNullException(nameof(move));
            if (move.bindings.Count < 10)
                throw new ArgumentException("Movement action must keep its two existing keyboard composites at bindings 0-9.", nameof(move));

            bool wasEnabled = move.enabled;
            if (wasEnabled) move.Disable();
            try
            {
                int gamepadStart = move.bindings.Count;
                move.AddCompositeBinding("2DVector")
                    .With("Up", "<Gamepad>/dpad/up")
                    .With("Down", "<Gamepad>/dpad/down")
                    .With("Left", "<Gamepad>/dpad/left")
                    .With("Right", "<Gamepad>/dpad/right");
                int stickStart = move.bindings.Count;
                move.AddCompositeBinding("2DVector(mode=2)")
                    .With("Up", "<Gamepad>/leftStick/up")
                    .With("Down", "<Gamepad>/leftStick/down")
                    .With("Left", "<Gamepad>/leftStick/left")
                    .With("Right", "<Gamepad>/leftStick/right");

                AddMovementEntry(move, "Move Up", "Mover para cima", 1, 6,
                    gamepadStart + 1, stickStart + 1);
                AddMovementEntry(move, "Move Down", "Mover para baixo", 2, 7,
                    gamepadStart + 2, stickStart + 2);
                AddMovementEntry(move, "Move Left", "Mover para a esquerda", 3, 8,
                    gamepadStart + 3, stickStart + 3);
                AddMovementEntry(move, "Move Right", "Mover para a direita", 4, 9,
                    gamepadStart + 4, stickStart + 4);
            }
            finally
            {
                if (wasEnabled && !move.enabled) move.Enable();
            }
        }

        public void AddButton(InputAction action, string en, string pt, string defaultGamepad,
            string defaultGamepad2 = "", string defaultKeyboard2 = "")
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (action.bindings.Count == 0)
                throw new ArgumentException("Button action must already have its primary keyboard binding at index 0.", nameof(action));

            bool wasEnabled = action.enabled;
            if (wasEnabled) action.Disable();
            try
            {
                int keyboard2 = action.bindings.Count;
                action.AddBinding(defaultKeyboard2 ?? string.Empty);
                int gamepad0 = action.bindings.Count;
                action.AddBinding(defaultGamepad ?? string.Empty);
                int gamepad1 = action.bindings.Count;
                action.AddBinding(defaultGamepad2 ?? string.Empty);

                var entry = new Entry(action, en, pt, 0, keyboard2, gamepad0, gamepad1);
                AddEntry(entry, new[] { 0, keyboard2 }, new[] { gamepad0, gamepad1 });
            }
            finally
            {
                if (wasEnabled && !action.enabled) action.Enable();
            }
        }

        public bool TryAssign(Entry entry, Device device, int slot, string path, out string error)
        {
            error = string.Empty;
            if (!Contains(entry))
            {
                error = "This control cannot be changed.";
                return false;
            }
            if ((uint)slot > 1u)
            {
                error = "This control cannot be changed.";
                return false;
            }
            if (!IsPathForDevice(device, path))
            {
                error = device == Device.Gamepad
                    ? "Choose a gamepad control."
                    : "Choose a keyboard or mouse control.";
                return false;
            }
            const string numpad = "<Keyboard>/numpad";
            if (device == Device.KeyboardMouse && path.StartsWith(numpad, StringComparison.OrdinalIgnoreCase) &&
                path.Length == numpad.Length + 1 && char.IsDigit(path[path.Length - 1]))
            {
                error = "That key is reserved for debugging.";
                return false;
            }
            if (ConflictsWithDifferentAction(entry, device, slot, path))
            {
                error = "That control is already assigned to another action.";
                return false;
            }

            int bindingIndex = entry.BindingIndex(device, slot);
            ApplyOverride(entry.Action, bindingIndex, path);
            _writePreference(PreferenceKey(entry, device, slot), path);
            return true;
        }

        public void ClearBinding(Entry entry, Device device, int slot)
        {
            EnsureValidEntryAndSlot(entry, slot);
            ApplyOverride(entry.Action, entry.BindingIndex(device, slot), string.Empty);
            _writePreference(PreferenceKey(entry, device, slot), ClearedBindingMarker);
        }

        public void RestoreDefaults(Device device)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                for (int slot = 0; slot < 2; slot++)
                {
                    ApplyOverride(entry.Action, entry.BindingIndex(device, slot), null);
                    _deletePreference(PreferenceKey(entry, device, slot));
                    if (device == Device.KeyboardMouse)
                        _deletePreference(LegacyPreferenceKey(entry, slot));
                }
            }
        }

        // Static callbacks never retain a mapping or its actions across scene changes.
        private static class LabelVersion
        {
            internal static int Current;
            static LabelVersion()
            {
                InputSystem.onDeviceChange += (_, __) => Current++;
                InputSystem.onLayoutChange += (_, __) => Current++;
                InputSystem.onActionChange += (_, change) =>
                {
                    if (change == InputActionChange.BoundControlsChanged) Current++;
                };
            }
        }

        public string Display(Entry entry, Device device, int slot)
        {
            if (!Contains(entry) || (uint)slot > 1u) return "—";
            int index = entry.BindingIndex(device, slot);
            try
            {
                var bindings = entry.Action.bindings;
                if ((uint)index >= (uint)bindings.Count) return "—";
                string path = bindings[index].effectivePath;
                string language = GameLanguage.CurrentCode;
                ref var cached = ref entry.Labels[device == Device.KeyboardMouse ? slot : slot + 2];
                if (cached.text != null && cached.path == path && cached.language == language &&
                    cached.revision == LabelVersion.Current) return cached.text;
                string display = entry.Action.GetBindingDisplayString(index);
                cached = (path, language, LabelVersion.Current, string.IsNullOrEmpty(display) ? "—" : display);
                return cached.text;
            }
            catch (ArgumentOutOfRangeException)
            {
                return "—";
            }
        }

        private void AddMovementEntry(InputAction action, string en, string pt,
            int keyboard0, int keyboard1, int gamepad0, int gamepad1)
        {
            var entry = new Entry(action, en, pt, keyboard0, keyboard1, gamepad0, gamepad1);
            AddEntry(entry, new[] { keyboard0, keyboard1 }, new[] { gamepad0, gamepad1 });
        }

        private void AddEntry(Entry entry, int[] keyboardIndices, int[] gamepadIndices)
        {
            _entries.Add(entry);
            LoadOverride(entry, Device.KeyboardMouse, 0, keyboardIndices[0]);
            LoadOverride(entry, Device.KeyboardMouse, 1, keyboardIndices[1]);
            LoadOverride(entry, Device.Gamepad, 0, gamepadIndices[0]);
            LoadOverride(entry, Device.Gamepad, 1, gamepadIndices[1]);
        }

        private void LoadOverride(Entry entry, Device device, int slot, int bindingIndex)
        {
            string stored = _readPreference(PreferenceKey(entry, device, slot));
            if (stored == null && device == Device.KeyboardMouse)
                stored = _readPreference(LegacyPreferenceKey(entry, slot));
            if (stored == null) return;
            ApplyOverride(entry.Action, bindingIndex, stored == ClearedBindingMarker ? string.Empty : stored);
        }

        private bool ConflictsWithDifferentAction(Entry target, Device device, int targetSlot, string path)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry other = _entries[i];
                // Slots of the same entry are alternatives; different movement
                // directions are separate entries even though they share Move.
                if (ReferenceEquals(other, target)) continue;
                for (int slot = 0; slot < 2; slot++)
                {
                    int index = other.BindingIndex(device, slot);
                    if ((uint)index >= (uint)other.Action.bindings.Count) continue;
                    string effective = other.Action.bindings[index].effectivePath;
                    if (!string.IsNullOrEmpty(effective) && string.Equals(effective, path, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        private static bool IsPathForDevice(Device device, string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path[0] != '<') return false;
            int end = path.IndexOf('>');
            if (end <= 1 || end + 1 >= path.Length || path[end + 1] != '/') return false;
            string layout = path.Substring(1, end - 1);
            if (device == Device.Gamepad)
                return string.Equals(layout, "Gamepad", StringComparison.OrdinalIgnoreCase);
            return string.Equals(layout, "Keyboard", StringComparison.OrdinalIgnoreCase)
                || string.Equals(layout, "Mouse", StringComparison.OrdinalIgnoreCase);
        }

        private static void ApplyOverride(InputAction action, int bindingIndex, string path)
        {
            if ((uint)bindingIndex >= (uint)action.bindings.Count) return;
            bool wasEnabled = action.enabled;
            if (wasEnabled) action.Disable();
            try
            {
                if (path == null) action.RemoveBindingOverride(bindingIndex);
                else action.ApplyBindingOverride(bindingIndex, path);
            }
            finally
            {
                if (wasEnabled && !action.enabled) action.Enable();
            }
        }

        private bool Contains(Entry entry)
        {
            if (entry == null) return false;
            for (int i = 0; i < _entries.Count; i++)
                if (ReferenceEquals(_entries[i], entry)) return true;
            return false;
        }

        private void EnsureValidEntryAndSlot(Entry entry, int slot)
        {
            if (!Contains(entry)) throw new ArgumentException("Entry does not belong to this mapping.", nameof(entry));
            if ((uint)slot > 1u) throw new ArgumentOutOfRangeException(nameof(slot));
        }

        private static string PreferenceKey(Entry entry, Device device, int slot)
        {
            return "ad_input_v2_" + (device == Device.Gamepad ? "gamepad" : "keyboardmouse")
                + "_" + slot + "_" + MakeToken(entry.Action.name) + "_" + entry.PreferenceToken;
        }

        private static string LegacyPreferenceKey(Entry entry, int slot)
        {
            return "ad_settings_key_" + entry.Action.name + "_" + entry.BindingIndex(Device.KeyboardMouse, slot);
        }

        private static string MakeToken(string value)
        {
            var builder = new StringBuilder(value == null ? 0 : value.Length);
            if (value != null)
            {
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                        builder.Append(char.ToLowerInvariant(c));
                }
            }
            return builder.Length == 0 ? "action" : builder.ToString();
        }
    }
}
