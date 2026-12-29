using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        /// <summary>
        /// The one bottom dialogue box every speaking scene shares: same left edge, width, baseline and
        /// minimum height, growing upward only when the content really needs more room.
        /// </summary>
        private static Rect StandardDialogueRect(float width, float height, float contentHeight = 0f)
        {
            float boxHeight = Mathf.Max(height * 0.23f, contentHeight);
            return new Rect(width * 0.065f, height * 0.96f - boxHeight, width * 0.87f, boxHeight);
        }

        private void DrawSpeakerWindow(Rect dialogue, string speaker)
        {
            NoteNarrationSpeaker(speaker);
            if (string.IsNullOrWhiteSpace(speaker)) return; // Narration has no speaker.
            var measured = CachedTextSize(_bodyStyle, speaker);
            var window = WindowDesignSystem.SpeakerWindow(dialogue, measured);
            DrawDialogueFrame(window, pageCorner: false);
            DrawInventoryFittedText(new Rect(window.x + WindowDesignSystem.Padding,
                window.y + 4f, window.width - WindowDesignSystem.Padding * 2f, window.height - 8f), speaker, _bodyStyle);
        }

        private static void DrawWindowPageCorner(Rect window)
        {
            if (Event.current.type != EventType.Repaint || window.width < 64f || window.height < 48f) return;
            if (!_pageCornerIcon) _pageCornerIcon = BuildPageCornerIcon();
            GUI.DrawTexture(WindowDesignSystem.PageCorner(window), _pageCornerIcon, ScaleMode.ScaleToFit, true);
        }
    }
}
