using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Menu controls in the game's HUD style (dark blue fill, gold lines - same as the inventory
    /// buttons), laid out row by row in virtual coordinates WITHOUT GUILayout areas/scroll views.
    /// IMGUI clip groups transform their clip rect with GUI.matrix, which is why text inside
    /// GUILayout menus could not be drawn crisp. Here nothing is clipped: a scrolling list only
    /// draws the rows that fit entirely inside the viewport, and every label goes through
    /// DrawHudText/CrispLabel, so text, boxes and sliders are sharp at any resolution.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float HudScrollbarWidth = 10f;
        private const float HudRowGap = 4f;
        private const float HudScrollBottomPadding = 40f;
        private static readonly Color HudGold = new(0.76f, 0.61f, 0.32f, 0.9f);
        private static readonly Color HudGoldBright = new(0.91f, 0.77f, 0.43f, 1f);
        private static readonly Color HudFillDark = new(0.02f, 0.035f, 0.13f, 0.64f);
        private static readonly Color HudTrack = new(0.10f, 0.12f, 0.26f, 0.9f);

        // Current scrolling form (one at a time).
        private Rect _formViewport;
        private float _formCursor;
        private float _formScroll;
        private bool _formHasScrollbar;
        private float _formLastGap;

        private GUIStyle _hudFormLabelStyle;
        private GUIStyle _hudFormWrapStyle;

        private GUIStyle HudFormLabelStyle => _hudFormLabelStyle ??=
            new GUIStyle(_bodyStyle) { wordWrap = false, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };

        private GUIStyle HudFormWrapStyle => _hudFormWrapStyle ??=
            new GUIStyle(_messageStyle) { wordWrap = true, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Clip };

        private static Color HudDim(Color color) => GUI.enabled ? color : new Color(color.r, color.g, color.b, color.a * 0.4f);

        // ------------------------------------------------------------------ form layout
        private void BeginHudForm(Rect viewport, float scroll, float contentHeightHint = 0f)
        {
            _formViewport = viewport;
            _formCursor = 0f;
            _formScroll = Mathf.Max(0f, scroll);
            _formLastGap = 0f;
            // A scrollbar column is reserved when the last frame's content did not fit.
            _formHasScrollbar = contentHeightHint > viewport.height + 0.5f;
        }

        private float HudFormWidth => _formViewport.width - (_formHasScrollbar ? HudScrollbarWidth + 6f : 0f);

        /// <summary>Next row of the form; returns false when it is not entirely visible (skip drawing it).</summary>
        /// <remarks>Lists that replace a GUI scroll view pass their own row pitch with gap 0.</remarks>
        private bool HudFormRow(float height, out Rect rect, float indent = 0f, float gap = HudRowGap)
        {
            _formRowFocused = _formNavNext;
            _formNavNext = false;
            rect = new Rect(_formViewport.x + indent, _formViewport.y + _formCursor - _formScroll, HudFormWidth - indent, height);
            _formCursor += height + gap;
            _formLastGap = gap;
            return rect.y >= _formViewport.y - 0.5f && rect.yMax <= _formViewport.yMax + 0.5f;
        }

        /// <summary>Advances past rows that are known to be off screen without visiting them (long lists).</summary>
        private void HudFormSkip(float height)
        {
            if (height <= 0f) return;
            _formCursor += height;
            _formLastGap = 0f;
        }

        /// <summary>Ends the form: mouse wheel, scrollbar, clamping. Returns the new scroll and the content height.</summary>
        /// <param name="rowStep">Uniform lists: the wheel moves one row per notch and the scroll rests on
        /// row boundaries, so no row is left half outside the viewport (and therefore hidden).</param>
        private float EndHudForm(out float contentHeight, float rowStep = 0f, bool preferStick = false, bool allowStick = true)
        {
            contentHeight = Mathf.Max(0f, _formCursor - _formLastGap);
            // Lists that need a scrollbar get breathing room under the last element (one row, or 40 px
            // for forms), and row-stepped lists round the limit UP to a whole row: before, the limit fell
            // inside the last row, the scroll rounded down and the half-visible last row was never drawn.
            if (contentHeight > _formViewport.height + 0.5f)
                contentHeight += rowStep > 0f ? rowStep : HudScrollBottomPadding;
            float max = Mathf.Max(0f, contentHeight - _formViewport.height);
            if (rowStep > 0f && max > 0f) max = Mathf.Ceil(max / rowStep - 0.001f) * rowStep;
            var e = Event.current;
            if (max > 0f && e.type == EventType.ScrollWheel && _formViewport.Contains(e.mousePosition) && !WheelNavigatesMenu)
            {
                _formScroll += rowStep > 0f ? Mathf.Sign(e.delta.y) * rowStep : e.delta.y * 18f;
                e.Use();
            }
            if (allowStick && max > 0f)
                _formScroll = ScrollMenuWithStick(_formViewport, _formScroll, max, rowStep, preferStick);
            if (max > 0f) _formScroll = DrawHudScrollbar(_formScroll, max, contentHeight);
            _formScroll = DragHudList(_formViewport, _formScroll, max);
            if (rowStep > 0f && !_listTouchHeld) _formScroll = Mathf.Round(_formScroll / rowStep) * rowStep;
            return Mathf.Clamp(_formScroll, 0f, max);
        }

        private float DrawHudScrollbar(float scroll, float max, float contentHeight)
        {
            var track = new Rect(_formViewport.xMax - HudScrollbarWidth, _formViewport.y, HudScrollbarWidth, _formViewport.height);
            float thumbHeight = Mathf.Max(24f, track.height * _formViewport.height / contentHeight);
            float thumbY = track.y + (track.height - thumbHeight) * Mathf.Clamp01(scroll / max);
            int id = GUIUtility.GetControlID(FocusType.Passive, track);
            var touchHit = new Rect(track.x - 10f, track.y, track.width + 20f, track.height);
            if (TryMobileSliderPointer(id, touchHit, out var touchPoint))
                scroll = ScrollFromMouse(touchPoint.y, track, thumbHeight, max);
            var e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when track.Contains(e.mousePosition):
                    GUIUtility.hotControl = id;
                    scroll = ScrollFromMouse(e.mousePosition.y, track, thumbHeight, max);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    scroll = ScrollFromMouse(e.mousePosition.y, track, thumbHeight, max);
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
                case EventType.Repaint:
                    bool thumbActive = GUIUtility.hotControl == id || track.Contains(e.mousePosition);
                    DrawHudFill(track, HudTrack);
                    DrawHudBorder(track, new Color(HudGold.r, HudGold.g, HudGold.b, thumbActive ? 0.55f : 0.30f), 1f);
                    var thumb = new Rect(track.x + 2f, thumbY, track.width - 4f, thumbHeight);
                    DrawHudFill(thumb, thumbActive ? HudGoldBright : HudGold);
                    DrawHudFill(new Rect(thumb.x, thumb.y, thumb.width, 2f), new Color(1f, 0.96f, 0.82f, thumbActive ? 0.55f : 0.25f));
                    if (scroll > 2f)
                        DrawHudFill(new Rect(track.x + 2f, track.y - 3f, track.width - 4f, 2f), HudGoldBright);
                    if (scroll < max - 2f)
                        DrawHudFill(new Rect(track.x + 2f, track.yMax + 1f, track.width - 4f, 2f), HudGoldBright);
                    break;
            }
            return scroll;
        }

        private static float ScrollFromMouse(float mouseY, Rect track, float thumbHeight, float max) =>
            Mathf.Clamp01((mouseY - track.y - thumbHeight * 0.5f) / Mathf.Max(1f, track.height - thumbHeight)) * max;

        // ------------------------------------------------------------------ controls
        private void HudFormLabel(Rect rect, string text, bool focused = false, GUIStyle style = null)
        {
            Color previous = GUI.color;
            if (!GUI.enabled) GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * 0.45f);
            // The focus marker sits in the margin left of the label: adding it to the text made the
            // label wider, so long labels shrank to fit and the rows jumped while moving the cursor.
            if (focused) DrawHudFocusMarker(rect);
            DrawHudText(rect, text, style ?? HudFormLabelStyle, dialogue: true);
            GUI.color = previous;
        }

        private void DrawHudFocusMarker(Rect rect) =>
            DrawHudText(new Rect(rect.x - 14f, rect.y, 14f, rect.height), "›", HudFormLabelStyle, dialogue: true);

        /// <summary>HUD-style button (same art as the inventory buttons), dimmed when GUI.enabled is false.</summary>
        private enum PickerList { None, Save, Load, Monster, Trap, Item, Quest }
        private PickerList _pressedList;
        private int _pressedRow;

        // IMGUI button IDs can change between down and up when a preceding HUD
        // control disappears. Match the logical row, including its entire label.
        private bool PickerRow(Rect rect, PickerList list, int row, string label = null)
        {
            var e = Event.current;
            if (e.button == 0 && GUI.enabled && rect.Contains(e.mousePosition))
            {
                if (e.type == EventType.MouseDown && GUIUtility.hotControl == 0)
                {
                    _pressedList = list;
                    _pressedRow = row;
                    e.Use();
                    return false;
                }
                if (e.type == EventType.MouseUp && _pressedList != PickerList.None)
                {
                    bool accept = _pressedList == list && _pressedRow == row && !ListDragSuppressesClick;
                    _pressedList = PickerList.None;
                    _mobileTapConsumedFrame = Time.frameCount;
                    e.Use();
                    return accept;
                }
            }
            return label == null ? CrispButton(rect, GUIContent.none, GUIStyle.none) : DrawInventoryButton(rect, label);
        }

        private bool HudFormButton(Rect rect, string text, bool selected = false, bool confirmSound = true)
        {
            Color previous = GUI.color;
            if (!GUI.enabled) GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * 0.45f);
            bool clicked = DrawInventoryButton(rect, text, selected || _formRowFocused && !_formNavInChoice);
            GUI.color = previous;
            if (!_formNavInChoice && FormNavConfirmed()) clicked = true;
            if (clicked && confirmSound) PlayRetailSound(RetailSfx.Confirm);
            return clicked;
        }

        /// <summary>Check box + label. Click anywhere on the row to toggle.</summary>
        private bool HudFormToggle(Rect rect, string label, bool value)
        {
            const float size = 18f;
            var box = new Rect(rect.x + 2f, rect.y + (rect.height - size) * 0.5f, size, size);
            if (Event.current.type == EventType.Repaint)
            {
                bool hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
                if (hovered) DrawHudFill(rect, new Color(0.16f, 0.26f, 0.52f, 0.24f));
                DrawHudFill(box, HudDim(HudFillDark));
                DrawHudBorder(box, HudDim(value || hovered || _formRowFocused ? HudGoldBright : HudGold), 1f);
                if (value)
                {
                    var inner = new Rect(box.x + 4f, box.y + 4f, box.width - 8f, box.height - 8f);
                    DrawHudFill(inner, HudDim(HudGoldBright));
                    DrawHudFill(new Rect(inner.x, inner.y, inner.width, 2f), HudDim(new Color(1f, 0.98f, 0.88f, 0.65f)));
                }
            }
            HudFormLabel(new Rect(box.xMax + 10f, rect.y, rect.xMax - box.xMax - 10f, rect.height), label, _formRowFocused);
            if (PointerButton(rect, GUIContent.none, GUIStyle.none) | (FormNavConfirmed() || FormNavSide() != 0))
            {
                PlayRetailSound(RetailSfx.Cursor);
                value = !value;
            }
            return value;
        }

        /// <summary>Label, gold track with a draggable knob, and the value text on the right.</summary>
        private float HudFormSlider(Rect rect, string label, float value, float min, float max, string valueText,
            float labelWidth = 180f, bool focused = false)
        {
            const float valueWidth = 70f;
            labelWidth = HudFormLabelWidth(labelWidth, rect.width, 2);
            HudFormLabel(new Rect(rect.x, rect.y, labelWidth, rect.height), label, focused || _formRowFocused);
            int side = FormNavSide();
            if (side != 0)
            {
                value = Mathf.Clamp(value + side * (max - min) * 0.05f, Mathf.Min(min, max), Mathf.Max(min, max));
                PlayRetailSound(RetailSfx.Cursor);
            }
            var track = new Rect(rect.x + labelWidth + 8f, rect.y + rect.height * 0.5f - 4f,
                Mathf.Max(20f, rect.width - labelWidth - valueWidth - 16f), 8f);
            var hit = new Rect(track.x - 6f, rect.y, track.width + 12f, rect.height);
            int id = GUIUtility.GetControlID(FocusType.Passive, hit);
            if (TryMobileSliderPointer(id, hit, out var touchPoint))
                value = SliderValueAt(touchPoint.x, track, min, max);
            var e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when GUI.enabled && hit.Contains(e.mousePosition):
                    GUIUtility.hotControl = id;
                    value = SliderValueAt(e.mousePosition.x, track, min, max);
                    e.Use();
                    break;
                // Wheel over the slider row adjusts it (5% per notch, up = more); the event is used so
                // the form does not also scroll. Elsewhere the wheel still scrolls the list.
                case EventType.ScrollWheel when GUI.enabled && rect.Contains(e.mousePosition) &&
                                                 !Mathf.Approximately(e.delta.y, 0f):
                    value = Mathf.Clamp(value - Mathf.Sign(e.delta.y) * (max - min) * 0.05f, Mathf.Min(min, max), Mathf.Max(min, max));
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    value = SliderValueAt(e.mousePosition.x, track, min, max);
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
                case EventType.Repaint:
                    bool hovered = GUI.enabled && (GUIUtility.hotControl == id || rect.Contains(e.mousePosition));
                    if (hovered) DrawHudFill(rect, new Color(0.16f, 0.26f, 0.52f, 0.22f));
                    float t = Mathf.Approximately(max, min) ? 0f : Mathf.Clamp01((value - min) / (max - min));
                    DrawHudFill(track, HudDim(HudTrack));
                    DrawHudBorder(track, HudDim(new Color(HudGold.r, HudGold.g, HudGold.b, hovered ? 0.55f : 0.32f)), 1f);
                    DrawHudFill(new Rect(track.x, track.y, track.width * t, track.height), HudDim(hovered ? HudGoldBright : HudGold));
                    var knob = new Rect(track.x + track.width * t - 5f, rect.y + rect.height * 0.5f - 9f, 10f, 18f);
                    DrawHudFill(knob, HudDim(hovered ? Color.Lerp(HudGoldBright, Color.white, 0.25f) : HudGoldBright));
                    DrawHudBorder(knob, HudDim(new Color(0.06f, 0.08f, 0.18f, 0.9f)), 1f);
                    break;
            }
            HudFormLabel(new Rect(track.xMax + 8f, rect.y, valueWidth, rect.height), valueText);
            return value;
        }

        private static float SliderValueAt(float mouseX, Rect track, float min, float max) =>
            Mathf.Lerp(min, max, Mathf.Clamp01((mouseX - track.x) / Mathf.Max(1f, track.width)));

        /// <summary>A label column followed by buttons sharing the rest of the row; returns the clicked index or -1.</summary>
        // The label column takes what longer languages need where the screen has room for it.
        private static float HudFormLabelWidth(float wanted, float row, int options) =>
            Mathf.Min(Mathf.Max(wanted, 290f), row * (options > 2 ? 0.4f : 0.45f));

        private int HudFormChoice(Rect rect, string label, float labelWidth, bool focused, string[] options, int selected)
        {
            if (Event.current.type == EventType.Repaint && GUI.enabled && rect.Contains(Event.current.mousePosition))
                DrawHudFill(rect, new Color(0.16f, 0.26f, 0.52f, 0.20f));
            labelWidth = HudFormLabelWidth(labelWidth, rect.width, options.Length);
            HudFormLabel(new Rect(rect.x, rect.y, labelWidth, rect.height), label, focused || _formRowFocused);
            float x = rect.x + labelWidth + 6f;
            float width = (rect.xMax - x - 6f * (options.Length - 1)) / options.Length;
            int clicked = -1;
            int side = FormNavSide();
            if (side != 0) clicked = Mathf.Clamp(selected + side, 0, options.Length - 1);
            else if (FormNavConfirmed()) clicked = (selected + 1) % options.Length;
            if (clicked >= 0) PlayRetailSound(RetailSfx.Confirm);
            _formNavInChoice = true;
            for (int i = 0; i < options.Length; i++)
            {
                var button = new Rect(x + i * (width + 6f), rect.y, width, rect.height);
                if (HudFormButton(button, (i == selected ? "› " : "") + options[i], i == selected)) clicked = i;
            }
            _formNavInChoice = false;
            return clicked;
        }

        /// <summary>Records a tooltip for the row under the mouse (shown by DrawSettingsTooltip).</summary>
        private void HudFormTooltip(Rect rect, string tooltip)
        {
            if (rect.Contains(Event.current.mousePosition)) _hudFormTooltip = tooltip;
            if (!ListDragSuppressesClick && _mobileTapFrame == Time.frameCount &&
                rect.Contains(GUI.matrix.inverse.MultiplyPoint3x4(_mobileTapPosition)))
                _touchSettingsTooltip = tooltip;
        }

        private string _hudFormTooltip;

        // ------------------------------------------------------------------ simple panel menus
        // Drop-in replacement for the old "frame + GUILayout.BeginArea + Label/Button" dialogs.
        // Each menu keeps its own scroll position and content height under a key.
        private readonly Dictionary<string, (float Scroll, float Height)> _hudMenuStates = new();
        private string _hudMenuKey;

        private void BeginHudPanelMenu(string key, Rect panel)
        {
            DrawDialogueFrame(panel, pageCorner: false);
            _hudMenuStates.TryGetValue(key, out var state);
            _hudMenuKey = key;
            BeginHudForm(WindowDesignSystem.Content(panel, footer: true), state.Scroll, state.Height);
        }

        /// <summary>One line (shrunk to fit) or, with wrap, a paragraph row as tall as its text.</summary>
        private void HudMenuLabel(string text, GUIStyle style = null, bool wrap = false, float rightInset = 0f)
        {
            style ??= _messageStyle;
            float width = HudFormWidth - rightInset;
            if (!wrap)
            {
                if (HudFormRow(26f, out var row)) DrawInventoryText(new Rect(row.x, row.y, width, row.height), text, style);
                return;
            }
            var wrapStyle = InventoryFitStyle(style, style.fontSize > 0 ? style.fontSize : 13, true);
            float height = Mathf.Max(24f, CachedTextHeight(wrapStyle, text, width) + 4f);
            if (HudFormRow(height, out var paragraph))
                DrawHudText(new Rect(paragraph.x, paragraph.y, width, paragraph.height), text, wrapStyle, dialogue: true);
        }

        private bool HudMenuButton(string label, bool selected = false, float height = 30f) =>
            HudFormRow(height, out var row) && HudFormButton(row, label, selected, confirmSound: false);

        private void EndHudPanelMenu()
        {
            float scroll = EndHudForm(out float height);
            _hudMenuStates[_hudMenuKey] = (scroll, height);
        }
    }
}
