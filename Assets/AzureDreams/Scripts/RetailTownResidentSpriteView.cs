using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;
using Unity.Collections;

namespace AzureDreamsReimagined
{
    /// <summary>Assembled retail field sprites with their original timed sequences.</summary>
    [DefaultExecutionOrder(10), DisallowMultipleComponent]
    public sealed partial class RetailTownResidentSpriteView : MonoBehaviour
    {
        [Serializable] private sealed class Sequence
        {
            public int[] frames;
            public int[] ticks;
            public bool loop;
            [NonSerialized] public int totalTicks;
        }

        [Serializable] private sealed class Clip
        {
            public string key;
            public Sequence[] directions;
        }

        [Serializable] private sealed class Bank
        {
            public int cellSize, columns, frameCount;
            public float pivotX, pivotY, ticksPerSecond, groundingPixels;
            public float pixelsPerUnitScale; // Optional HD overlay scale; absent native manifests retain 1x.
            public bool idleBreathing = false;
            // Optional per-cel HD calibration. Native banks omit these and retain 1x.
            public float[] frameScales;
            // Horizontal correction after the height/ground calibration, for uneven HD proportions.
            public float[] frameWidthScales;
            public int[] frameOpaqueTopPixels; // Offline alpha>16 top+1, in bottom-up cell pixels.
            public Vector2[] framePivots;
            public Clip[] clips;
        }

        [SerializeField] private Texture2D _atlas;
        [SerializeField] private TextAsset _animationData;
        // Retail field cels are 1 px = 1/48 unit, but SpawnActor enlarges Koh's sprite by 1.8x
        // (KohVisualScale). Residents use the same on-screen pixel size by lowering the
        // pixels-per-unit instead of scaling or resampling the texture: every cel pixel stays square.
        internal const float KohVisualScale = 1.8f;
        internal const float TownPixelsPerUnit = 48f / KohVisualScale;
        [SerializeField, Min(1f)] private float _pixelsPerUnit = TownPixelsPerUnit;
        private Sprite[] _frames;
        private ResidentAtlasPack _pack; // null: the sheet is the plain grid of cells
        private Bank _bank;
        private Clip _clip;
        private SpriteRenderer _renderer;
        private Camera _camera;
        private double _ticks;
        private bool _moving, _explicitClip, _childBank, _childRunning;
        private Sprite[] _externalFrames;
        private Texture2D _externalTexture;
        private int[] _externalTicks;
        private int _externalFixedColumn = -1;
        private float _runDistance;
        private Vector3 _lastPosition;
        internal bool UsesAtlas(Texture2D atlas) => _atlas == atlas && _frames != null;
        internal bool UsesResidentPath(string path) => _residentArtPath == path && (_frames != null || _residentArtSuspended);
        internal bool UsesArt(Texture2D atlas, TextAsset data, string path) =>
            UsesAtlas(atlas) && _animationData == data && _residentArtPath == path;

        public void Configure(Texture2D atlas, TextAsset animations, float pixelsPerUnit = TownPixelsPerUnit) =>
            ConfigureArt(atlas, animations, pixelsPerUnit, atlas ? ResidentArtPath(atlas.name) : null);

        internal void ConfigureArt(Texture2D atlas, TextAsset animations, float pixelsPerUnit, string artPath)
        {
            string previousArtPath = _residentArtPath;
            _residentArtSuspended = false;
            bool reuseHdRenderer = _renderer && _atlas && atlas && artPath != null && artPath == _residentArtPath;
            _residentArtPath = artPath;
            // A resident can be reconfigured (e.g. a town bank replaced by a scene-specific
            // minigame bank in the casino or gym): drop the previous frames and visual.
            if (_frames != null)
            {
                if (_renderer && _bank != null && (_bank.idleBreathing || _bank.frameWidthScales is { Length: > 0 }))
                    SetSeated(_seated);
                ReleaseExternalFrames();
                ReleaseFrames();
                if (_renderer && !reuseHdRenderer) ReleaseFieldObject(_renderer.gameObject);
                _frames = null;
                if (!reuseHdRenderer) _renderer = null;
                _clip = null;
                _bank = null;
            }
            _atlas = atlas;
            _animationData = animations;
            _childBank = animations && (animations.name is "miru" or "kiku");
            if (previousArtPath != artPath && previousArtPath != null)
                StreamedTextures.ReleaseOwnerPath(previousArtPath, this);
            _pixelsPerUnit = pixelsPerUnit;
            Awake();
        }

