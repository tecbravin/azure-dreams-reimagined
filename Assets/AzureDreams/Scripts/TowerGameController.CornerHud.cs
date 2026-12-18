using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Texture2D _hudGoldIcon, _hudGearIcon;
        private ArtStyle? _hudIconStyle;

        private bool ShowMoneyHud => _area == Area.Town &&
            (_constructionOpen || (_storySpeaker && _storySpeaker.npcId == "nico" &&
                (_storyPortraitPath == NicoPortraitPrefix + "2_frame0" ||
                 _storyPortraitPath == NicoPortraitPrefix + "3_frame0")) || (InCarpenterShop &&
                ((_storySpeaker && _storySpeaker.npcId == "tonka") ||
                 (_activeTownNpc && _activeTownNpc.npcId == "tonka"))) ||
             _barryPage is BarryShopPage.Buy or BarryShopPage.Sell or BarryShopPage.Temper ||
             _generalStorePage is GeneralStorePage.Buy or GeneralStorePage.Purchased ||
             _monsterShopPage is MonsterShopPage.Buy or MonsterShopPage.ConfirmBuy or
                 MonsterShopPage.Sell or MonsterShopPage.Confirm or
                 MonsterShopPage.InfusionFamiliar or MonsterShopPage.InfusionSpell ||
             _octopusDumplingStallOpen || (_shielaChargeOpen && _storySpeaker && _storySpeaker.npcId == "shiela"));

        private void LoadCornerHudIcons()
        {
            if (!_hudGearIcon) _hudGearIcon = SettingsGearVisual.Icon;
            if (!_hudGoldIcon || _hudIconStyle != AssetMode.Current)
            {
                _hudGoldIcon = AssetMode.Load<Texture2D>("UI/Hud/gold_coin");
                _hudIconStyle = AssetMode.Current;
            }
        }

        private void DrawTownMoneyHud(float width)
        {
            if (!ShowMoneyHud) return;
            LoadCornerHudIcons();
            const float moneyWidth=159f*.6f;
            var plaque = new Rect(width-50f-moneyWidth,24f,moneyWidth,34f);
            DrawRetailHudPlaque(plaque);
            if (_hudGoldIcon)
                GUI.DrawTexture(new Rect(plaque.x+5f,plaque.y+9f,16f,16f),_hudGoldIcon,ScaleMode.ScaleToFit,true);
            DrawInventoryFittedText(new Rect(plaque.x+24f,plaque.y+3f,plaque.width-29f,28f),HudGoldText(),InventoryEmphasisStyle(_bodyStyle));
        }

        private static Rect CornerSettingsButton(float width,bool town) =>
            new Rect(width-55f,town ? 15f : 58f,39f,39f);

        private GUIContent _cornerSettingsContent;

        private void DrawCornerSettingsButton(Rect button)
        {
            LoadCornerHudIcons();

            // Reused content (was a new GUIContent per OnGUI event); the tooltip follows the language.
            _cornerSettingsContent ??= new GUIContent(string.Empty);
            _cornerSettingsContent.tooltip = T("Settings", "Configurações") + $" [{BindingLabel(_settingsAction, "O")}]";
            // Preserve the shared pointer/touch handling without Unity's button chrome.
            bool hovered = GUI.enabled && button.Contains(Event.current.mousePosition);
            if (CrispButton(button,_cornerSettingsContent,GUIStyle.none))
            {
                PlayRetailSound(RetailSfx.Confirm);
                OpenSettings();
            }
            if (_hudGearIcon)
            {
                Color previous = GUI.color;
                GUI.color = previous * SettingsGearVisual.Tint(hovered, false);
                GUI.DrawTexture(button,_hudGearIcon,ScaleMode.ScaleToFit,true);
                GUI.color = previous;
            }
        }
    }
}
