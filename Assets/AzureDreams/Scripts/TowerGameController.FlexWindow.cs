using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // A small column layout for menu windows: queue the content, then FlexShow measures it, sizes and centres the
        // frame around it and draws it. Use it for new windows instead of fixed rectangles - the text differs in five
        // languages and in font size on phones.
        //
        //     FlexBegin(title);
        //     FlexText(question);
        //     FlexPair(0, yes, 1, no);
        //     switch (FlexShow(85f, 470f)) { case 0: ...; case 1: ...; }
        private enum FlexKind { Text, Button, Pair, Footer }

        private struct FlexItem
        {
            internal FlexKind Kind;
            internal string Text, Second;
            internal GUIStyle Style;
            internal int Id, SecondId, BackId;
            internal bool Selected;
            internal Texture2D Icon;
            internal DungeonItemEntry Cursed;
            internal float Height;
        }

        internal const int FlexPrevious = 1000, FlexNext = 1001, FlexBack = 1002;
        private const float FlexPadding = 18f, FlexGap = 8f, FlexRowGap = 3f, FlexIcon = 32f;
        private readonly List<FlexItem> _flex = new();
        private string _flexTitle;

        private void FlexBegin(string title)
        {
            _flex.Clear();
            _flexTitle = title;
        }

        /// <param name="icon">Shown at the left of the text.</param>
        /// <param name="cursed">Equipment whose curse mark precedes the text.</param>
        private void FlexText(string text, GUIStyle style = null, Texture2D icon = null, DungeonItemEntry cursed = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            _flex.Add(new FlexItem { Kind = FlexKind.Text, Text = text, Style = InventoryFitStyle(style ?? _messageStyle,
                MinimumFontOf(style ?? _messageStyle), true), Icon = icon, Cursed = cursed });
        }

        private void FlexButton(int id, string label, bool selected = false, Texture2D icon = null, DungeonItemEntry cursed = null) =>
            _flex.Add(new FlexItem { Kind = FlexKind.Button, Id = id, Text = label, Selected = selected, Icon = icon, Cursed = cursed });

        private void FlexPair(int id, string label, int secondId, string second) =>
            _flex.Add(new FlexItem { Kind = FlexKind.Pair, Id = id, Text = label, SecondId = secondId, Second = second });

        /// <summary>Page arrows and the way out (the animated door).</summary>
        private void FlexFooter(bool previous, bool next, bool back = true) =>
            _flex.Add(new FlexItem { Kind = FlexKind.Footer, Id = previous ? FlexPrevious : -1, SecondId = next ? FlexNext : -1, BackId = back ? FlexBack : -1 });

        private static int MinimumFontOf(GUIStyle style) => Mathf.Max(MinTextSize, style.fontSize);

        private float FlexButtonHeight(string label, float width)
        {
            label = GameLanguage.Localize("› " + label); // measured with the selection mark: rows must not jump
            var one = CachedTextSize(InventoryFitStyle(ShopButtonSource(), 16, false), label);
            float needed = one.x <= width ? one.y : CachedTextHeight(InventoryFitStyle(ShopButtonSource(), 16, true), label, width);
            return Mathf.Max(30f, needed + 4f);
        }

        /// <summary>Lays the queued content out and draws it. Returns the id of the button clicked now, or -1.</summary>
        private int FlexShow(float x, float width, float screenHeight = 480f)
        {
            float inner = width - FlexPadding * 2f, total = FlexPadding * 2f, texts = 0f;
            float titleHeight = string.IsNullOrEmpty(_flexTitle) ? 0f : Mathf.Max(24f, CachedTextSize(_bodyStyle, GameLanguage.Localize(_flexTitle)).y + 2f);
            total += titleHeight;
            for (int i = 0; i < _flex.Count; i++)
            {
                var item = _flex[i];
                item.Height = item.Kind switch
                {
                    FlexKind.Text => Mathf.Max(item.Icon ? FlexIcon : item.Cursed != null ? 28f : 0f,
                        CachedTextHeight(item.Style, GameLanguage.Localize(item.Text), FlexTextWidth(item, inner)) + 2f),
                    FlexKind.Button => FlexButtonHeight(item.Text, FlexTextWidth(item, inner)),
                    FlexKind.Pair => Mathf.Max(FlexButtonHeight(item.Text, (inner - 4f) * .5f), FlexButtonHeight(item.Second, (inner - 4f) * .5f)),
                    _ => 28f
                };
                if (item.Kind == FlexKind.Text) texts += item.Height;
                total += item.Height + FlexSpacing(i);
                _flex[i] = item;
            }
            // A screen too short for everything takes the space from the texts, which then shrink instead of being cut.
            float limit = screenHeight - 12f, squeeze = total > limit && texts > 0f ? Mathf.Clamp01((texts - (total - limit)) / texts) : 1f;
            total -= texts * (1f - squeeze);

            var panel = new Rect(x, Mathf.Max(6f, (screenHeight - total) * .5f), width, total);
            DrawHudPanel(panel);
            float y = panel.y + FlexPadding;
            if (titleHeight > 0f)
            {
                ShopTitle(new Rect(panel.x + FlexPadding, y, inner, titleHeight), _flexTitle);
                y += titleHeight;
            }
            int clicked = -1;
            for (int i = 0; i < _flex.Count; i++)
            {
                var item = _flex[i];
                y += FlexSpacing(i);
                var row = new Rect(panel.x + FlexPadding, y, inner, item.Kind == FlexKind.Text ? item.Height * squeeze : item.Height);
                y += row.height;
                switch (item.Kind)
                {
                    case FlexKind.Text:
                        if (item.Icon)
                        {
                            if (Event.current.type == EventType.Repaint)
                                GUI.DrawTexture(new Rect(row.x, row.y, FlexIcon, FlexIcon), item.Icon, ScaleMode.ScaleToFit);
                            row.xMin += FlexIcon + 10f;
                        }
                        if (item.Cursed != null) row = DrawEquipmentCurseIcon(row, item.Cursed);
                        ShopDialogue(row, GameLanguage.Localize(item.Text), item.Style);
                        break;
                    case FlexKind.Button:
                        if (item.Cursed != null) row = DrawEquipmentCurseIcon(row, item.Cursed);
                        if (FlexDrawButton(row, item.Selected ? "› " + item.Text : item.Text)) clicked = item.Id;
                        if (item.Icon && Event.current.type == EventType.Repaint)
                            GUI.DrawTexture(new Rect(row.x + 6f, row.center.y - 10f, 20f, 20f), item.Icon, ScaleMode.ScaleToFit);
                        break;
                    case FlexKind.Pair:
                        float half = (inner - 4f) * .5f;
                        if (FlexDrawButton(new Rect(row.x, row.y, half, row.height), item.Text)) clicked = item.Id;
                        if (item.SecondId == FlexBack && string.IsNullOrEmpty(item.Second))
                        {
                            if (ShopBackButton(new Rect(row.x + half + 4f, row.y, half, row.height))) clicked = FlexBack;
                        }
                        else if (FlexDrawButton(new Rect(row.x + half + 4f, row.y, half, row.height), item.Second)) clicked = item.SecondId;
                        break;
                    default:
                        if (item.Id >= 0 && ShopArrowButton(new Rect(row.x, row.y, 110f, row.height), true)) clicked = item.Id;
                        if (item.SecondId >= 0 && ShopArrowButton(new Rect(row.x + 115f, row.y, 110f, row.height), false)) clicked = item.SecondId;
                        if (item.BackId >= 0 && ShopBackButton(new Rect(row.xMax - 119f, row.y, 119f, row.height))) clicked = item.BackId;
                        break;
                }
            }
            return clicked;
        }

        private static float FlexTextWidth(in FlexItem item, float inner) =>
            inner - (item.Icon && item.Kind == FlexKind.Text ? FlexIcon + 10f : item.Icon ? 30f : 0f) - (item.Cursed != null ? 19f : 0f);

        private float FlexSpacing(int index) =>
            index > 0 && _flex[index].Kind == FlexKind.Button && _flex[index - 1].Kind == FlexKind.Button ? FlexRowGap : FlexGap;

        private bool FlexDrawButton(Rect rect, string label) => CrispButton(rect, label, FlexButtonStyle(rect, label));

        private GUIStyle _flexWrapped, _flexWrappedSource;

        // One line when it fits; a longer label wraps inside its (already measured) taller row.
        private GUIStyle FlexButtonStyle(Rect rect, string label)
        {
            var source = ShopButtonSource();
            var one = InventoryFitStyle(source, 16, false);
            if (CachedTextSize(one, GameLanguage.Localize(label)).x <= rect.width) return one;
            if (_flexWrappedSource != source)
            {
                _flexWrappedSource = source;
                _flexWrapped = new GUIStyle(source) { wordWrap = true, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
            }
            return _flexWrapped;
        }
    }
}