        private void Awake()
        {
            if (_frames != null) return;
            ResolveResidentArtAssets();
            _visibleBodyHeight = -1f;
            if (!_atlas || !_animationData) return;
            _bank = GetSharedResidentBank(_animationData);
            _pack = ResidentAtlasPack.Load(_residentArtPath, _atlas, _bank?.cellSize ?? 0, _bank?.columns ?? 0, _bank?.frameCount ?? 0);
            if (!ValidBankForAtlas())
            {
                Debug.LogError("Invalid retail town sprite animation bank.", this);
                return;
            }
            _frames = new Sprite[_bank.frameCount];
            for (int i = 0; i < _frames.Length; i++)
            {
                var rectangle = new Rect((i % _bank.columns) * _bank.cellSize,
                    _atlas.height - (i / _bank.columns + 1) * _bank.cellSize,
                    _bank.cellSize, _bank.cellSize);
                // Align the lowest standing/walking foot pixel with the actor's floor anchor.
                // One constant per bank preserves the original animation's bounce and scale.
                var pivot = new Vector2(_bank.pivotX, _bank.pivotY - _bank.groundingPixels / _bank.cellSize);
                if (_bank.framePivots != null && i < _bank.framePivots.Length)
                    pivot = _bank.framePivots[i];
                float frameScale = _bank.frameScales != null && i < _bank.frameScales.Length && _bank.frameScales[i] > 0f
                    ? _bank.frameScales[i] : 1f;
                float framePixelsPerUnit = _pixelsPerUnit * (_bank.pixelsPerUnitScale > 0f ? _bank.pixelsPerUnitScale : 1f) / frameScale;
                var cellPivot = pivot * _bank.cellSize;
                if (_pack != null)
                {
                    // Same picture in the same place: only the empty margin of the cell is left out of the quad.
                    rectangle = _pack.Frames[i];
                    pivot = (cellPivot - _pack.Offsets[i]) / rectangle.size;
                }
                _frames[i] = Sprite.Create(_atlas, rectangle, pivot, framePixelsPerUnit, 0, SpriteMeshType.FullRect);
                if (_pack != null)
                    Rendering.SpriteCells.Add(_frames[i], new Bounds((Vector2.one * (_bank.cellSize * .5f) - cellPivot) / framePixelsPerUnit,
                        new Vector3(_bank.cellSize / framePixelsPerUnit, _bank.cellSize / framePixelsPerUnit, _frames[i].bounds.size.z)));
                _frames[i].name = name + " retail frame " + i;
            }
            if (!_renderer)
            {
                var visual = new GameObject("Retail field sprite");
                visual.transform.SetParent(transform, false);
                _renderer = visual.AddComponent<SpriteRenderer>();
            }
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            // A soft foot contact avoids projecting the full billboard onto the town pavement.
            if (TryGetComponent<Rendering.ActorGroundShadow>(out var groundShadow))
                groundShadow.SoftContactOnly = true;
            _lastPosition = transform.position;
            if (!SelectClip("idle"))
            {
                Debug.LogError("Retail town sprite bank has no idle sequence.", this);
                return;
            }
            PresentFrame(_clip.directions.Length == 8 ? 2 : 1);
            if (_seated) SetSeated(true);
            ApplyTheaterCostume();
            StreamedArtWait.Begin(this, _renderer, RedesignedArtMissing);
        }

        private bool ValidBankForAtlas()
        {
            return _bank != null && _atlas && (_pack != null ||
                _atlas.width >= _bank.columns * _bank.cellSize &&
                _atlas.height >= ((_bank.frameCount + _bank.columns - 1) / _bank.columns) * _bank.cellSize);
        }

        private void ReleaseFrames()
        {
            foreach (var frame in _frames)
            {
                Rendering.SpriteCells.Remove(frame);
                if (frame) ReleaseFieldObject(frame);
            }
        }

        internal bool ShowFrontPose { get; set; }

