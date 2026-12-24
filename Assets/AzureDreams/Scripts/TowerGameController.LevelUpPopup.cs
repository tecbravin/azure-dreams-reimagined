using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// "LEVEL UP!!" over a unit that gains a level, as the retail game shows it.
    /// raise_entity_level calls create_actor_value_popup(0x8003, unit, -2, 1): value -2 picks the second text
    /// of the popup table D_800DF24C ("LEVEL UP!!"; the first is "MISS!!"), waits 0x18 frames, and flag 0x8000
    /// makes the text flash. Its callback update_attached_fading_effect (30 Hz): starts 0x80 units above the
    /// anchor and drops with a velocity halved every second frame, rebounding at half strength until it
    /// settles; brightness fades in over 16 frames; it holds 8 frames, then shrinks to nothing over 8 frames
    /// while sinking 6 units a frame. The flash writes colour 0xF0F0F0 on every fourth frame and 0x404040 on the
    /// others. World scale (0x80 units = half a tile here) and the text colour are chosen for the remake.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private sealed class LevelUpPopup
        {
            internal GameObject Unit;
            internal Vector3 Anchor;
            internal float Started;
        }

        private const float LevelUpPopupDelayFrames = 0x18;
        private const float LevelUpPopupWorldPerUnit = 0.5f / 0x80;
        private readonly List<LevelUpPopup> _levelUpPopups = new();
        private static readonly GUIContent LevelUpLabel = new("LEVEL UP!!");
        private static readonly Color LevelUpTint = new(1f, .86f, .3f);
        private float[] _levelUpHeights, _levelUpScales;

        /// <summary>Simulates update_attached_fading_effect once; heights (units above the anchor) and scales per frame.</summary>
        private static void SimulateLevelUpPopup(out float[] heights, out float[] scales)
        {
            var h = new List<float>();
            var s = new List<float>();
            int phase = 0, counter = 0, frame = 0;
            float z = -0x80, velocity = 0x20, rebound = 0x20, scale = 1f;
            for (int guard = 0; guard < 400; guard++)
            {
                if (phase == 0) { counter = 16; phase = 1; }
                if (phase == 1) { if (--counter <= 0) phase = 2; }
                else if (phase == 3) { if (--counter <= 0) { counter = 8; phase = 4; } }
                else if (phase == 4)
                {
                    if (--counter > 0) { scale += (0f - scale) / counter; z += 6; }
                    else break;
                }
                z += velocity;
                if ((++frame & 1) != 0)
                {
                    velocity /= 2f;
                    if (Mathf.Abs(velocity) < 2f)
                    {
                        rebound = -rebound / 2f;
                        velocity = rebound;
                        if (Mathf.Abs(rebound) < 2f && phase < 3) { phase = 3; counter = 8; }
                    }
                }
                h.Add(-z);
                s.Add(scale);
            }
            heights = h.ToArray();
            scales = s.ToArray();
        }

        private void ShowLevelUpPopup(GameObject unit)
        {
            if (!unit) return;
            if (_player && unit == _player) Haptics.Pulse(80);
            if (_levelUpHeights == null) SimulateLevelUpPopup(out _levelUpHeights, out _levelUpScales);
            _levelUpPopups.Add(new LevelUpPopup { Unit = unit, Anchor = unit.transform.position, Started = Time.unscaledTime });
        }

        /// <summary>"+N EXP" over Koh, sized by its text ("Level N!" did not fit the old fixed box) and kept above the
        /// bouncing "LEVEL UP!!", which used to be drawn across it.</summary>
        private void DrawExperienceNotice(float width, float height)
        {
            var size = CachedTextSize(_experienceNoticeStyle, _experienceNotice);
            size = new Vector2(Mathf.Min(width - 16f, Mathf.Ceil(size.x * 1.12f) + 16f), Mathf.Ceil(size.y) + 4f);
            float bottom = height * .38f + size.y;
            if (_levelUpPopups.Count > 0 && _gameCamera && _player)
            {
                var top = _gameCamera.WorldToScreenPoint(_player.transform.position + _gameCamera.transform.up * 1.05f); // highest point of the bounce
                if (top.z > 0f) bottom = Mathf.Min(bottom, (1f - top.y / Screen.height) * height - 24f); // and its letters
            }
            DrawHudText(new Rect((width - size.x) * .5f, Mathf.Max(4f, bottom - size.y), size.x, size.y), _experienceNotice, _experienceNoticeStyle);
        }

        private void DrawLevelUpPopups()
        {
            if (Event.current.type != EventType.Repaint || _levelUpPopups.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = _levelUpPopups.Count - 1; i >= 0; i--)
            {
                var popup = _levelUpPopups[i];
                float frames = (now - popup.Started) * RetailFrameRate - LevelUpPopupDelayFrames;
                if (frames >= _levelUpHeights.Length || _area != Area.Tower) { _levelUpPopups.RemoveAt(i); continue; }
                if (frames < 0f || !_gameCamera || _damageNumberStyle == null) continue;
                if (popup.Unit) popup.Anchor = popup.Unit.transform.position; // attached: follows the unit
                int frame = Mathf.Clamp((int)frames, 0, _levelUpHeights.Length - 1);
                var head = popup.Anchor + _gameCamera.transform.up * (0.55f + _levelUpHeights[frame] * LevelUpPopupWorldPerUnit);
                var screen = _gameCamera.WorldToScreenPoint(head);
                if (screen.z <= 0f) continue;
                float fadeIn = Mathf.Clamp01((frame + 1) / 16f);
                // Retail flash: bright on every fourth frame, dim on the others.
                float flash = (frame & 3) == 0 ? 1.35f : .55f;
                var color = LevelUpTint * Mathf.Min(1f, flash) + Color.white * Mathf.Max(0f, flash - 1f);
                color.a = fadeIn;
                int fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .032f), 18, 38);
                _damageNumberStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(fontSize * _levelUpScales[frame]));
                var size = _damageNumberStyle.CalcSize(LevelUpLabel);
                var rect = new Rect(Mathf.Round(screen.x - size.x * .5f), Mathf.Round(Screen.height - screen.y - size.y), size.x, size.y);
                _damageNumberStyle.normal.textColor = color;
                CrispLabel(rect, LevelUpLabel, _damageNumberStyle);
            }
        }
    }
}
