using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined: the HD Dreamin art has no hypnosis prop (the native sprite holds up a ring clock). While its magic action
    /// plays, a pocket watch with a hypnotic dial swings from the raised hand like a pendulum. Procedural sprite, child of the
    /// body renderer so it follows scale, flip and sorting; hidden for every other species and action.
    /// </summary>
    public sealed partial class MonsterTurnSpriteView
    {
        // Hand position (renderer-local units) for the raised arm, per HD pose group of the magic frames (/15): 0 front, 1..3 turning, 4 back.
        private static readonly Vector2[] DreaminHand =
        {
            new(0.165f, 0.464f), new(0.162f, 0.457f), new(0.173f, 0.460f), new(0.171f, 0.448f), new(0.184f, 0.466f)
        };
        private const float WatchSwingDegrees = 38f, WatchSwings = 2.5f;
        private static Sprite s_watchSprite;
        private Transform _watch;
        private SpriteRenderer _watchRenderer;

        private void UpdateHypnosisWatch(bool active, float progress, int octant)
        {
            active &= _hdAssetName == "Dreamin" && _renderer && _hdActions != null;
            if (!active)
            {
                if (_watch && _watch.gameObject.activeSelf) _watch.gameObject.SetActive(false);
                return;
            }
            if (!_watch)
            {
                var go = new GameObject("Hypnosis watch");
                _watch = go.transform;
                _watch.SetParent(_renderer.transform, false);
                _watchRenderer = go.AddComponent<SpriteRenderer>();
                _watchRenderer.sprite = WatchSprite();
                _watchRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _watchRenderer.receiveShadows = false;
            }
            if (!_watch.gameObject.activeSelf) _watch.gameObject.SetActive(true);
            int group = Mathf.Clamp(_hdActions[3].directions[octant & 7].frames[2] / 15, 0, 4);
            var hand = DreaminHand[group];
            bool flip = _renderer.flipX;
            _watch.localPosition = new Vector3(flip ? -hand.x : hand.x, hand.y, 0f);
            float swing = Mathf.Sin(progress * Mathf.PI * 2f * WatchSwings) * WatchSwingDegrees;
            _watch.localRotation = Quaternion.Euler(0f, 0f, swing);
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(progress, 1f - progress) * 8f));   // grows in and out over the first/last 12%
            _watch.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, fade);
            _watchRenderer.color = new Color(1f, 1f, 1f, fade);
            _watchRenderer.sortingLayerID = _renderer.sortingLayerID;
            _watchRenderer.sortingOrder = _renderer.sortingOrder + 1;
            _watchRenderer.sharedMaterial = _renderer.sharedMaterial;
        }

        private void ReleaseHypnosisWatch()
        {
            if (_watch) Destroy(_watch.gameObject);
            _watch = null; _watchRenderer = null;
        }

        /// <summary>Chain from the top centre (pivot) down to a gold watch with a spiral dial; 2x resolution of the 288 PPU art.</summary>
        private static Sprite WatchSprite()
        {
            if (s_watchSprite) return s_watchSprite;
            const int w = 128, h = 256;
            var pixels = new Color32[w * h];
            float cx = w / 2f, chainEnd = 90f, radius = 52f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fy = h - 1 - y;                                              // distance below the top
                float dx = x + 0.5f - cx;
                Color c = Color.clear;
                // chain: small gold links
                if (fy < chainEnd && Mathf.Abs(dx) < 3.2f)
                {
                    bool link = ((int)(fy / 7f) & 1) == 0;
                    c = link ? new Color(0.95f, 0.78f, 0.25f, 1f) : new Color(0.62f, 0.45f, 0.1f, 1f);
                }
                float dy = fy - (chainEnd + radius * 0.5f + 6f) ;                  // watch centre sits below the chain
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < radius)
                {
                    float edge = radius - d;
                    if (edge < 7f)                                                 // gold rim with a bevel
                    {
                        float light = Mathf.Clamp01(0.55f + (-dx - dy) / radius * 0.45f);
                        c = Color.Lerp(new Color(0.45f, 0.30f, 0.05f, 1f), new Color(1f, 0.9f, 0.45f, 1f), light);
                    }
                    else
                    {
                        // hypnotic dial: dark spiral over cream
                        float ang = Mathf.Atan2(dy, dx);
                        float spiral = Mathf.Repeat(d / 6.5f - ang / (2f * Mathf.PI), 1f);
                        float dark = Mathf.SmoothStep(0.30f, 0.0f, Mathf.Abs(spiral - 0.5f) - 0.05f);
                        c = Color.Lerp(new Color(0.98f, 0.95f, 0.85f, 1f), new Color(0.12f, 0.2f, 0.45f, 1f), dark);
                        if (d < 5f) c = new Color(0.9f, 0.25f, 0.2f, 1f);          // red centre
                        float shade = 1f - Mathf.Clamp01((dx + dy) / radius) * 0.12f;
                        c.r *= shade; c.g *= shade; c.b *= shade;
                    }
                }
                // crown + ring above the watch
                float rdy = fy - chainEnd;
                if (rdy > -2f && rdy < 12f && Mathf.Abs(dx) < 7f && d >= radius - 1f)
                    c = new Color(0.9f, 0.7f, 0.2f, 1f);
                pixels[y * w + x] = c;
            }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            // Pivot at the top centre so the rotation swings the watch from the hand; 576 PPU = half the size of the 288 PPU frames.
            s_watchSprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), 576f);
            s_watchSprite.hideFlags = HideFlags.HideAndDontSave;
            return s_watchSprite;
        }
    }
}
