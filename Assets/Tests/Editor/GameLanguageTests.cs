using System.Collections.Generic;
using System.Reflection;
using AzureDreamsReimagined;
using NUnit.Framework;

namespace AzureDreams.Reimagined.EditorTests
{
    public sealed class GameLanguageTests
    {
        private static readonly System.Type LanguageType = typeof(TowerGameController).Assembly.GetType("AzureDreamsReimagined.GameLanguage");

        [Test]
        public void LanguageSelectorCyclesEveryLanguageAndFallsBackToEnglishWithoutSaving()
        {
            var snapshot = new LanguageSnapshot();
            try
            {
                Select("en");
                AssertLanguage("en", 0, "English", portuguese: false);
                Cycle(1);
                AssertLanguage("pt-BR", 1, "Português (Brasil)", portuguese: true);
                Cycle(1);
                AssertLanguage("es", 2, "Español", portuguese: false);
                Cycle(1);
                AssertLanguage("de", 3, "Deutsch", portuguese: false);
                Cycle(1);
                AssertLanguage("fr", 4, "Français", portuguese: false);
                Cycle(1);
                AssertLanguage("it", 5, "Italiano", portuguese: false);
                Cycle(1);
                AssertLanguage("ru", 6, "Русский", portuguese: false);
                Cycle(1);
                AssertLanguage("ja", 7, "日本語", portuguese: false);
                Cycle(1);
                AssertLanguage("zh-CN", 8, "简体中文", portuguese: false);
                Cycle(1);
                AssertLanguage("en", 0, "English", portuguese: false);
                Cycle(-1);
                AssertLanguage("zh-CN", 8, "简体中文", portuguese: false);

                Select("de");
                Assert.That(Text("Close", "Cerrar"), Is.EqualTo("Schließen"));
                Assert.That(Text("__missing_catalog_key__", "fallback"), Is.EqualTo("__missing_catalog_key__"));
                Select("fr");
                Assert.That(Text("Close", "Cerrar"), Is.EqualTo("Fermer"));
                Assert.That(Text("__missing_catalog_key__", "fallback"), Is.EqualTo("__missing_catalog_key__"));
                Select("es");
                Assert.That(Text("Close", "Cerrar"), Is.EqualTo("Cerrar"));
                Assert.That(Text("__missing_catalog_key__", "fallback"), Is.EqualTo("__missing_catalog_key__"));
                Select("ja");
                Assert.That(Text("Close", "Cerrar"), Is.EqualTo("閉じる"));
                Assert.That(Localize("閉じる"), Is.EqualTo("閉じる"));
                Assert.That(Localize("Your Dragon hatched!"), Does.Not.Contain("{0}"));
                Assert.That(Text("__missing_catalog_key__", "fallback"), Is.EqualTo("__missing_catalog_key__"));
                Select("zh-CN");
                Assert.That(Text("Close", "Cerrar"), Is.EqualTo("关闭"));
                Assert.That(Localize("关闭"), Is.EqualTo("关闭"));
                Assert.That(Text("__missing_catalog_key__", "fallback"), Is.EqualTo("__missing_catalog_key__"));
                Select("it");
                Assert.That(Text("Close", "Cerrar"), Is.EqualTo("Chiudi"));
                Assert.That(Localize("Dragon vanished!"), Is.EqualTo("Dragon è svanito!"));
                Select("ru");
                Assert.That(Text("Close", "Cerrar"), Is.EqualTo("Закрыть"));
                Assert.That(Localize("Закрыть"), Is.EqualTo("Закрыть"));
                Assert.That(Text("__missing_catalog_key__", "fallback"), Is.EqualTo("__missing_catalog_key__"));
                Select("invalid-code");
                AssertLanguage("en", 0, "English", portuguese: false);
            }
            finally
            {
                snapshot.Restore();
            }
        }

