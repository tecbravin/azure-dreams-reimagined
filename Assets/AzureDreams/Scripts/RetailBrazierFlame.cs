using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>The original PS1 brazier's pixel flame, independent of redesigned particle fire.</summary>
    public sealed class RetailBrazierFlame : MonoBehaviour
    {
        private Sprite[] _frames;
        private SpriteRenderer _renderer;
        private Camera _camera;
        private float _clock;
        private int _frame = -1;

        public void Initialize()
        {
            var sheet = AssetMode.Load<Texture2D>("Tower/Retail/BrazierFlame");
            if (!sheet) { enabled = false; return; }
            sheet.filterMode = FilterMode.Point;
            int count = sheet.width / 16;
            _frames = new Sprite[count];
            for (int i = 0; i < count; i++)
                _frames[i] = Sprite.Create(sheet, new Rect(i * 16, 0, 16, sheet.height), new Vector2(.5f, 0f), 24f);
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sprite = _frames[0];
            _camera = Rendering.ActorVisualBudget.Camera ?? Camera.main;
        }

        private void LateUpdate()
        {
            if (!Rendering.ActorVisualBudget.IsVisible(_renderer, transform.position)) return;
            var cam = Rendering.ActorVisualBudget.Camera ?? _camera;
            if (cam)
            {
                var billboard = Rendering.CameraFacingSprite.Billboard(cam);
                if (transform.rotation != billboard) transform.rotation = billboard;
            }
            if (_frames == null || _frames.Length == 0) return;
            _clock += Time.deltaTime;
            int frame = (int)(_clock * 15f) % _frames.Length;
            if (frame == _frame) return;
            _frame = frame;
            _renderer.sprite = _frames[frame];
        }

        private void OnDestroy()
        {
            if (_frames == null) return;
            foreach (var frame in _frames)
                if (frame)
                {
                    if (Application.isPlaying) Destroy(frame);
                    else DestroyImmediate(frame);
                }
        }
    }
}
