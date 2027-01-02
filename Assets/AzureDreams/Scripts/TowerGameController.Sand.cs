using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Red / Blue Sand as the PS1 plays them (30 Hz): apply_equipped_item_upgrade starts action 0x2E, Koh turns to the
        // camera 45 degrees per tick, poses (KohSpriteView.SandPose) and create_radial_effect_controller throws a red
        // (0x202080) or blue (0x802020) spiral of sparkles. The equipment only improves when it ends.
        private DungeonItemEntry _sandEquipment;
        private SandSpiral _sandSpiral;
        private float _sandTime;
        private int _sandTick, _sandTurnTicks, _sandPoseTicks;
        private bool _sandShield;

        private void UseSand(DungeonItemEntry equipment)
        {
            if (!_turnBusy || _area != Area.Tower || !_kohSprite)
            {
                TemperEquipment(equipment);
                return;
            }
            _sandEquipment = equipment;
            _sandShield = equipment.Kind == ItemSystem.Kind.Shield;
            _sandTime = 0f;
            _sandTick = 0;
            _sandTurnTicks = _kohSprite.SandTurnSteps;
            _sandPoseTicks = 0;
            // Animation ticks run at 60 Hz, two per game tick.
            if (!_sandShield)
                for (int cel = 0; cel < KohSpriteView.SandRaisedSword; cel++) _sandPoseTicks += _kohSprite.SandCelTicks(cel);
            _kohSprite.PresentSandTurn(0);
        }

        private bool AdvanceSand(float deltaTime)
        {
            if (deltaTime == float.MaxValue) { FinishSand(); return true; }
            _sandTime += deltaTime * RetailFrameRate;
            while (_sandTick + 1 <= _sandTime)
            {
                _sandTick++;
                int pose = _sandTick - _sandTurnTicks;
                if (pose <= 0) { _kohSprite.PresentSandTurn(_sandTick); continue; }
                int cel = _sandShield ? KohSpriteView.SandRaisedShield : KohSpriteView.SandRaisedSword;
                int ticks = (pose - 1) * 2;
                if (ticks < _sandPoseTicks)
                    for (cel = 0; cel < KohSpriteView.SandRaisedSword - 1 && ticks >= _kohSprite.SandCelTicks(cel); cel++)
                        ticks -= _kohSprite.SandCelTicks(cel);
                _kohSprite.PresentSandCel(cel);
                if (cel < KohSpriteView.SandRaisedSword) continue;
                if (_sandSpiral == null)
                {
                    _sandSpiral = new SandSpiral(_kohSprite.SandAnchor(cel, _gameCamera),
                        _sandShield ? new Color(.25f, .25f, 1f) : new Color(1f, .25f, .25f));
                    PlayRetailSound(RetailSfx.SandSparkle);
                    if (_player) PulseGlow(_player.transform.position, _sandShield ? new Color(.4f, .56f, 1f) : new Color(1f, .5f, .4f), .8f, 2.3f, 3.4f);
                }
                if (_sandSpiral.Tick()) continue;
                FinishSand();
                return true;
            }
            _sandSpiral?.Draw(_gameCamera);
            return false;
        }

        private void FinishSand()
        {
            var equipment = _sandEquipment;
            ReleaseSand();
            if (equipment != null) TemperEquipment(equipment, silent: true);
            RefreshInventoryCommands();
        }

        /// <summary>Ends the show early; the sand was already spent, so the equipment still improves.</summary>
        private void ClearSand()
        {
            if (_sandEquipment != null) FinishSand();
        }

        private void ReleaseSand()
        {
            _sandEquipment = null;
            _sandSpiral?.Release();
            _sandSpiral = null;
            if (_kohSprite) _kohSprite.EndSand();
        }

        /// <summary>update_radial_effect / update_spiral_effect: eight sparkles per tick for 60 ticks.</summary>
        private sealed class SandSpiral
        {
            private const float Unit = 1f / 64f;
            private const int EmitTicks = 60, Cels = 14;
            private const float HalfSize = 16f * .375f / 48f * .5f; // 16 px at scale 0x600

            private struct Spark
            {
                public int Angle, Age;
                public float Radius, RadiusStep, StepChange, Rise, RiseSpeed, Light;
            }

            private readonly Vector3 _origin;
            private readonly Color _color;
            private readonly List<Spark> _sparks = new(128);
            private readonly System.Random _random = new();
            private readonly GameObject _view;
            private readonly Mesh _mesh;
            private readonly Material _material;
            private readonly List<Vector3> _vertices = new(512);
            private readonly List<Vector2> _uvs = new(512);
            private readonly List<Color> _colors = new(512);
            private readonly List<int> _triangles = new(768);
            private int _tick;
            private bool _dirty = true;
            private Quaternion _drawnRotation;

            internal SandSpiral(Vector3 anchor, Color color)
            {
                _origin = anchor + Vector3.down * (0x20 * Unit);
                _color = AssetMode.IsReimagined
                    ? (color.b > color.r ? new Color(.68f, .94f, 1.45f) : new Color(1.22f, .79f, .58f))
                    : color;
                var shader = AssetMode.Load<Shader>("Shaders/NativeAdditiveSprite");
                var texture = AssetMode.Load<Texture2D>("Tower/SandSparkle");
                if (!shader || !texture) return;
                _material = new Material(shader) { mainTexture = texture, renderQueue = 3100, hideFlags = HideFlags.DontSave };
                _mesh = new Mesh { name = "Sand sparkles", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
                _view = new GameObject("Sand sparkles");
                _view.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var renderer = _view.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            /// <summary>One 30 Hz step; false once the last sparkle is gone.</summary>
            internal bool Tick()
            {
                for (int i = _sparks.Count - 1; i >= 0; i--)
                {
                    var spark = _sparks[i];
                    spark.Rise += spark.RiseSpeed;
                    if (spark.Rise > 0x60) // additive sparkles: their order does not matter
                    {
                        _sparks[i] = _sparks[_sparks.Count - 1];
                        _sparks.RemoveAt(_sparks.Count - 1);
                        continue;
                    }
                    spark.RiseSpeed += 2f - _random.Next(256) / 128f;
                    spark.Angle += 0x80 + _random.Next(64);
                    spark.RadiusStep += spark.StepChange;
                    spark.Radius += spark.Radius <= 0f ? spark.RadiusStep / 4f : spark.RadiusStep;
                    spark.Light *= 15f / 16f;
                    spark.Age++;
                    _sparks[i] = spark;
                }
                if (_tick < EmitTicks)
                {
                    int left = EmitTicks - _tick;
                    for (int i = 0; i < 8; i++)
                        _sparks.Add(new Spark
                        {
                            Angle = i * 0x200 + left * 0x28, Radius = 24f - _tick / 8f, RadiusStep = 6f,
                            StepChange = -_tick / 16f, RiseSpeed = 4f, Light = 1f
                        });
                }
                _tick++;
                _dirty = true;
                return _tick < EmitTicks + 8 || _sparks.Count > 0;
            }

            internal void Draw(Camera camera)
            {
                if (!_mesh) return;
                // The sparkles only move at 30 Hz: other frames keep the mesh unless the camera turned.
                var rotation = camera ? camera.transform.rotation : Quaternion.identity;
                if (!_dirty && rotation == _drawnRotation) return;
                _dirty = false;
                _drawnRotation = rotation;
                var right = rotation * Vector3.right * HalfSize;
                var up = rotation * Vector3.up * HalfSize;
                _vertices.Clear(); _uvs.Clear(); _colors.Clear();
                foreach (var spark in _sparks)
                {
                    float radians = spark.Angle * Mathf.PI * 2f / 4096f;
                    var center = _origin + new Vector3(Mathf.Sin(radians) * spark.Radius, spark.Rise, Mathf.Cos(radians) * spark.Radius) * Unit;
                    var color = _color * spark.Light;
                    color.a = 1f;
                    float u = spark.Age % Cels / (float)Cels, next = u + 1f / Cels;
                    _vertices.Add(center - right - up); _uvs.Add(new Vector2(u, 0f));
                    _vertices.Add(center - right + up); _uvs.Add(new Vector2(u, 1f));
                    _vertices.Add(center + right + up); _uvs.Add(new Vector2(next, 1f));
                    _vertices.Add(center + right - up); _uvs.Add(new Vector2(next, 0f));
                    for (int i = 0; i < 4; i++) _colors.Add(color);
                }
                for (int first = _triangles.Count / 6 * 4; first < _vertices.Count; first += 4)
                {
                    _triangles.Add(first); _triangles.Add(first + 1); _triangles.Add(first + 2);
                    _triangles.Add(first); _triangles.Add(first + 2); _triangles.Add(first + 3);
                }
                _mesh.Clear();
                _mesh.SetVertices(_vertices);
                _mesh.SetUVs(0, _uvs);
                _mesh.SetColors(_colors);
                _mesh.SetTriangles(_triangles, 0, _sparks.Count * 6, 0, false);
                _mesh.bounds = new Bounds(_origin, Vector3.one * 12f); // the spiral stays well inside
            }

            internal void Release()
            {
                Discard(_view);
                Discard(_mesh);
                Discard(_material);

                static void Discard(Object item)
                {
                    if (!item) return;
                    if (item is GameObject view) view.SetActive(false);
                    if (Application.isPlaying) Destroy(item); else DestroyImmediate(item);
                }
            }
        }
    }
}
