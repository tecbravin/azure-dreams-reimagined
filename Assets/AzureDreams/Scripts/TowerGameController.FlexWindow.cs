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
        private enum FlexKind { Text, Button, Pair, Footer, Columns }

        private struct FlexItem
        {
            internal FlexKind Kind;
            internal string Text, Second;
            internal GUIStyle Style;
            internal int Id, SecondId, BackId, PairSelected;
            internal int PairChosen; // 1 = first, 2 = second, 0 = this pair is not a setting
            internal bool Selected, LeftEnabled, RightEnabled;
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

        private void FlexPair(int id, string label, int secondId, string second, int selectedIndex = -1,
            bool leftEnabled = true, bool rightEnabled = true, int chosenIndex = -1) =>
            _flex.Add(new FlexItem
            {
                Kind = FlexKind.Pair, Id = id, Text = label, SecondId = secondId, Second = second,
                PairSelected = selectedIndex, PairChosen = chosenIndex + 1, LeftEnabled = leftEnabled, RightEnabled = rightEnabled
            });

        /// <summary>Two texts side by side, under the buttons of a FlexPair.</summary>
        private void FlexColumns(string left, string right, GUIStyle style = null) =>
            _flex.Add(new FlexItem { Kind = FlexKind.Columns, Text = left, Second = right,
                Style = InventoryFitStyle(style ?? _messageStyle, MinimumFontOf(style ?? _messageStyle), true) });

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

        /// <summary>Lays the queued content out and draws it centred for the current virtual HUD size.</summary>
        private int FlexShowCentered(float screenWidth, float screenHeight, float maxWidth = ShopWindowWidth)
        {
            float w = Mathf.Min(maxWidth, screenWidth - 24f);
            return FlexShow((screenWidth - w) * 0.5f, w, screenHeight);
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
                    FlexKind.Columns => Mathf.Max(CachedTextHeight(item.Style, GameLanguage.Localize(item.Text), FlexColumnWidth(inner)),
                        CachedTextHeight(item.Style, GameLanguage.Localize(item.Second), FlexColumnWidth(inner))) + 2f,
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
                        if (FlexDrawButton(row, item.Text, item.Selected)) clicked = item.Id;
                        if (item.Icon && Event.current.type == EventType.Repaint)
                            GUI.DrawTexture(new Rect(row.x + 6f, row.center.y - 10f, 20f, 20f), item.Icon, ScaleMode.ScaleToFit);
                        break;
                    case FlexKind.Pair:
                        float half = (inner - 4f) * .5f;
                        bool prevEnabled = GUI.enabled;
                        GUI.enabled = prevEnabled && item.LeftEnabled;
                        if (FlexDrawButton(new Rect(row.x, row.y, half, row.height), item.Text, item.PairSelected == 0)) clicked = item.Id;
                        GUI.enabled = prevEnabled && item.RightEnabled;
                        if (item.SecondId == FlexBack && string.IsNullOrEmpty(item.Second))
                        {
                            if (ShopBackButton(new Rect(row.x + half + 4f, row.y, half, row.height))) clicked = FlexBack;
                        }
                        else if (FlexDrawButton(new Rect(row.x + half + 4f, row.y, half, row.height), item.Second, item.PairSelected == 1)) clicked = item.SecondId;
                        GUI.enabled = prevEnabled;
                        if (item.PairChosen > 0 && Event.current.type == EventType.Repaint)
                        {
                            var chosen = new Rect(row.x + (item.PairChosen - 1) * (half + 4f), row.y, half, row.height);
                            DrawHudFill(chosen, new Color(0.25f, 0.55f, 1f, 0.22f));
                            DrawHudBorder(chosen, new Color(0.45f, 0.78f, 1f, 1f), 2f);
                        }
                        break;
                    case FlexKind.Columns:
                        float column = FlexColumnWidth(inner);
                        ShopDialogue(new Rect(row.x + 4f, row.y, column, row.height), GameLanguage.Localize(item.Text), item.Style);
                        ShopDialogue(new Rect(row.xMax - 4f - column, row.y, column, row.height), GameLanguage.Localize(item.Second), item.Style);
                        break;
                    default:
                        float footW = Mathf.Min(110f, (inner - 10f) / 3f);
                        float backW = Mathf.Min(119f, (inner - 10f) / 3f);
                        if (item.Id >= 0 && ShopArrowButton(new Rect(row.x, row.y, footW, row.height), true)) clicked = item.Id;
                        if (item.SecondId >= 0 && ShopArrowButton(new Rect(row.x + footW + 5f, row.y, footW, row.height), false)) clicked = item.SecondId;
                        if (item.BackId >= 0 && ShopBackButton(new Rect(row.xMax - backW, row.y, backW, row.height))) clicked = item.BackId;
                        break;
                }
            }
            return clicked;
        }

        private static float FlexColumnWidth(float inner) => (inner - 4f) * .5f - 8f;

        private static float FlexTextWidth(in FlexItem item, float inner) =>
            inner - (item.Icon && item.Kind == FlexKind.Text ? FlexIcon + 10f : item.Icon ? 30f : 0f) - (item.Cursed != null ? 19f : 0f);

        private float FlexSpacing(int index) =>
            index > 0 && _flex[index].Kind == FlexKind.Button && _flex[index - 1].Kind == FlexKind.Button ? FlexRowGap : FlexGap;

        private bool FlexDrawButton(Rect rect, string label, bool selected = false) =>
            DrawInventoryButton(rect, label, selected, FlexButtonStyle(rect, label), fitText: false);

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
