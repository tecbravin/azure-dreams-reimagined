using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Swap a whole native sprite's art without changing its world canvas or pivot.</summary>
    [DisallowMultipleComponent]
    public sealed class NativeSizedSpriteBinding : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private string _resource;
        private Vector2 _pivot;
        private float _worldWidth;
        private Sprite _owned;
        private bool _subscribed;

        internal void Configure(SpriteRenderer renderer, string resource)
        {
            _renderer = renderer;
            _resource = resource;
            var sprite = renderer.sprite;
            _pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            _worldWidth = sprite.rect.width / sprite.pixelsPerUnit;
            Refresh();
        }

        private void OnEnable()
        {
            if (_subscribed) return;
            AssetMode.Changed += Refresh; StreamedTextures.Ready += Ready; _subscribed = true;
        }
        private void OnDisable()
        {
            AssetMode.Changed -= Refresh; StreamedTextures.Ready -= Ready; _subscribed = false;
        }
        private void Ready(string resource) { if (resource == _resource) Refresh(); }
        private void Refresh()
        {
            if (!_renderer || string.IsNullOrEmpty(_resource) || _worldWidth <= 0f) return;
            var texture = AssetMode.Load<Texture2D>(_resource);
            if (!texture || (_owned && _owned.texture == texture)) return;
            var previous = _owned;
            _owned = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), _pivot,
                texture.width / _worldWidth, 0, SpriteMeshType.FullRect);
            _renderer.sprite = _owned;
            if (previous) Release(previous);
        }

        private static void Release(Sprite sprite)
        {
            if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite);
        }
        private void OnDestroy() { OnDisable(); if (_owned) Release(_owned); }
    }
}
