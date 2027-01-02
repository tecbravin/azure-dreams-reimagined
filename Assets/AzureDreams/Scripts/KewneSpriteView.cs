using UnityEngine;

namespace AzureDreamsReimagined
{
    [DefaultExecutionOrder(10)]
    public sealed partial class KewneSpriteView : MonoBehaviour
    {
        internal float PlaybackSpeed { get; set; } = 1f;
        private float AnimationTime => Time.time * PlaybackSpeed;
        private static readonly int[] Rows = { 4, 3, 2, 1, 0, 1, 2, 3 };
        // Register the side cycle on Kewne's body so the tail swing does not shift the sprite.
        private static readonly int[] SideBodyPivotPixels = { 27, 27, 26, 23, 29, 27, 25, 25 };
        [SerializeField] private Texture2D _atlas;
        [SerializeField] private Texture2D _actionsAtlas;
        [SerializeField] private Texture2D _retailActionsAtlas;
        private Texture2D _frameAtlas, _actionFrameAtlas, _retailFrameAtlas;
        private Sprite[] _retailActions;
        private float _castProgress = 1f;
        private bool _sleeping, _exhausted, _paralyzed;

        internal void PresentCast(Vector2 direction, float progress)
        {
            Face(direction);
            _castProgress = progress;
        }

        internal bool PresentStatus(bool sleeping, bool exhausted, bool paralyzed)
        {
            bool canPresent = _frames != null && (!sleeping || _retailActions != null || _hdFrames != null);
            _paralyzed = canPresent && paralyzed;
            if (!canPresent) return false;
            _sleeping = sleeping;
            _exhausted = exhausted;
            return true;
        }
        private Sprite[] _frames;
        private Sprite[] _actions;
        private bool _townFlight;

        internal void SetTownFlight() => _townFlight = true;
        // Lying on the floor: no hover bob while he sleeps there.
        private bool _downed;
        internal void SetDowned(bool downed) => _downed = downed;
        private SpriteRenderer _renderer;
        private ActorLocomotionView _locomotion;
        private Vector3 _facing = Vector3.back;
        internal Vector2 Facing => new(_facing.x, _facing.z);
        private Vector3 _previousPosition;
        private float _phase;
        private float _townWingPhase;
        private float _townWingRate = 8f;
        private bool _carried;
        private Transform _visual;
        private float _attackProgress = -1f;
        private int _attackHeightOffset;

        public void PresentAttack(Vector2 direction, float progress, int targetHeightOffset = 0)
        {
            Face(direction);
            _attackHeightOffset = targetHeightOffset;
            _attackProgress = progress >= 1f ? -1f : Mathf.Clamp01(progress);
        }
        public void SetCarried(bool carried)
        {
            _carried = carried;
            _phase = 0f;
            _previousPosition = transform.position;
        }

        public void Face(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f) _facing = new Vector3(direction.x, 0f, direction.y);
        }

        internal void PresentMovement(Vector3 direction, bool moving)
        {
            if (!_townFlight && !_carried && _attackProgress < 0f && _castProgress >= 1f &&
                direction.sqrMagnitude > 0.000001f)
                _facing = new Vector3(direction.x, 0f, direction.z);
        }

        private void Awake()
        {
            if (!_atlas || _atlas.width != 512 || _atlas.height != 320) return;
            _previousPosition = transform.position;
            var visual = new GameObject("Kewne Sprite");
            visual.transform.SetParent(transform, false);
            _visual = visual.transform;
            visual.transform.localPosition = Vector3.down * 0.47f;
            _renderer = visual.AddComponent<SpriteRenderer>();
        }

        private void Start()
        {
            _locomotion = GetComponent<ActorLocomotionView>();
            _viewCamera = Camera.main;
            if (_frames == null) SetPalette(2, MonsterPaletteVariant.Enemy);
        }

