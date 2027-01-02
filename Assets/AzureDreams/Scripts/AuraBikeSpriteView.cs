using System;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    // The base game supplies the same eight-facing HD vehicle for both art styles and booster states.
    public sealed class AuraBikeSpriteView : MonoBehaviour
    {
        [Serializable] private sealed class Sequence
        {
            public int[] frames, ticks;
            [NonSerialized] public int totalTicks;
        }
        [Serializable] private sealed class Clip { public Sequence[] directions; }
        [Serializable] private sealed class Frame { public float[] rect, pivot, contacts; public bool flip; }
        [Serializable] private sealed class Bank
        {
            public int frameCount, cellSize, columns;
            public float groundingPixels, pixelsPerUnit;
            public bool fullDirections;
            public Frame[] frames;
            public Clip[] clips;
        }
        private Bank _bank;
        private Sprite[] _sprites;
        private SpriteRenderer _renderer;
        private float _clock;
        private float _wheelSpeed = 1f;
        private Vector2 _heading = Vector2.down;
        private bool _moving;
        private Camera _camera;
        private static readonly int HdSprite = Shader.PropertyToID("_HdSprite");
        private MaterialPropertyBlock _properties;
        private AuraBikeGroundContact _groundContact;
        public void Initialize()
        {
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
            const string path = "BaseGameData/Town/AuraBike/Bike";
            var atlas = AssetMode.LoadLocal<Texture2D>(path);
            var data = AssetMode.LoadLocal<TextAsset>(path);
            if (!atlas || !data)
            {
                Debug.LogError("The base game Aura Bike HD atlas or layout is missing.", this);
                return;
            }
            var bank = JsonUtility.FromJson<Bank>(data.text);
            int size = bank.cellSize > 0 ? bank.cellSize : 128;
            int columns = bank.columns > 0 ? bank.columns : 8;
            if (bank.frameCount <= 0 || bank.clips == null || bank.clips.Length != 2 ||
                !(bank.frames is { Length: > 0 } rects && rects.Length == bank.frameCount && rects[0].rect is { Length: 4 }) &&
                (atlas.width % size != 0 || atlas.width / size != columns || bank.frameCount > columns * (atlas.height / size))) return;
            foreach (var clip in bank.clips)
            {
                if (clip?.directions == null || clip.directions.Length != 8) return;
                foreach (var sequence in clip.directions)
                {
                    if (sequence?.frames == null || sequence.frames.Length == 0 || sequence.ticks == null ||
                        sequence.frames.Length != sequence.ticks.Length) return;
                    int total = 0;
                    foreach (int tick in sequence.ticks) total += Mathf.Max(1, tick);
                    sequence.totalTicks = Mathf.Max(1, total);
                    foreach (int frame in sequence.frames) if (frame < 0 || frame >= bank.frameCount) return;
                }
            }
            ReleaseFrames();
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
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _properties);
            _clock = 0f;
            RenderFrame(_camera ? _camera.transform.eulerAngles.y : 0f);
        }
        public void Present(Vector2 heading, bool moving) { _heading = heading; _moving = moving; }
        private void LateUpdate()
        {
            if (!_renderer || _bank == null) return;
            // Wheels turn 2.2x faster while moving (retail clip is 6 ticks per frame).
            _wheelSpeed = Mathf.MoveTowards(_wheelSpeed, _moving ? 2.2f : 1f, Time.deltaTime * 6f);
            _clock += Time.deltaTime * 60f * _wheelSpeed;
            var cam = ActorVisualBudget.Camera ?? _camera;
            RenderFrame(cam ? cam.transform.eulerAngles.y : 0f);
        }
        private void RenderFrame(float yaw)
        {
            float angle = Mathf.Atan2(_heading.x, _heading.y) * Mathf.Rad2Deg - yaw;
            int direction = (6 - Mathf.RoundToInt(angle / 45f)) & 7;
            var seq = _bank.clips[_moving ? 1 : 0].directions[direction];
            int total = seq.totalTicks > 0 ? seq.totalTicks : 1;
            float phase = _clock % total;
            int index = 0;
            while (index + 1 < seq.frames.Length && phase >= Mathf.Max(1, seq.ticks[index])) phase -= Mathf.Max(1, seq.ticks[index++]);
            int frame = seq.frames[index];
            _renderer.sprite = _sprites[frame];
            // Three views are exact mirrors of three others, so the sheet holds only one of each pair (Tools/pack_aura_bike.py).
            _renderer.flipX = _bank.fullDirections ? _bank.frames != null && _bank.frames[frame].flip : direction is >= 3 and <= 5;
            _groundContact.SetContacts(_bank.fullDirections && _bank.frames != null ? _bank.frames[frame].contacts : null);
        }
        private void ReleaseFrames()
        {
            if (_sprites != null) foreach (var sprite in _sprites) if (sprite)
            { if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite); }
            _sprites = null;
        }
        private void OnDestroy() => ReleaseFrames();
    }
}
