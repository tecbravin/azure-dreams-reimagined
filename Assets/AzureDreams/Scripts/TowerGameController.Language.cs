using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Choosing the language: a list on the first launch, before the art style, and the same list in Settings. In the
    /// browser each language is a separate file (GameLanguage.PackOf) downloaded when it is chosen; the texts change
    /// only once it has arrived.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private bool _languageListOpen, _languageFailed;
        private int _languageRow;
        private string _languageLoading;
        private float _languageListOpened;

        // A player who already chose the art style has played before: do not ask.
        private static bool NeedsLanguageChoice => !PlayerPrefs.HasKey(GameLanguage.Preference) && NeedsStyleChoice;

        private void OpenLanguageChoice()
        {
            _titlePage = TitlePage.LanguageChoice;
            _languageRow = GameLanguage.IndexOfSystem(Application.systemLanguage);
            _languageFailed = false;
            _languageListOpened = Time.unscaledTime;
        }

        private void OpenLanguageList()
        {
            _languageListOpen = true;
            _languageRow = GameLanguage.CurrentIndex;
            _languageFailed = false;
            _languageListOpened = Time.unscaledTime;
        }

        /// <summary>The saved language of an earlier visit; the game starts in English until its file is here.</summary>
        private void LoadSavedLanguage()
        {
            if (GameLanguage.PendingCode == null) return;
            _languageLoading = GameLanguage.PendingCode;
            StartCoroutine(LoadLanguage(_languageLoading));
        }

        private void HandleLanguageListInput(bool confirm)
        {
            int step = (MenuDirectionPressed(2) ? 1 : 0) - (MenuDirectionPressed(1) ? 1 : 0);
            if (step != 0)
            {
                _languageRow = (_languageRow + step + GameLanguage.Count) % GameLanguage.Count;
                PlayRetailSound(RetailSfx.Cursor);
            }
            else if (confirm && Time.unscaledTime - _languageListOpened > .3f) ChooseLanguage(_languageRow);
        }

        private void ChooseLanguage(int index)
        {
            string code = GameLanguage.CodeAt(index);
            _languageRow = index;
            if (_languageLoading == code) return;
            PlayRetailSound(RetailSfx.Confirm);
            _languageFailed = false;
            _languageLoading = null; // another choice replaces one still downloading
            if (GameLanguage.Ready(code)) { ApplyLanguage(code); return; }
            _languageLoading = code;
            StartCoroutine(LoadLanguage(code));
        }

        private IEnumerator LoadLanguage(string code)
        {
            yield return WebDeferredResources.LoadPack(GameLanguage.PackOf(code));
            if (_languageLoading != code) yield break;
            _languageLoading = null;
            if (GameLanguage.Ready(code)) ApplyLanguage(code);
            else _languageFailed = true;
        }

        private void ApplyLanguage(string code)
        {
            GameLanguage.Select(code);
            RefreshLanguageFonts();
            ReleaseMobileInput(); // built again with labels in the new language
            _languageListOpen = false;
            if (_titlePage == TitlePage.LanguageChoice) ShowTitle(); // next question: the art style
        }

        private void DrawLanguageList(float width, float height)
        {
            const float gap = 3f, statusHeight = 54f; // the message may take two lines
            float rowHeight = Mathf.Clamp((height - 114f) / Mathf.Max(1, GameLanguage.Count) - gap, 24f, 32f);
            bool first = _titlePage == TitlePage.LanguageChoice;
            if (first && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.blackTexture);
            string status = _languageLoading != null ? T("Loading game resources…", "Carregando recursos do jogo…")
                : _languageFailed ? T("Download failed. Try again.", "O download falhou. Tente novamente.") : null;
            float panelWidth = Mathf.Min(360f, width - 24f), panelHeight = 14f + 30f + 6f + GameLanguage.Count * (rowHeight + gap) + statusHeight + 6f;
            var panel = new Rect((width - panelWidth) * .5f, Mathf.Max(2f, (height - panelHeight) * .5f), panelWidth, panelHeight);
            DrawHudPanel(panel);
            float x = panel.x + 18f, inner = panelWidth - 36f, y = panel.y + 14f;
            DrawInventoryFittedText(new Rect(x, y, inner - 60f, 30f), first ? "Language" : T("Language", "Idioma"), _bodyStyle);
            if (!first && ShopBackButton(new Rect(x + inner - 56f, y, 56f, 30f))) { CloseLanguageList(); return; }
            y += 36f;
            for (int i = 0; i < GameLanguage.Count; i++, y += rowHeight + gap)
            {
                var row = new Rect(x, y, inner, rowHeight);
                bool current = !first && i == GameLanguage.CurrentIndex;
                string name = current ? "<color=#FFD75A>" + GameLanguage.NameAt(i) + "</color>" : GameLanguage.NameAt(i);
                if (DrawInventoryButton(row, name, _languageRow == i, LanguageNameStyle(i)))
                {
                    ChooseLanguage(i);
                    return;
                }
            }
            if (status != null) DrawHudText(new Rect(x, y, inner, statusHeight), status, InventoryFitStyle(_messageStyle, MinTextSize, true));
        }

        private GUIStyle LanguageNameStyle(int index)
        {
            var font = GameLanguage.NameFont(index);
            if (!font) return _bodyStyle;
            if (!_languageNameStyles.TryGetValue(index, out var style))
                _languageNameStyles[index] = style = new GUIStyle(_bodyStyle) { font = font, fontStyle = FontStyle.Normal };
            return style;
        }

        private readonly Dictionary<int, GUIStyle> _languageNameStyles = new();

        private void CloseLanguageList()
        {
            PlayRetailSound(RetailSfx.Cancel);
            _languageListOpen = false;
        }

        // ----- fonts ---------------------------------------------------------------------------

        private static FieldInfo[] _styleFields;

        /// <summary>Japanese and Chinese have their own font: hand it to every style already made.</summary>
        private void RefreshLanguageFonts()
        {
            var font = GameLanguage.LoadFace("Regular");
            if (!font || font == _windowFont) return;
            _windowFont = font;
            _facesLoaded = false;
            if (_windowSkin)
            {
                _windowSkin.font = font;
                foreach (var style in SkinStyles(_windowSkin)) UseLanguageFace(style);
            }
            _styleFields ??= System.Array.FindAll(typeof(TowerGameController).GetFields(BindingFlags.Instance | BindingFlags.NonPublic),
                field => field.FieldType == typeof(GUIStyle));
            foreach (var field in _styleFields) UseLanguageFace(field.GetValue(this) as GUIStyle);
            // Styles and sizes worked out with the previous font.
            _inventoryFitStyles.Clear();
            _inventoryNumberStyles.Clear();
            _shopWrapStyles.Clear();
            _inventoryFittedStyles.Clear();
            _textHeightCache.Clear();
            _textSizeCache.Clear();
            CrispFitSizes.Clear();
            CrispFitLru.Clear();
        }

        private static IEnumerable<GUIStyle> SkinStyles(GUISkin skin) => new[]
            { skin.label, skin.button, skin.box, skin.toggle, skin.textField, skin.textArea, skin.window };

        private static void UseLanguageFace(GUIStyle style)
        {
            string name = style == null ? null : GameLanguage.FaceOf(style.font);
            var face = name == null ? null : GameLanguage.LoadFace(name);
            if (face) style.font = face;
        }
    }
}
