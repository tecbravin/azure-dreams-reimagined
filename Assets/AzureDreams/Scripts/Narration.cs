using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Which Japanese recording belongs to a line on screen (Tools/build_japanese_narration.py). The index is keyed by the
    /// English line; <see cref="GameLanguage.Text"/> reports every text it hands out, so the line is found again in any
    /// language, also when the window shows only a page of it.
    /// </summary>
    internal static class Narration
    {
        [Serializable] internal sealed class Take { public int s; public string[] c; public string k; }
        [Serializable] internal sealed class Line { public string en; public bool check; public Take[] takes; }
        [Serializable] private sealed class Index { public Line[] lines; }

        private const char Slot = '\u0001';
        private const int Kept = 384;
        private static Dictionary<string, Line> _lines;
        private static readonly Dictionary<string, Line> Shown = new(StringComparer.Ordinal);
        private static readonly Queue<string> Order = new();
        private static bool _listening;

        /// <summary>The player's name, so that "Hi, Koh." is recognised as "Hi, {name}."</summary>
        internal static string Hero = string.Empty;

        internal static bool Listening
        {
            get => _listening;
            set
            {
                _listening = value;
                if (value) { Load(); return; }
                Shown.Clear();
                Order.Clear();
            }
        }

        private static void Load()
        {
            if (_lines != null) return;
            var file = AssetMode.Load<TextAsset>("Narration/JapaneseVoices");
            if (!file) return;
            _lines = new Dictionary<string, Line>(StringComparer.Ordinal);
            foreach (var line in JsonUtility.FromJson<Index>(file.text).lines) _lines[Template(line.en)] = line;
        }

        private static string Template(string text)
        {
            int open = text.IndexOf('{');
            if (open < 0) return text;
            var result = new System.Text.StringBuilder(text.Length);
            int at = 0;
            for (; open >= 0; open = text.IndexOf('{', at))
            {
                int close = text.IndexOf('}', open);
                if (close < 0) break;
                result.Append(text, at, open - at).Append(Slot);
                at = close + 1;
            }
            return result.Append(text, at, text.Length - at).ToString();
        }

        private static bool Named(string text) =>
            Hero.Length > 0 && text.IndexOf(Hero, StringComparison.Ordinal) >= 0;

        private static string Key(string text) => Template(Named(text) ? text.Replace(Hero, "{name}") : text);

        internal static Line Find(string english)
        {
            if (_lines == null || string.IsNullOrEmpty(english)) return null;
            if (_lines.TryGetValue(english, out var line)) return line;
            bool open = english.IndexOf('{') >= 0;
            if (!open && !Named(english)) return null;
            if (_lines.TryGetValue(Key(english), out line)) return line;
            return open && _lines.TryGetValue(Template(english), out line) ? line : null;
        }

        /// <summary>A text was handed out in the current language.</summary>
        internal static void Heard(string english, string shown)
        {
            if (Find(english) is { } line) Remember(shown, line);
        }

        /// <summary>A text already handed out got another wording (formal Spanish).</summary>
        internal static void Reworded(string before, string after)
        {
            if (before == null || before == after) return;
            if (Shown.TryGetValue(Key(before), out var line)) Remember(after, line);
        }

        private static void Remember(string shown, Line line)
        {
            if (string.IsNullOrEmpty(shown)) return;
            string key = Key(shown);
            if (Shown.ContainsKey(key)) { Shown[key] = line; return; }
            Shown[key] = line;
            Order.Enqueue(key);
            if (Order.Count > Kept) Shown.Remove(Order.Dequeue());
        }

        /// <summary>The recorded line of a text on screen; <paramref name="later"/> = a page after its beginning.</summary>
        internal static Line OnScreen(string text, out bool later)
        {
            later = false;
            string key = Key(text);
            if (Shown.TryGetValue(key, out var line)) return line;
            if (key.Length < 8) return null;
            foreach (var pair in Shown)
            {
                int at = pair.Key.IndexOf(key, StringComparison.Ordinal);
                if (at < 0) continue;
                line = pair.Value;
                later = at > 0;
                if (!later) break;
            }
            return line;
        }

        // Person numbers of the scripts. Everyday lines are only spoken by the person who recorded them.
        private static readonly Dictionary<int, string> People = new()
        {
            [2] = "Kewne", [3] = "Guy", [4] = "Wreath", [5] = "Weedy", [6] = "Ghosh", [7] = "Selfi", [8] = "Patty", [9] = "Fur",
            [10] = "Mia", [11] = "Nico", [12] = "Vivian", [13] = "Cherrl", [14] = "Pen", [15] = "Fon", [16] = "Barry", [17] = "Beldo",
            [18] = "Okami", [21] = "Silver", [22] = "Jorda", [23] = "Dr. Hal", [24] = "Tonka", [25] = "Hush", [26] = "Nadia",
            [37] = "Chero", [49] = "Bet"
        };

        private static bool Is(string speaker, string name) => speaker == name || speaker == GameLanguage.Text(name, name);

        internal static Take Choose(Line line, string speaker)
        {
            if (line?.takes == null || line.takes.Length == 0) return null;
            if (!line.check) return line.takes[0];
            if (line.takes.Length == 1 && line.takes[0].s <= 1) return line.takes[0]; // the script does not say who
            foreach (var take in line.takes)
                if (People.TryGetValue(take.s, out string name) && Is(speaker, name)) return take;
            // Townspeople have no name in the table: only when the person on screen is not a known one either.
            foreach (string name in People.Values)
                if (Is(speaker, name)) return null;
            foreach (var take in line.takes)
                if (!People.ContainsKey(take.s)) return take;
            return null;
        }
    }
}
