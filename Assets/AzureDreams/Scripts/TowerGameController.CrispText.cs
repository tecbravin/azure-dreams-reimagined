using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Sharp HUD text. The whole IMGUI is laid out on a 640x480 virtual screen and enlarged with
    /// GUI.matrix, so text used to be rasterized at 13-17 px and then stretched (2.25x on 1080p),
    /// which made it soft. CrispLabel keeps the virtual layout but, when painting, undoes the
    /// matrix scale and draws the same text at fontSize x scale in the same screen rectangle, so
    /// glyphs are rasterized at the real screen size.
    /// Falls back to a plain GUI.Label whenever that is not provably safe: non-Repaint events,
    /// rotated/non-uniform matrices (minimap), or inside a scroll view / group (clip offset).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly CrispStyleCache<(GUIStyle Source, int Size), GUIStyle> CrispStyles = new(4096, 512);
        private static readonly GUIContent CrispContent = new();

        private static void CrispLabel(Rect rect, string text) => CrispLabel(rect, text, GUI.skin.label);

        private static void CrispLabel(Rect rect, string text, GUIStyle style)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            CrispContent.text = GameLanguage.Localize(text);
            CrispContent.image = null;
            CrispContent.tooltip = null;
            CrispLabel(rect, CrispContent, style);
        }

        private static void CrispLabel(Rect rect, GUIContent content, GUIStyle style)
        {
            // Draw directly: GUI.Label allocates a control ID, which would shift the
            // buttons after it on Repaint only and lose their mouse capture. Layout and input
            // events have nothing to do, so skip them instead of running the label code 2-4x a frame.
            if (Event.current.type != EventType.Repaint || content == null) return;
            if (GUI.color.a * GUI.contentColor.a <= 0.002f) return; // fully faded out: nothing to draw
            style ??= GUI.skin.label;
            if (!TryCrispScale(out float scale))
            {
                style.Draw(rect, content, false, false, false, false);
                return;
            }
            var matrix = GUI.matrix;
            var screenRect = CrispScreenRect(rect, matrix, scale);
            var crisp = CrispFittedStyle(style, content.text, rect, ref screenRect, scale);
            GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(1f / scale, 1f / scale, 1f));
            try { crisp.Draw(screenRect, content, false, false, false, false); }
            finally { GUI.matrix = matrix; }
        }

        // A <color> tag also colours the shadow, which then reads as a second, thicker copy of the letters.
        private static readonly System.Collections.Generic.Dictionary<string, string> ShadowTexts = new();
        private static readonly System.Text.RegularExpressions.Regex ColorTagRegex =
            new("</?color[^>]*>", System.Text.RegularExpressions.RegexOptions.Compiled);
        private static string WithoutColors(string text)
        {
            if (text.IndexOf("<color", System.StringComparison.Ordinal) < 0) return text;
            if (ShadowTexts.TryGetValue(text, out string plain)) return plain;
            if (ShadowTexts.Count >= 256) ShadowTexts.Clear();
            return ShadowTexts[text] = ColorTagRegex.Replace(text, "");
        }

        /// <summary>
        /// HUD text with its drop shadow in one pass: the fitted style is resolved once for both
        /// copies, and the shadow offset is a whole number of screen pixels (about one virtual
        /// pixel) in both axes. It used to be (1, 2) virtual pixels scaled by the GUI matrix -
        /// 2 x 4.5 screen pixels on 1080p - which read as a smeared double image under the text.
        /// </summary>
        private static void CrispShadowLabel(Rect rect, string text, GUIStyle style, Color shadow, bool localize = true)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            if (localize) text = GameLanguage.Localize(text);
            if (string.IsNullOrEmpty(text)) return;
            if (GUI.color.a * GUI.contentColor.a <= 0.002f) return; // fully faded out: nothing to draw
            style ??= GUI.skin.label;
            CrispContent.text = text;
            CrispContent.image = null;
            CrispContent.tooltip = null;
            Color previous = GUI.contentColor;
            try
            {
                if (!TryCrispScale(out float scale))
                {
                    GUI.contentColor = shadow;
                    CrispContent.text = WithoutColors(text);
                    style.Draw(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), CrispContent, false, false, false, false);
                    GUI.contentColor = previous;
                    CrispContent.text = text;
                    style.Draw(rect, CrispContent, false, false, false, false);
                    return;
                }
                var matrix = GUI.matrix;
                var screenRect = CrispScreenRect(rect, matrix, scale);
                var crisp = CrispFittedStyle(style, text, rect, ref screenRect, scale);
                float offset = Mathf.Max(1f, Mathf.Round(scale));
                GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(1f / scale, 1f / scale, 1f));
                try
                {
                    GUI.contentColor = HighContrastTextEnabled ? new Color(shadow.r, shadow.g, shadow.b, Mathf.Max(shadow.a, 0.94f)) : shadow;
                    CrispContent.text = WithoutColors(text);
                    if (HighContrastTextEnabled)
                    {
                        crisp.Draw(new Rect(screenRect.x - offset, screenRect.y, screenRect.width, screenRect.height), CrispContent, false, false, false, false);
                        crisp.Draw(new Rect(screenRect.x + offset, screenRect.y, screenRect.width, screenRect.height), CrispContent, false, false, false, false);
                        crisp.Draw(new Rect(screenRect.x, screenRect.y - offset, screenRect.width, screenRect.height), CrispContent, false, false, false, false);
                        crisp.Draw(new Rect(screenRect.x, screenRect.y + offset, screenRect.width, screenRect.height), CrispContent, false, false, false, false);
                    }
                    else
                    {
                        crisp.Draw(new Rect(screenRect.x + offset, screenRect.y + offset, screenRect.width, screenRect.height),
                            CrispContent, false, false, false, false);
                    }
                    GUI.contentColor = previous;
                    CrispContent.text = text;
                    crisp.Draw(screenRect, CrispContent, false, false, false, false);
                }
                finally { GUI.matrix = matrix; }
            }
            finally { GUI.contentColor = previous; }
        }

        // The virtual rectangle in screen pixels, snapped to whole pixels in final screen space
        // (matrix translation included), so glyph quads start on pixel boundaries.
        private static Rect CrispScreenRect(Rect rect, Matrix4x4 matrix, float scale) => new(
            Mathf.Round(matrix.m03 + rect.x * scale) - matrix.m03,
            Mathf.Round(matrix.m13 + rect.y * scale) - matrix.m13,
            Mathf.Round(rect.width * scale), Mathf.Round(rect.height * scale));

        // ------------------------------------------------------------------ buttons
        // GUI.Button(rect, "text") rasterizes its label stretched like any other text. CrispButton
        // lets the button draw only its background (same look, same input handling) and paints
        // the label on top with CrispLabel. Where crisp drawing is not safe it is a plain GUI.Button.
        private static readonly GUIContent CrispButtonText = new();
        private static readonly GUIContent CrispButtonChrome = new();
        private static readonly CrispStyleCache<GUIStyle, GUIStyle> CrispButtonTextStyles = new(1024, 128);

        private static bool CrispButton(Rect rect, string text) => CrispButton(rect, text, GUI.skin.button);

        private static bool CrispButton(Rect rect, GUIContent content) => CrispButton(rect, content, GUI.skin.button);

        private static bool CrispButton(Rect rect, string text, GUIStyle style)
        {
            CrispButtonText.text = GameLanguage.Localize(text);
            CrispButtonText.image = null;
            CrispButtonText.tooltip = null;
            return CrispButton(rect, CrispButtonText, style);
        }

        private static bool CrispButton(Rect rect, GUIContent content, GUIStyle style)
        {
            style ??= GUI.skin.button;
            if (content == null || string.IsNullOrEmpty(content.text) || content.image || !TryCrispScale(out _))
                return PointerButton(rect, content ?? GUIContent.none, style);
            // Background and input from the real button; the tooltip stays on it.
            CrispButtonChrome.text = string.Empty;
            CrispButtonChrome.image = null;
            CrispButtonChrome.tooltip = content.tooltip;
            string text = content.text; // content may be CrispButtonText, reused by CrispLabel below.
            bool clicked = PointerButton(rect, CrispButtonChrome, style);
            if (Event.current.type == EventType.Repaint)
                CrispLabel(rect, text, CrispButtonTextStyle(style));
            return clicked;
        }

        private static bool PointerButton(Rect rect, GUIContent content, GUIStyle style)
        {
            // InputActions own keyboard confirmation. Do not let IMGUI submit a
            // focused button again on Space; text fields still receive their spaces.
            DrawPointerButtonFeedback(rect, style);
            if (ConsumeMobileGuiTap(rect)) return true;
            var current = Event.current;
            var type = current.type;
            bool space = current.keyCode == KeyCode.Space &&
                type is EventType.KeyDown or EventType.KeyUp;
            if (!space)
            {
                bool clicked = GUI.Button(rect, content, style) && !ListDragSuppressesClick;
                if (clicked) _mobileTapConsumedFrame = Time.frameCount;
                return clicked;
            }
            current.type = EventType.Ignore;
            try { return GUI.Button(rect, content, style); }
            finally { current.type = type; }
        }

        private static GUIStyle CrispButtonTextStyle(GUIStyle button)
        {
            if (!CrispButtonTextStyles.TryGetValue(button, out var text))
            {
                text = new GUIStyle(button);
                text.normal.background = text.hover.background = text.active.background = text.focused.background = null;
                text.onNormal.background = text.onHover.background = text.onActive.background = text.onFocused.background = null;
                CrispButtonTextStyles[button] = text;
            }
            // Follow runtime changes to the button style (all skin text colours are white).
            text.font = button.font;
            text.fontSize = button.fontSize;
            text.fontStyle = button.fontStyle;
            text.alignment = button.alignment;
            text.wordWrap = button.wordWrap;
            text.richText = button.richText;
            text.normal.textColor = button.normal.textColor;
            return text;
        }

        private static bool TryCrispScale(out float scale)
        {
            var m = GUI.matrix;
            scale = m.m00;
            if (scale < 1.05f) return false; // Nothing to gain at (or below) 1:1.
            if (Mathf.Abs(m.m01) > 0.0001f || Mathf.Abs(m.m10) > 0.0001f || Mathf.Abs(m.m11 - scale) > 0.0001f)
                return false; // Rotated (minimap) or non-uniform.
            // Inside a scroll view / group the clip adds an offset; keep the plain path there.
            Vector2 origin = GUIUtility.GUIToScreenPoint(Vector2.zero);
            return Mathf.Abs(origin.x - m.m03) < 0.5f && Mathf.Abs(origin.y - m.m13) < 0.5f;
        }

        // Glyph advances are rounded to whole pixels at every font size, so text measured to fit
        // exactly at the virtual size (layouts shrink labels until they just fit) can come out a
        // little wider/taller when rasterized at the real size, and its end got clipped. Re-measure
        // at the real size and step the font down until it fits again (cached per text and box).
