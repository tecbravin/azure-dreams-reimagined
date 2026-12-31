using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Jorda's visit never shows more than three lines at once (owner, 2026-12-24). The pages are cut from the
    /// text as it is measured on screen, so every language, font size and button name gets its own cut.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int BlessingMaxLines = 3;
        private int _blessingPart, _blessingPartLine = -1;
        private string _blessingPartText;
        private float _blessingPartWidth;
        private int _blessingPartFont;
        private List<string> _blessingParts;

        /// <summary>The page of this line to draw; also remembers how many there are.</summary>
        private string BlessingPart(string body, float width)
        {
            if (_blessingPartLine != _prologueLine)
            {
                _blessingPartLine = _prologueLine;
                _blessingPart = 0;
                _blessingParts = null;
            }
            if (_blessingParts == null || _blessingPartText != body || !Mathf.Approximately(_blessingPartWidth, width) ||
                _blessingPartFont != _dialogueTextStyle.fontSize)
            {
                _blessingPartText = body;
                _blessingPartWidth = width;
                _blessingPartFont = _dialogueTextStyle.fontSize;
                _blessingParts = SplitDialogue(body, _dialogueTextStyle, width, BlessingMaxLines);
                _blessingPart = Mathf.Min(_blessingPart, _blessingParts.Count - 1);
            }
            return _blessingParts[_blessingPart];
        }

        private bool BlessingHasMoreParts => _prologue == Prologue.Blessing && _blessingPartLine == _prologueLine &&
            _blessingParts != null && _blessingPart + 1 < _blessingParts.Count;

        private bool NextBlessingPart()
        {
            if (!BlessingHasMoreParts) return false;
            _blessingPart++;
            _prologueChoice = 0;
            return true;
        }

        private static readonly GUIContent SplitDialogueContent = new();
        private static readonly string[] SplitDialogueSamples = { "A", "A\nA", "A\nA\nA", "A\nA\nA\nA", "A\nA\nA\nA\nA" };

        /// <summary>Cuts at paragraphs, then at the end of a sentence, then at a comma, and only then between words.</summary>
        private static List<string> SplitDialogue(string text, GUIStyle style, float width, int maxLines)
        {
            var pages = new List<string>();
            int sampleIndex = Mathf.Clamp(maxLines - 1, 0, SplitDialogueSamples.Length - 1);
            SplitDialogueContent.text = maxLines <= SplitDialogueSamples.Length
                ? SplitDialogueSamples[sampleIndex]
                : "A" + new string('\n', maxLines - 1).Replace("\n", "\nA");
            float limit = style.CalcHeight(SplitDialogueContent, width) + .5f;
            bool Fits(string part)
            {
                SplitDialogueContent.text = part;
                return style.CalcHeight(SplitDialogueContent, width) <= limit;
            }
            foreach (string paragraph in text.Split("\n\n"))
            {
                string rest = paragraph.Trim();
                while (rest.Length > 0)
                {
                    if (Fits(rest)) { pages.Add(rest); break; }
                    int sentence = 0, clause = 0, word = 0, depth = 0;
                    for (int i = 0; i < rest.Length; i++)
                    {
                        char c = rest[i];
                        if (c == '[') depth++;
                        else if (c == ']') depth = Mathf.Max(0, depth - 1);
                        if (depth > 0 || i == 0) continue; // a button name stays whole
                        // Japanese and Chinese have no spaces: they are cut after its own punctuation.
                        bool stop = rest[i - 1] is '。' or '！' or '？' or '、' or '，' or '；' && "。！？、，；」）”】".IndexOf(c) < 0;
                        if (!char.IsWhiteSpace(c) && !stop) continue;
                        if (!Fits(rest[..i] + "...")) break;
                        word = i;
                        if (rest[i - 1] is '.' or '!' or '?' or '…' or '。' or '！' or '？') sentence = i;
                        else if (rest[i - 1] is ',' or ';' or ':' or '、' or '，' or '；') clause = i;
                    }
                    int cut = sentence > 0 ? sentence : clause > word * .4f ? clause : word;
                    if (cut <= 0) { pages.Add(rest); break; }
                    pages.Add(rest[..cut].TrimEnd() + (cut == sentence || cut == clause ? "" : "..."));
                    rest = rest[cut..].TrimStart();
                }
            }
            if (pages.Count == 0) pages.Add(text);
            return pages;
        }
    }
}
