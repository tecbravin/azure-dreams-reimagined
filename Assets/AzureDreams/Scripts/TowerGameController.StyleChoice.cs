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
            var panel = new Rect((width - 520f) * .5f, (height - 250f) * .5f, 520f, 250f);
            DrawDialogueFrame(panel);
            DrawInventoryText(new Rect(panel.x + 20f, panel.y + 18f, panel.width - 40f, 28f),
                T("Choose the game style", "Escolha o estilo do jogo"), _bodyStyle);
            DrawInventoryParagraph(new Rect(panel.x + 20f, panel.y + 50f, panel.width - 40f, 50f),
                T("You can change it later in Settings > Game style.",
                  "Você pode mudar depois em Configurações > Estilo do jogo."), 2);
            for (int i = 0; i < 2; i++)
            {
                var button = new Rect(panel.x + 20f + i * 245f, panel.y + 108f, 235f, 44f);
                string label = i == 0 ? AssetModeLabel(ArtStyle.Reimagined) : AssetModeLabel(ArtStyle.Classic);
                if (DrawInventoryFittedButton(button, label, _styleChoice == i)) { _styleChoice = i; ChooseStyle(i); return; }
                DrawInventoryParagraph(new Rect(button.x, button.yMax + 6f, button.width, 70f), i == 0
                    ? T("Redrawn high-definition art and new music.", "Arte redesenhada em alta definição e músicas novas.")
                    : T("The original PlayStation graphics and music.", "Os gráficos e as músicas originais do PlayStation."), 3);
            }
        }
    }
}
