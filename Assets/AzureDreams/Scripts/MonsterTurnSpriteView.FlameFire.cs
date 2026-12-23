using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        private static readonly int FlameMotionId = Shader.PropertyToID("_FlameMotion");
        private static readonly int FlameSocketId = Shader.PropertyToID("_FlameSockets");
        private static readonly int FlameJetId = Shader.PropertyToID("_FlameJets");
        private static readonly int FlameBodyId = Shader.PropertyToID("_FlameBody");
        private static readonly int FlameBodyUvId = Shader.PropertyToID("_FlameBodyUv");
        private static readonly int FlameBodyBoundsId = Shader.PropertyToID("_FlameBodyBounds");
        // Visor, helmet crown and both boot openings are measured from each unmirrored source sprite pivot at 288 px/unit.
        // The streamed atlas is repacked at 216 px/unit and keeps the same world scale.
        // Zero Y denotes a visor or boot opening hidden in that pose.
        private const float FlameSocketPixelsPerUnit = 288f;
        // XY = visor, ZW = crown.
        private static readonly Vector4[] FlameSockets =
        {
            new(-13, 89, -7, 110), new(-11, 94, -6, 113), new(-10, 94, -5, 114), new(-10, 94, -5, 114), new(-9, 93, -5, 113),
            new(-5, 101, 3, 118), new(-6, 102, 2, 120), new(-5, 100, 0, 118), new(-5, 102, 2, 120), new(-6, 100, 2, 119),
            new(-12, 101, 6, 117), new(-13, 99, 5, 116), new(-10, 100, 7, 117), new(-13, 100, 6, 117), new(-12, 101, 6, 118),
            new(0, 0, 12, 114), new(0, 0, 12, 113), new(0, 0, 9, 110), new(0, 0, 12, 114), new(0, 0, 12, 113),
            new(0, 0, 4, 111), new(0, 0, 4, 111), new(0, 0, 3, 110), new(0, 0, 3, 110), new(0, 0, 4, 111),
            new(1, 104, 6, 123), new(-10, 98, -5, 118), new(-9, 94, -4, 113), new(-12, 92, -7, 112), new(-5, 113, 2, 132),
            new(-5, 102, 3, 119), new(-5, 102, 3, 119), new(-8, 98, 1, 116), new(0, 102, 10, 120), new(-5, 102, 3, 119),
            new(-5, 103, 1, 120), new(-4, 101, 2, 119), new(0, 0, 13, 113), new(0, 0, 13, 112), new(0, 0, 14, 113),
            new(0, 0, 12, 112), new(0, 0, 1, 102), new(0, 0, 0, 101), new(0, 0, 0, 101), new(0, 0, 0, 101),
            new(-7, 112, -2, 129), new(-5, 121, 0, 139), new(-6, 119, -1, 137), new(-8, 119, -1, 137), new(0, 0, 0, 129),
            new(0, 0, 7, 126), new(-8, 100, 0, 117), new(0, 0, 4, 116), new(0, 0, 4, 114), new(1, 92, 6, 110),
            new(15, 92, 14, 110), new(16, 90, 15, 110), new(0, 0, 2, 115), new(0, 0, 2, 116), new(0, 0, 4, 114),
        };

        // XY = left boot, ZW = right boot in the unmirrored sprite.
        private static readonly Vector4[] FlameJets =
        {
            new(-34, 44, 0, 42), new(-32, 44, 6, 43), new(-30, 43, 7, 42), new(-30, 45, 9, 44), new(-28, 43, 9, 43),
            new(0, 0, 14, 50), new(0, 0, 13, 47), new(-29, 45, 0, 0), new(-26, 45, 0, 0), new(-29, 44, 2, 44),
            new(0, 0, 34, 54), new(0, 0, 35, 51), new(0, 0, 35, 51), new(0, 0, 33, 50), new(0, 0, 35, 51),
            new(7, 44, 31, 45), new(7, 44, 31, 45), new(-3, 37, 30, 43), new(7, 45, 33, 45), new(8, 45, 33, 44),
            new(-3, 33, 37, 33), new(-3, 34, 34, 34), new(-3, 33, 32, 33), new(-4, 35, 32, 35), new(-3, 34, 34, 34),
            new(-13, 54, 10, 60), new(-26, 43, 9, 45), new(-23, 42, 10, 44), new(-26, 41, 8, 43), new(-7, 65, 0, 0),
            new(-7, 46, 0, 0), new(-4, 46, 0, 0), new(-6, 46, 0, 0), new(0, 0, 30, 54), new(0, 0, 36, 49),
            new(0, 0, 38, 47), new(0, 0, 53, 49), new(3, 38, 41, 42), new(17, 48, 41, 51), new(7, 29, 59, 41),
            new(17, 45, 41, 49), new(-6, 41, 19, 42), new(-5, 39, 22, 41), new(-7, 38, 20, 41), new(-7, 39, 19, 40),
            new(-16, 44, 0, 0), new(-22, 42, 17, 41), new(-17, 39, 19, 40), new(0, 0, 20, 43), new(-11, 46, 13, 45),
            new(-6, 45, 23, 46), new(3, 45, 30, 45), new(15, 37, 38, 44), new(18, 32, 40, 39), new(9, 44, 39, 44),
            new(9, 33, 40, 37), new(9, 29, 37, 35), new(-1, 35, 29, 36), new(-3, 36, 29, 37), new(1, 32, 30, 33),
        };

        private static Material s_flameFireMaterial;
        private static Mesh s_flameFireQuad;
        private MeshRenderer _flameFire;
        private MaterialPropertyBlock _flameFireProperties;
        private float _flameFirePhase;
        private Sprite _flameFireSprite;
        // 0 = burning, 1 = asleep: the fire dies down to embers while Flame sleeps and flares back on waking.
        private float _flameFireExtinguish;
        private const float FlameFireDimSeconds = 1.6f, FlameFireReigniteSeconds = 0.35f;

        private bool _flameDefeat;
        private float _flameDefeatStart;
        internal const float FlameDim = .24f, FlameFall = .17f;
        internal float FlameDefeatAge => Time.time - _flameDefeatStart;
        private bool FallenFlame => _flameDefeat && FlameDefeatAge >= FlameDim;

        internal void BeginFlameDefeat()
        {
            // Do not stand back up or rekindle if defeated while already on the ground.
            bool grounded = _showingFlameSleep || (_sleeping && _hdFrames == null);
            _flameDefeatStart = Time.time - (grounded ? FlameDim + FlameFall + .11f : 0f);
            _flameDefeat = _defeated = true;
            _defeatStartedAt = AnimationTime;
            _walking = _casting = _sleeping = false;
            _progress = 1f;
        }

        private void PresentFlameFire(int frame)
        {
            if (!_flameFire || (uint)frame >= FlameSockets.Length) return;

            if ((_defeated && (!_flameDefeat || FallenFlame)) || !_renderer.enabled || _renderer.color.a <= 0.01f)
            {
                HideFlameFire();
                return;
            }

            _flameFire.enabled = true;
            _flameFire.transform.localScale = new Vector3(_renderer.flipX ? -1f : 1f, 1f, 1f);
            _flameFire.sortingLayerID = _renderer.sortingLayerID;
            _flameFire.sortingOrder = _renderer.sortingOrder + 1;
            var sprite = _renderer.sprite;
            if (_flameFireSprite != sprite)
            {
                _flameFireSprite = sprite;
                var bounds = sprite.bounds;
                var atlas = sprite.texture;
                var rect = sprite.rect;
                float ppu = sprite.pixelsPerUnit;
                _flameFireProperties.SetTexture(FlameBodyId, atlas);
                _flameFireProperties.SetVector(FlameBodyUvId, new Vector4(ppu / atlas.width, ppu / atlas.height,
                    (rect.x - bounds.min.x * ppu) / atlas.width, (rect.y - bounds.min.y * ppu) / atlas.height));
                _flameFireProperties.SetVector(FlameBodyBoundsId,
                    new Vector4(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y));
                _flameFireProperties.SetVector(FlameSocketId, FlameSockets[frame] / FlameSocketPixelsPerUnit);
                _flameFireProperties.SetVector(FlameJetId, FlameJets[frame] / FlameSocketPixelsPerUnit);
            }
            float target = _sleeping ? 1f : 0f;
            if (_flameDefeat)
                _flameFireExtinguish = Mathf.Max(_flameFireExtinguish, Mathf.Clamp01(FlameDefeatAge / FlameDim));
            else
                _flameFireExtinguish = Mathf.MoveTowards(_flameFireExtinguish, target,
                    Time.deltaTime / (target > _flameFireExtinguish ? FlameFireDimSeconds : FlameFireReigniteSeconds));
            _flameFireProperties.SetVector(FlameMotionId,
                new Vector4(AnimationTime, _renderer.color.a, _flameFirePhase, _flameFireExtinguish));
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_flameFire, _flameFireProperties);
        }

        private void CreateFlameFire()
        {
            if (!s_flameFireMaterial)
            {
                var shader = AssetMode.Load<Shader>("Shaders/FlameFireHD");
                if (!shader) return;
                s_flameFireMaterial = new Material(shader)
                {
                    name = "Flame HD fire",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
            if (!s_flameFireQuad)
            {
                // The retail spawn_animated_monster uses child displays and animation
                // entries 0x19–0x1B for fire. One quad carries all of the HD flames.
                s_flameFireQuad = new Mesh
                {
                    name = "Flame HD fire quad",
                    hideFlags = HideFlags.HideAndDontSave,
                    vertices = new Vector3[]
                    {
                        new(-0.39f, -0.10f, 0), new(0.39f, -0.10f, 0),
                        new(-0.39f, 0.72f, 0), new(0.39f, 0.72f, 0)
                    },
                    triangles = new[] { 0, 2, 1, 1, 2, 3 }
                };
                s_flameFireQuad.UploadMeshData(true);
            }

            var fire = new GameObject("Flame HD animated fire");
            fire.layer = _renderer.gameObject.layer;
            fire.transform.SetParent(_renderer.transform, false);
            fire.transform.localPosition = new Vector3(0, 0, -0.012f);
            fire.AddComponent<MeshFilter>().sharedMesh = s_flameFireQuad;
            _flameFire = fire.AddComponent<MeshRenderer>();
            _flameFire.sharedMaterial = s_flameFireMaterial;
            _flameFire.shadowCastingMode = ShadowCastingMode.Off;
            _flameFire.receiveShadows = false;
            _flameFire.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _flameFireProperties = new MaterialPropertyBlock();
            _flameFirePhase = (GetEntityId().GetHashCode() & 255) * 0.041f;
            _flameFire.enabled = false;
        }

        private void HideFlameFire()
        {
            if (_flameFire) _flameFire.enabled = false;
        }

        private void ReleaseFlameFire()
        {
            if (!_flameFire) return;
            HideFlameFire();
            var fire = _flameFire.gameObject;
            _flameFire = null;
            _flameFireProperties = null;
            _flameFireSprite = null;
            if (Application.isPlaying) Destroy(fire);
            else DestroyImmediate(fire);
        }
    }
}