        internal void SetPalette(int species, MonsterPaletteVariant variant)
        {
            _hdSpecies = species;
            // While the Redesigned HD frames are shown the three Classic sheets are never drawn: build their
            // frames from the source sheets (no 44 ms GPU readback + recolour) and recolour them only when the
            // Classic frames are actually needed (ResolveDeferredClassicPalette, style switch / missing HD).
            bool deferClassic = AssetMode.IsReimagined && species == 2 && (HdFramesAvailable() || HdFramesComing);
            _deferredPalette = deferClassic ? variant : null;
            BuildFrames(deferClassic ? _atlas : MonsterPalettes.Recolor(_atlas, species, variant),
                deferClassic ? _actionsAtlas : MonsterPalettes.Recolor(_actionsAtlas, species, variant));
            RefreshReimaginedPresentation();
            // Never drawn while the HD frames are up: not even loaded (3.7 MB); ResolveDeferredClassicPalette comes back here.
            if (deferClassic && _retailActions == null) return;
            // Loaded on first use instead of through the prefab, so the main scene does not hold it from startup.
            if (_renderer && !_retailActionsAtlas)
                _retailActionsAtlas = AssetMode.LoadLocal<Texture2D>("Monsters/Authored/KewneIndexedActions");
            if (!_renderer || !_retailActionsAtlas) return;
            var pack = ResidentAtlasPack.Load("Monsters/Authored/KewneIndexedActions", _retailActionsAtlas, 96, 20, 100);
            if (pack == null && (_retailActionsAtlas.width != 1920 || _retailActionsAtlas.height != 480)) return;
            var atlas = deferClassic ? _retailActionsAtlas : MonsterPalettes.Recolor(_retailActionsAtlas, species, variant, indexed: true);
            if (_retailFrameAtlas == atlas) return;
            ClearRetailFrames();
            _retailFrameAtlas = atlas;
            MonsterPalettes.Retain(atlas);
            _retailActions = new Sprite[100];
            for (int row = 0; row < 5; row++)
                for (int i = 0; i < 20; i++)
                    _retailActions[row * 20 + i] = ResidentAtlasPack.Cut(atlas, pack, row * 20 + i,
                        new Rect(i * 96, (4 - row) * 96, 96, 96), new Vector2(0.5f, 0.125f), 54f);
        }

        private void BuildFrames(Texture2D atlas, Texture2D actions)
        {
            if (!_renderer || (_frameAtlas == atlas && _actionFrameAtlas == actions)) return;
            ClearFrames();
            _frameAtlas = atlas;
            _actionFrameAtlas = actions;
            MonsterPalettes.Retain(atlas);
            MonsterPalettes.Retain(actions);
            _frames = new Sprite[40];
            for (int row = 0; row < 5; row++)
                for (int i = 0; i < 8; i++)
                {
                    float pivotX = row == 2 ? SideBodyPivotPixels[i] / 64f : 0.5f;
                    _frames[row * 8 + i] = Sprite.Create(atlas, new Rect(i * 64, (4 - row) * 64, 64, 64),
                        new Vector2(pivotX, 0.125f), 54f, 0, SpriteMeshType.FullRect);
                }
            _renderer.sprite = _frames[0];
            if (!actions || actions.width != 576 || actions.height != 320) return;
            _actions = new Sprite[45];
            for (int row = 0; row < 5; row++)
                for (int i = 0; i < 9; i++)
                    _actions[row * 9 + i] = Sprite.Create(actions, new Rect(i * 64, (4 - row) * 64, 64, 64),
                        new Vector2(0.5f, 0.125f), 54f, 0, SpriteMeshType.FullRect);
        }

        private float _stationarySeconds;
        private float _idleBobWeight;
        private float _presentedFacingAngle;
        private bool _presentedFacingReady;
        private float _secondaryScaleY = 1f;
        private float _secondaryScaleVel;
        private Vector3 _baseVisualScale;
        private bool _baseVisualScaleCaptured;
        private float _victoryHopStarted = -10f;
        private const float VictoryHopDuration = 0.48f;

        internal void TriggerVictoryHop()
        {
            if (!AssetMode.IsReimagined) return;
            _victoryHopStarted = Time.time;
            _secondaryScaleVel += 2.8f;
        }

