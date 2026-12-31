using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AzureDreamsReimagined
{
    internal static partial class GameLanguage
    {
        [Serializable] private sealed class SpanishCatalog { public SpanishEntry[] entries; }
        [Serializable] private sealed class SpanishEntry { public string en, es, formal; }
        /// <summary>
        /// A catalog text with slots. Its literals must all be in a matching text, so comparing them first rejects nearly
        /// every template without running (or even building) its pattern: a new HP number used to run hundreds of them.
        /// </summary>
        private sealed class SpanishTemplate
        {
            public string Source, Translation, Prefix, Suffix, Longest;
            public int LiteralLength;
            private Regex _pattern;

            public Match Match(string text)
            {
                if (text.Length < LiteralLength || !text.StartsWith(Prefix, StringComparison.Ordinal) ||
                    !text.EndsWith(Suffix, StringComparison.Ordinal) ||
                    text.IndexOf(Longest, StringComparison.Ordinal) < 0) return null;
                var match = (_pattern ??= SpanishPattern(Source)).Match(text);
                return match.Success ? match : null;
            }
        }
        private static Dictionary<string, string> _spanish, _spanishFormal;
        private static HashSet<string> _spanishValues;
        private static readonly Dictionary<string, string> SpanishResolved = new(StringComparer.Ordinal);
        private static List<SpanishTemplate> _spanishTemplates, _spanishFormalTemplates;
        private static readonly Dictionary<string, string> SpanishFormalResolved = new(StringComparer.Ordinal);
        private static bool _spanishLoaded;
        private static readonly Regex SpanishPlaceholder = new(@"\{(?<key>\d+|name)(?:[^{}]*)\}", RegexOptions.CultureInvariant);

        private static void ResetSpanish()
        {
            _spanishLoaded = false; _spanish = _spanishFormal = null;
            _spanishValues = null;
            _spanishTemplates = _spanishFormalTemplates = null; SpanishResolved.Clear(); SpanishFormalResolved.Clear();
        }

        internal static string Localize(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string code = CurrentCode;
            if ((code == English || code == BrazilianPortuguese) && !Narration.Listening) return text;
            if (code == Spanish)
            {
                EnsureSpanishLoaded();
                if (text != null && _spanishValues != null && _spanishValues.Contains(text)) return text;
            }
            if (code == German || code == French)
            {
                EnsureCatalogLoaded();
                // Rendering may receive a string already translated by T().
                // German "Gift" (poison), for example, must not become a present.
                var values = code == German ? _germanValues : _frenchValues;
                if (text != null && values != null && values.Contains(text)) return text;
            }
            return Text(text, null);
        }

        internal static string Dialogue(string speaker, string en, string ptBr = null)
        {
            string shown = Worded(speaker, en, ptBr);
            if (!Narration.Listening) return shown;
            Narration.Heard(en, shown);
            Narration.Reworded(en, shown);
            return shown;
        }

        private static string Worded(string speaker, string en, string ptBr)
        {
            if (CurrentCode != Spanish)
                return CurrentCode is German or French ? Localize(en) : Text(en, ptBr);
            EnsureSpanishLoaded();
            if (IsFormalSpanishSpeaker(speaker) && _spanishFormal != null && en != null)
            {
                if (_spanishFormal.TryGetValue(en, out string formal)) return formal;
                if (SpanishFormalResolved.TryGetValue(en, out formal)) return formal;
                formal = TranslateSpanishTemplate(en, _spanishFormalTemplates) ?? Localize(en);
                if (SpanishFormalResolved.Count >= 1024) SpanishFormalResolved.Clear();
                SpanishFormalResolved[en] = formal;
                return formal;
            }
            return Localize(en);
        }

        private static bool IsFormalSpanishSpeaker(string speaker) =>
            string.Equals(speaker, "Ghosh", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(speaker, "Dr. Hal", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(speaker, "Hal", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(speaker, "Dr Hal", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(speaker, "Dr.Hal", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(speaker, "Jorda", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(speaker, "Beldo", StringComparison.OrdinalIgnoreCase);

        private static string SpanishText(string source)
        {
            if (string.IsNullOrEmpty(source)) return source;
            EnsureSpanishLoaded();
            if (_spanish == null) return source;
            if (_spanish.TryGetValue(source, out string exact)) return exact;
            if (SpanishResolved.TryGetValue(source, out string cached)) return cached;
            string translated = TranslateSpanishTemplate(source, _spanishTemplates) ?? source;
            if (SpanishResolved.Count >= 4094) SpanishResolved.Clear();
            SpanishResolved[source] = translated;
            if (!SpanishResolved.ContainsKey(translated)) SpanishResolved[translated] = translated;
            return translated;
        }

        private static string TranslateSpanishTemplate(string source, List<SpanishTemplate> templates)
        {
            foreach (var template in templates)
            {
                var match = template.Match(source);
                if (match == null) continue;
                return SpanishPlaceholder.Replace(template.Translation, placeholder =>
                    match.Groups["p" + placeholder.Groups["key"].Value].Value);
            }
            return null;
        }

        private static void AddSpanishTemplate(List<SpanishTemplate> templates, string source, string translated)
        {
            var slots = SpanishPlaceholder.Matches(source);
            if (slots.Count == 0 || source.Length <= slots[0].Length) return;
            int position = 0, literalLength = source.Length;
            string longest = string.Empty;
            foreach (Match slot in slots)
            {
                if (slot.Index - position > longest.Length) longest = source.Substring(position, slot.Index - position);
                position = slot.Index + slot.Length;
                literalLength -= slot.Length;
            }
            string suffix = source.Substring(position);
            if (suffix.Length > longest.Length) longest = suffix;
            templates.Add(new SpanishTemplate {
                Source = source, Translation = translated, Prefix = source.Substring(0, slots[0].Index), Suffix = suffix,
                Longest = longest, LiteralLength = literalLength });
        }

        private static Regex SpanishPattern(string source)
        {
            var pattern = new StringBuilder(@"\A"); int position = 0;
            foreach (Match slot in SpanishPlaceholder.Matches(source))
            {
                pattern.Append(Regex.Escape(source.Substring(position, slot.Index - position)));
                pattern.Append("(?<p").Append(slot.Groups["key"].Value).Append(">.*?)");
                position = slot.Index + slot.Length;
            }
            pattern.Append(Regex.Escape(source.Substring(position))).Append(@"\z");
            return new Regex(pattern.ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline);
        }

        private static void EnsureSpanishLoaded()
        {
            if (_spanishLoaded) return;
            _spanishLoaded = true;
            var asset = AssetMode.Load<TextAsset>("Localization/Spanish");
            if (!asset) return;
            var catalog = JsonUtility.FromJson<SpanishCatalog>(asset.text);
            _spanish = new Dictionary<string, string>(StringComparer.Ordinal);
            _spanishFormal = new Dictionary<string, string>(StringComparer.Ordinal);
            _spanishValues = new HashSet<string>(StringComparer.Ordinal);
            _spanishTemplates = new List<SpanishTemplate>();
            _spanishFormalTemplates = new List<SpanishTemplate>();
            if (catalog?.entries == null) return;
            foreach (var entry in catalog.entries)
            {
                if (string.IsNullOrEmpty(entry.en) || string.IsNullOrEmpty(entry.es)) continue;
                _spanish[entry.en] = entry.es;
                _spanishValues.Add(entry.es);
                if (!string.IsNullOrEmpty(entry.formal))
                {
                    _spanishFormal[entry.en] = entry.formal; _spanishFormal[entry.es] = entry.formal;
                    _spanishValues.Add(entry.formal);
                    AddSpanishTemplate(_spanishFormalTemplates, entry.en, entry.formal);
                    AddSpanishTemplate(_spanishFormalTemplates, entry.es, entry.formal);
                }
                AddSpanishTemplate(_spanishTemplates, entry.en, entry.es);
            }
            _spanishFormalTemplates.Sort(CompareSpanishTemplates);
            _spanishTemplates.Sort(CompareSpanishTemplates);
        }

        private static int CompareSpanishTemplates(SpanishTemplate a, SpanishTemplate b)
        {
            int prefix = b.Prefix.Length.CompareTo(a.Prefix.Length);
            return prefix != 0 ? prefix : b.LiteralLength.CompareTo(a.LiteralLength);
        }
    }
}
