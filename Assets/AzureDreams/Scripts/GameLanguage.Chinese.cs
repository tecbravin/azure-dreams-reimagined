using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Simplified Chinese. There is no official Chinese version: Chinese.json was written for the remake. The template
    /// and line breaking rules are the ones of the Japanese file.
    /// </summary>
    internal static partial class GameLanguage
    {
        private const string Chinese = "zh-CN";
        private const string ChineseFont = "Azure Sans SC";
        private static readonly string[] Faces =
            { "UI/OpenDyslexic-Regular", "UI/OpenDyslexic-Bold", "UI/OpenDyslexic-Italic", "UI/OpenDyslexic-BoldItalic" };
        private static readonly KanjiCatalog ChineseTexts = new("Localization/Chinese");
        private static bool _chineseFirst;

        internal static bool IsChinese => CurrentCode == Chinese;

        /// <summary>
        /// Japanese and Chinese draw many characters differently under the same code. Both fallback fonts are referenced
        /// by every OpenDyslexic face, and the order of the names decides which one is asked first.
        /// </summary>
        private static void OrderFallbackFonts()
        {
            // The Editor keeps the order of the last session on the imported font.
            if (_chineseFirst == IsChinese && !Application.isEditor) return;
            _chineseFirst = IsChinese;
            foreach (string face in Faces)
            {
                var font = Resources.Load<Font>(face);
                var names = font ? font.fontNames : null;
                int at = names == null ? -1 : Array.IndexOf(names, ChineseFont);
                int wanted = _chineseFirst ? 1 : names?.Length - 1 ?? 0;
                if (at < 1 || at == wanted) continue;
                (names[at], names[wanted]) = (names[wanted], names[at]);
                font.fontNames = names;
            }
        }
    }
}
