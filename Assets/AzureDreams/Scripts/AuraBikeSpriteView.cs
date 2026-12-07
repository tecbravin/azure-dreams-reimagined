using System;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    // Retail eight-facing Aura Bike commands, including the booster variant.
    public sealed class AuraBikeSpriteView : MonoBehaviour
    {
        [Serializable] private sealed class Sequence { public int[] frames, ticks; }
        [Serializable] private sealed class Clip { public Sequence[] directions; }
        [Serializable] private sealed class Frame { public float[] rect, pivot, contacts; }
        [Serializable] private sealed class Bank
        {
            public int frameCount, cellSize, columns;
            public float groundingPixels, pixelsPerUnit;
            public bool fullDirections;
            public Frame[] frames;
            public Clip[] clips;
        }
        private Bank _bank;
        private Texture2D _loadedAtlas; private TextAsset _loadedData;
        private Sprite[] _sprites;
        private SpriteRenderer _renderer;
        private float _clock;
        private Vector2 _heading = Vector2.down;
        private bool _moving;
        private bool _booster, _initialized;
        private Camera _camera;
        private static readonly int HdSprite = Shader.PropertyToID("_HdSprite");
        private MaterialPropertyBlock _properties;
        private AuraBikeGroundContact _groundContact;
        private void OnEnable() { AssetMode.ArtChanged += Reload; StreamedTextures.Ready += OnTextureReady; if (_initialized) Reload(); }
        private void OnDisable() { AssetMode.ArtChanged -= Reload; StreamedTextures.Ready -= OnTextureReady; }
        private void OnTextureReady(string path) { if (path == "Town/AuraBike/Bike" || path == "Town/AuraBike/Booster") Reload(); }
        public void Initialize(bool booster)
        {
            _booster = booster;
            _initialized = true;
            _camera = Camera.main;
            if (!_renderer) _renderer = GetComponent<SpriteRenderer>();
            if (!_renderer) _renderer = gameObject.AddComponent<SpriteRenderer>();
            if (!TryGetComponent<CameraFacingSprite>(out _)) gameObject.AddComponent<CameraFacingSprite>();
            if (!TryGetComponent<ActorSpriteDepth>(out _)) gameObject.AddComponent<ActorSpriteDepth>();
            if (!_groundContact) _groundContact = GetComponent<AuraBikeGroundContact>();
            if (!_groundContact) _groundContact = gameObject.AddComponent<AuraBikeGroundContact>();
            if (!TryGetComponent<ActorGroundShadow>(out var groundShadow)) groundShadow = gameObject.AddComponent<ActorGroundShadow>();
            _groundContact.Initialize(_renderer, _camera, groundShadow);
            Reload();
        }
        private void Reload()
        {
            if (!_initialized || !_renderer) return;
            // Booster changes gameplay speed; the approved HD vehicle is shared.
            string path = "Town/AuraBike/" + (AssetMode.IsClassic && _booster ? "Booster" : "Bike");
            var atlas = AssetMode.Load<Texture2D>(path);
            var data = AssetMode.Load<TextAsset>(path);
            if (!atlas || !data) return;
            if (_bank != null && atlas == _loadedAtlas && data == _loadedData) return; // ArtChanged also fires for unrelated downloads
            var bank = JsonUtility.FromJson<Bank>(data.text);
            int size = bank.cellSize > 0 ? bank.cellSize : 128;
            int columns = bank.columns > 0 ? bank.columns : 8;
            if (bank.frameCount <= 0 || bank.clips == null || bank.clips.Length != 2 ||
                atlas.width % size != 0 || atlas.width / size != columns ||
                bank.frameCount > columns * (atlas.height / size)) return;
            foreach (var clip in bank.clips)
            {
                if (clip?.directions == null || clip.directions.Length != 8) return;
                foreach (var sequence in clip.directions)
                {
                    if (sequence?.frames == null || sequence.frames.Length == 0 || sequence.ticks == null ||
                        sequence.frames.Length != sequence.ticks.Length) return;
                    foreach (int frame in sequence.frames) if (frame < 0 || frame >= bank.frameCount) return;
                }
            }
            ReleaseFrames();
            _loadedAtlas = atlas; _loadedData = data;
            _bank = bank;
            _sprites = new Sprite[_bank.frameCount];
            for (int i = 0; i < _sprites.Length; i++)
            {
                var frame = bank.frames != null && i < bank.frames.Length ? bank.frames[i] : null;
                var rect = frame?.rect is { Length: 4 } r ? new Rect(r[0], r[1], r[2], r[3]) :
                    new Rect(i % columns * size, atlas.height - (i / columns + 1) * size, size, size);
                var pivot = frame?.pivot is { Length: 2 } p ? new Vector2(p[0], p[1]) :
                    new Vector2(.5f, (28f-bank.groundingPixels) / 128f);
                _sprites[i] = Sprite.Create(atlas, rect, pivot,
                    bank.pixelsPerUnit > 0 ? bank.pixelsPerUnit : RetailTownResidentSpriteView.TownPixelsPerUnit,
                    0, SpriteMeshType.FullRect);
            }
            _properties ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_properties);
            _properties.SetFloat(HdSprite, bank.fullDirections ? 1f : 0f);
            _renderer.SetPropertyBlock(_properties);
            _clock = 0f;
            RenderFrame(_camera ? _camera.transform.eulerAngles.y : 0f);
        }
        public void Present(Vector2 heading, bool moving) { _heading = heading; _moving = moving; }
        private void LateUpdate()
        {
            if (!_renderer || _bank == null) return;
            // Wheels turn 2.2x faster while moving (retail clip is 6 ticks per frame).
            _clock += Time.deltaTime * 60f * (_moving ? 2.2f : 1f);
            RenderFrame(_camera ? _camera.transform.eulerAngles.y : 0f);
        }
        private void RenderFrame(float yaw)
        {
            float angle = Mathf.Atan2(_heading.x, _heading.y) * Mathf.Rad2Deg - yaw;
            int direction = (6 - Mathf.RoundToInt(angle / 45f)) & 7;
            var seq = _bank.clips[_moving ? 1 : 0].directions[direction];
            int total = 0; foreach (int tick in seq.ticks) total += Mathf.Max(1, tick);
            float phase = _clock % Mathf.Max(1, total);
            int index = 0;
            while (index + 1 < seq.frames.Length && phase >= Mathf.Max(1, seq.ticks[index])) phase -= Mathf.Max(1, seq.ticks[index++]);
            int frame = seq.frames[index];
            _renderer.sprite = _sprites[frame];
            _renderer.flipX = !_bank.fullDirections && direction is >= 3 and <= 5;
            _groundContact.SetContacts(_bank.fullDirections && _bank.frames != null ? _bank.frames[frame].contacts : null);
        }
        private void ReleaseFrames()
        {
            if (_sprites != null) foreach (var sprite in _sprites) if (sprite)
            { if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite); }
            _sprites = null;
        }
        private void OnDestroy() { AssetMode.ArtChanged -= Reload; ReleaseFrames(); }
    }
}