        private void LateUpdate()
        {
            if (_deferredPalette != null && _hdFrames == null && !HdFramesComing) ResolveDeferredClassicPalette(); // the download failed
            if (!_renderer || _frames == null || _frames.Length == 0) return;
            if (!_locomotion) _locomotion = GetComponent<ActorLocomotionView>();
            Vector3 delta = transform.position - _previousPosition;
            _previousPosition = transform.position;
            delta.y = 0f;
            bool moving = !_carried && (
                (_townFlight && delta.sqrMagnitude > 0.000001f) ||
                (_locomotion ? (_locomotion.IsMoving && delta.sqrMagnitude > 1e-9f) : delta.sqrMagnitude > 0.000001f));
            if (moving && !_townFlight && _attackProgress < 0f && _castProgress >= 1f && delta.sqrMagnitude > 1e-9f)
                _facing = delta;
            if (!_townFlight && !_carried && _locomotion && _locomotion.PartyWalking)
            {
                moving = true;
                _phase = _locomotion.PartyStride * 8f;
            }
            else
                _phase = moving ? Mathf.Repeat(_phase + delta.magnitude * 3.36f, 8f) : 0f;
            bool canIdle = !moving && !_carried && _attackProgress < 0f && _castProgress >= 1f && !_exhausted && !_paralyzed;
            _stationarySeconds = canIdle ? _stationarySeconds + Time.deltaTime : 0f;
            bool landingIdle = _stationarySeconds >= 30f;
            bool groundedIdle = _stationarySeconds >= 31f;
            var camera = Rendering.ActorVisualBudget.Camera;
            if (!camera) camera = _viewCamera ? _viewCamera : _viewCamera = Camera.main;
            float targetAngle = Mathf.Atan2(_facing.x, _facing.z) * Mathf.Rad2Deg;
            float angle;
            if (AssetMode.IsReimagined && _presentedFacingReady)
            {
                float turnSpeed = _attackProgress >= 0f ? 2200f : 1500f;
                _presentedFacingAngle = Mathf.MoveTowardsAngle(_presentedFacingAngle, targetAngle, turnSpeed * Time.deltaTime);
                angle = _presentedFacingAngle;
            }
            else
            {
                _presentedFacingAngle = targetAngle;
                _presentedFacingReady = true;
                angle = targetAngle;
            }
            if (camera)
            {
                _renderer.transform.rotation = Rendering.CameraFacingSprite.Billboard(camera);
                angle -= camera.transform.eulerAngles.y;
            }
            int octant = Mathf.RoundToInt(angle / 45f) & 7;
            _renderer.flipX = octant >= 1 && octant <= 3;
            float lunge = 0f;
            float strikeScaleY = 1f;
            if (!_carried && _attackProgress >= 0f)
            {
                float p = Mathf.Clamp01(_attackProgress);
                if (AssetMode.IsReimagined)
                {
                    if (p < 0.20f)
                    {
                        float w = Mathf.SmoothStep(0f, 1f, p / 0.20f);
                        lunge = -0.18f * w;
                        strikeScaleY = Mathf.Lerp(1f, 0.92f, w);
                    }
                    else if (p < 0.48f)
                    {
                        float s = Mathf.SmoothStep(0f, 1f, (p - 0.20f) / 0.28f);
                        lunge = Mathf.Lerp(-0.18f, 1.08f, s);
                        strikeScaleY = Mathf.Lerp(0.92f, 1.09f, s);
                    }
                    else
                    {
                        float r = (p - 0.48f) / 0.52f;
                        float smooth = Mathf.SmoothStep(0f, 1f, r);
                        lunge = Mathf.Lerp(1.08f, 0f, smooth);
                        strikeScaleY = Mathf.Lerp(1.09f, 1f, smooth) - Mathf.Sin(r * Mathf.PI) * 0.035f;
                    }
                }
                else
                {
                    lunge = Mathf.Sin(p * Mathf.PI);
                }
            }
            if (_visual)
            {
                if (AssetMode.IsReimagined && !TowerGameController.ReduceMotionEnabled)
                {
                    float targetScaleY = strikeScaleY;
                    if (_attackProgress < 0f && !_sleeping && !_downed && !_carried)
                        targetScaleY *= 1f + Mathf.Sin(AnimationTime * (moving ? 14f : 4f)) * (moving ? 0.025f : 0.015f);
                    float hopElapsed = Time.time - _victoryHopStarted;
                    if (hopElapsed >= 0f && hopElapsed < VictoryHopDuration)
                        targetScaleY *= 1f + Mathf.Sin(hopElapsed / VictoryHopDuration * Mathf.PI * 2f) * 0.11f;
                    if (!_baseVisualScaleCaptured)
                    {
                        _baseVisualScale = _visual.localScale;
                        _baseVisualScaleCaptured = true;
                    }
                    float dt = Mathf.Min(Time.deltaTime, 0.05f);
                    float force = (targetScaleY - _secondaryScaleY) * 320f - _secondaryScaleVel * 28f;
                    _secondaryScaleVel += force * dt;
                    _secondaryScaleY = Mathf.Clamp(_secondaryScaleY + _secondaryScaleVel * dt, 0.85f, 1.18f);
                    Vector3 s = _baseVisualScale;
                    s.y *= _secondaryScaleY;
                    s.x /= Mathf.Sqrt(Mathf.Max(0.5f, _secondaryScaleY));
                    if (_visual.localScale != s) _visual.localScale = s;
                }
                else if (_baseVisualScaleCaptured)
                {
                    _visual.localScale = _baseVisualScale;
                    _baseVisualScaleCaptured = false;
                    _secondaryScaleY = 1f;
                    _secondaryScaleVel = 0f;
                }
            }
            bool wantIdleBob = !_downed && !landingIdle && !moving && !_carried && _attackProgress < 0f;
            _idleBobWeight = Mathf.MoveTowards(_idleBobWeight, wantIdleBob ? 1f : 0f, Time.deltaTime * 6f);
            float idleBob = _idleBobWeight > 0f ? (1f - Mathf.Cos(AnimationTime * 4f)) * 0.022f * _idleBobWeight : 0f;
            // Retail switches uphill at +32 and downhill below -16.
            int heightAttackColumn = _attackHeightOffset >= 32 ? 0 : _attackHeightOffset < -16 ? 6 : -1;
            float attackRise = heightAttackColumn < 0 ? 0f : Mathf.Clamp(_attackHeightOffset, -64, 64) / 128f;
            if (_townFlight)
            {
                // Integrate the wing rate so changing speed never jumps the wing pose.
                _townWingRate = Mathf.MoveTowards(_townWingRate, moving ? 5.04f : 8f, Time.deltaTime * 12f);
                _townWingPhase = Mathf.Repeat(_townWingPhase + Time.deltaTime * PlaybackSpeed * _townWingRate, 8f);
                _visual.position = transform.position + Vector3.up * (Mathf.Lerp(Mathf.Sin(AnimationTime * 6f) * 0.06f, -0.55f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stationarySeconds - 30f))));
            }
            else if (_visual)
                _visual.position = transform.position + Vector3.up * (-0.55f + 0.08f * _visual.localScale.y)
                    + _facing.normalized * lunge * 0.32f + Vector3.up * (lunge * (0.12f + attackRise) + idleBob)
                    + (_locomotion ? _locomotion.HitOffset : Vector3.zero);
            int row = Rows[octant];
            Color statusTint = !_townFlight && _paralyzed ? TowerStatusColors.Paralysis :
                !_townFlight && !_carried && _exhausted
                ? Color.Lerp(Color.white, new Color(0.28f, 0.55f, 1f), 0.48f + 0.45f * Mathf.Sin(AnimationTime * 12f))
                : Color.white;
            float hit = _locomotion ? _locomotion.HitProgress : 1f;
            if (PresentReimaginedFrame(octant, moving, landingIdle, groundedIdle, hit, statusTint)) return;
            _renderer.color = statusTint;
            if (!_carried && hit < 1f && _actions != null)
            {
                _renderer.sprite = _actions[row * 9 + 6 + Mathf.Min(2, (int)(hit * 3f))];
                return;
            }
            if (!_townFlight && !_carried && _retailActions != null)
            {
                if (_sleeping)
                {
                    _renderer.sprite = _retailActions[row * 20 + 18 + (Mathf.FloorToInt(AnimationTime * 2f) & 1)];
                    return;
                }
                if (_castProgress < 1f)
                {
                    _renderer.sprite = _retailActions[row * 20 + 12 + Mathf.Clamp((int)(_castProgress * 6f), 0, 5)];
                    return;
                }
            }
            if (!_townFlight && !_carried && _attackProgress >= 0f && heightAttackColumn >= 0 && _retailActions != null)
            {
                _renderer.sprite = _retailActions[row * 20 + heightAttackColumn + Mathf.Min(5, (int)(_attackProgress * 6f))];
                return;
            }
            if (!_carried && _attackProgress >= 0f && _actions != null)
            {
                _renderer.sprite = _actions[row * 9 + Mathf.Min(5, (int)(_attackProgress * 6f))];
                return;
            }
            int frame = groundedIdle ? Mathf.FloorToInt(Mathf.Repeat((_stationarySeconds - 31f) * 5f, 2f)) :
                landingIdle ? 0 :
                _townFlight ? Mathf.FloorToInt(_townWingPhase) :
                _attackProgress >= 0f ? Mathf.Clamp(Mathf.FloorToInt(_attackProgress * 8f), 0, 7) :
                Mathf.Clamp(Mathf.FloorToInt(_phase), 0, 7);
            int frameIndex = row * 8 + frame;
            if (frameIndex < 0 || frameIndex >= _frames.Length || !_frames[frameIndex])
                frameIndex = Mathf.Clamp(row * 8, 0, _frames.Length - 1);
            _renderer.sprite = _frames[frameIndex];
        }

        private void OnDestroy()
        {
            ReleaseReimaginedFrames();
            ClearFrames();
            ClearRetailFrames();
        }

        private void ClearRetailFrames()
        {
            if (_retailActions == null) return;
            foreach (var sprite in _retailActions) ReleaseSprite(sprite);
            _retailActions = null;
            MonsterPalettes.Release(_retailFrameAtlas);
            _retailFrameAtlas = null;
        }

        private void ClearFrames()
        {
            MonsterPalettes.Release(_frameAtlas);
            MonsterPalettes.Release(_actionFrameAtlas);
            _frameAtlas = _actionFrameAtlas = null;
            if (_actions != null)
                foreach (var sprite in _actions) ReleaseSprite(sprite);
            _actions = null;
            if (_frames == null) return;
            foreach (var sprite in _frames) ReleaseSprite(sprite);
            _frames = null;
        }

        private static void ReleaseSprite(Sprite sprite)
        {
            if (!sprite) return;
            Rendering.SpriteCells.Remove(sprite);
            if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite);
        }
    }
}
