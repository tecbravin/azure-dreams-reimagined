using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    internal static partial class GameLanguage
    {
        private const string Preference = "ad_language";
        private const string English = "en";
        private const string BrazilianPortuguese = "pt-BR";
        private const string Spanish = "es";
        private const string German = "de";
        private const string French = "fr";
        private const string CatalogResourcePath = "Localization/EuropeanMenu";
        private const string OfficialCatalogResourcePath = "Localization/EuropeanPAL";
        private static readonly string[] Codes = { English, BrazilianPortuguese, Spanish, German, French, Italian, Russian, Japanese, Chinese };
        private static readonly string[] Names = { "English", "Português (Brasil)", "Español", "Deutsch", "Français", "Italiano", "Русский", "日本語", "简体中文" };

        [Serializable]
        private sealed class Catalog
        {
            public Entry[] entries;
        }

        [Serializable]
        private sealed class Entry
        {
            public string en;
            public string de;
            public string fr;
        }

        private static string _selectedCode;
        private static bool _catalogLoaded;
        private static Dictionary<string, Entry> _catalog;
        private static HashSet<string> _germanValues, _frenchValues;
        // Entries with numbered slots ({0}, {1}) match text whose values were already filled in.
        private static List<SpanishTemplate> _germanTemplates, _frenchTemplates;
        private static readonly Dictionary<(string Code, string Text), string> EuropeanResolved = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSelection()
        {
            ResetSpanish();
            JapaneseTexts.Reset();
            ChineseTexts.Reset();
            ItalianTexts.Reset();
            RussianTexts.Reset();
            _chineseFirst = false;
            _selectedCode = null;
            _catalogLoaded = false;
            _catalog = null;
            _germanTemplates = _frenchTemplates = null; EuropeanResolved.Clear();
            _germanValues = _frenchValues = null;
        }

        private static string Normalize(string code) => code switch
        {
            BrazilianPortuguese => BrazilianPortuguese,
            Spanish => Spanish,
            German => German,
            French => French,
            Italian => Italian,
            Russian => Russian,
            Japanese => Japanese,
            Chinese => Chinese,
            _ => English
        };

        private static int IndexOf(string code)
        {
            for (int i = 0; i < Codes.Length; i++)
                if (Codes[i] == code) return i;
            return 0;
        }

        internal static string CurrentCode => _selectedCode ??= Normalize(PlayerPrefs.GetString(Preference, English));
        internal static int CurrentIndex => IndexOf(CurrentCode);
        internal static string DisplayName => Names[CurrentIndex];

        // Legacy callers still use this flag for the existing Brazilian Portuguese dialogue data.
        internal static bool Portuguese => CurrentCode == BrazilianPortuguese;

        internal static void Initialize()
        {
            string code = CurrentCode;
            SyncBrowserLanguage(code);
            if (code == Spanish) EnsureSpanishLoaded();
            WholeCatalog(code)?.Load();
            OrderFallbackFonts();
            if (code == German || code == French) EnsureCatalogLoaded();
        }

        // Existing call sites provide English and Brazilian Portuguese strings. German and French
        // use the English text as a stable catalog key and fall back to it when not translated.
        internal static string Text(string en, string ptBr)
        {
            string code = CurrentCode;
            if (code == Spanish) return SpanishText(en);
            if (code == BrazilianPortuguese) return !string.IsNullOrEmpty(ptBr) ? ptBr : en;
            var whole = WholeCatalog(code);
            if (whole != null) return whole.Text(en);
            if ((code == German || code == French) && TryGetTranslation(en, code, out string translated))
                return translated;
            return en;
        }

        internal static void Select(string code, bool save = true)
        {
            _selectedCode = Normalize(code);
            if (_selectedCode == Spanish) EnsureSpanishLoaded();
            WholeCatalog(_selectedCode)?.Load();
            OrderFallbackFonts();
            if (_selectedCode == German || _selectedCode == French) EnsureCatalogLoaded();
            if (!save) return;
            PlayerPrefs.SetString(Preference, _selectedCode);
            PlayerPrefs.Save();
            SyncBrowserLanguage(_selectedCode);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void Azure_SetGameLanguage(string code);
#endif
        private static void SyncBrowserLanguage(string code)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Azure_SetGameLanguage(code);
#endif
        }

        internal static void Cycle(int direction, bool save = true)
        {
            if (direction == 0) return;
            int next = (CurrentIndex + direction) % Codes.Length;
            if (next < 0) next += Codes.Length;
            Select(Codes[next], save);
        }

        private static bool TryGetTranslation(string key, string code, out string translated)
        {
            translated = null;
            if (string.IsNullOrEmpty(key)) return false;
            EnsureCatalogLoaded();
            if (_catalog == null) return false;
            if (!_catalog.TryGetValue(key, out Entry entry)) return TryEuropeanTemplate(key, code, out translated);
            translated = code == German ? entry.de : entry.fr;
            return !string.IsNullOrEmpty(translated);
        }

        private static bool TryEuropeanTemplate(string key, string code, out string translated)
        {
            if (!EuropeanResolved.TryGetValue((code, key), out translated))
            {
                translated = TranslateSpanishTemplate(key, code == German ? _germanTemplates : _frenchTemplates);
                if (EuropeanResolved.Count >= 2048) EuropeanResolved.Clear();
                EuropeanResolved[(code, key)] = translated; // null is remembered too: most misses are drawn every frame
                // The result may be localized again while drawing; it must come back unchanged.
                if (translated != null) EuropeanResolved[(code, translated)] = translated;
            }
            return translated != null;
        }

        private static void EnsureCatalogLoaded()
        {
            if (_catalogLoaded) return;
            _catalogLoaded = true;
            var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
            AddEuropeanCatalog(entries, CatalogResourcePath);
            // Verified retail text takes precedence over translations authored for
            // the remake. Missing retail keys continue using the menu catalog.
            AddEuropeanCatalog(entries, OfficialCatalogResourcePath);
            _catalog = entries;
            _germanValues = new HashSet<string>(StringComparer.Ordinal);
            _frenchValues = new HashSet<string>(StringComparer.Ordinal);
            _germanTemplates = new List<SpanishTemplate>();
            _frenchTemplates = new List<SpanishTemplate>();
            foreach (Entry entry in entries.Values)
            {
                if (!string.IsNullOrEmpty(entry.de)) _germanValues.Add(entry.de);
                if (!string.IsNullOrEmpty(entry.fr)) _frenchValues.Add(entry.fr);
                if (entry.en.IndexOf("{0}", StringComparison.Ordinal) < 0) continue;
                if (!string.IsNullOrEmpty(entry.de)) AddSpanishTemplate(_germanTemplates, entry.en, entry.de);
                if (!string.IsNullOrEmpty(entry.fr)) AddSpanishTemplate(_frenchTemplates, entry.en, entry.fr);
            }
            _germanTemplates.Sort(CompareSpanishTemplates);
            _frenchTemplates.Sort(CompareSpanishTemplates);
        }

        private static void AddEuropeanCatalog(Dictionary<string, Entry> entries, string resource)
        {
            TextAsset asset = AssetMode.Load<TextAsset>(resource);
            if (asset == null) return;
            Catalog parsed = JsonUtility.FromJson<Catalog>(asset.text);
            if (parsed?.entries == null) return;
            foreach (Entry entry in parsed.entries)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.en)) entries[entry.en] = entry;
            }
        }
    }
}
