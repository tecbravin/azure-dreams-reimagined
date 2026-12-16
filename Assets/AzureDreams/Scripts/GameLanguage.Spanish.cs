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
        private sealed class SpanishTemplate { public Regex Pattern; public string Translation; public string Prefix; public int LiteralLength; }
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
            string code = CurrentCode;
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
                if (template.Prefix.Length != 0 && !source.StartsWith(template.Prefix, StringComparison.Ordinal)) continue;
                var match = template.Pattern.Match(source);
                if (!match.Success) continue;
                return SpanishPlaceholder.Replace(template.Translation, placeholder =>
                    match.Groups["p" + placeholder.Groups["key"].Value].Value);
            }
            return null;
        }

        private static void AddSpanishTemplate(List<SpanishTemplate> templates, string source, string translated)
        {
            var slots = SpanishPlaceholder.Matches(source);
            if (slots.Count == 0 || source.Length <= slots[0].Length) return;
            var pattern = new StringBuilder(@"\A"); int position = 0, literalLength = source.Length;
            foreach (Match slot in slots)
            {
                pattern.Append(Regex.Escape(source.Substring(position, slot.Index - position)));
                pattern.Append("(?<p").Append(slot.Groups["key"].Value).Append(">.*?)");
                position = slot.Index + slot.Length;
                literalLength -= slot.Length;
            }
            pattern.Append(Regex.Escape(source.Substring(position))).Append(@"\z");
            templates.Add(new SpanishTemplate {
                Pattern = new Regex(pattern.ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline),
                Translation = translated, Prefix = source.Substring(0, slots[0].Index), LiteralLength = literalLength });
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
