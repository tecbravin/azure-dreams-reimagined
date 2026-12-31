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
             _upgradeAmount != null || _octopusDumplingStallOpen || (_shielaChargeOpen && _storySpeaker && _storySpeaker.npcId == "shiela"));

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
            string goldText = HudGoldText();
            var goldStyle = InventoryEmphasisStyle(_bodyStyle);
            float moneyWidth = Mathf.Max(159f * .6f, Mathf.Ceil(CachedTextSize(goldStyle, goldText).x) + 34f);
            var plaque = new Rect(width - 50f - moneyWidth, 24f, moneyWidth, 34f);
            DrawRetailHudPlaque(plaque);
            if (_hudGoldIcon && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(plaque.x + 5f, plaque.y + 9f, 16f, 16f), _hudGoldIcon, ScaleMode.ScaleToFit, true);
            DrawInventoryFittedText(new Rect(plaque.x + 24f, plaque.y + 3f, plaque.width - 29f, 28f), goldText, goldStyle);
        }

        private static Rect CornerSettingsButton(float width,bool town) =>
            new Rect(width-55f,town ? 15f : 58f,39f,39f);

        private GUIContent _cornerSettingsContent;
        private string _cornerHintLanguage;
        private bool _cornerHintGamepad, _cornerHintTouch;
        private UnityEngine.InputSystem.InputAction _cornerHintAction;
        private string[] _cornerHintPaths;

        private bool CornerHintBindingMatches()
        {
            if (_cornerHintAction != _settingsAction) return false;
            if (_settingsAction == null) return true;
            var bindings = _settingsAction.bindings;
            if (_cornerHintPaths == null || _cornerHintPaths.Length != bindings.Count) return false;
            for (int i = 0; i < bindings.Count; i++)
                if (_cornerHintPaths[i] != bindings[i].effectivePath) return false;
            return true;
        }

        private void CaptureCornerHintBindings()
        {
            _cornerHintAction = _settingsAction;
            if (_settingsAction == null) { _cornerHintPaths = null; return; }
            var bindings = _settingsAction.bindings;
            if (_cornerHintPaths == null || _cornerHintPaths.Length != bindings.Count)
                _cornerHintPaths = new string[bindings.Count];
            for (int i = 0; i < bindings.Count; i++) _cornerHintPaths[i] = bindings[i].effectivePath;
        }

        private void RefreshCornerHint()
        {
            // Reused content (was a new GUIContent per OnGUI event); the tooltip follows the language.
            _cornerSettingsContent ??= new GUIContent(string.Empty);
            string language = GameLanguage.CurrentCode;
            bool touch = _mobileControls && !_usingGamepad;
            if (_cornerHintLanguage != language || _cornerHintGamepad != _usingGamepad ||
                _cornerHintTouch != touch || !CornerHintBindingMatches())
            {
                _cornerHintLanguage = language;
                _cornerHintGamepad = _usingGamepad;
                _cornerHintTouch = touch;
                string binding = BindingLabel(_settingsAction, "O");
                _cornerSettingsContent.tooltip = T("Settings", "Configurações") + $" [{binding}]";
                CaptureCornerHintBindings();
            }
        }

        private void DrawCornerSettingsButton(Rect button, bool covered = false)
        {
            LoadCornerHudIcons();

            RefreshCornerHint();
            // Preserve the shared pointer/touch handling without Unity's button chrome.
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !covered; // under a menu: the menu gets the click
            bool hovered = GUI.enabled && button.Contains(Event.current.mousePosition);
            bool clicked = CrispButton(button,_cornerSettingsContent,RoundIconButton);
            GUI.enabled = wasEnabled;
            if (clicked)
            {
                PlayRetailSound(RetailSfx.Confirm);
                OpenSettings();
            }
            if (hovered && Event.current.type == EventType.Repaint && (!_mobileControls || !OnScreenButtonsEnabled))
            {
                var ring = new Rect(button.x - 2f, button.y - 2f, button.width + 4f, button.height + 4f);
                GUI.DrawTexture(ring, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    new Color(1f, 0.86f, 0.36f, 0.85f), 2f, ring.width * 0.5f);
            }
            if (_hudGearIcon && Event.current.type == EventType.Repaint)
            {
                Color previous = GUI.color;
                GUI.color = previous * SettingsGearVisual.Tint(hovered, false);
                GUI.DrawTexture(button,_hudGearIcon,ScaleMode.ScaleToFit,true);
                GUI.color = previous;
            }
            if (hovered && Event.current.type == EventType.Repaint && (!_mobileControls || !OnScreenButtonsEnabled) &&
                _cornerSettingsContent != null && !string.IsNullOrEmpty(_cornerSettingsContent.tooltip))
            {
                string tip = _cornerSettingsContent.tooltip;
                var style = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize - 2), false);
                float tipW = Mathf.Clamp(CachedTextSize(style, tip).x + 18f, 110f, 240f);
                float tipX = Mathf.Max(8f, button.xMax - tipW);
                float tipY = button.y > 40f ? button.y - 30f : button.yMax + 4f;
                var tipRect = new Rect(tipX, tipY, tipW, 26f);
                DrawHudFill(tipRect, new Color(0.04f, 0.06f, 0.14f, 0.90f));
                DrawHudBorder(tipRect, new Color(0.76f, 0.61f, 0.32f, 0.70f), 1f);
                DrawHudText(new Rect(tipRect.x + 8f, tipRect.y + 3f, tipRect.width - 16f, tipRect.height - 6f), tip, style, dialogue: true);
            }
        }
    }
}
