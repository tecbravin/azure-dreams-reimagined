using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private SealRelease _bossRelease, _entranceRelease;

        // The old seal itself lifts off the orb. No particles, extra renderer or gameplay delay.
        private struct SealRelease
        {
            private bool _running;
            private float _start;
            private Vector3 _position, _scale;
            private Quaternion _rotation;
            private Color _color;

            internal void Reset(SpriteRenderer seal)
            {
                if (!_running) return;
                seal.transform.SetLocalPositionAndRotation(_position, _rotation);
                seal.transform.localScale = _scale;
                seal.color = _color;
                _running = false;
            }

            internal void Animate(SpriteRenderer seal, float now)
            {
                if (!AssetMode.IsReimagined || !seal.sprite)
                {
                    Reset(seal);
                    seal.enabled = false;
                    return;
                }
                var glyph = seal.transform;
                if (!_running)
                {
                    _running = true;
                    _start = now;
                    _position = glyph.localPosition;
                    _rotation = glyph.localRotation;
                    _scale = glyph.localScale;
                    _color = seal.color;
                }
                float t = Mathf.Clamp01((now - _start) / .55f);
                if (t >= 1f)
                {
                    Reset(seal);
                    seal.enabled = false;
                    return;
                }
                float rise = Mathf.SmoothStep(0f, 1f, t);
                glyph.SetLocalPositionAndRotation(_position + Vector3.up * (.32f * rise),
                    _rotation * Quaternion.AngleAxis(42f * rise, Vector3.forward));
                glyph.localScale = _scale * (1f + .48f * rise);
                Color light = Color.Lerp(_color, new Color(1f, .8f, .35f), t * 5f);
                light.a *= 1f - rise;
                seal.color = light;
            }
        }
    }
}
