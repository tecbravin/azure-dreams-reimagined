using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Visual-only rendering for the Golem's native flying effect. The caller owns timing and
    /// calls Sample(progress); this component never starts a coroutine or advances itself.
    /// </summary>
    public sealed class GolemRocketPunchView : MonoBehaviour
    {
        public const int NativeTicksPerFrame = 2;
        public const int NativeFrameCount = 16;
        public const int NativeAnimationTicks = NativeTicksPerFrame * NativeFrameCount;
        public const float ImpactProgress = 0.5f;

        private const int ClassicCell = 96, HdCell = 128;
        private const int AtlasColumns = 4;
        private const int AtlasRows = 4;
        private const string AtlasPath = "Monsters/NativeEffects/GolemRocketPunch";
        private static Sprite[] _sharedFrames;
        private static Texture2D _sharedAtlas;
        private static bool _sharedHd;
        private static Material _sharedLineMaterial;
        private static int _activeViews;

        private readonly LineRenderer[] _streaks = new LineRenderer[7];
        private SpriteRenderer _projectile;
        private bool _finishing;
        private bool _holdsSharedAssets;

        /// <summary>
        /// Creates the view under owner. The sprite source is used only to match draw order and
        /// orientation; both atlases follow the timing of native animation entry 0x3F.
        /// </summary>
        public static GolemRocketPunchView Create(
            Transform owner,
            MonsterTurnSpriteView source,
            Vector3 from,
            Vector3 to,
            Camera camera)
        {
            if (!owner || !source || !TryLoadFrames()) return null;

            var viewObject = new GameObject("Golem Native Rocket Punch");
            viewObject.transform.SetParent(owner, false);
            var view = viewObject.AddComponent<GolemRocketPunchView>();
            _activeViews++;
            view._holdsSharedAssets = true;
            view.Initialize(source, from, to, camera);
            return view;
        }

        private Vector3 _from;
        private Vector3 _to;
        private Vector3 _lineAxis0;
        private Vector3 _lineAxis1;
        private Vector3 _lineAxis2;
        private float _pathDistance;

        private void Initialize(MonsterTurnSpriteView source, Vector3 from, Vector3 to, Camera camera)
        {
            _from = from;
            _to = to;
            _pathDistance = Vector3.Distance(from, to);

            var sourceRenderer = source.GetComponent<SpriteRenderer>();
            var sourceTransform = source.transform;
            transform.rotation = sourceTransform.rotation;

            var spriteObject = new GameObject("Native animation 0x3F");
            spriteObject.transform.SetParent(transform, false);
            _projectile = spriteObject.AddComponent<SpriteRenderer>();
            SpellGlow.Attach(spriteObject, new Color(1f, .3f, .22f), .5f, 2.6f, 0f);
            _projectile.sprite = _sharedFrames[0];
            _projectile.color = _sharedHd ? Color.white : new Color(1f, 1f, 1f, 0.5f); // Native source colour is RGB 0x80.
            if (sourceRenderer)
            {
                _projectile.sortingLayerID = sourceRenderer.sortingLayerID;
                _projectile.sortingOrder = sourceRenderer.sortingOrder + 2;
            }

            // Native draw_randomized_shaded_polylines emits seven lines along the path. Unity's
            // world-up/right/forward axes are the deterministic, camera-stable version of them.
            var cameraTransform = camera ? camera.transform : sourceTransform;
            _lineAxis0 = cameraTransform.right;
            _lineAxis1 = cameraTransform.up;
            _lineAxis2 = cameraTransform.forward;
            CreateStreaks(sourceRenderer);
            Sample(0f);
        }

        private static bool TryLoadFrames()
        {
            if (_sharedFrames is { Length: NativeFrameCount } && _sharedAtlas) return true;

            var atlas = AssetMode.Load<Texture2D>(AtlasPath);
            if (!atlas) return false;
            var pack = ResidentAtlasPack.Load(AtlasPath, atlas); // the Classic sheet, Tools/pack_sheets.py
            int cellSize = pack != null ? pack.Cell : atlas.width / AtlasColumns;
            if (pack == null && (atlas.width != atlas.height || atlas.width != cellSize * AtlasColumns) || (cellSize != ClassicCell && cellSize != HdCell))
                return false;

            // The HD artwork fills its cell. Classic includes the original transparent margins.
            float pixelsPerUnit = cellSize == HdCell ? HdCell * 3f : ClassicCell;
            _sharedAtlas = atlas;
            _sharedHd = cellSize == HdCell;
            _sharedFrames = new Sprite[NativeFrameCount];
            for (int index = 0; index < NativeFrameCount; index++)
            {
                int x = (index % AtlasColumns) * cellSize;
                int rowFromTop = index / AtlasColumns;
                int y = (AtlasRows - 1 - rowFromTop) * cellSize;
                _sharedFrames[index] = ResidentAtlasPack.Cut(
                    _sharedAtlas, pack, index,
                    new Rect(x, y, cellSize, cellSize),
                    new Vector2(0.5f, 0.5f),
                    pixelsPerUnit);
            }
            return true;
        }

        private void CreateStreaks(SpriteRenderer sourceRenderer)
        {
            var material = SharedLineMaterial();
            for (int i = 0; i < _streaks.Length; i++)
            {
                var lineObject = new GameObject("Native punch trail " + i);
                lineObject.transform.SetParent(transform, false);
                var line = lineObject.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 3;
                line.alignment = LineAlignment.View;
                line.numCapVertices = 0;
                line.numCornerVertices = 0;
                line.startWidth = 0.022f;
                line.endWidth = 0.012f;
                line.startColor = new Color(1f, 0.15f, 0.15f, 0.7f);
                line.endColor = new Color(0.65f, 0.65f, 0.65f, 0.45f);
                line.sharedMaterial = material;
                if (sourceRenderer)
                {
                    line.sortingLayerID = sourceRenderer.sortingLayerID;
                    line.sortingOrder = sourceRenderer.sortingOrder + 1;
                }
                _streaks[i] = line;
            }
        }

        private static Material SharedLineMaterial()
        {
            if (_sharedLineMaterial) return _sharedLineMaterial;
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return null;
            _sharedLineMaterial = new Material(shader)
            {
                name = "Golem Native Punch Trails",
                hideFlags = HideFlags.HideAndDontSave
            };
            return _sharedLineMaterial;
        }

        /// <summary>
        /// Samples the 16-frame, 2-native-tick-per-frame sequence. The projectile reaches its
        /// target at ImpactProgress and returns to the caster during the second half, matching the
        /// staged native target-motion callback. No allocations occur in this method.
        /// </summary>
        public void Sample(float progress)
        {
            if (_finishing || !_projectile) return;
            float t = Mathf.Clamp01(progress);
            int frame = Mathf.Min(NativeFrameCount - 1, (int)(t * NativeFrameCount));
            _projectile.sprite = _sharedFrames[frame];

            float travel = t <= ImpactProgress ? t / ImpactProgress : (1f - t) / ImpactProgress;
            Vector3 position = Vector3.LerpUnclamped(_from, _to, Mathf.Clamp01(travel));
            _projectile.transform.position = position;
            UpdateStreaks(position, t <= ImpactProgress);
        }

        private void UpdateStreaks(Vector3 position, bool outbound)
        {
            float strength = outbound ? 1f : Mathf.Clamp01((1f - Vector3.Distance(_from, position) /
                Mathf.Max(_pathDistance, 0.0001f)) * 2f);
            for (int i = 0; i < _streaks.Length; i++)
            {
                var line = _streaks[i];
                if (!line) continue;
                line.enabled = strength > 0.001f;
                if (!line.enabled) continue;

                Vector3 axis = i == 6 ? Vector3.zero : (i / 2) switch
                {
                    0 => _lineAxis0,
                    1 => _lineAxis1,
                    _ => _lineAxis2
                };
                float sign = i == 6 ? 0f : (i % 2 == 0 ? -1f : 1f);
                float offset = i == 6 ? 0f : (0.03125f + (i % 3) * 0.03125f) * sign;
                float spread = Mathf.Min(1f, _pathDistance) * strength;
                Vector3 sourcePoint = _from + axis * (offset * 0.5f);
                Vector3 centerPoint = Vector3.LerpUnclamped(_from, position, 0.5f) + axis * (offset + spread * 0.08f);
                Vector3 endPoint = position - axis * (offset * 0.5f);
                line.SetPosition(0, sourcePoint);
                line.SetPosition(1, centerPoint);
                line.SetPosition(2, endPoint);
            }
        }

        /// <summary>Immediately removes the effect view. Call when the externally owned sample ends.</summary>
        public void Finish()
        {
            if (_finishing) return;
            _finishing = true;
            HideRenderers();
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
            ReleaseSharedAssets();
        }

        private void OnDisable()
        {
            if (_finishing) return;
            _finishing = true;
            HideRenderers();
            if (Application.isPlaying) Destroy(gameObject);
            ReleaseSharedAssets();
        }

        private void OnDestroy()
        {
            HideRenderers();
            ReleaseSharedAssets();
        }

        private void ReleaseSharedAssets()
        {
            if (!_holdsSharedAssets) return;
            _holdsSharedAssets = false;
            _activeViews = Mathf.Max(0, _activeViews - 1);
            if (_activeViews != 0) return;

            if (_sharedFrames != null)
            {
                for (int i = 0; i < _sharedFrames.Length; i++)
                {
                    var frame = _sharedFrames[i];
                    if (!frame) continue;
                    Rendering.SpriteCells.Remove(frame);
                    if (Application.isPlaying) Destroy(frame);
                    else DestroyImmediate(frame);
                }
            }
            _sharedFrames = null;
            _sharedAtlas = null;
            if (_sharedLineMaterial)
            {
                if (Application.isPlaying) Destroy(_sharedLineMaterial);
                else DestroyImmediate(_sharedLineMaterial);
                _sharedLineMaterial = null;
            }
        }

        private void HideRenderers()
        {
            if (_projectile) _projectile.enabled = false;
            for (int i = 0; i < _streaks.Length; i++)
                if (_streaks[i]) _streaks[i].enabled = false;
        }
    }
}