        internal void Present(Vector3 direction, bool moving, bool running = false, float distance = 0f)
        {
            _childRunning = _childBank && moving && running;
            _runDistance = distance;
            _moving = moving;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            // Choose the clip once in LateUpdate. NPC patrol can report idle
            // before a story coroutine reports movement in the same frame.
            // Selecting here would restart the walking sequence every frame.
        }

        /// <summary>Plays an extracted clip; loop/hold and per-frame duration come from the disc.</summary>
        public bool PlayClip(string key)
        {
            if (!SelectClip(key)) return false;
            _externalTicks = null;
            _externalFixedColumn = -1;
            _explicitClip = true;
            _ticks = 0;
            return true;
        }

        /// <summary>Plays a 3x5 external attack sheet (front, front-left, left, back-left, back) on this resident's renderer.</summary>
        internal bool PlayExternalAttack(Texture2D sheet, int[] ticks, int fixedColumn = -1)
        {
            if (!sheet || _bank == null || ticks == null || ticks.Length != 3 ||
                sheet.width < 3 || sheet.height < 5)
                return false;
            // Tools/pack_sheets.py; read only when the frames have to be cut again.
            bool cut = _externalTexture != sheet || _externalFrames == null || _externalFrames.Length != 15;
            var pack = cut ? ResidentAtlasPack.Load("Tower/" + sheet.name, sheet) : null;
            if (cut && (pack != null ? pack.Frames.Length != 15 : sheet.width % 3 != 0 || sheet.height % 5 != 0)) return false;
            int cellW = pack != null ? pack.Cell : sheet.width / 3;
            int cellH = pack != null ? pack.Cell : sheet.height / 5;
            if (cut)
            {
                ReleaseExternalFrames();
                _externalTexture = sheet;
                _externalFrames = new Sprite[15];
                var pivot = new Vector2(_bank.pivotX, _bank.pivotY - _bank.groundingPixels / _bank.cellSize);
                float bankScale = _bank.pixelsPerUnitScale > 0f ? _bank.pixelsPerUnitScale : 1f;
                float cellScale = _bank.cellSize > 0 ? (float)cellW / _bank.cellSize : 1f;
                float ppu = _pixelsPerUnit * bankScale * cellScale;
                for (int r = 0; r < 5; r++)
                    for (int c = 0; c < 3; c++)
                        _externalFrames[r * 3 + c] = ResidentAtlasPack.Cut(sheet, pack, r * 3 + c,
                            new Rect(c * cellW, (4 - r) * cellH, cellW, cellH), pivot, ppu);
            }
            _externalTicks = ticks;
            _externalFixedColumn = fixedColumn;
            _ticks = 0;
            _explicitClip = true;
            return true;
        }

        private void ReleaseExternalFrames()
        {
            if (_externalFrames != null)
                foreach (var frame in _externalFrames)
                    if (frame) { Rendering.SpriteCells.Remove(frame); ReleaseFieldObject(frame); }
            _externalFrames = null;
            _externalTexture = null;
            _externalTicks = null;
            _externalFixedColumn = -1;
        }

        public string CurrentClip => _clip?.key;
        public bool PlayingExplicitClip => _explicitClip;

        public void ResumeLocomotion()
        {
            _externalTicks = null;
            _externalFixedColumn = -1;
            _explicitClip = false;
            SelectClip(_moving ? "walk" : "idle");
        }

        private bool SelectClip(string key)
        {
            if (_bank?.clips == null) return false;
            if (_clip?.key == key) return true;
            foreach (var clip in _bank.clips)
                if (clip.key == key)
                {
                    _clip = clip;
                    _ticks = !_explicitClip && key == "idle" ? (GetHashCode() & 63) * 1.37 : 0;
                    return true;
                }
            return false;
        }

        private bool _poolSwimming;
        private bool _seated;
        private Sprite[] _seatBank;
        private float _seatHip;
        private MaterialPropertyBlock _seatProperties;
        private static readonly int SeatHipId = Shader.PropertyToID("_SeatHip");

