using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MobileControlsOverlay
    {
        private struct UserLayout
        {
            public RectTransform Rect;
            public Vector2 Min, Max, Pivot, Position, Size;
            public Vector3 Scale;
        }
        private UserLayout[] _userLayouts;
        private CanvasGroup _userOpacity;
        private bool _userStickEnlarged;

        public void ApplyUserPreferences() => ApplyUserLayout(MobileControlPreferences.Size, MobileControlPreferences.Opacity, MobileControlPreferences.LeftHanded);

        public void ApplyUserLayout(float size, float opacity, bool mirror)
        {
            if (!_built) return;
            if (_userLayouts == null)
            {
                // The movement hit area is an ancestor of the pad; scale/mirror that root,
                // not the art (which continues to tilt independently).
                var movement = _stickBase;
                while (movement && movement.parent != _navigation) movement = movement.parent as RectTransform;
                _userLayouts = new UserLayout[_buttons.Length + 1];
                for (int i = 0; i < _buttons.Length; i++)
                {
                    var b = _buttons[i];
                    if (b == _familiarButton || b == _familiarBlueButton) continue;
                    _userLayouts[i] = RememberUserLayout((RectTransform)b.transform);
                }
                if (movement) _userLayouts[_buttons.Length] = RememberUserLayout(movement);
                _userOpacity = GetComponent<CanvasGroup>();
                if (!_userOpacity) _userOpacity = gameObject.AddComponent<CanvasGroup>();
            }
            float scale = Mathf.Clamp(size, .75f, 1.25f);
            _userStickEnlarged = scale > 1f;
            for (int i = 0; i < _userLayouts.Length; i++)
            {
                var s = _userLayouts[i];
                if (!s.Rect) continue;
                var min = s.Min; var max = s.Max; var pivot = s.Pivot; var pos = s.Position * scale;
                if (i == _buttons.Length && _userStickEnlarged)
                    pos.y = LowerEnlargedStick(s.Position.y, s.Size.y * s.Scale.y, scale);
                if (mirror)
                {
                    min.x = 1f - s.Max.x; max.x = 1f - s.Min.x;
                    pivot.x = 1f - pivot.x; pos.x = -pos.x;
                }
                s.Rect.anchorMin = min; s.Rect.anchorMax = max; s.Rect.pivot = pivot;
                s.Rect.anchoredPosition = pos;
                // Movement descendants keep their authored stick travel; scale the whole root.
                if (i == _buttons.Length) s.Rect.localScale = s.Scale * scale;
                else s.Rect.sizeDelta = s.Size * scale;
            }
            _userOpacity.alpha = Mathf.Clamp(opacity, .25f, 1f);
            _confirmLayout = CaptureButtonLayout((RectTransform)_confirmButton.transform);
            _cancelLayout = CaptureButtonLayout((RectTransform)_cancelButton.transform);
            InvalidateVisibleBoundsCache();
        }

        private static float LowerEnlargedStick(float center, float height, float scale)
        {
            float halfHeight = height * .5f;
            // Grow toward the bottom. Keep the artwork above the safe-area edge even
            // if the larger invisible touch pad extends beneath it.
            return Mathf.Max(halfHeight * scale * StickPadVisualScale,
                center - halfHeight * (scale - 1f));
        }

        private static UserLayout RememberUserLayout(RectTransform r) => new UserLayout
        { Rect = r, Min = r.anchorMin, Max = r.anchorMax, Pivot = r.pivot, Position = r.anchoredPosition, Size = r.sizeDelta, Scale = r.localScale };
    }
}
