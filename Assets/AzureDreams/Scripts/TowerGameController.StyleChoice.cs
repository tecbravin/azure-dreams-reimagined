using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// First launch only (no saved art style yet): before the Konami logo the player picks Redesigned
    /// or Classic. Arrows/wheel, confirm, mouse or touch. The choice is saved and can still be changed in
    /// Settings > Game style. Text follows the current language (English by default).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private int _styleChoice; // 0 = Redesigned, 1 = Classic
        private float _styleChoiceStarted;

        private static bool NeedsStyleChoice => !PlayerPrefs.HasKey(AssetMode.Preference);

        private void OpenStyleChoice()
        {
            _titlePage = TitlePage.StyleChoice;
            _styleChoice = 0;
            _styleChoiceStarted = Time.unscaledTime;
        }

        private bool HandleStyleChoiceInput(bool confirm)
        {
            int step = (MenuDirectionPressed(2) || MenuDirectionPressed(4) ? 1 : 0) -
                       (MenuDirectionPressed(1) || MenuDirectionPressed(3) ? 1 : 0);
            if (step != 0)
            {
                int next = Mathf.Clamp(_styleChoice + step, 0, 1);
                if (next != _styleChoice) { _styleChoice = next; PlayRetailSound(RetailSfx.Cursor); }
            }
            else if (confirm && Time.unscaledTime - _styleChoiceStarted > .3f) ChooseStyle(_styleChoice);
            return true;
        }

        private void ChooseStyle(int choice)
        {
            PlayRetailSound(RetailSfx.Confirm);
            AssetMode.Select(choice == 0 ? ArtStyle.Reimagined : ArtStyle.Classic);
            ShowTitle(); // now the opening videos
        }

        private void DrawStyleChoice(float width, float height)
        {
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.blackTexture);
            // Measured: the texts differ in five languages and are larger on phones.
            string title = T("Choose the game style", "Escolha o estilo do jogo");
            string note = T("You can change it later in Settings > Game style.",
                "Você pode mudar depois em Configurações > Estilo do jogo.");
            string redesigned = T("Redrawn high-definition art and new music.", "Arte redesenhada em alta definição e músicas novas.");
            string classic = T("The original PlayStation graphics and music.", "Os gráficos e as músicas originais do PlayStation.");
            float panelWidth = Mathf.Min(560f, width - 24f), inner = panelWidth - 40f, column = (inner - 12f) * .5f;
            var text = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), true);
            float noteHeight = CachedTextHeight(text, note, inner) + 4f;
            float detail = Mathf.Max(CachedTextHeight(text, redesigned, column), CachedTextHeight(text, classic, column)) + 4f;
            float panelHeight = 18f + 30f + 6f + noteHeight + 10f + 44f + 8f + detail + 18f;
            var panel = new Rect((width - panelWidth) * .5f, (height - panelHeight) * .5f, panelWidth, panelHeight);
            DrawDialogueFrame(panel, pageCorner: false);
            float y = panel.y + 18f;
            DrawInventoryFittedText(new Rect(panel.x + 20f, y, inner, 30f), title, _bodyStyle);
            y += 36f;
            DrawInventoryText(new Rect(panel.x + 20f, y, inner, noteHeight), note, text);
            y += noteHeight + 10f;
            for (int i = 0; i < 2; i++)
            {
                var button = new Rect(panel.x + 20f + i * (column + 12f), y, column, 44f);
                string label = i == 0 ? AssetModeLabel(ArtStyle.Reimagined) : AssetModeLabel(ArtStyle.Classic);
                if (DrawInventoryFittedButton(button, label, _styleChoice == i)) { _styleChoice = i; ChooseStyle(i); return; }
                DrawInventoryText(new Rect(button.x, button.yMax + 8f, column, detail), i == 0 ? redesigned : classic, text);
            }
        }
    }
}
