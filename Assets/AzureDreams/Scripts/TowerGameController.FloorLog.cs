using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const int MaxFloorLogEntries = 50;
        private readonly List<string> _floorMessageHistory = new();
        private readonly float[] _floorLogRowHeights = new float[MaxFloorLogEntries];
        private int _floorLogFloor = int.MinValue;
        private Vector2 _floorLogScroll;
        private bool _floorLogScrollToBottom;
        private bool _townInteractHintShown;
        private float _townInteractHintUntil;

        private void RecordFloorMessage(string text)
        {
            if (_area != Area.Tower || string.IsNullOrWhiteSpace(text)) return;
            if (_floor != _floorLogFloor)
            {
                _floorMessageHistory.Clear();
                _floorLogFloor = _floor;
            }
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line)) continue;
                if (_floorMessageHistory.Count > 0 && _floorMessageHistory[_floorMessageHistory.Count - 1] == line)
                    continue;
                _floorMessageHistory.Add(line);
            }
            if (_floorMessageHistory.Count > MaxFloorLogEntries)
                _floorMessageHistory.RemoveRange(0, _floorMessageHistory.Count - MaxFloorLogEntries);
        }

        private void OpenFloorMessageHistory()
        {
            if (_area == Area.Tower && _floor != _floorLogFloor)
            {
                _floorMessageHistory.Clear();
                _floorLogFloor = _floor;
            }
            _inventoryMenu = InventoryMenu.Messages;
            _floorLogScrollToBottom = true;
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void HandleFloorMessageHistoryInput(int vertical)
        {
            if (vertical != 0)
                _floorLogScroll.y = Mathf.Max(0f, _floorLogScroll.y + vertical * 30f);
            if (_interact?.WasPressedThisFrame() == true)
                BackInventoryMenu();
        }

        private void DrawFloorMessageHistory(float width, float height)
        {
            float panelWidth = Mathf.Min(640f, width - 36f);
            float panelHeight = Mathf.Min(460f, height - 48f);
            var panel = new Rect((width - panelWidth) * 0.5f, (height - panelHeight) * 0.5f, panelWidth, panelHeight);
            DrawDialogueFrame(panel, pageCorner: false);

            const float inset = 14f;
            float innerWidth = panel.width - inset * 2f;
            var heading = InventoryFitStyle(_bodyStyle, Mathf.Max(MinTextSize, _bodyStyle.fontSize), false);
            var lineStyle = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), true);
            DrawHudText(new Rect(panel.x + inset, panel.y + 10f, innerWidth, 30f),
                T("Floor Messages", "Mensagens do andar") + $" ({_floorMessageHistory.Count}/{MaxFloorLogEntries})", heading, dialogue: true);

            float footerHeight = 36f;
            var viewport = new Rect(panel.x + inset, panel.y + 44f, innerWidth,
                Mathf.Max(60f, panel.height - 44f - footerHeight - 18f));

            if (_floorMessageHistory.Count == 0)
            {
                DrawHudText(viewport, T("No messages on this floor yet.", "Nenhuma mensagem neste andar ainda."),
                    lineStyle, dialogue: true);
            }
            else
            {
                float totalHeight = 0f;
                int count = Mathf.Min(_floorMessageHistory.Count, _floorLogRowHeights.Length);
                for (int i = 0; i < count; i++)
                {
                    float h = Mathf.Max(26f, CachedTextHeight(lineStyle, _floorMessageHistory[i], viewport.width - 14f) + 6f);
                    _floorLogRowHeights[i] = h;
                    totalHeight += h;
                }
                if (_floorLogScrollToBottom)
                {
                    _floorLogScroll.y = Mathf.Max(0f, totalHeight - viewport.height);
                    _floorLogScrollToBottom = false;
                }
                BeginHudForm(viewport, _floorLogScroll.y, totalHeight);
                for (int i = 0; i < count; i++)
                {
                    if (!HudFormRow(_floorLogRowHeights[i], out var row, gap: 0f)) continue;
                    if (Event.current.type == EventType.Repaint && (i & 1) == 0)
                        DrawHudFill(row, new Color(0.14f, 0.22f, 0.44f, 0.16f));
                    DrawHudText(new Rect(row.x + 4f, row.y, row.width - 8f, row.height), _floorMessageHistory[i], lineStyle, dialogue: true);
                }
                _floorLogScroll.y = EndHudForm(out _, 28f, preferStick: true, allowStick: true);
            }

            var backRect = new Rect(panel.x + inset, panel.yMax - footerHeight - 10f, innerWidth, footerHeight);
            if (DrawInventoryButton(backRect, WithCancelHint("Back", "Voltar"), selected: true))
                BackInventoryMenu();
        }

        private void DrawTownInteractHint(float width, float height)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_area != Area.Town || _interior != null || _arcadePhase != ArcadePhase.Closed || _raceScreen != RaceScreen.Closed)
                return;
            if (_mobileControls && !_usingGamepad) return;
            if (!_townInteractHintShown && !_activeTownNpc && !_storySpeaker && !KewneMeetingSpeaking && !_townObjectDialogueOpen)
            {
                _townInteractHintShown = true;
                _townInteractHintUntil = Time.unscaledTime + 4.5f;
            }
            float left = _townInteractHintUntil - Time.unscaledTime;
            if (left <= 0f) return;
            float alpha = Mathf.Clamp01(left / 0.8f);
            string text = T($"{InteractKey} to interact", $"{InteractKey} para interagir");
            var style = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), false);
            float boxWidth = Mathf.Clamp(CachedTextSize(style, text).x + 28f, 130f, width - 24f);
            float boxHeight = 34f;
            var box = new Rect(width - boxWidth - 16f, height - boxHeight - 16f, boxWidth, boxHeight);
            var prev = GUI.color;
            GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * alpha);
            DrawHudFill(box, new Color(0.05f, 0.08f, 0.16f, 0.86f));
            DrawHudBorder(box, new Color(0.76f, 0.61f, 0.32f, 0.72f), 1f);
            DrawHudText(new Rect(box.x + 12f, box.y + 4f, box.width - 24f, box.height - 8f), text, style, dialogue: true);
            GUI.color = prev;
        }
    }
}
