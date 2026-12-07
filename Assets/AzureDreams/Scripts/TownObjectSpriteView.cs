using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Style-aware static object art with fixed native canvas/world registration.</summary>
    public sealed class TownObjectSpriteView : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private string _resource;
        private float _canvas, _pixelsPerUnit;
        private Vector2 _pivot;
        private Texture2D _firstTexture, _secondTexture;
        private Sprite _firstSprite, _secondSprite;

        public void Configure(string resource, float nativeCanvas, float nativePixelsPerUnit, Vector2 pivot)
        {
            if (!string.IsNullOrEmpty(_resource)) return;
            _renderer = GetComponent<SpriteRenderer>();
            _resource = resource;
            _canvas = nativeCanvas;
            _pixelsPerUnit = nativePixelsPerUnit;
            _pivot = pivot;
            RefreshStyle();
        }

        private void OnEnable()
        {
            AssetMode.ArtChanged += RefreshStyle;
            StreamedTextures.Ready += OnTextureReady;
            RefreshStyle();
        }

        private void OnDisable() { AssetMode.ArtChanged -= RefreshStyle; StreamedTextures.Ready -= OnTextureReady; }
        private void OnTextureReady(string path) { if (path == _resource) RefreshStyle(); }

        private void RefreshStyle()
        {
            if (!_renderer || string.IsNullOrEmpty(_resource)) return;
            var texture = AssetMode.Load<Texture2D>(_resource);
            if (!texture) return;
            if (texture == _firstTexture) _renderer.sprite = _firstSprite;
            else if (texture == _secondTexture) _renderer.sprite = _secondSprite;
            else
            {
                var sprite = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height),
                    _pivot, _pixelsPerUnit * texture.width / _canvas, 0, SpriteMeshType.FullRect);
                sprite.name = _resource;
                if (!_firstSprite) { _firstTexture = texture; _firstSprite = sprite; }
                else { Release(_secondSprite); _secondTexture = texture; _secondSprite = sprite; }
                _renderer.sprite = sprite;
            }
        }

        private static void Release(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }

        private void OnDestroy()
        {
            Release(_firstSprite);
            Release(_secondSprite);
        }
    }
}
