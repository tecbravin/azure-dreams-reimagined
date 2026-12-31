using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        // NTSC-U default frameTable bytes select groups5..9 for these species.
        // Griffon: DUNGEON.BIN0xABF43C / vram0x80174C3C =7,6,5,6,7,8,9,8.
        // Grineut0xA94948, Zu0xFAB2D4, Garuda0x1029080. Golem0x10A8710 now puts idle (group 5) in cols 0..1 and walk (group 0) in cols 2..6.
        // The existing five walking columns already contain the sampled fidget cels.
        private bool UsesNativeFidgetIdle => _indexedSpecies is 7 or 8 or 38 or 41;

        private Vector3 _hdIdleBaseScale;
        private bool _hdIdleBreathing;
        private float _hdIdleHeight = 1f;

        private void PresentHdIdleBreathing(bool idle, float time)
        {
            // These HD banks have only one neutral drawing; the native banks have
            // several idle cels. A small anchored breath is a presentation fallback,
            // not a recreation of those missing drawings. Parent actor/collider stays fixed.
            bool needsBreath = idle && AssetMode.IsReimagined &&
                _hdSpecies is 14 or 18 or 19 or 39 or 40 or 43;
            if (!needsBreath)
            {
                if (!_hdIdleBreathing) return;
                _hdIdleHeight = Mathf.MoveTowards(_hdIdleHeight, 1f, Time.deltaTime * 3.5f);
                if (Mathf.Abs(_hdIdleHeight - 1f) < 0.0005f) { ResetHdIdleBreathing(); return; }
                PresentHdIdleHeight(_hdIdleHeight);
                return;
            }
            float phase = (GetHashCode() & 255) * 0.02454369f;
            float target = 1f + 0.015f * (0.5f - 0.5f * Mathf.Cos(time * (Mathf.PI * 2f / 1.6f) + phase));
            _hdIdleHeight = Mathf.Lerp(_hdIdleHeight, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
            PresentHdIdleHeight(_hdIdleHeight);
        }

        private void PresentHdIdleHeight(float height)
        {
            if (!_hdIdleBreathing)
            {
                _hdIdleBaseScale = transform.localScale;
                _hdIdleBreathing = true;
            }
            Vector3 scale = _hdIdleBaseScale;
            scale.y *= height;
            scale.x /= Mathf.Sqrt(Mathf.Max(0.5f, height));
            transform.localScale = scale;
        }

        private void ResetHdIdleBreathing()
        {
            _hdIdleHeight = 1f;
            if (!_hdIdleBreathing) return;
            transform.localScale = _hdIdleBaseScale;
            _hdIdleBreathing = false;
        }
    }
}
