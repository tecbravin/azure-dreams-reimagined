using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined-only combat intent badges (telegraphed boss charges) and manual
    /// familiar targeting AoE / elemental affinity preview. Preserves all hidden
    /// information of the original game and leaves Classic mode untouched.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly GUIContent IntentBadgeContent = new();

        private void DrawCombatIntentBadges(float width, float height)
        {
            if (!AssetMode.IsReimagined || _area != Area.Tower || !_gameCamera ||
                Event.current.type != EventType.Repaint || KohIsBlind) return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);

            // Nyuel telegraphed charge (1 turn remaining).
            if (_chargingNyuel != null && _chargingNyuel.Hp > 0 && _chargeLength > 0)
            {
                int idx = CreatureIndexOf(_chargingNyuel);
                if (idx >= 0 && _creatures[idx].View && _creatures[idx].View.activeInHierarchy)
                {
                    DrawWorldIntentBadge(
                        _creatures[idx].View.transform.position + Vector3.up * 1.15f,
                        width, height,
                        "! 1T",
                        new Color(1f, 0.42f, 0.14f, 0.88f + 0.12f * pulse),
                        new Color(1f, 0.84f, 0.42f, 1f));
                }
            }

            // Guy telegraphed SoulStrike (1 turn remaining).
            if (_soulCharge != null && _soulCharge.activeInHierarchy)
            {
                DrawWorldIntentBadge(
                    _soulCharge.transform.position + Vector3.up * 1.25f,
                    width, height,
                    "! 1T",
                    new Color(0.18f, 0.62f, 0.96f, 0.88f + 0.12f * pulse),
                    new Color(0.74f, 0.96f, 1f, 1f));
            }
        }

        private void DrawWorldIntentBadge(Vector3 worldPos, float width, float height, string label, Color bg, Color border)
        {
            Vector3 screen = _gameCamera.WorldToScreenPoint(worldPos);
            if (screen.z <= 0f) return;
            float sx = screen.x * width / Screen.width;
            float sy = (1f - screen.y / Screen.height) * height;
            const float bw = 42f, bh = 20f;
            var rect = new Rect(sx - bw * 0.5f, sy - bh * 0.5f, bw, bh);
            DrawHudFill(rect, bg);
            DrawHudBorder(rect, border, 1.5f);
            IntentBadgeContent.text = label;
            if (_bodyStyle != null)
            {
                var prevAlign = _bodyStyle.alignment;
                _bodyStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(rect, IntentBadgeContent, _bodyStyle);
                _bodyStyle.alignment = prevAlign;
            }
        }

        private void DrawManualOrderAoEPreview(ActorRecord actor, Vector2Int from, float width, float height)
        {
            if (!AssetMode.IsReimagined || Event.current.type != EventType.Repaint || !_gameCamera) return;
            if (_commandDirection == Vector2Int.zero) return;

            bool isSpell = _selectedManualOrder == ManualOrder.Magic && _selectedCommandSpell > 0;
            bool isAttack = _selectedManualOrder == ManualOrder.Attack;
            if (!isSpell && !isAttack) return;

            int range = isSpell ? 5 : 1;
            int spellElement = isSpell ? CastElement(actor, _selectedCommandSpell) : 0;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            Color fill = isSpell
                ? new Color(0.24f, 0.72f, 1f, 0.24f + 0.14f * pulse)
                : new Color(1f, 0.56f, 0.22f, 0.24f + 0.14f * pulse);
            Color border = isSpell
                ? new Color(0.66f, 0.92f, 1f, 0.85f)
                : new Color(1f, 0.82f, 0.45f, 0.85f);

            var cell = from;
            for (int i = 0; i < range; i++)
            {
                var next = cell + _commandDirection;
                if (!InsideMap(next) || !IsFloorAt(next)) break;
                cell = next;

                Vector3 pt = _gameCamera.WorldToScreenPoint(CellPosition(cell) - Vector3.up * 0.5f);
                if (pt.z > 0f)
                {
                    float sx = pt.x * width / Screen.width;
                    float sy = (1f - pt.y / Screen.height) * height;
                    var tile = new Rect(sx - 14f, sy - 11f, 28f, 22f);
                    DrawHudFill(tile, fill);
                    DrawHudBorder(tile, border, 1.5f);
                }

                int enemyIdx = CreatureAt(cell);
                if (enemyIdx >= 0 && _creatures[enemyIdx].Health > 0 && _creatures[enemyIdx].View)
                {
                    var enemy = _creatures[enemyIdx].Actor;
                    if (isSpell && spellElement != 0 && !IsSubmerged(enemy))
                    {
                        int affinity = ElementalAffinityDirection(spellElement, UnitElement(enemy));
                        if (affinity != 0)
                        {
                            string tag = affinity > 0 ? "▲" : "▼";
                            Color tagBg = affinity > 0
                                ? new Color(0.14f, 0.58f, 0.92f, 0.92f)
                                : new Color(0.72f, 0.44f, 0.12f, 0.92f);
                            Color tagBorder = affinity > 0
                                ? new Color(0.72f, 0.96f, 1f, 1f)
                                : new Color(1f, 0.84f, 0.45f, 1f);
                            DrawWorldIntentBadge(
                                _creatures[enemyIdx].View.transform.position + Vector3.up * 1.05f,
                                width, height, tag, tagBg, tagBorder);
                        }
                    }
                    break; // Projectile/strike stops at the first target in line.
                }
            }
        }

        private static int ElementalAffinityDirection(int attack, int defender)
        {
            if (attack == 0 || defender == 0) return 0;
            if (attack == defender) return -1;
            if ((attack == Element.Water && defender == Element.Fire) ||
                (attack == Element.Fire && defender == Element.Wind) ||
                (attack == Element.Wind && defender == Element.Water))
                return 1;
            return -1;
        }
    }
}
