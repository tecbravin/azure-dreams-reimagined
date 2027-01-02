using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Vendor menus (blacksmith, monster shop, general store): text always shrinks until it fits its box
    // instead of being clipped. Dialogue/labels wrap and shrink by height; button rows shrink by width.
    public sealed partial class TowerGameController
    {
        private readonly HudMeasurementCache<(GUIStyle Source, string Value, int Width, int Height), GUIStyle> _shopWrapStyles = new();

        private GUIStyle ShopWrapStyle(Rect rect, string value, GUIStyle source)
        {
            source ??= GUI.skin.label;
            value ??= string.Empty;
            var key = (source, value, Mathf.RoundToInt(rect.width * 4f), Mathf.RoundToInt(rect.height * 4f));
            if (_shopWrapStyles.TryGetValue(key, out var cached)) return cached;
            int maxSize = Mathf.Max(MinTextSize, source.fontSize > 0 ? source.fontSize : MinTextSize);
            _fitMeasureContent.text = value;
            bool Fits(GUIStyle candidate, int size) => candidate.CalcHeight(_fitMeasureContent, rect.width) <=
                rect.height + (size <= MinTextSize ? candidate.lineHeight * .5f : 0f);
            GUIStyle fitted = InventoryFitStyle(source, maxSize, true);
            if (!Fits(fitted, maxSize) && maxSize > LastResortTextSize)
            {
                int lo = LastResortTextSize, hi = maxSize - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) >> 1;
                    if (Fits(InventoryFitStyle(source, mid, true), mid)) lo = mid;
                    else hi = mid - 1;
                }
                fitted = InventoryFitStyle(source, lo, true);
            }
            _shopWrapStyles.Add(key, fitted);
            return fitted;
        }

        private void ShopDialogue(Rect rect, string text, GUIStyle style) =>
            DrawHudText(rect, text, ShopWrapStyle(rect, text, style), dialogue: true);

        private void ShopLabel(Rect rect, string text, GUIStyle style = null) =>
            CrispLabel(rect, text, ShopWrapStyle(rect, text, style));

        // Button text: 16 px, no vertical padding (the skin's 5 px top/bottom made the fit loop shrink it to ~12).
        private GUIStyle _shopButtonSource;
        private GUIStyle ShopButtonSource()
        {
            if (_shopButtonSource == null || _shopButtonSource.font != GUI.skin.button.font)
            {
                _shopButtonSource = new GUIStyle(GUI.skin.button) { fontSize = 16, padding = new RectOffset(8, 8, 0, 0) };
            }
            return _shopButtonSource;
        }

        private bool ShopButton(Rect rect, string label, bool selected = false) =>
            DrawInventoryButton(rect, label, selected, ShopButtonSource());

        // Shop title: one line, bold, shrinks to the panel width instead of being cut.
        private void ShopTitle(Rect rect, string text) =>
            CrispLabel(rect, text, InventoryFittedStyle(rect, text, _bodyStyle));

        // "Back" is an animated opening door instead of text (plus the cancel key as a small hint).
        // Animated left/right arrow for the page buttons (replaces the "Previous" / "Next" text).
        private bool ShopArrowButton(Rect rect, bool left)
        {
            bool clicked = DrawInventoryButton(rect, string.Empty);
            DrawArrowIcon(rect, left);
            return clicked;
        }

        private static void DrawArrowIcon(Rect rect, bool left)
        {
            if (Event.current.type != EventType.Repaint) return;
            bool enabled = GUI.enabled;
            bool hovered = enabled && rect.Contains(Event.current.mousePosition);
            float h = Mathf.Min(rect.height - 8f, 16f);
            float nudge = enabled ? Mathf.Sin(Time.unscaledTime * 6f) * 3f * (left ? -1f : 1f) : 0f;
            float cx = rect.center.x + nudge, cy = rect.center.y;
            var color = hovered ? new Color(1f, 0.97f, 0.74f, 1f) : new Color(1f, 0.92f, 0.55f, enabled ? 1f : 0.42f);
            void Fill(Rect r) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
            // Shaft.
            Fill(new Rect(cx - 8f, cy - 1.5f, 16f, 3f));
            // Head: stacked 2px columns that narrow towards the tip.
            int steps = Mathf.RoundToInt(h * 0.5f);
            for (int i = 0; i < steps; i++)
            {
                float span = h * (i + 1f) / steps; // tip (i = 0) is narrowest
                float x = left ? cx - 8f + i * 2f : cx + 8f - i * 2f - 2f;
                Fill(new Rect(x, cy - span * 0.5f, 2f, span));
            }
        }

        private bool ShopBackButton(Rect rect)
        {
            bool clicked = DrawInventoryButton(rect, string.Empty);
            DrawDoorIcon(rect);
            return clicked;
        }

        /// <summary>The animated opening door (back/close), centred in the rect, no key text.</summary>
        private void DrawDoorIcon(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;
            bool enabled = GUI.enabled;
            bool hovered = enabled && rect.Contains(Event.current.mousePosition);
            float alpha = enabled ? 1f : 0.42f;
            float height = Mathf.Min(rect.height - 6f, 22f), width = height * 0.72f;
            var frame = new Rect(rect.center.x - width * 0.5f, rect.center.y - height * 0.5f, width, height);
            float t = enabled ? Mathf.Repeat(Time.unscaledTime * 0.7f, 1f) : 0f;
            // Closed -> opens -> holds open -> closes.
            float open = t < 0.35f ? t / 0.35f : t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
            open = Mathf.SmoothStep(0f, 1f, open);
            void Fill(Rect r, Color c) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(c.r, c.g, c.b, c.a * alpha), 0f, 0f);
            Fill(frame, hovered ? new Color(0.72f, 0.54f, 0.24f) : new Color(0.45f, 0.29f, 0.13f));
            var inner = new Rect(frame.x + 2f, frame.y + 2f, frame.width - 4f, frame.height - 2f);
            Fill(inner, Color.Lerp(new Color(0.2f, 0.14f, 0.08f), hovered ? new Color(1f, 0.96f, 0.68f) : new Color(1f, 0.92f, 0.55f), open));
            var leaf = new Rect(inner.x, inner.y, Mathf.Max(2f, inner.width * (1f - 0.8f * open)), inner.height);
            Fill(leaf, hovered ? new Color(0.88f, 0.62f, 0.30f) : new Color(0.78f, 0.52f, 0.25f));
            Fill(new Rect(leaf.xMax - 3f, leaf.center.y, 2f, 2f), hovered ? new Color(1f, 0.95f, 0.55f) : new Color(1f, 0.85f, 0.3f));
        }
    }
}