        [Test]
        public void SpanishDialogueUsesFormalVoiceOnlyForIntendedSpeakersAndPreservesNames()
        {
            var snapshot = new LanguageSnapshot();
            try
            {
                Select("es");
                MethodInfo isFormal = LanguageType.GetMethod("IsFormalSpanishSpeaker", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.That(isFormal, Is.Not.Null);
                foreach (string speaker in new[] { "Ghosh", "Dr. Hal", "Hal", "Jorda", "Beldo" })
                    Assert.That(isFormal.Invoke(null, new object[] { speaker }), Is.True, speaker);
                Assert.That(isFormal.Invoke(null, new object[] { "Nico" }), Is.False);

                string baseSource = "Any beautiful thing in the world looks pale when compared to you.";
                string informal = Dialogue("Nico", baseSource);
                string formal = Dialogue("Ghosh", baseSource);
                Assert.That(formal, Is.Not.EqualTo(informal));
                Assert.That(formal, Does.Contain("usted").Or.Contain("su"));

                string personalized = Dialogue("Ghosh", "Huh, it’s Koh.");
                Assert.That(personalized, Does.Contain("Koh"));
                Assert.That(personalized, Does.Not.Contain("{name}"));
            }
            finally
            {
                snapshot.Restore();
            }
        }

        [Test]
        public void SpanishCatalogKeepsInterpolatedSourceAndPlayerNameIntact()
        {
            var snapshot = new LanguageSnapshot();
            try
            {
                Select("es");
                string source = "Huh, it’s Koh.";
                Assert.That(Dialogue("Nico", source), Does.Contain("Koh"));
                Assert.That(Localize("Lap 2/4 · Place 1/4"), Is.EqualTo("Vuelta 2/4 · Puesto 1/4"));
            }
            finally
            {
                snapshot.Restore();
            }
        }

        [Test]
        public void OfficialPalBirthDialogueResolvesCombinedRetailPagesWithoutSaving()
        {
            var snapshot = new LanguageSnapshot();
            try
            {
                // PAL TOWN: EN 0x42785F/0x4278A7, FR 0x42604F and next page,
                // DE 0x42705B and next page; homologous VM bank ordinal 5.
                const string source = "Wreath! You did well! He’s a boy!\nHa ha, he looks just like me.";
                Select("fr");
                string french = Dialogue("Guy", source);
                Assert.That(french, Does.Contain("Quelle splendeur").And.Contain("garçon").And.Contain("il me ressemble"));
                Assert.That(Localize(french), Is.EqualTo(french));
                Select("de");
                string german = Dialogue("Guy", source);
                Assert.That(german, Does.Contain("Gut gemacht").And.Contain("Junge").And.Contain("wie ich"));
                Assert.That(Localize(german), Is.EqualTo(german));
            }
            finally { snapshot.Restore(); }
        }

        private sealed class LanguageSnapshot
        {
            private readonly string _selectedCode = (string)Field("_selectedCode").GetValue(null);
            private readonly object _catalogLoaded = Field("_catalogLoaded").GetValue(null);
            private readonly object _catalog = Field("_catalog").GetValue(null);
            private readonly object _germanValues = Field("_germanValues").GetValue(null);
            private readonly object _frenchValues = Field("_frenchValues").GetValue(null);
            private readonly object _spanishLoaded = Field("_spanishLoaded").GetValue(null);
            private readonly object _spanish = Field("_spanish").GetValue(null);
            private readonly object _spanishValues = Field("_spanishValues").GetValue(null);
            private readonly object _spanishFormal = Field("_spanishFormal").GetValue(null);
            private readonly object _spanishTemplates = Field("_spanishTemplates").GetValue(null);
            private readonly object _spanishFormalTemplates = Field("_spanishFormalTemplates").GetValue(null);
            private readonly Dictionary<string, string> _spanishResolved = CopyDictionary("SpanishResolved");
            private readonly Dictionary<string, string> _spanishFormalResolved = CopyDictionary("SpanishFormalResolved");

            internal void Restore()
            {
                Field("_selectedCode").SetValue(null, _selectedCode);
                Field("_catalogLoaded").SetValue(null, _catalogLoaded);
                Field("_catalog").SetValue(null, _catalog);
                Field("_germanValues").SetValue(null, _germanValues);
                Field("_frenchValues").SetValue(null, _frenchValues);
                Field("_spanishLoaded").SetValue(null, _spanishLoaded);
                Field("_spanish").SetValue(null, _spanish);
                Field("_spanishValues").SetValue(null, _spanishValues);
                Field("_spanishFormal").SetValue(null, _spanishFormal);
                Field("_spanishTemplates").SetValue(null, _spanishTemplates);
                Field("_spanishFormalTemplates").SetValue(null, _spanishFormalTemplates);
                RestoreDictionary("SpanishResolved", _spanishResolved);
                RestoreDictionary("SpanishFormalResolved", _spanishFormalResolved);
            }
        }

        private static FieldInfo Field(string name) => LanguageType.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
        private static Dictionary<string, string> CopyDictionary(string name)
        {
            var source = (Dictionary<string, string>)Field(name).GetValue(null);
            return source == null ? null : new Dictionary<string, string>(source, source.Comparer);
        }

        private static void RestoreDictionary(string name, Dictionary<string, string> snapshot)
        {
            var target = (Dictionary<string, string>)Field(name).GetValue(null);
            target.Clear();
            if (snapshot == null) return;
            foreach (var pair in snapshot) target.Add(pair.Key, pair.Value);
        }

        private static void AssertLanguage(string code, int index, string name, bool portuguese)
        {
            Assert.That(Property("CurrentCode"), Is.EqualTo(code));
            Assert.That(Property("CurrentIndex"), Is.EqualTo(index));
            Assert.That(Property("DisplayName"), Is.EqualTo(name));
            Assert.That(Property("Portuguese"), Is.EqualTo(portuguese));
        }

        private static object Property(string name) => LanguageType.GetProperty(name, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        private static void Select(string code) => LanguageType.GetMethod("Select", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { code, false });
        private static void Cycle(int direction) => Select((string)LanguageType.GetMethod("CodeAt", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[]
            { ((int)LanguageType.GetProperty("CurrentIndex", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) + direction + 9) % 9 }));
        private static string Text(string en, string ptBr) => (string)LanguageType.GetMethod("Text", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { en, ptBr });
        private static string Dialogue(string speaker, string en) => (string)LanguageType.GetMethod("Dialogue", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { speaker, en, null });
        private static string Localize(string text) => (string)LanguageType.GetMethod("Localize", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { text });
    }
}
