using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private void DrawStreamFailureNotice(float width)
        {
            if (!StreamedTextures.HasFailures || _messageStyle == null) return;
            const float padding = 12f;
            const float gap = 12f;
            float noticeWidth = Mathf.Min(440f, width - 24f);
            float textWidth = noticeWidth - padding * 2f;
            string message = T("Some HD art failed to load.", "Falha ao carregar algumas artes HD.");
            string retry = T("Retry download", "Tentar baixar novamente");
            var textStyle = InventoryFitStyle(_messageStyle, MinTextSize, true);
            float messageHeight = Mathf.Max(44f, CachedTextHeight(textStyle, message, textWidth) + 12f);
            float buttonHeight = Mathf.Max(44f, CachedTextHeight(textStyle, retry, textWidth - 10f) + 16f);
            var panel = new Rect((width - noticeWidth) * .5f, 8f, noticeWidth,
                padding * 2f + messageHeight + gap + buttonHeight);
            DrawDialogueFrame(panel, pageCorner: false);
            if (Event.current.type == EventType.Repaint)
                DrawHudBorder(panel, new Color(0.92f, 0.34f, 0.30f, 0.85f), 1.5f);
            var content = WindowDesignSystem.Content(panel);
            DrawHudText(new Rect(content.x, content.y, content.width, messageHeight), message, textStyle);
            var button = new Rect(content.x, content.y + messageHeight + gap, content.width, buttonHeight);
            if (DrawInventoryButton(button, retry, selected: true, textStyle: textStyle, fitText: false))
            {
                StreamedTextures.RetryFailedWanted();
                PlayRetailSound(RetailSfx.Confirm);
            }
        }
    }
}
