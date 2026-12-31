using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// First launch only (no saved art style yet): before the Konami logo the player picks Redesigned
    /// or Classic and turns the narration on or off. Arrows/wheel, confirm, mouse or touch. The choices are saved and
    /// can still be changed in Settings. Text follows the current language (English by default).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int StyleContinueRow = 2;
        private int _styleChoice; // 0 = Redesigned, 1 = Classic
        private int _styleRow; // 0 = style, 1 = narration, 2 = Continue
        private float _styleChoiceStarted;

        private static bool NeedsStyleChoice => !PlayerPrefs.HasKey(AssetMode.Preference);

        private void OpenStyleChoice()
        {
            _titlePage = TitlePage.StyleChoice;
            _styleChoice = 0;
            _styleRow = 0;
            _styleChoiceStarted = Time.unscaledTime;
        }

        private bool HandleStyleChoiceInput(bool confirm)
        {
            int down = (MenuDirectionPressed(2) ? 1 : 0) - (MenuDirectionPressed(1) ? 1 : 0);
            int side = (MenuDirectionPressed(4) ? 1 : 0) - (MenuDirectionPressed(3) ? 1 : 0);
            if (down != 0)
            {
                int row = Mathf.Clamp(_styleRow + down, 0, StyleContinueRow);
                if (row != _styleRow) { _styleRow = row; PlayRetailSound(RetailSfx.Cursor); }
            }
            else if (side != 0 && _styleRow == 0) PickStyle(side > 0 ? 1 : 0);
            else if (side != 0 && _styleRow == 1) PickFirstNarration(side < 0);
            else if (confirm && Time.unscaledTime - _styleChoiceStarted > .3f)
            {
                if (_styleRow == StyleContinueRow) ChooseStyle(_styleChoice);
                else { _styleRow++; PlayRetailSound(RetailSfx.Cursor); }
            }
            return true;
        }

        private void PickStyle(int choice)
        {
            _styleRow = 0;
            if (choice == _styleChoice) return;
            _styleChoice = choice;
            PlayRetailSound(RetailSfx.Cursor);
        }

        private void PickFirstNarration(bool on)
        {
            _styleRow = 1;
            if (on == _narrationEnabled) return;
            SetNarration(on);
            PlayRetailSound(RetailSfx.Cursor);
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
            var heading = InventoryFitStyle(_bodyStyle, 20, true);
            var detail = InventoryFitStyle(_messageStyle, 17, true);
            int narration = _narrationEnabled ? 0 : 1;
            FlexBegin(null);
            FlexText(T("Choose the game style", "Escolha o estilo do jogo"), heading);
            FlexPair(0, AssetModeLabel(ArtStyle.Reimagined), 1, AssetModeLabel(ArtStyle.Classic),
                _styleRow == 0 ? _styleChoice : -1, chosenIndex: _styleChoice);
            FlexColumns(T("Redrawn high-definition art and new music.", "Arte redesenhada em alta definição e músicas novas."),
                T("The original PlayStation graphics and music.", "Os gráficos e as músicas originais do PlayStation."), detail);
            FlexText(T("Narration", "Narração"), heading);
            FlexPair(2, T("On", "Ligado"), 3, T("Off", "Desligado"), _styleRow == 1 ? narration : -1, chosenIndex: narration);
            FlexText(T("Characters speak their lines with the Japanese voices of the original game.",
                "Os personagens falam com as vozes em japonês do jogo original."), detail);
            FlexButton(4, T("Continue", "Continuar"), _styleRow == StyleContinueRow);
            FlexText("<color=#A9BEDF>" + T("Don't worry, you can change these settings at any time in the menu.",
                "Não se preocupe, você pode alterar essas configurações a qualquer momento no menu.") + "</color>",
                InventoryFitStyle(_messageStyle, MinTextSize, true));
            int clicked = FlexShowCentered(width, height, 700f);
            if (clicked == 0 || clicked == 1) PickStyle(clicked);
            else if (clicked == 2 || clicked == 3) PickFirstNarration(clicked == 2);
            else if (clicked == 4) ChooseStyle(_styleChoice);
        }
    }
}