#if UNITY_EDITOR
        /// <summary>Audits: text, its box, the height and width it needs and the size used (all in layout units).</summary>
        internal static System.Action<string, Rect, float, float, float> TextFitProbe;
#endif

        private readonly struct CrispFitEntry
        {
            internal readonly (GUIStyle Style, string Text, int Width, int Height, int Size) Key;
            internal readonly int Size;
            internal readonly int Needed; // screen height of the whole text at that size

            internal CrispFitEntry((GUIStyle Style, string Text, int Width, int Height, int Size) key, int size, int needed)
            {
                Key = key;
                Size = size;
                Needed = needed;
            }
        }

        private static readonly Dictionary<(GUIStyle Style, string Text, int Width, int Height, int Size), LinkedListNode<CrispFitEntry>> CrispFitSizes = new();
        private static readonly LinkedList<CrispFitEntry> CrispFitLru = new();
        private static readonly GUIContent CrispMeasure = new();
        private const int MaxCrispFitEntries = 4096;
        private const int CrispFitEvictionBatch = MaxCrispFitEntries / 8;

        // A row a few pixels shorter than its font used to shave the tops and tails off the letters. The rectangle
        // grows around the text instead, by less than a line, so nothing that was meant to be cut appears.
        private static void GrowToText(ref Rect rect, GUIStyle style, int needed)
        {
            float missing = needed - rect.height;
            if (missing <= 0f || missing > style.lineHeight * .75f) return;
            int row = (int)style.alignment / 3; // upper, middle, lower
            rect.y -= Mathf.Round(missing * row * .5f);
            rect.height = needed;
        }

        private static GUIStyle CrispFittedStyle(GUIStyle source, string text, Rect virtualRect, ref Rect screenRect, float scale)
        {
            var style = CrispStyle(source, scale);
            if (string.IsNullOrEmpty(text)) return style;
            int width = Mathf.RoundToInt(screenRect.width), height = Mathf.RoundToInt(screenRect.height);
            var key = (source, text, width, height, style.fontSize);
            if (!TryGetCrispFitSize(key, out int size, out int needed))
            {
                size = style.fontSize;
                CrispMeasure.text = text;
                // Only enforce what the virtual layout itself satisfied: text that was already
                // meant to overflow/clip there (e.g. long log lines) keeps behaving the same.
                bool wrap = source.wordWrap;
                Vector2 virtualSize = wrap ? Vector2.zero : source.CalcSize(CrispMeasure);
                bool fitWidth = !wrap && virtualSize.x <= virtualRect.width + 0.5f;
                bool fitHeight = wrap
                    ? source.CalcHeight(CrispMeasure, virtualRect.width) <= virtualRect.height + 0.5f
                    : virtualSize.y <= virtualRect.height + 0.5f;
                // Screen pixels: never below the virtual minimum (MinTextSize) at this scale.
                int minimum = Mathf.Min(style.fontSize, Mathf.Max(Mathf.FloorToInt(style.fontSize * 0.7f),
                    Mathf.FloorToInt(LastResortTextSize * scale)));
                bool Overflows(GUIStyle candidate)
                {
                    if (wrap) return fitHeight && candidate.CalcHeight(CrispMeasure, width) > height + 0.5f;
                    var measured = candidate.CalcSize(CrispMeasure);
                    return (fitWidth && measured.x > width + 0.5f) || (fitHeight && measured.y > height + 0.5f);
                }
                if (size > minimum && (fitWidth || fitHeight) && Overflows(style))
                {
                    int lo = minimum, hi = size - 1;
                    while (lo < hi)
                    {
                        int mid = (lo + hi + 1) >> 1;
                        if (!Overflows(CrispStyle(source, scale, mid))) lo = mid;
                        else hi = mid - 1;
                    }
                    size = lo;
                }
                if (CrispFitSizes.Count >= MaxCrispFitEntries) EvictOldestCrispFitEntries();
                var final = size == style.fontSize ? style : CrispStyle(source, scale, size);
                needed = Mathf.CeilToInt(wrap ? final.CalcHeight(CrispMeasure, width) : final.CalcSize(CrispMeasure).y);
                var node = CrispFitLru.AddLast(new CrispFitEntry(key, size, needed));
                CrispFitSizes[key] = node;
                style = final;
            }
            else if (size != style.fontSize) style = CrispStyle(source, scale, size);
#if UNITY_EDITOR
            TextFitProbe?.Invoke(text, virtualRect, needed / scale, style.wordWrap ? 0f : style.CalcSize(new GUIContent(text)).x / scale, size / scale);
#endif
            GrowToText(ref screenRect, style, needed);
            return style;
        }

        private static bool TryGetCrispFitSize((GUIStyle Style, string Text, int Width, int Height, int Size) key, out int size, out int needed)
        {
            if (!CrispFitSizes.TryGetValue(key, out var cached))
            {
                size = needed = 0;
                return false;
            }

            if (cached != CrispFitLru.Last)
            {
                CrispFitLru.Remove(cached);
                CrispFitLru.AddLast(cached);
            }
            size = cached.Value.Size;
            needed = cached.Value.Needed;
            return true;
        }

        private static void EvictOldestCrispFitEntries()
        {
            int count = Mathf.Min(CrispFitEvictionBatch, CrispFitLru.Count);
            for (int i = 0; i < count; i++)
            {
                var oldest = CrispFitLru.First;
                if (oldest == null) break;
                CrispFitSizes.Remove(oldest.Value.Key);
                CrispFitLru.RemoveFirst();
            }
        }

        private static GUIStyle CrispStyle(GUIStyle source, float scale, int sizeOverride = 0)
        {
            int baseSize = source.fontSize > 0 ? source.fontSize
                : source.font ? source.font.fontSize : GUI.skin.font ? GUI.skin.font.fontSize : 13;
            if (baseSize <= 0) baseSize = 13;
            // Floor: never wider than what the layout measured at the virtual size.
            int size = sizeOverride > 0 ? sizeOverride : Mathf.Max(1, Mathf.FloorToInt(baseSize * scale));
            if (!CrispStyles.TryGetValue((source, size), out var style))
            {
                style = new GUIStyle(source)
                {
                    // Geometry rarely changes: scale it once per (style, size).
                    padding = ScaledOffset(source.padding, scale),
                    contentOffset = source.contentOffset * scale,
                    fixedWidth = source.fixedWidth * scale,
                    fixedHeight = source.fixedHeight * scale,
                };
                CrispStyles[(source, size)] = style;
            }
            // Refresh what callers may change on their style between frames.
            (style.font, style.fontStyle) = CrispFace(source.font, source.fontStyle);
            style.fontSize = size;
            style.alignment = source.alignment;
            style.wordWrap = source.wordWrap;
            style.richText = source.richText;
            style.clipping = source.clipping;
            style.normal.textColor = source.normal.textColor;
            style.normal.background = source.normal.background;
            return style;
        }

        // OpenDyslexic ships real Bold / Italic / Bold Italic files (Resources/UI). Without them
        // the text engine synthesizes bold by thickening the regular outlines, which smears the
        // counters (e, a, o) at HUD sizes. Crisp text swaps in the real face.
        private static Font _faceRegular, _faceBold, _faceItalic, _faceBoldItalic;
        private static bool _facesLoaded;
        private const string RegularFaceName = "OpenDyslexic-Regular";
        private static readonly Dictionary<Font, bool> RegularFaceCache = new();

        private static (Font Font, FontStyle Style) CrispFace(Font font, FontStyle fontStyle)
        {
            if (fontStyle == FontStyle.Normal) return (font, fontStyle);
            var regular = font ? font : GUI.skin.font;
            if (!regular) return (font, fontStyle);
            if (!_facesLoaded)
            {
                _facesLoaded = true;
                _faceRegular = GameLanguage.LoadFace("Regular");
                _faceBold = GameLanguage.LoadFace("Bold");
                _faceItalic = GameLanguage.LoadFace("Italic");
                _faceBoldItalic = GameLanguage.LoadFace("BoldItalic");
            }
            // The scene refers to its own copy of OpenDyslexic-Regular: same name, another object.
            if (regular != _faceRegular)
            {
                if (!RegularFaceCache.TryGetValue(regular, out bool isRegular))
                    RegularFaceCache[regular] = isRegular = regular.name == RegularFaceName;
                if (!isRegular) return (font, fontStyle);
            }
            var face = fontStyle switch
            {
                FontStyle.Bold => _faceBold,
                FontStyle.Italic => _faceItalic,
                _ => _faceBoldItalic,
            };
            return face ? (face, FontStyle.Normal) : (font, fontStyle);
        }

        private static RectOffset ScaledOffset(RectOffset offset, float scale) => new(
            Mathf.RoundToInt(offset.left * scale), Mathf.RoundToInt(offset.right * scale),
            Mathf.RoundToInt(offset.top * scale), Mathf.RoundToInt(offset.bottom * scale));
    }
}
