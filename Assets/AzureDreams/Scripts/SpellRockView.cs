using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The retail obstacle sprites, read from the disc by Tools/extract_spell_obstacles.py: DeaRock's fire, DeRock's
    /// iceberg, DeoRock's tornado and Volcano's rock, with their own frames, ticks (30 Hz) and scale.
    /// The iceberg and the rock have redesigned models (TowerObstacleArtView), so there the sprite is Classic only.
    /// </summary>
    public sealed class SpellRockView : MonoBehaviour
    {
        [Serializable] private sealed class Catalog { public Obstacle[] obstacles; }
        [Serializable]
        private sealed class Obstacle
        {
            public string name;
            public int x, width, height;
            public float scaleX, scaleY;
            public bool additive;
            public int[] ticks;
        }

        private const string Folder = "Tower/Retail/Obstacles/";
        private static Catalog _catalog;

        private Obstacle _data;
        private Sprite[] _frames;
        private Material _additive;
        private SpriteRenderer _sprite;
        private MeshRenderer _model;
        private bool _classicOnly;
        private float _clock;
        private int _frame, _length;

        /// <param name="centerHeight">Height of the marker's centre above the ground.</param>
        internal static void Attach(GameObject marker, string obstacle, float centerHeight, bool classicOnly) =>
            marker.AddComponent<SpellRockView>().Configure(obstacle, centerHeight, classicOnly);

        private void Configure(string obstacle, float centerHeight, bool classicOnly)
        {
            if (_catalog == null && AssetMode.Load<TextAsset>(Folder + "obstacles") is { } json)
                _catalog = JsonUtility.FromJson<Catalog>(json.text);
            _data = _catalog == null ? null : Array.Find(_catalog.obstacles, entry => entry.name == obstacle);
            var sheet = AssetMode.Load<Texture2D>(Folder + obstacle);
            if (_data == null || !sheet) return;

            _classicOnly = classicOnly;
            _model = GetComponent<MeshRenderer>();
            _frames = new Sprite[_data.ticks.Length];
            int fine = Mathf.Max(1, sheet.height / _data.height); // the redesigned sheet has the same frames, drawn larger
            for (int i = 0; i < _frames.Length; i++)
            {
                _length += _data.ticks[i];
                _frames[i] = Sprite.Create(sheet, new Rect(i * _data.width * fine, 0, _data.width * fine, _data.height * fine),
                    new Vector2(-_data.x / (float)_data.width, 0f), RetailTownResidentSpriteView.TownPixelsPerUnit * fine, 0,
                    SpriteMeshType.FullRect);
            }
            var child = new GameObject("Retail " + obstacle);
            child.transform.SetParent(transform, false);
            child.transform.position = transform.position - Vector3.up * centerHeight;
            var parent = transform.lossyScale;
            child.transform.localScale = new Vector3(_data.scaleX / parent.x, _data.scaleY / parent.y, 1f / parent.z);
            _sprite = child.AddComponent<SpriteRenderer>();
            _sprite.sprite = _frames[0];
            child.AddComponent<Rendering.CameraFacingSprite>();
            if (_data.additive && AssetMode.Load<Shader>("Shaders/NativeAdditiveSprite") is { } shader)
                _sprite.sharedMaterial = _additive = new Material(shader) { name = "Retail additive sprite" };
            else child.AddComponent<Rendering.ActorSpriteDepth>();
            AssetMode.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            bool native = !_classicOnly || !AssetMode.IsReimagined;
            if (_sprite) _sprite.enabled = native;
            if (_model) _model.enabled = !native;
        }

        private void Update()
        {
            if (_frames == null || _frames.Length < 2) return;
            _clock += Time.deltaTime * 30f;
            int tick = (int)_clock % _length, frame = 0;
            while (tick >= _data.ticks[frame]) tick -= _data.ticks[frame++];
            if (frame != _frame) _sprite.sprite = _frames[_frame = frame];
        }

        private void OnDestroy()
        {
            AssetMode.Changed -= Refresh;
            Release(_additive);
            if (_frames == null) return;
            foreach (var frame in _frames) Release(frame);
        }

        private static void Release(UnityEngine.Object item)
        {
            if (!item) return;
            if (Application.isPlaying) Destroy(item); else DestroyImmediate(item);
        }
    }
}