        // Sprite.Create gives each resident its own quads. Split at knee and hip once per
        // bank so the vertex shader can fold just the legs, keeping the atlas UVs intact.
        private void PrepareChairPose()
        {
            if (_frames == null || _frames == _seatBank) return;
            _seatBank = _frames;
            _seatHip = Mathf.Clamp(VisibleBodyHeight() * .41f, .54f, .82f);
            var vertices = new Vector3[8];
            ushort[] indices = { 0,2,1, 1,2,3, 2,4,3, 3,4,5, 4,6,5, 5,6,7 };
            using var triangles = new NativeArray<ushort>(indices, Allocator.Temp);
            using var positions = new NativeArray<Vector3>(8, Allocator.Temp);
            foreach (var frame in _frames)
            {
                if (!frame) continue;
                float w = frame.rect.width, h = frame.rect.height;
                float hip = Mathf.Clamp(frame.pivot.y + _seatHip * frame.pixelsPerUnit, 2f, h - 1f);
                float knee = Mathf.Clamp(frame.pivot.y + .52f * _seatHip * frame.pixelsPerUnit, 1f, hip - 1f);
                for (int i = 0; i < 4; i++)
                {
                    float y = i == 0 ? 0f : i == 1 ? knee : i == 2 ? hip : h;
                    vertices[2*i] = new Vector2(0,y);
                    vertices[2*i+1] = new Vector2(w,y);
                }
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] = (vertices[i] - (Vector3)frame.pivot) / frame.pixelsPerUnit;
                positions.CopyFrom(vertices);
                frame.SetVertexCount(vertices.Length);
                frame.SetVertexAttribute(VertexAttribute.Position, positions);
                frame.SetIndices(triangles);
            }
        }
        internal void SetSeated(bool seated)
        {
            _seated = seated;
            if (!_renderer) return;
            _renderer.transform.localScale = Vector3.one;
            if (!seated && _seatProperties == null) return;
            if (seated) PrepareChairPose();
            _seatProperties ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_seatProperties);
            _seatProperties.SetFloat(SeatHipId, seated ? _seatHip : 0f);
            Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _seatProperties);
        }
        private static readonly int PoolWaterHeightId = Shader.PropertyToID("_PoolWaterHeight");
        private float _poolWaterHeight;
        private Material _poolSpriteMaterial, _drySpriteMaterial;
        private MaterialPropertyBlock _poolSpriteProperties;
        internal void PresentPoolSwimming(bool swimming, float waterHeight)
        {
            _poolSwimming = swimming;
            _poolWaterHeight = waterHeight;
        }

        private string _weedyCheckedPath;
        private bool _isWeedyArt;
        private float _lastWalkSeen = float.NegativeInfinity;

        private void LateUpdate()
        {
            if (!TickResidentLease()) return;
            if (!_renderer || _clip == null) return;
            // Scripted residents can move without a patrol/locomotion call.
            Vector3 displacement = transform.position - _lastPosition;
            _lastPosition = transform.position;
            displacement.y = 0;
            if (!_explicitClip)
            {
                bool displaced = displacement.sqrMagnitude > 0.000001f && displacement.sqrMagnitude < 1f;
                if (displaced && !_moving && !_seated) transform.rotation = Quaternion.LookRotation(displacement, Vector3.up);
                if (_moving || displaced) _lastWalkSeen = Time.time;
                // Brief gaps between scripted steps should not restart the idle/walk clips.
                bool walking = !_seated && (_moving || displaced || Time.time - _lastWalkSeen < .12f);
                SelectClip(walking ? "walk" : "idle");
            }
            if (!ReferenceEquals(_weedyCheckedPath, _residentArtPath))
            {
                _weedyCheckedPath = _residentArtPath;
                _isWeedyArt = _residentArtPath == "Town/Residents/Retail/wedy";
            }
            float idleRate = _isWeedyArt && _clip.key == "idle" ? .5f : 1f;
            _ticks += Time.deltaTime * _bank.ticksPerSecond * idleRate;
            _camera = Rendering.ActorVisualBudget.Camera;
            if (!Rendering.ActorVisualBudget.IsVisible(_renderer, transform.position)) return;
            UpdatePoolWaterline();
            int direction = _clip.directions.Length == 8 ? 2 : 1;
            if (_camera)
            {
                Vector3 forward = Rendering.ActorVisualBudget.ViewerForwardFlat;
                float side = Vector3.Dot(_seated ? Vector3.forward : transform.forward, Rendering.ActorVisualBudget.ViewerRight);
                float depth = Vector3.Dot(_seated ? Vector3.forward : transform.forward, forward);
                if (!ShowFrontPose) direction = FieldSpriteDirection(side, depth, _clip.directions.Length);
                var billboard = Rendering.CameraFacingSprite.Billboard(_camera);
                if (_renderer.transform.rotation != billboard) _renderer.transform.rotation = billboard;
            }
            // Owner-requested calmer Weedy idle; locomotion and scripted actions retain native timing.
            PresentFrame(direction);
        }

        private float _visibleBodyHeight = -1f;

        /// <summary>World height from the feet to the opaque top of the displayed frame.</summary>
        internal float VisibleBodyHeight()
        {
            var measuredSprite = _renderer ? _renderer.sprite : null;
            if (measuredSprite && _bank?.frameOpaqueTopPixels != null && _frames != null &&
                _bank.frameOpaqueTopPixels.Length == _frames.Length)
            {
                // This query is infrequent (pool/prologue). No texture readback or
                // atlas-sized allocation; use the actual frame's pivot/PPU/scale.
                for (int i = 0; i < _frames.Length && i < _bank.frameOpaqueTopPixels.Length; i++)
                    if (_frames[i] == measuredSprite)
                    {
                        int top = _bank.frameOpaqueTopPixels[i];
                        float below = _pack != null ? _pack.Offsets[i].y : 0f; // margin of the cell under the packed picture
                        if (top < 0 || top > (_pack != null ? _bank.cellSize : measuredSprite.rect.height)) break;
                        float heightPixels = top > 0 ? Mathf.Max(8f, top - below - measuredSprite.pivot.y) : 42f;
                        return heightPixels / Mathf.Max(1f, measuredSprite.pixelsPerUnit) *
                            Mathf.Abs(_renderer.transform.lossyScale.y);
                    }
            }
            if (_visibleBodyHeight > 0f) return _visibleBodyHeight;
            float scale = _renderer ? Mathf.Abs(_renderer.transform.lossyScale.y) : 1f;
            float pixels = 42f;
            var sprite = _renderer ? _renderer.sprite : null;
            // Older/custom banks without offline measurements use a stable local
            // estimate. Never stall the render thread to read an atlas at runtime.
            float ppu = sprite ? sprite.pixelsPerUnit : _pixelsPerUnit;
            _visibleBodyHeight = pixels / Mathf.Max(1f, ppu) * scale;
            return _visibleBodyHeight;
        }

        internal float FloorAnchorOffset { get; set; }

        private void UpdatePoolWaterline()
        {
            if (!_poolSwimming)
            {
                if (_poolSpriteMaterial && _renderer.sharedMaterial == _poolSpriteMaterial)
                    _renderer.sharedMaterial = _drySpriteMaterial;
                var targetPos = Vector3.up * (FloorAnchorOffset + (_seated ? .025f : 0f));
                if (_renderer.transform.localPosition != targetPos) _renderer.transform.localPosition = targetPos;
                return;
            }

            // Half submerged: the waterline sits at the waist of THIS sprite (bodies differ a
            // lot: Nico's cels are much shorter than the grandpa's). The shader hides the submerged
            // portion even when transparent sprite and water sorting disagree.
            // Only the legs and hips under water; capped so a mis-measured (too tall) frame never sinks
            // a resident past the waist.
            float waistHeight = Mathf.Min(VisibleBodyHeight() * .35f, .55f);
            float bob = Mathf.Sin(Time.time * 2.8f) * .02f;
            var position = transform.position;
            position.y = _poolWaterHeight - waistHeight + bob;
            _renderer.transform.position = position;
            if (!_poolSpriteMaterial)
            {
                var shader = AssetMode.Load<Shader>("Shaders/PoolResident");
                if (!shader) return;
                _poolSpriteMaterial = new Material(shader) { name = "Pool resident waterline" };
                _poolSpriteProperties = new MaterialPropertyBlock();
            }
            if (_renderer.sharedMaterial != _poolSpriteMaterial)
            {
                _drySpriteMaterial = _renderer.sharedMaterial;
                _renderer.sharedMaterial = _poolSpriteMaterial;
            }
            _renderer.GetPropertyBlock(_poolSpriteProperties);
            _poolSpriteProperties.SetFloat(PoolWaterHeightId, _poolWaterHeight);
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _poolSpriteProperties);
        }

        private static int FieldSpriteDirection(float side, float depth, int directions)
        {
            if (directions == 8)
            {
                // Native eight-direction order: left, front-left, front, front-right,
                // right, back-right, back, back-left. Repeated side chains mirror.
                int octant = Mathf.RoundToInt(Mathf.Atan2(side, -depth) * Mathf.Rad2Deg / 45f) & 7;
                return (octant + 2) & 7;
            }
            return Mathf.Abs(side) > Mathf.Abs(depth) ? (side >= 0f ? 2 : 0) : (depth > 0f ? 3 : 1);
        }

        private void PresentFrame(int direction)
        {
            _presentedDirection = direction;
            if (_externalFrames != null && _externalTicks != null)
            {
                int row = direction switch { 2 => 0, 1 or 3 => 1, 0 or 4 => 2, 5 or 7 => 3, _ => 4 };
                int extEntry = 0;
                if (_externalFixedColumn >= 0)
                {
                    extEntry = Math.Min(_externalFixedColumn, 2);
                }
                else
                {
                    int extTotal = _externalTicks[0] + _externalTicks[1] + _externalTicks[2];
                    double extTime = Math.Min(_ticks, extTotal - 0.001);
                    while (extEntry + 1 < _externalTicks.Length && extTime >= _externalTicks[extEntry])
                        extTime -= _externalTicks[extEntry++];
                }
                _renderer.sprite = _externalFrames[row * 3 + extEntry];
                _renderer.flipX = direction is >= 3 and <= 5;
                return;
            }
            var sequence = _clip.directions[direction];
            int total = sequence.totalTicks;
            if (total <= 0)
            {
                foreach (int ticks in sequence.ticks) total += ticks;
                sequence.totalTicks = total;
            }
            double time = sequence.loop ? _ticks % total : Math.Min(_ticks, total - 0.001);
            int entry = 0;
            while (entry + 1 < sequence.frames.Length && time >= sequence.ticks[entry])
                time -= sequence.ticks[entry++];
            // Fountain patrol supplies cumulative distance. Keep the eight poses, but
            // shorten the feet-together frames (3 and 7) to give each stride a flight phase.
            if (_childRunning && !_explicitClip && _clip.key == "walk" && sequence.frames.Length == 8)
            {
                const float stride = .8f;
                float phase = Mathf.Repeat(_runDistance / stride, 2f);
                entry = (phase >= 1f ? 4 : 0) + (int)((phase % 1f) * 3.4f);
            }
            int frameIndex = sequence.frames[entry];
            if (_frames == null || frameIndex >= _frames.Length) return; // sprites lost to a script reload; the next load refills them
            _renderer.sprite = _frames[frameIndex];
            // HD banks whose original idle slots contain strides use a planted pose.
            // Keep the pivot fixed and restore normal height on the first walking frame.
            var widths = _bank.frameWidthScales;
            if (_bank.idleBreathing || widths is { Length: > 0 })
            {
                float width = widths != null && frameIndex < widths.Length && widths[frameIndex] > 0f
                    ? widths[frameIndex] : 1f;
                float height = 1f;
                if (_bank.idleBreathing && !_poolSwimming && (_clip.key == "idle" || _clip.key == "action_05"))
                    height *= 1f - .005f * (1f - Mathf.Cos((float)(_ticks % 108d) * (2f * Mathf.PI / 108f)));
                _renderer.transform.localScale = new Vector3(width, height, 1f);
            }
            ApplyTheaterCostume();
            // The source side chain faces left; the opposite direction mirrors it.
            _renderer.flipX = _clip.directions.Length == 8 ? direction is >= 3 and <= 5 : direction == 2;
        }

        private void OnDestroy()
        {
            ReleaseExternalFrames();
            if (_poolSpriteMaterial) ReleaseFieldObject(_poolSpriteMaterial);
            if (_frames != null)
                foreach (var frame in _frames)
                    if (frame) ReleaseFieldObject(frame);
            if (_renderer) _renderer.sprite = null;
            _atlas = null;
            StreamedTextures.ReleaseOwner(this);
        }
    }
}
