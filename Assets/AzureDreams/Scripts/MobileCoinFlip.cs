using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Short coin spin on a mobile button icon: the face turns away to the left, the new icon arrives as the
    /// back of the coin. Runs only while flipping (the component disables itself afterwards).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobileCoinFlip : MonoBehaviour
    {
        private const float Duration = .32f;
        private UnityEngine.UI.Image _image;
        private Sprite _next;
        private float _started;
        private bool _swapped;

        public static MobileCoinFlip For(UnityEngine.UI.Image image)
        {
            if (!image) return null;
            var flip = image.GetComponent<MobileCoinFlip>();
            if (!flip) flip = image.gameObject.AddComponent<MobileCoinFlip>();
            flip._image = image;
            flip.enabled = false;
            return flip;
        }

        public void Flip(Sprite next)
        {
            if (!_image || !next) return;
            if (!isActiveAndEnabled && !gameObject.activeInHierarchy) { _image.sprite = next; return; }
            _next = next;
            _swapped = false;
            _started = Time.unscaledTime;
            enabled = true;
            Apply(0f);
        }

        public void Finish()
        {
            if (_next && _image) _image.sprite = _next;
            _next = null;
            if (_image)
            {
                _image.rectTransform.localRotation = Quaternion.identity;
                _image.rectTransform.localScale = Vector3.one;
            }
            enabled = false;
        }

        private void Update()
        {
            float t = (Time.unscaledTime - _started) / Duration;
            if (t >= 1f) { Finish(); return; }
            Apply(t);
        }

        private void OnDisable()
        {
            if (_next) Finish();
        }

        private void Apply(float t)
        {
            // 0..0.5: the face turns to the left edge (0 -> 90 degrees); 0.5..1: the back comes round (-90 -> 0).
            float angle;
            if (t < .5f)
            {
                float k = t / .5f;
                angle = 90f * k * k;
            }
            else
            {
                if (!_swapped) { _swapped = true; if (_next) _image.sprite = _next; }
                float k = (t - .5f) / .5f;
                angle = -90f * (1f - k) * (1f - k);
            }
            _image.rectTransform.localRotation = Quaternion.Euler(0f, angle, 0f);
            float pop = 1f + 0.14f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            _image.rectTransform.localScale = new Vector3(pop, pop, 1f);
        }
    }
}
