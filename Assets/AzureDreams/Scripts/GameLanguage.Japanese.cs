using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Japanese. JapaneseRetail.json holds the official text of the Japanese disc and wins; JapaneseMenu.json holds
    /// what was written for the remake. Both are keyed by the English text, like the other catalogs.
    /// </summary>
    internal static partial class GameLanguage
    {
        private const string Japanese = "ja";
        private const string NoLineStart = "、。，．・：；？！ー）］」』】〉》〕｝”’…‥ぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ々♥·～,.!?)]";
        private const string NoLineEnd = "（［「『【〈《〔｛“‘([";

        internal static bool IsJapanese => CurrentCode == Japanese;

        /// <summary>For an English word the catalogs already use with another meaning (Poison: the spell and the trap).</summary>
        internal static string Sense(string en, string ptBr, string ja, string zh = null, string it = null, string ru = null) =>
            CurrentCode switch { Japanese => ja, Chinese => zh, Italian => it, Russian => ru, _ => null } ?? Text(en, ptBr);

        private static readonly KanjiCatalog JapaneseTexts = new("Localization/JapaneseMenu", "Localization/JapaneseRetail");

        [Serializable] private sealed class KanjiFile { public KanjiEntry[] entries; }
        [Serializable] private sealed class KanjiEntry { public string en, ja, zh, it, ru; }

        /// <summary>English → Japanese, Chinese, Italian or Russian. Later files win over earlier ones.</summary>
        private sealed class KanjiCatalog
        {
            private readonly string[] _resources;
            private readonly Dictionary<string, string> _resolved = new(StringComparer.Ordinal);
            private Dictionary<string, string> _texts;
            private HashSet<string> _values;
            private List<SpanishTemplate> _templates;

            internal KanjiCatalog(params string[] resources) => _resources = resources;

            internal void Reset()
            {
                _texts = null;
                _values = null;
                _templates = null;
                _resolved.Clear();
            }

            internal void Load()
            {
                if (_texts != null) return;
                _texts = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string resource in _resources)
                {
                    var asset = AssetMode.Load<TextAsset>(resource);
                    var entries = asset ? JsonUtility.FromJson<KanjiFile>(asset.text)?.entries : null;
                    if (entries == null) continue;
                    foreach (var entry in entries)
                    {
                        string text = First(First(entry.ja, entry.zh), First(entry.it, entry.ru));
                        if (!string.IsNullOrEmpty(entry.en) && !string.IsNullOrEmpty(text)) _texts[entry.en] = text;
                    }
                }
                _values = new HashSet<string>(_texts.Values, StringComparer.Ordinal);
                _templates = new List<SpanishTemplate>();
                foreach (var entry in _texts) AddSpanishTemplate(_templates, entry.Key, entry.Value);
                _templates.Sort(CompareSpanishTemplates);
            }

            private static string First(string a, string b) => string.IsNullOrEmpty(a) ? b : a;

            internal string Text(string source)
            {
                if (string.IsNullOrEmpty(source)) return source;
                Load();
                if (_texts.TryGetValue(source, out string exact)) return exact;
                if (_resolved.TryGetValue(source, out string cached)) return cached;
                // Text drawn twice arrives already translated; no template may touch it again.
                string translated = _values.Contains(source) || (HasKanji(source) || HasCyrillic(source)) && !HasLatin(source)
                    ? source
                    : Fill(source) ?? source;
                if (_resolved.Count >= 4094) _resolved.Clear();
                _resolved[source] = translated;
                _resolved.TryAdd(translated, translated);
                return translated;
            }

            private string Fill(string source)
            {
                foreach (var template in _templates)
                {
                    if (template.Prefix.Length != 0 && !source.StartsWith(template.Prefix, StringComparison.Ordinal)) continue;
                    var match = template.Pattern.Match(source);
                    if (!match.Success) continue;
                    return SpanishPlaceholder.Replace(template.Translation, placeholder =>
                    {
                        // Names put into a sentence (monsters, items) often arrive in English.
                        string value = match.Groups["p" + placeholder.Groups["key"].Value].Value;
                        return _texts.TryGetValue(value, out string known) ? known : value;
                    });
                }
                return null;
            }
        }

        private static bool HasKanji(string text)
        {
            foreach (char c in text)
                if (c is >= '\u3040' and <= '\u30ff' or >= '\u4e00' and <= '\u9fff') return true;
            return false;
        }

        private static bool HasCyrillic(string text)
        {
            foreach (char c in text)
                if (c is >= '\u0400' and <= '\u04ff') return true;
            return false;
        }

        private static bool HasLatin(string text)
        {
            foreach (char c in text)
                if (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z') return true;
            return false;
        }

        /// <summary>
        /// Where a line without spaces may end, at or before <paramref name="take"/>: not inside a colored span,
        /// not before closing punctuation or small kana, not after an opening bracket, not inside a Latin word.
        /// </summary>
        internal static int LineBreak(string text, int take)
        {
            if (take >= text.Length || !HasKanji(text)) return take;
            for (int at = take; at > Mathf.Max(0, take - 12); at--)
            {
                if (NoLineStart.IndexOf(text[at]) >= 0 || NoLineEnd.IndexOf(text[at - 1]) >= 0) continue;
                if (IsLatin(text[at]) && IsLatin(text[at - 1]) || SplitsTag(text, at)) continue;
                return at;
            }
            while (take > 1 && SplitsTag(text, take)) take--;
            return take;
        }

        private static bool IsLatin(char c) => c < 128 && char.IsLetterOrDigit(c);

        private static bool SplitsTag(string text, int at)
        {
            int open = text.LastIndexOf("<color", at - 1, StringComparison.Ordinal);
            if (open < 0) return false;
            int close = text.IndexOf("</color>", open, StringComparison.Ordinal);
            return close >= 0 && at < close + 8;
        }
    }
}
