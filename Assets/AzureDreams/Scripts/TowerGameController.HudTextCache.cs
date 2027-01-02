namespace AzureDreamsReimagined
{
    // The tower HUD is IMGUI: OnGUI runs at least twice per frame (Layout + Repaint).
    // Rebuild its number strings only when the value (or language) changes instead of
    // interpolating new strings on every GUI event.
    public sealed partial class TowerGameController
    {
        private int _hudLevelValue = int.MinValue;
        private string _hudLevelText;
        private int _hudHpValue = int.MinValue, _hudMaxHpValue = int.MinValue;
        private bool _hudHpPortuguese;
        private string _hudHpText;
        private int _hudLootValue = int.MinValue;
        private string _hudLootText;
        private int _hudFloorValue = int.MinValue;
        private string _hudFloorLanguage;
        private bool _hudFloorSecondTower;
        private string _hudFloorText;

        private string HudLevelText(int level)
        {
            if (_hudLevelText == null || level != _hudLevelValue)
            {
                _hudLevelValue = level;
                _hudLevelText = $"{level}";
            }
            return _hudLevelText;
        }

        private void RefreshHudHpText(int currentHp, int maxHp)
        {
            bool portuguese = GameLanguage.Portuguese;
            if (_hudHpText != null && currentHp == _hudHpValue && maxHp == _hudMaxHpValue && portuguese == _hudHpPortuguese)
                return;
            _hudHpValue = currentHp;
            _hudMaxHpValue = maxHp;
            _hudHpPortuguese = portuguese;
            _hudHpText = portuguese
                ? $"{currentHp:000} / {maxHp:000} M\u00c1X"
                : $"{currentHp:000} / MAX {maxHp:000}";
        }

        private int _hudGoldValue = int.MinValue;
        private string _hudGoldText;

        // Currency is represented by the plaque's coin icon; cache only the amount.
        private string HudGoldText()
        {
            if (_hudGoldText == null || _gold != _hudGoldValue)
            {
                _hudGoldValue = _gold;
                _hudGoldText = _gold.ToString();
            }
            return _hudGoldText;
        }

        private int _lootFrom, _lootGoal, _lootFrame = -2;
        private float _lootSince;

        private string HudLootText()
        {
            int frame = UnityEngine.Time.frameCount;
            float now = UnityEngine.Time.unscaledTime;
            if (!AssetMode.IsReimagined || frame > _lootFrame + 1 || _runLoot < _lootGoal || _hudLootText == null)
                _lootFrom = _lootGoal = _runLoot;
            else if (_runLoot != _lootGoal)
            {
                _lootFrom = _hudLootValue;
                _lootGoal = _runLoot;
                _lootSince = now;
            }
            _lootFrame = frame;
            float t = UnityEngine.Mathf.Clamp01((now - _lootSince) / .26f);
            int shown = t >= 1f || _lootFrom == _lootGoal ? _lootGoal :
                _lootGoal - UnityEngine.Mathf.RoundToInt((_lootGoal - _lootFrom) * (1f-t) * (1f-t));
            if (_hudLootText == null || shown != _hudLootValue)
            {
                _hudLootValue = shown;
                _hudLootText = shown.ToString();
            }
            return _hudLootText;
        }

        private string CachedHudFloorText()
        {
            string language = GameLanguage.CurrentCode;
            bool secondTower = InSecondTower;
            if (_hudFloorText == null || _floor != _hudFloorValue || language != _hudFloorLanguage ||
                secondTower != _hudFloorSecondTower)
            {
                _hudFloorValue = _floor;
                _hudFloorLanguage = language;
                _hudFloorSecondTower = secondTower;
                _hudFloorText = HudFloorText;
            }
            return _hudFloorText;
        }
    }
}
