using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined-only UI & world juice from the 2D/2.5D benchmark:
    ///  - Expressive dialogue text motion (Celeste)
    ///  - Instant item rarity/category accent bar in Azure palette (Hades)
    ///  - Short panel open & directional page-slide transitions (Celeste / Hades)
    ///  - Subtle speaker reaction badges '?', '!', '...' (Lost in Play / Hades)
    ///  - Radial foliage shockwave uniform _AzureShockwave (Sea of Stars)
    ///  - Optional HD-2D diorama focus preference (Octopath Traveler)
    /// Classic mode is untouched and ReduceMotionEnabled disables all motion effects.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly int AzureShockwaveId = Shader.PropertyToID("_AzureShockwave");
        private static readonly GUIContent ReactionBadgeContent = new();

        // Radial foliage shockwave (Sea of Stars).
        private Vector3 _shockwaveOrigin;
        private float _shockwaveStarted = -10f;
        private float _shockwaveStrength;
        private const float ShockwaveDuration = 0.42f;
        private bool _shockwaveZeroed = true;

        private void TriggerFoliageShockwave(Vector3 worldPos, float strength = 0.8f)
        {
            if (!AssetMode.IsReimagined || ReduceMotionEnabled) return;
            _shockwaveOrigin = worldPos;
            _shockwaveStrength = Mathf.Clamp01(strength);
            _shockwaveStarted = Time.unscaledTime;
            _shockwaveZeroed = false;
        }

        private void TickFoliageShockwave()
        {
            float elapsed = Time.unscaledTime - _shockwaveStarted;
            if (elapsed < 0f || elapsed >= ShockwaveDuration || !AssetMode.IsReimagined || ReduceMotionEnabled)
            {
                if (!_shockwaveZeroed)
                {
                    Shader.SetGlobalVector(AzureShockwaveId, Vector4.zero);
                    _shockwaveZeroed = true;
                }
                return;
            }
            float t = elapsed / ShockwaveDuration;
            float wave = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.4f) * _shockwaveStrength;
            Shader.SetGlobalVector(AzureShockwaveId, new Vector4(_shockwaveOrigin.x, _shockwaveOrigin.y, _shockwaveOrigin.z, wave));
        }

        // Panel open & directional page-slide transitions (Celeste / Hades).
        private float _panelOpenStarted = -10f;
        private float _pageSlideStarted = -10f;
        private int _pageSlideDir;
        private const float PanelOpenDuration = 0.11f;
        private const float PageSlideDuration = 0.12f;

        private void TriggerPanelOpen()
        {
            if (!AssetMode.IsReimagined || ReduceMotionEnabled) return;
            _panelOpenStarted = Time.unscaledTime;
        }

        private void TriggerPageSlide(int direction)
        {
            if (!AssetMode.IsReimagined || ReduceMotionEnabled || direction == 0) return;
            _pageSlideDir = direction > 0 ? 1 : -1;
            _pageSlideStarted = Time.unscaledTime;
        }

        private float CurrentPageSlideOffset()
        {
            if (!AssetMode.IsReimagined || ReduceMotionEnabled) return 0f;
            float elapsed = Time.unscaledTime - _pageSlideStarted;
            if (elapsed < 0f || elapsed >= PageSlideDuration) return 0f;
            float t = 1f - Mathf.SmoothStep(0f, 1f, elapsed / PageSlideDuration);
            return _pageSlideDir * 14f * t;
        }

        // Expressive dialogue text motion (Celeste).
        private Rect ApplyDialogueTextMotion(Rect rect, string text, float startedAt)
        {
            if (!AssetMode.IsReimagined || ReduceMotionEnabled || InstantDialogueText || string.IsNullOrEmpty(text))
                return rect;
            float elapsed = Time.unscaledTime - startedAt;
            if (elapsed < 0f) return rect;
            char last = text[text.Length - 1];
            if (last == '!' && elapsed < 0.36f)
            {
                float decay = 1f - elapsed / 0.36f;
                float jx = Mathf.Sin(Time.unscaledTime * 68f) * 1.4f * decay;
                float jy = Mathf.Cos(Time.unscaledTime * 54f) * 1.0f * decay;
                rect.x += jx;
                rect.y += jy;
            }
            else if ((last == '~' || text.EndsWith("...")) && elapsed < 2.5f)
            {
                rect.y += Mathf.Sin(Time.unscaledTime * 4.2f) * 0.9f;
            }
            return rect;
        }

        // Instant item rarity/category accent bar in Azure palette (Hades).
        private void DrawItemCategoryAccent(Rect row, DungeonItemEntry item)
        {
            if (!AssetMode.IsReimagined || Event.current.type != EventType.Repaint || item == null) return;
            Color accent;
            if (item.Kind == ItemKind.Egg)
                accent = new Color(0.28f, 0.88f, 0.82f, 0.90f); // teal-cyan for eggs
            else if (IsBlueCollar(item) || HasGroundItemHalo(item))
                accent = new Color(0.32f, 0.78f, 1f, 0.95f); // bright azure for rare / halo
            else if (item.Kind is ItemKind.Sword or ItemKind.Shield or ItemKind.Wand)
                accent = new Color(0.66f, 0.92f, 1f, 0.85f); // sky-azure for equipment
            else
                return;
            DrawHudFill(new Rect(row.x + 1f, row.y + 3f, 3f, Mathf.Max(4f, row.height - 6f)), accent);
        }

        // Discrete speaker reaction badges '?', '!', '...' (Lost in Play / Hades).
        private Transform _reactionSpeaker;
        private string _reactionSymbol;
        private float _reactionStarted = -10f;
        private const float ReactionDuration = 1.15f;

        private void TriggerSpeakerReaction(Transform speaker, string symbol)
        {
            if (!AssetMode.IsReimagined || !speaker || string.IsNullOrEmpty(symbol)) return;
            _reactionSpeaker = speaker;
            _reactionSymbol = symbol;
            _reactionStarted = Time.unscaledTime;
        }

        private void DrawSpeakerReaction(float width, float height)
        {
            if (!AssetMode.IsReimagined || !_reactionSpeaker || !_gameCamera ||
                Event.current.type != EventType.Repaint) return;
            float elapsed = Time.unscaledTime - _reactionStarted;
            if (elapsed < 0f || elapsed >= ReactionDuration)
            {
                _reactionSpeaker = null;
                return;
            }
            float pop = ReduceMotionEnabled ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.14f));
            float fade = elapsed > ReactionDuration - 0.25f ? (ReactionDuration - elapsed) / 0.25f : 1f;
            float bob = ReduceMotionEnabled ? 0f : Mathf.Sin(elapsed * 8f) * 0.04f;
            Vector3 world = _reactionSpeaker.position + Vector3.up * (1.25f + bob);
            Vector3 screen = _gameCamera.WorldToScreenPoint(world);
            if (screen.z <= 0f) return;

            float sx = screen.x * width / Screen.width;
            float sy = (1f - screen.y / Screen.height) * height;
            float bw = 24f * pop, bh = 20f * pop;
            var rect = new Rect(sx - bw * 0.5f, sy - bh * 0.5f, bw, bh);
            DrawHudFill(rect, new Color(0.08f, 0.16f, 0.28f, 0.88f * fade));
            DrawHudBorder(rect, new Color(0.45f, 0.82f, 1f, 0.95f * fade), 1.5f);
            ReactionBadgeContent.text = _reactionSymbol;
            if (_bodyStyle != null)
            {
                var prevColor = GUI.contentColor;
                var prevAlign = _bodyStyle.alignment;
                GUI.contentColor = new Color(0.92f, 0.98f, 1f, fade);
                _bodyStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(rect, ReactionBadgeContent, _bodyStyle);
                _bodyStyle.alignment = prevAlign;
                GUI.contentColor = prevColor;
            }
        }

        // Animated gold counter roll (Balatro / modern RPG HUD).
        private float _displayGoldValue = -1f;
        private float _goldPulseUntil = -10f;

        private int AnimatedDisplayGold(int actualGold)
        {
            if (!AssetMode.IsReimagined || ReduceMotionEnabled || _displayGoldValue < 0f)
            {
                _displayGoldValue = actualGold;
                return actualGold;
            }
            if (Mathf.Abs(_displayGoldValue - actualGold) < 0.5f)
            {
                _displayGoldValue = actualGold;
                return actualGold;
            }
            if (actualGold > _displayGoldValue + 0.5f) _goldPulseUntil = Time.unscaledTime + 0.35f;
            _displayGoldValue = Mathf.MoveTowards(_displayGoldValue, actualGold,
                Mathf.Max(20f, Mathf.Abs(actualGold - _displayGoldValue) * 6.5f) * Time.unscaledDeltaTime);
            return Mathf.RoundToInt(_displayGoldValue);
        }

        // Compact rare item / egg acquisition toast (Hades).
        private static readonly GUIContent RareToastContent = new();
        private string _rareToastText;
        private float _rareToastStarted = -10f;
        private const float RareToastDuration = 2.2f;

        private void TriggerRareItemToast(DungeonItemEntry item)
        {
            if (!AssetMode.IsReimagined || item == null) return;
            _rareToastText = InventoryItemName(item);
            _rareToastStarted = Time.unscaledTime;
        }

        private void DrawRareItemToast(float width, float height)
        {
            if (!AssetMode.IsReimagined || string.IsNullOrEmpty(_rareToastText) ||
                Event.current.type != EventType.Repaint) return;
            float elapsed = Time.unscaledTime - _rareToastStarted;
            if (elapsed < 0f || elapsed >= RareToastDuration)
            {
                _rareToastText = null;
                return;
            }
            float slideIn = ReduceMotionEnabled ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.16f));
            float fadeOut = elapsed > RareToastDuration - 0.30f ? (RareToastDuration - elapsed) / 0.30f : 1f;
            float alpha = slideIn * fadeOut;
            float tw = Mathf.Min(280f, width * 0.45f);
            float th = 30f;
            float ty = Mathf.Lerp(-th, 14f, slideIn);
            var rect = new Rect((width - tw) * 0.5f, ty, tw, th);
            DrawHudFill(rect, new Color(0.05f, 0.13f, 0.26f, 0.90f * alpha));
            DrawHudBorder(rect, new Color(0.38f, 0.80f, 1f, 0.95f * alpha), 1.5f);
            DrawHudFill(new Rect(rect.x + 1f, rect.y + 1f, 4f, rect.height - 2f), new Color(0.55f, 0.92f, 1f, alpha));
            RareToastContent.text = _rareToastText;
            if (_bodyStyle != null)
            {
                var prevColor = GUI.contentColor;
                var prevAlign = _bodyStyle.alignment;
                GUI.contentColor = new Color(0.94f, 0.98f, 1f, alpha);
                _bodyStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(rect.x + 8f, rect.y, rect.width - 12f, rect.height), RareToastContent, _bodyStyle);
                _bodyStyle.alignment = prevAlign;
                GUI.contentColor = prevColor;
            }
        }
    }
}
