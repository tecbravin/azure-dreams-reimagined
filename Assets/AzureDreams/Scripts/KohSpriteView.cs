using AzureDreams.Core;
using System.Collections.Generic;
using UnityEngine;
namespace AzureDreamsReimagined
{
    /// <summary>Camera-relative locomotion using the recovered PS1 body frames.</summary>
    [DefaultExecutionOrder(10)]
    public sealed partial class KohSpriteView : MonoBehaviour
    {
        private const int CellSize = 64;
        private const int FramesPerCycle = 8;
        private const int AtlasColumns = 17;
        private const int AtlasRows = 5;
        private const float RetailPixelsPerUnit = 48f;
        private const int EquipmentSwords = 12;
        private const int EquipmentWands = 9;
        private const int EquipmentShields = 11;
        private const int EquipmentRows = EquipmentSwords + EquipmentWands + EquipmentShields;
        // Dark Shield (12), Gold Shield (13) and Demon Hunter Shield (14, Scorch row in blue) and Spike Shield (15, Steel row in dark iron) have their own 5x1 atlases (Tower/KohDarkShield: Diamond row in dark
        // violet; Tower/KohGoldShield: Copper row in gold). Their _shieldRow is -2 - index.
        private static readonly string[] CustomShieldAtlases = { "Tower/KohDarkShield", "Tower/KohGoldShield", "Tower/KohDemonHunterShield", "Tower/KohSpikeShield" };
        private const int FirstCustomShieldSubtype = 12;
        private readonly Texture2D[] _customShieldAtlas = new Texture2D[CustomShieldAtlases.Length];
        private readonly Sprite[][] _customShieldFrames = new Sprite[CustomShieldAtlases.Length][];
        // Original groups 0–4 contain front, front diagonal, side, rear diagonal and rear.
        private static readonly int[] AtlasRowByOctant = { 4, 3, 2, 1, 0, 1, 2, 3 };

        // Pixel shifts of the cap relative to the idle frame, measured in the source atlas.
        // Matching a fixed body feature leaves the changing silhouette of the stride intact.
        private static readonly Vector2Int[,] RunPivotOffsets =
        {
            { new(0, 1), new(0, 0), new(0, 0), new(0, 1), new(1, 1), new(0, 0), new(0, 0), new(0, 1) },
            { new(-1, 1), new(-1, -1), new(0, 0), new(0, 0), new(0, 1), new(0, 0), new(0, 0), new(0, 0) },
            { new(0, 0), new(0, -2), new(0, -2), new(0, -1), new(-1, 0), new(0, -2), new(-1, -2), new(0, -1) },
            { new(0, 0), new(0, -2), new(0, -1), new(0, -1), new(-1, 1), new(-1, -2), new(-1, -1), new(0, -1) },
            { new(0, 1), new(0, -1), new(0, -1), new(0, -1), new(-1, 1), new(0, -2), new(0, -1), new(0, -1) }
        };

        internal bool HasRetailRun => _retailFrames != null;
        /// <summary>How far Koh sinks into shallow water (town stream); the part below the surface is clipped.</summary>
        internal float WadeDepth;
        internal float SwimWaterline => _swimming ? _swimmingWaterHeight : float.NaN;
        internal SpriteRenderer GroundContactSprite => _renderer;
        internal Camera GroundContactCamera => _gameplayCamera;
        internal bool HasBootContact => enabled && !_ridingBike && !_swimming && !_dining && !_sleeping &&
            !_bathPose && !_bagPose && _warmingPhase < 0 && _returnPoseTick < 0 && _sandCel < 0 && _levelUpProgress < 0f && WadeDepth <= 0f;
        private bool _reversed;
        internal void PresentReversal(bool reversed) => _reversed = reversed;

        [SerializeField] private Texture2D _sheet;
        [SerializeField] private Texture2D _retailLocomotion;
        private Sprite[] _retailFrames;
        private Texture2D _reimaginedLocomotionAtlas;
        private Sprite[] _reimaginedLocomotionFrames;
        private ReimaginedLocomotionLayout _reimaginedLocomotionLayout;
        private int _locomotionPoseIndex;

        [System.Serializable]
        private sealed class ReimaginedLocomotionLayout
        {
            public int cellSize;
            public float pixelsPerUnit;
            public float pivotY;
            public float[] pivotX;
            public int rows;
            public int[] rowByOctant;
            public float walkRate;
            public float runRate;
        }
        [System.Serializable]
        private sealed class RetailGrounding
        {
            public int[] locomotion;
            public int[] attack;
            public int[] lift;
            public int[] sleep;
        }

        private RetailGrounding _grounding;
        private readonly Dictionary<Sprite, float> _soleClearances = new();
        [SerializeField] private Texture2D _attackAtlas;
        private Sprite[] _attackFrames;
        private Texture2D _sleepAtlas;
        private Sprite[] _sleepFrames;
        private bool _sleeping;
        [System.Serializable] private sealed class BathTimings { public int columns; public int[] enter, soak, exit; }
        private BathTimings _bathTimings;
        private Texture2D _bathAtlas;
        private Sprite[] _bathFrames;
        private Sprite _bathPose;
        private int _bathPoseIndex = -1;
        [System.Serializable] private sealed class BikeSequence { public int[] frames, ticks; }
        [System.Serializable] private sealed class BikeRiderBank { public int frameCount; public BikeSequence[] directions; }
        private BikeRiderBank _bikeBank;
        private Sprite[] _bikeRiderFrames;
        private Texture2D _bikeRiderAtlas;
        private bool _ridingBike;
        private Transform _bikeAnchor;
        private int _onFootOrder;
        private bool _seatedOnBike;
        internal void PresentBike(bool riding, Transform bike = null)
        {
            if (riding && !_ridingBike && _renderer) _onFootOrder = _renderer.sortingOrder;
            if (!riding && _ridingBike && _renderer) _renderer.sortingOrder = _onFootOrder;
            _ridingBike = riding;
            _bikeAnchor = riding ? bike : null;
        }
        /// <summary>The body card (ActorSpriteDepth gives it a depth-only pass; equipment stays layered).</summary>
        internal SpriteRenderer BodyRenderer => _renderer;
        internal bool RidingBike => _ridingBike;
        // The rider clip alternates two frames every 2 ticks (30 Hz) and the second sits 1 native px lower:
        // that is Koh's vibration on the Aura Bike. Koh keeps 70% of it; the bike takes half of the original.
        private const float BikeShakeKohReduction = 0.3f, BikeShakeBikeShare = 0.5f;
        internal static bool BikeShakeOdd => Time.time * 60f % 4f >= 2f;
        internal float BikeShakeBikeUnits => BikeShakeBikeShare * _visualUnitsPerPixel;
        private bool PresentBikeFrame(int octant)
        {
            int direction = (6 - octant) & 7;
            // One fixed seat per heading. The moving bike supplies the engine motion.
            var seated = HdPoseFrame("rider", direction * 2, 8, 2, 96, RetailPixelsPerUnit, new Vector2(48f, 27f));
            // The bike is the HD one in both styles: the Classic rider also sits on top of it, fixed to its wheels.
            _seatedOnBike = _bikeAnchor;
            if (seated && _bikeAnchor)
            {
                _renderer.sprite = seated;
                _renderer.flipX = direction is >= 3 and <= 5;
                return true;
            }
            if (_bikeRiderFrames == null)
            {
                var image=AssetMode.LoadLocal<TextAsset>("Town/AuraBike/Rider");
                // Separate names for the two TextAssets avoid Resources ambiguity.
                var data=AssetMode.LoadLocal<TextAsset>("Town/AuraBike/RiderTimings");
                if(!image || !data) return false;
                _bikeBank=JsonUtility.FromJson<BikeRiderBank>(data.text);
                _bikeRiderAtlas=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
                if(!_bikeRiderAtlas.LoadImage(image.bytes,true)) return false;
                _bikeRiderFrames=new Sprite[_bikeBank.frameCount];
                for(int i=0;i<_bikeRiderFrames.Length;i++)
                    _bikeRiderFrames[i]=Sprite.Create(_bikeRiderAtlas,new Rect(i%8*96,_bikeRiderAtlas.height-(i/8+1)*96,96,96),new Vector2(.5f,27f/96),RetailPixelsPerUnit,0,SpriteMeshType.FullRect);
            }
            var seq=_bikeBank.directions[direction];int total=0;foreach(int ticks in seq.ticks)total+=ticks;
            float phase=Time.time*60f%Mathf.Max(1,total);int entry=0;
            while(entry+1<seq.frames.Length && phase>=seq.ticks[entry])phase-=seq.ticks[entry++];
            // The rear rider cels shift sideways. Keep the seated silhouette anchored
            // and let LateUpdate provide its vertical engine vibration.
            int frameIndex = seq.frames[octant == 0 ? 0 : entry];
            _renderer.sprite = seated ? seated : _bikeRiderFrames[frameIndex];
            _renderer.flipX=direction is >=3 and <=5;
            return true;
        }
        internal float PresentBath(int phase, float elapsed)
        {
            if (phase < 0) { _bathPose = null; _bathPoseIndex = -1; return 0f; }
            if (_bathFrames == null)
            {
                var image = AssetMode.LoadLocal<TextAsset>("Town/Retail/koh-bath");
                var json = AssetMode.LoadLocal<TextAsset>("Town/Retail/koh-bath-timings");
                if (!image || !json) return 0f;
                _bathTimings = JsonUtility.FromJson<BathTimings>(json.text);
                _bathAtlas = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                if (!_bathAtlas.LoadImage(image.bytes, true)) return 0f;
                _bathFrames = new Sprite[_bathTimings.columns * 3];
                for (int row = 0; row < 3; row++)
                for (int col = 0; col < _bathTimings.columns; col++)
                    _bathFrames[row * _bathTimings.columns + col] = Sprite.Create(_bathAtlas,
                        new Rect(col * 96, (2 - row) * 96, 96, 96), new Vector2(.5f, 27f / 96f),
                        RetailPixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
            var durations = phase == 0 ? _bathTimings.enter : phase == 1 ? _bathTimings.soak : _bathTimings.exit;
            int total = 0; foreach (int duration in durations) total += duration;
            int tick = Mathf.Min(total - 1, Mathf.FloorToInt(elapsed * 60f));
            int frame = 0;
            while (frame < durations.Length - 1 && tick >= durations[frame]) tick -= durations[frame++];
            int index = phase * _bathTimings.columns + frame;
            _bathPoseIndex = index;
            _bathPose = _bathFrames[index];
            return total / 60f;
        }
        [System.Serializable] private sealed class WarmingTimings { public int columns; public int[] sit, warm, stand; }
        private WarmingTimings _warmingTimings;
        private Texture2D _warmingAtlas;
        private Sprite[] _warmingFrames;
        private int _warmingPhase = -1;
        private float _warmingStarted;

        internal void PresentWarming(bool warming)
        {
            if (warming && _warmingPhase is 0 or 1 || !warming && _warmingPhase < 0) return;
            if (warming && !LoadWarmingFrames()) return;
            _warmingPhase = warming ? 0 : 2;
            _warmingStarted = Time.unscaledTime;
        }

        private bool LoadWarmingFrames()
        {
            if (_warmingFrames != null) return true;
            var image = AssetMode.Load<TextAsset>("Tower/koh-retail-warming");
            // The timing file uses a separate resource name to avoid TextAsset ambiguity.
            var json = AssetMode.Load<TextAsset>("Tower/koh-retail-warming-timings");
            if (!image || !json) return false;
            _warmingTimings = JsonUtility.FromJson<WarmingTimings>(json.text);
            if (_warmingAtlas) Destroy(_warmingAtlas);
            _warmingAtlas = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!_warmingAtlas.LoadImage(image.bytes, false)) return false;
            var pixels = _warmingAtlas.GetPixels32();
            var frames = new Sprite[_warmingTimings.columns * 3];
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < _warmingTimings.columns; col++)
            {
                int bottom = (2 - row) * CellSize;
                int support = CellSize;
                for (int y = 0; y < CellSize && support == CellSize; y++)
                for (int x = 0; x < CellSize; x++)
                    if (pixels[(bottom + y) * _warmingAtlas.width + col * CellSize + x].a >= 32)
                    { support = y; break; }
                // The fallen/standing cels extend two pixels below the old 11px pivot.
                // Correct only those cels; keep the intentional seated/airborne offsets.
                float pivotY = support < 11 ? Mathf.Max(0, support - .25f) : 11f;
                frames[row * _warmingTimings.columns + col] = Sprite.Create(_warmingAtlas,
                    new Rect(col * CellSize, bottom, CellSize, CellSize),
                    new Vector2(0.5f, pivotY / CellSize), RetailPixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
            _warmingAtlas.Apply(false, true); // Discard the temporary CPU pixels after measuring support.
            _warmingFrames = frames;
            return true;
        }

        /// <summary>
        /// Decodes the tower-only Koh banks (hit, collapse/sleep, egg warming) ahead of time.
        /// They used to be PNG-decoded the first time Koh got hit or fell asleep, i.e. in the
        /// middle of a fight, which showed up as a one-off frame hitch.
        /// </summary>
        internal void PrewarmTowerFrames()
        {
            if (!_hitFramesRequested) LoadHitFrames();
            LoadSleepFrames();
            LoadWarmingFrames();
        }

        private bool PresentWarmingFrame()
        {
            if (_warmingPhase < 0 || _warmingFrames == null) return false;
            int[] timings = _warmingPhase == 0 ? _warmingTimings.sit :
                _warmingPhase == 1 ? _warmingTimings.warm : _warmingTimings.stand;
            int ticks = Mathf.FloorToInt((Time.unscaledTime - _warmingStarted) * 60f);
            int total = 0;
            foreach (int duration in timings) total += duration;
            if (ticks >= total && _warmingPhase != 1)
            {
                _warmingPhase = _warmingPhase == 0 ? 1 : -1;
                _warmingStarted = Time.unscaledTime;
                return PresentWarmingFrame();
            }
            ticks %= total;
            int column = 0;
            while (column < timings.Length - 1 && ticks >= timings[column]) ticks -= timings[column++];
            _renderer.flipX = false; // Retail warming is a single, unmirrored animation.
            int index = _warmingPhase * _warmingTimings.columns + column;
            _renderer.sprite = HdPoseFrame("warming", index, _warmingTimings.columns, 3, CellSize,
                RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _warmingFrames) ?? _warmingFrames[index];
            return true;
        }
        private float _sleepStartedAt;
        private const int SleepColumns = 8;
        private const int HitColumns = 9;
        private Texture2D _hitAtlas;
        private Sprite[] _hitFrames;
        private bool _hitFramesRequested;
        [SerializeField] private Texture2D _liftAtlas;
        private Sprite[] _liftFrames;
        private bool _lifting;
        private bool _swimming;
        private bool _dining;
        private bool _diningEating;
        private float _diningStartedAt;
        private Texture2D _diningAtlas;
        private Sprite[] _diningFrames;
        private const int DiningCell = 80;
        private const int DiningColumns = 8;
        private bool _inTown;
        private float PlaybackSpeed => _inTown ? 1f : TowerGameController.TowerAnimationSpeed;
        private float _framingScale = 1f;
        private float _uprightHeightScale = 1f;
        private float _visualUnitsPerPixel = 1f / RetailPixelsPerUnit;
        private Camera _gameplayCamera;
        private Sprite _bagPose;
        private bool _bagPoseFlip;

        internal void ConfigurePresentation(Camera camera, bool inTown, float framingScale, float cameraPitch)
        {
            _gameplayCamera = camera;
            _inTown = inTown;
            _framingScale = framingScale;
            // _uprightHeightScale is kept for LiftHandPosition's town-only hand offset below,
            // but it must NOT scale Koh's own sprite: that stretched his height by 1/cos(pitch)
            // (about 1.8x at the tower's 56.25 degree pitch), tall enough to poke through
            // ceiling beams and wall decorations that were sized for his authored height.
            // A Y-axis billboard's screen height is genuinely foreshortened at a steep pitch,
            // but the retail game never corrected for that, so Koh's own scale must stay
            // exactly his authored size here.
            _uprightHeightScale = 1f / Mathf.Cos(cameraPitch * Mathf.Deg2Rad);
            if (_renderer)
            {
                _baseVisualScale ??= _renderer.transform.localScale;
                _baseVisualPosition ??= _renderer.transform.localPosition;
                var scale = _baseVisualScale.Value * _framingScale;
                _renderer.transform.localScale = scale;
                _visualUnitsPerPixel = scale.y / RetailPixelsPerUnit;
            }
        }

        internal void SetBagPose(Sprite pose, bool flip) => SetBagPose(pose, flip, -1);
        private int _bagPoseHdIndex = -1;
        internal void SetBagPose(Sprite pose, bool flip, int hdFrameIndex)
        {
            _bagPose = pose;
            _bagPoseHdIndex = pose ? hdFrameIndex : -1;
            _bagPoseFlip = flip;
        }
        private float _liftStartedAt;
        private const int LiftColumns = 19;
        private const float LiftDuration = 0.28f;
        private const int HeldIdleColumn = 6;
        private const int HeldWalkColumn = 7;
        private const int PushColumn = 16;
        private static readonly int[,] HeldWalkHandRisePixels =
        {
            { -5, 1, 2, 1, -5, 1, 2, 1 },
            { -4, 5, 6, 5, -4, 5, 6, 5 },
            { -3, 5, 7, 5, -3, 5, 7, 5 },
            { -3, 6, 7, 6, -3, 6, 7, 6 },
            { -2, 7, 8, 7, -2, 7, 8, 7 }
        };
        // Held walk: both strides. Columns 7..11 are the original stride; 12..14 are the
        // same poses 8..10 with the legs mirrored so the other leg leads (see Validation/HeldWalk).
        private static readonly int[] HeldWalkColumns = { 7, 8, 9, 10, 11, 12, 13, 14 };

        internal void PresentLift(bool lifting)
        {
            if (lifting && !LiftPoseActive) _liftStartedAt = Time.time;
            _lifting = lifting;
        }

        /// <summary>Pool presentation state. Gameplay movement remains owned by the town controller.</summary>
        private bool _wearingSwimsuit;
        private Texture2D _swimsuitAtlas;
        private Sprite[] _swimsuitFrames;
        [System.Serializable] private sealed class SwimmingTimings { public int columns; public int[] ticks; }
        private SwimmingTimings _swimTimings;
        private Texture2D _swimmingAtlas;
        private Sprite[] _swimmingFrames;
        private float _swimmingStarted, _swimmingWaterHeight;
        private float _swimBobPhase, _swimBobRate = 3.5f;
        // Neck reference in each 64-pixel cel, measured from its top-left corner.
        private static readonly RectInt[] SwimmingWaterlineBounds =
        {
            new(18, 15, 28, 19), new(9, 15, 25, 19), new(8, 13, 26, 20),
            new(12, 13, 24, 20), new(20, 12, 27, 17)
        };

        // Lowest opaque texel in each Classic swimsuit cel. The HD sheet retains
        // the same support coordinates at 3x scale.
        private static readonly int[] SwimsuitSolePixels =
        {
            54, 54, 55, 55, 54, 54, 55, 55, 54, 55, 55, 55, 52, 47, 51, 51, 53,
            55, 55, 55, 54, 53, 53, 55, 55, 55, 55, 56, 55, 53, 48, 50, 51, 53,
            54, 54, 55, 54, 54, 52, 54, 53, 54, 54, 57, 57, 54, 49, 49, 49, 52,
            54, 54, 55, 55, 54, 53, 54, 55, 53, 54, 57, 57, 55, 50, 50, 46, 51,
            53, 53, 55, 55, 54, 53, 55, 55, 54, 55, 57, 57, 55, 51, 50, 49, 50
        };

        internal bool PresentSwimsuit(bool wearing)
        {
            if (wearing && _swimsuitFrames == null)
            {
                var data = AssetMode.Load<TextAsset>("Town/Retail/koh-swimsuit");
                if (!data) return false;
                var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                if (!atlas.LoadImage(data.bytes, markNonReadable: true) ||
                    atlas.width != AtlasColumns * CellSize || atlas.height != AtlasRows * CellSize)
                { Destroy(atlas); return false; }
                _swimsuitAtlas = atlas;
                _swimsuitFrames = new Sprite[AtlasRows * AtlasColumns];
                for (int row = 0; row < AtlasRows; row++)
                for (int column = 0; column < AtlasColumns; column++)
                {
                    int index = row * AtlasColumns + column;
                    _swimsuitFrames[index] = CreateRetailBodyFrame(atlas, row, column, Vector2Int.zero, SwimsuitSolePixels, index);
                }
            }
            _wearingSwimsuit = wearing;
            if (!wearing) _swimming = false;
            return true;
        }

        internal void PresentSwimming(bool swimming, float waterHeight = 0f)
        {
            if (swimming && !_swimming)
            {
                if (_swimmingFrames == null) LoadSwimmingFrames();
                _swimmingStarted = Time.time;
                _swimBobPhase = 0f;
                _swimBobRate = 3.5f;
            }
            _swimmingWaterHeight = waterHeight;
            _swimming = swimming;
        }

        private void LoadSwimmingFrames()
        {
            var image = AssetMode.Load<TextAsset>("Town/Retail/koh-swimming");
            var timings = AssetMode.Load<TextAsset>("Town/Retail/koh-swimming-timings");
            if (!image || !timings) return;
            var data = JsonUtility.FromJson<SwimmingTimings>(timings.text);
            if (data == null || data.columns <= 0 || data.ticks?.Length != data.columns) return;

            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!atlas.LoadImage(image.bytes, markNonReadable: true) || atlas.width != data.columns * CellSize ||
                atlas.height != AtlasRows * CellSize)
            {
                Destroy(atlas);
                return;
            }

            _swimTimings = data;
            _swimmingAtlas = atlas;
            _swimmingFrames = new Sprite[AtlasRows * data.columns];
            for (int row = 0; row < AtlasRows; row++)
            for (int column = 0; column < data.columns; column++)
                _swimmingFrames[row * data.columns + column] = CreateRetailBodyFrame(atlas, row, column,
                    Vector2Int.zero, null, row * data.columns + column);
        }

        internal void PresentDining(bool seated, bool eating = false)
        {
            if (_dining != seated || _diningEating != eating) _diningStartedAt = Time.unscaledTime;
            _dining = seated;
            _diningEating = eating;
            if (!seated || _diningFrames != null) return;
            var asset = AssetMode.Load<TextAsset>("Town/Retail/koh-dining");
            if (!asset) return;
            _diningAtlas = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!_diningAtlas.LoadImage(asset.bytes, true) ||
                _diningAtlas.width != DiningColumns * DiningCell || _diningAtlas.height != AtlasRows * DiningCell)
            {
                Destroy(_diningAtlas);
                _diningAtlas = null;
                return;
            }
            _diningFrames = new Sprite[AtlasRows * DiningColumns];
            for (int row = 0; row < AtlasRows; row++)
            for (int column = 0; column < DiningColumns; column++)
                _diningFrames[row * DiningColumns + column] = Sprite.Create(_diningAtlas,
                    new Rect(column * DiningCell, (AtlasRows - 1 - row) * DiningCell, DiningCell, DiningCell),
                    new Vector2(40f, 19f) / DiningCell, RetailPixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        private float LiftProgress => Mathf.Clamp01((Time.time - _liftStartedAt) * PlaybackSpeed / LiftDuration);

        internal Vector3 LiftHandPosition(Camera camera, Vector2 direction)
        {
            Vector3 forward = new(direction.x, 0f, direction.y);
            Vector3 right = camera ? camera.transform.right : Vector3.right;
            Vector3 up = camera && !_inTown ? camera.transform.up : Vector3.up;
            if (_inTown) up *= _uprightHeightScale;
            float side = Vector3.Dot(right, forward.normalized);
            // The frontal and rear poses hold the object centered over the head.
            float offset = Mathf.Abs(side) < 0.35f ? 0f : side * 0.16f;
            Vector3 feet = _renderer ? _renderer.transform.position : transform.position - Vector3.up * 0.55f;
            float lift = LiftProgress;
            float height = Mathf.SmoothStep(0.67f, 1.38f, lift);
            if (_liftFrames != null && lift >= 1f && _locomotion && _locomotion.IsMoving)
            {
                AdvanceWalkClock();
                float angle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                if (camera) angle -= camera.transform.eulerAngles.y;
                int row = AtlasRowByOctant[Mathf.RoundToInt(angle / 45f) & 7];
                if (!UsesReimaginedCarry)
                    height += HeldWalkHandRisePixels[row, HeldWalkStride] / 48f;
            }
            Vector3 hand = feet + (up * height + right * offset) * _framingScale;
            return camera ? hand - camera.transform.forward * 0.07f : hand;
        }

        private int HeldWalkStride
        {
            get
            {
                // HD has four grounded key poses held across eight equal slots;
                // the native burst timings made these redraws snap between stances.
                if (UsesReimaginedCarry) return Mathf.Clamp((int)_clock, 0, FramesPerCycle - 1);
                // Retail timing is 2, 4, 6, 4, 2 ticks across one stride; the second stride
                // repeats it (4, 6, 4) with the opposite leg, 32 ticks per two-step cycle.
                float tick = _clock * (32f / FramesPerCycle);
                return tick < 2f ? 0 : tick < 6f ? 1 : tick < 12f ? 2 : tick < 16f ? 3 : tick < 18f ? 4 :
                    tick < 22f ? 5 : tick < 28f ? 6 : 7;
            }
        }

        // begin_selected_target_level_up (decomp): Koh keeps his facing; the action lasts 0x78 frames and
        // starts return_magic_frames (0x800DD0F8) at frame index 1 instead of 0 (the wake-up start).
        // That bank's first cels lie on the floor and cels 3-4 lean into a fall, so the hop keeps the
        // standing cel 5 and moves the body straight up and down. Owner-described "short hop"; the exact
        // retail frame order past index 1 was not decoded.
        private const int LevelUpHopFrames = 16;
        private const float LevelUpHopHeight = 0.28f;
        private float _levelUpProgress = -1f, _levelUpSeconds;
        private int _levelUpOctant = -1;

        internal void PresentLevelUp(float progress, float seconds = 0f)
        {
            if (progress >= 0f && _levelUpProgress < 0f) _levelUpOctant = -1;
            _levelUpProgress = progress;
            _levelUpSeconds = seconds;
        }

        // Owner: a short hop raising the right knee and the left arm, then landing. That is cel 4 of the bank
        // (in the air, knee up, arms out); cel 3 leans like a fall and is not used. Two frames standing,
        // the hop on cel 4, then the standing cel 5.
        private const int LevelUpTakeOffFrames = 2;
        private int LevelUpCel()
        {
            int frame = Mathf.FloorToInt(_levelUpSeconds * 30f) - LevelUpTakeOffFrames;
            return frame >= 0 && frame < LevelUpHopFrames ? 4 : 5;
        }

        private float LevelUpHop()
        {
            float t = (_levelUpSeconds * 30f - LevelUpTakeOffFrames) / LevelUpHopFrames;
            return t <= 0f || t >= 1f ? 0f : 4f * t * (1f - t) * LevelUpHopHeight;
        }

        private float _attackProgress = -1f;
        private float _pushEffort;
        private bool _airborne;
        private bool _paralyzed;

        internal void PresentParalysis(bool paralyzed) => _paralyzed = paralyzed;

        internal void PresentSleep(bool sleeping, bool alreadyLying = false)
        {
            if (_sleeping == sleeping) return;
            _sleeping = sleeping;
            if (!sleeping || _retailFrames == null) return;
            _sleepStartedAt = Time.unscaledTime - (alreadyLying ? 1f : 0f);
            LoadSleepFrames();
        }

        private void LoadSleepFrames()
        {
            // Anchor the collapse silhouette above the floor in billboard space. A world-Y
            // clearance cannot compensate for pixels below the pivot at every camera pitch.
            if (_sleepFrames != null || _retailFrames == null) return;
            var asset = AssetMode.Load<TextAsset>("Tower/koh-retail-sleep");
            if (!asset) return;
            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!atlas.LoadImage(asset.bytes, markNonReadable: true) ||
                atlas.width != SleepColumns * CellSize || atlas.height != AtlasRows * CellSize)
            {
                Destroy(atlas);
                return;
            }
            _sleepAtlas = atlas;
            var frames = new Sprite[AtlasRows * SleepColumns];
            for (int row = 0; row < AtlasRows; row++)
            for (int column = 0; column < SleepColumns; column++)
            {
                int index = row * SleepColumns + column;
                float pivotY = 11f;
                if (_grounding?.sleep != null && index < _grounding.sleep.Length)
                    pivotY = Mathf.Clamp(CellSize - _grounding.sleep[index] - .25f, 0f, pivotY);
                var rect = new Rect(column * CellSize, (AtlasRows - 1 - row) * CellSize, CellSize, CellSize);
                frames[index] = Sprite.Create(atlas, rect, new Vector2(.5f, pivotY / CellSize),
                    RetailPixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
            _sleepFrames = frames;
        }

        private static int SleepFrameAt(int tick)
        {
            // Play the collapse once and hold the final pose until waking.
            if (tick < 2) return 0;
            if (tick < 4) return 1;
            if (tick < 8) return 2;
            if (tick < 14) return 3;
            return Mathf.Min(SleepColumns - 1, 4 + (tick - 14) / 2);
        }

        internal void SetAirborne(bool airborne) => _airborne = airborne;
        private Vector3? _baseVisualPosition;
        private Vector3? _baseVisualScale;

        public void PresentPush(Vector2 facing, float effort)
        {
            _pushEffort = Mathf.Clamp01(effort);
            if (_pushEffort > 0f) SetFacing(facing);
        }
        public void PresentAttack(Vector2 facing, float progress)
        {
            SetFacing(facing);
            _attackProgress = progress >= 1f ? -1f : Mathf.Clamp01(progress);
        }
        [SerializeField] private Material _material;
        // Clockwise from screen up. A missing cycle uses the supplied side walk.
        [SerializeField] private DirectionCycle[] _directionCycles = new DirectionCycle[8];

        [System.Serializable]
        private sealed class DirectionCycle
        {
            public Sprite idle;
            public Sprite[] walk;
        }

        private Sprite[] _frames;
        private Vector2 _facing = Vector2.down;

        public void SetFacing(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f) _facing = direction;
        }
        private SpriteRenderer _renderer;
        private Color? _colorBeforeStatusTint;
        private ActorLocomotionView _locomotion;
        // Chained tower steps leave one or two frames between tiles where the locomotion reports "not moving";
        // drawing the standing pose there made the stride flicker on every tile. Moving is held through the
        // gap (tower only) so the walk cycle plays continuously until Koh really stops.
        private const float TowerStepGap = 0.07f;
        private float _movingUntil = float.NegativeInfinity;
        private bool _lastRunning;
        private bool LocomotionMoving()
        {
            if (!_locomotion) return false;
            if (_locomotion.IsMoving)
            {
                _movingUntil = Time.time + TowerStepGap;
                _lastRunning = _locomotion.IsRunningNow;
                return true;
            }
            return !_inTown && Time.time < _movingUntil;
        }
        private bool LocomotionRunning() => _locomotion && (_locomotion.IsMoving ? _locomotion.IsRunningNow : !_inTown && Time.time < _movingUntil && _lastRunning);
        private float _clock;
        private int _clockFrame = -1;

        private void AdvanceWalkClock()
        {
            if (_clockFrame == Time.frameCount) return;
            _clockFrame = Time.frameCount;
            bool walking = !_sleeping && !_paralyzed && LocomotionMoving();
            bool running = LocomotionRunning();
            float rate = _retailFrames != null ? (running ? 15f : 10f) : (running ? 16f : 8f);
            if (UsesReimaginedGait)
            {
                float authoredRate = running ? _reimaginedLocomotionLayout.runRate : _reimaginedLocomotionLayout.walkRate;
                if (authoredRate > 0f) rate = authoredRate;
            }
            else if (UsesReimaginedCarry) rate = ReimaginedCarryRate(running);
            // Keep the stride phase through the brief stop between tower tiles.
            // Resetting it here restarted the walk cycle on every step.
            if (walking) _clock = (_clock + Time.deltaTime * PlaybackSpeed * rate) % FramesPerCycle;
        }
        public void Configure(Texture2D sheet, Material material) { _sheet = sheet; _material = material; }

        private Sprite CreateRetailBodyFrame(Texture2D atlas, int row, int column, Vector2Int offset, int[] bottoms, int index)
        {
            var rect = new Rect(column * CellSize, (AtlasRows - 1 - row) * CellSize, CellSize, CellSize);
            float pivotY = 11f - offset.y;
            var pivot = new Vector2(32f + offset.x, pivotY) / CellSize;
            var sprite = Sprite.Create(atlas, rect, pivot, RetailPixelsPerUnit, 0, SpriteMeshType.FullRect);
            // The retail anchor sometimes crosses the soles. Lift the whole visual just enough
            // to clear the floor so the gear still lines up and the collider stays in place.
            if (bottoms != null && index < bottoms.Length)
            {
                float clearance = bottoms[index] - (CellSize - pivotY) + 0.25f;
                if (clearance > 0f) _soleClearances.Add(sprite, clearance);
            }
            return sprite;
        }

        private void LoadReimaginedLocomotion()
        {
            if (!AssetMode.IsReimagined || _reimaginedLocomotionFrames != null || _retailFrames == null) return;
            var atlas = AssetMode.Load<Texture2D>("Tower/KohLocomotion");
            var metadata = AssetMode.Load<TextAsset>("Tower/KohLocomotion");
            if (!atlas || !metadata) return;
            var layout = JsonUtility.FromJson<ReimaginedLocomotionLayout>(metadata.text);
            int rows = layout != null && layout.rows > 0 ? layout.rows : AtlasRows;
            int count = rows * AtlasColumns;
            if (layout == null || layout.cellSize <= 0 || layout.pixelsPerUnit <= 0f ||
                layout.pivotX == null || layout.pivotX.Length != count) return;
            if (rows != AtlasRows && (rows != 8 || layout.rowByOctant == null || layout.rowByOctant.Length != 8)) return;
            if (layout.rowByOctant != null)
                foreach (int row in layout.rowByOctant) if ((uint)row >= rows) return;
            var pack = ResidentAtlasPack.Load("Tower/KohLocomotion", atlas, layout.cellSize, AtlasColumns, count);
            if (pack == null && (atlas.width != AtlasColumns * layout.cellSize || atlas.height != rows * layout.cellSize)) return;
            layout.rows = rows;
            _reimaginedLocomotionAtlas = atlas;
            _reimaginedLocomotionLayout = layout;
            _reimaginedLocomotionFrames = new Sprite[count];
            for (int row = 0; row < rows; row++)
            for (int column = 0; column < AtlasColumns; column++)
            {
                int index = row * AtlasColumns + column;
                var rect = new Rect(column * layout.cellSize, (rows - row - 1) * layout.cellSize,
                    layout.cellSize, layout.cellSize);
                var pivot = new Vector2(layout.pivotX[index], layout.pivotY) / layout.cellSize;
                _reimaginedLocomotionFrames[index] = ResidentAtlasPack.Cut(atlas, pack, index, rect, pivot, layout.pixelsPerUnit);
            }
        }

        private bool UsesReimaginedGait => AssetMode.IsReimagined && _reimaginedLocomotionFrames != null &&
            _reimaginedLocomotionLayout != null && !_wearingSwimsuit && !_swimming && !LiftPoseActive &&
            !_sleeping && !_dining && !_ridingBike && !_bathPose && !_bagPose && _warmingPhase < 0 &&
            _pushEffort == 0f && _attackProgress < 0f && _levelUpProgress < 0f;

        private Sprite LocomotionFrame(int index, int octant = 4)
        {
            // Equipment retains the original five-angle pose coordinates. The HD
            // body has eight explicit directions and plays every phase in order.
            _locomotionPoseIndex = index;
            if (AssetMode.IsReimagined && _reimaginedLocomotionFrames != null)
            {
                int row = _reimaginedLocomotionLayout.rowByOctant != null
                    ? _reimaginedLocomotionLayout.rowByOctant[octant & 7] : index / AtlasColumns;
                int column = index % AtlasColumns;
                if (_reimaginedLocomotionLayout.rows == 8) _renderer.flipX = false;
                return _reimaginedLocomotionFrames[row * AtlasColumns + column];
            }
            return _retailFrames[index];
        }

        private void OnEnable()
        {
            AssetMode.Changed += LoadReimaginedLocomotion;
            AssetMode.Changed += ResetHdKohEquipmentCache;
            StreamedTextures.Ready += OnHdKohEquipmentStreamReady;
            LoadReimaginedLocomotion();
        }

        private void Awake()
        {
            if (!_retailLocomotion && (!_sheet || !_material)) { enabled = false; return; }
            foreach (var mesh in GetComponentsInChildren<MeshRenderer>(true)) mesh.enabled = false;
            var visual = new GameObject("Koh Sprite");
            visual.transform.SetParent(transform, false);
            visual.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            _renderer = visual.AddComponent<SpriteRenderer>();
            if (!TryGetComponent<Rendering.ActorGroundShadow>(out var groundShadow))
                groundShadow = gameObject.AddComponent<Rendering.ActorGroundShadow>();
            groundShadow.ConfigureKohContact(this);
            if (_retailLocomotion && _retailLocomotion.width == AtlasColumns * CellSize &&
                _retailLocomotion.height == AtlasRows * CellSize)
            {
                var grounding = AssetMode.Load<TextAsset>("Tower/koh-retail-grounding");
                if (grounding) _grounding = JsonUtility.FromJson<RetailGrounding>(grounding.text);
                _retailFrames = new Sprite[AtlasRows * AtlasColumns];
                if (!AssetMode.IsReimagined) _equipmentAtlas = AssetMode.Load<Texture2D>("Tower/KohEquipment");
                float runClearance = 0f;
                for (int row = 0; row < AtlasRows; row++)
                {
                    for (int column = 0; column < AtlasColumns; column++)
                    {
                        var offset = column > FramesPerCycle ? RunPivotOffsets[row, column - FramesPerCycle - 1] : Vector2Int.zero;
                        int index = row * AtlasColumns + column;
                        var frame = CreateRetailBodyFrame(_retailLocomotion, row, column, offset, _grounding?.locomotion, index);
                        _retailFrames[index] = frame;
                        if (column > FramesPerCycle && _soleClearances.TryGetValue(frame, out float clearance))
                            runClearance = Mathf.Max(runClearance, clearance);
                    }
                }
                // Keep the stabilized running poses at one height throughout the stride.
                if (runClearance > 0f)
                    for (int row = 0; row < AtlasRows; row++)
                    for (int column = 1 + FramesPerCycle; column < AtlasColumns; column++)
                        _soleClearances[_retailFrames[row * AtlasColumns + column]] = runClearance;

                if (_attackAtlas)
                {
                    _attackFrames = new Sprite[15];
                    for (int row = 0; row < AtlasRows; row++)
                    for (int column = 0; column < 3; column++)
                    {
                        int index = row * 3 + column;
                        _attackFrames[index] = CreateRetailBodyFrame(_attackAtlas, row, column, Vector2Int.zero, _grounding?.attack, index);
                    }
                }
                if (_liftAtlas && _liftAtlas.width == LiftColumns * CellSize && _liftAtlas.height == AtlasRows * CellSize)
                {
                    _liftFrames = new Sprite[AtlasRows * LiftColumns];
                    for (int row = 0; row < AtlasRows; row++)
                    for (int column = 0; column < LiftColumns; column++)
                    {
                        if (column is >= 12 and < PushColumn) continue;
                        int index = row * LiftColumns + column;
                        _liftFrames[index] = CreateRetailBodyFrame(_liftAtlas, row, column, Vector2Int.zero, _grounding?.lift, index);
                    }
                }
                LoadReimaginedLocomotion();
                _renderer.sprite = LocomotionFrame(0);
                return;
            }
            if (!_sheet || !_material) { enabled = false; return; }
            _renderer.sharedMaterial = _material;
            var textureBinding = new MaterialPropertyBlock();
            textureBinding.SetTexture("_MainTex", _sheet);
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, textureBinding);
            _frames = new Sprite[8];
            for (int i = 0; i < _frames.Length; i++)
            {
                _frames[i] = Sprite.Create(_sheet, new Rect(i * 96, 0, 96, 96), new Vector2(0.52f, 10f / 96f), 48f, 0, SpriteMeshType.FullRect);
                _frames[i].name = "Koh walk " + i;
            }
            _renderer.sprite = _frames[0];
        }
        internal void PresentStatusTint(bool paralyzed, bool greenFlash, bool burning = false, bool poisoned = false, bool confused = false)
        {
            if (!_renderer) return;
            if (paralyzed || greenFlash || burning)
            {
                Color normal = _colorBeforeStatusTint ??= _renderer.color;
                float phase = Mathf.Repeat(Time.unscaledTime * 4f, 1f);
                if (burning)
                {
                    _renderer.color = normal * Color.Lerp(new Color(1f, .30f, .24f), new Color(1f, .48f, .36f),
                        .5f + .5f * Mathf.Sin(Time.unscaledTime * 7f));
                }
                else if (paralyzed)
                {
                    _renderer.color = normal * TowerStatusColors.Paralysis;
                }
                else if (AssetMode.IsReimagined && (poisoned || confused))
                {
                    float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 6f);
                    Color poisonTint = new(0.68f, 0.44f, 1f, 1f);
                    Color confuseTint = new(1f, 0.56f, 0.94f, 1f);
                    Color target = poisoned && confused
                        ? (phase < 0.5f ? poisonTint : confuseTint)
                        : poisoned ? poisonTint : confuseTint;
                    _renderer.color = Color.Lerp(normal, normal * target, 0.65f * pulse);
                }
                else
                {
                    _renderer.color = phase < 0.5f ? normal * new Color(0.45f, 1f, 0.42f, 1f) : normal;
                }
            }
            else if (_colorBeforeStatusTint is { } original)
            {
                _renderer.color = original;
                _colorBeforeStatusTint = null;
            }
        }

        private SpriteRenderer _rightWeapon, _leftShield;
        private Texture2D _equipmentAtlas;
        private ResidentAtlasPack _equipmentPack, _wandEquipmentPack;
        private Sprite[,] _equipmentFrames;
        private Sprite _weaponIcon, _shieldIcon;
        private int _weaponRow = -1, _shieldRow = -1;
        private bool _equippedWeaponIsSword;
        private const int WandPoseColumns = 20, WandCellSize = 32;
        private Texture2D _wandEquipmentAtlas;
        private Sprite[] _wandEquipmentFrames;
        [System.Serializable] private class WandHandOffset { public int x, y, behind; }
        [System.Serializable] private class WandHandOffsets { public WandHandOffset[] offsets; }
        private WandHandOffset[] _wandHandOffsets;

        // HD finishes: cloth base, wood, leather and polished equipment.
        internal float SurfaceFinish(SpriteRenderer part)
        {
            if (part == _renderer && !RidingBike) return 1f;
            if (part == _rightWeapon) return TowerWandEquipped && _weaponRow != EquipmentSwords + 4 ? 2f : 4f;
            if (part != _leftShield) return 0f;
            int shield = _shieldRow - EquipmentSwords - EquipmentWands + 1;
            return shield == 1 ? 2f : shield == 2 ? 3f : 4f;
        }

        private bool TowerWandEquipped => !_inTown &&
            _weaponRow >= EquipmentSwords && _weaponRow < EquipmentSwords + EquipmentWands;

        private int WandEquipmentIndex(int facingRow, bool walking, bool running)
        {
            if (!TowerWandEquipped || _retailFrames == null) return -1;
            int pose = _attackFrames != null && _attackProgress >= 0f
                ? 17 + Mathf.Min(2, Mathf.FloorToInt(_attackProgress * 3f))
                : walking ? 1 + (running ? FramesPerCycle : 0) + Mathf.Clamp((int)_clock, 0, FramesPerCycle - 1) : 0;
            return ((_weaponRow - EquipmentSwords) * AtlasRows + facingRow) * WandPoseColumns + pose;
        }

        private Sprite WandEquipmentFrame(int index)
        {
            if (index < 0) return null;
            if (_wandEquipmentFrames == null)
            {
                var offsets = AssetMode.Load<TextAsset>("Tower/KohWandEquipment");
                _wandHandOffsets = offsets ? JsonUtility.FromJson<WandHandOffsets>(offsets.text)?.offsets : null;
                if (_wandHandOffsets?.Length != EquipmentWands * AtlasRows * WandPoseColumns) return null;
                _wandEquipmentFrames = new Sprite[_wandHandOffsets.Length];
            }
            if (TryGetHdWandMotionFrame(index, out var hdFrame)) return hdFrame;
            if (!_wandEquipmentAtlas) _wandEquipmentAtlas = AssetMode.Load<Texture2D>("Tower/KohWandEquipment");
            if (!_wandEquipmentAtlas) return null;
            _wandEquipmentPack ??= ResidentAtlasPack.Load("Tower/KohWandEquipment", _wandEquipmentAtlas, WandCellSize, WandPoseColumns, _wandEquipmentFrames.Length);
            if (_wandEquipmentPack == null && (_wandEquipmentAtlas.width != WandPoseColumns * WandCellSize ||
                _wandEquipmentAtlas.height != EquipmentWands * AtlasRows * WandCellSize)) return null;
            int row = index / WandPoseColumns, column = index % WandPoseColumns;
            return _wandEquipmentFrames[index] ??= ResidentAtlasPack.Cut(_wandEquipmentAtlas, _wandEquipmentPack, index,
                new Rect(column * WandCellSize, _wandEquipmentAtlas.height - (row + 1) * WandCellSize, WandCellSize, WandCellSize),
                new Vector2(.5f, .5f), RetailPixelsPerUnit);
        }

        internal void SetEquipment(byte weaponKind, byte weaponSubtype, Sprite weaponIcon, byte shieldSubtype, Sprite shieldIcon, int weaponElement = 0)
        {
            _weaponIcon = weaponIcon;
            _shieldIcon = shieldIcon;
            _equippedWeaponIsSword = weaponKind == ItemKind.Sword;
            _swordTrailElement = weaponKind == ItemKind.Sword ? weaponElement : 0;
            _swordTrailSubtype = weaponKind == ItemKind.Sword ? weaponSubtype : (byte)0;
            _archmageWandEquipped = weaponKind == ItemKind.Wand && weaponSubtype == TowerGameController.ArchmageWandSubtype;
            if (_archmageWandEquipped) weaponSubtype = ItemSystem.Id.TrainedWand;
            _weaponRow = (weaponKind, weaponSubtype) switch
            {
                (ItemKind.Sword, >= 1 and <= EquipmentSwords) => weaponSubtype - 1,
                (ItemKind.Wand, >= 1 and <= EquipmentWands) => EquipmentSwords + weaponSubtype - 1,
                _ => -1
            };
            _shieldRow = shieldSubtype >= FirstCustomShieldSubtype && shieldSubtype < FirstCustomShieldSubtype + CustomShieldAtlases.Length
                ? -2 - (shieldSubtype - FirstCustomShieldSubtype)
                : shieldSubtype is >= 1 and <= EquipmentShields
                ? EquipmentSwords + EquipmentWands + shieldSubtype - 1 : -1;
        }

        private Sprite CustomShieldFrame(int index, int facingRow)
        {
            if (AssetMode.IsReimagined && TryGetHdCustomShieldFrame(index, facingRow, out var hdFrame)) return hdFrame;
            if (!_customShieldAtlas[index]) _customShieldAtlas[index] = AssetMode.Load<Texture2D>(CustomShieldAtlases[index]);
            var atlas = _customShieldAtlas[index];
            if (!atlas || atlas.width != AtlasRows * CellSize || atlas.height != CellSize) return null;
            var frames = _customShieldFrames[index] ??= new Sprite[AtlasRows];
            return frames[facingRow] ??= Sprite.Create(atlas,
                new Rect(facingRow * CellSize, 0, CellSize, CellSize), new Vector2(0.5f, 11f / CellSize), 48f, 0, SpriteMeshType.FullRect);
        }

        private Sprite EquipmentFrame(int row, int facingRow)
        {
            if (row <= -2) return CustomShieldFrame(-2 - row, facingRow);
            if (TryGetHdStaticEquipmentFrame(row, facingRow, out var hdFrame)) return hdFrame;
            if (row < 0) return null;
            // Redesigned: only when a drawing of its own is missing.
            if (!_equipmentAtlas) _equipmentAtlas = AssetMode.Load<Texture2D>("Tower/KohEquipment");
            if (!_equipmentAtlas) return null;
            _equipmentPack ??= ResidentAtlasPack.Load("Tower/KohEquipment", _equipmentAtlas, CellSize, AtlasRows, EquipmentRows * AtlasRows);
            if (_equipmentPack == null && (_equipmentAtlas.width != AtlasRows * CellSize || _equipmentAtlas.height != EquipmentRows * CellSize)) return null;
            _equipmentFrames ??= new Sprite[EquipmentRows, AtlasRows];
            return _equipmentFrames[row, facingRow] ??= ResidentAtlasPack.Cut(_equipmentAtlas, _equipmentPack, row * AtlasRows + facingRow,
                new Rect(facingRow * CellSize, (EquipmentRows - 1 - row) * CellSize, CellSize, CellSize),
                new Vector2(0.5f, 11f / CellSize), 48f);
        }

        private void SetHandSprite(ref SpriteRenderer hand, Sprite sprite, string name)
        {
            if (!hand)
            {
                if (!sprite) return;
                var view = new GameObject(name);
                view.transform.SetParent(_renderer.transform, false);
                hand = view.AddComponent<SpriteRenderer>();
                hand.sortingLayerID = _renderer.sortingLayerID;
            }
            // Same material as the body so the hand items get the same depth test/occlusion
            // by scenery; a default sprite material drew them over walls and props.
            if (_renderer && hand.sharedMaterial != _renderer.sharedMaterial) hand.sharedMaterial = _renderer.sharedMaterial;
            if (hand.sprite != sprite) hand.sprite = sprite;
        }

        // Glove centres measured from the top left of the 192px attack cells.
        // The first two columns share the wind-up pose. The rear glove is obscured.
        private static readonly Vector2[,] AttackGloves =
        {
            { new(97,139), new(72,122) },
            { new(71,141), new(83,130) },
            { new(64,126), new(75,124) },
            { new(97,104), new(128,119) },
            { new(114,107), new(121,126) }
        };

        // Left wrist anchors in the 3x attack cels (192px, top-left origin).
        private static readonly Vector2[,] AttackShieldGloves =
        {
            { new(113, 111), new(110, 131) },
            { new(116, 116), new(115, 115) },
            { new(110, 114), new(123, 111) },
            { new(92, 115), new(75, 118) },
            { new(84, 112), new(85, 110) }
        };

        private void PlaceAttackShield(SpriteRenderer hand, int facingRow)
        {
            int row = _shownAttack / 3;
            bool follow = _shownAttack % 3 == 2;
            var point = AttackShieldGloves[row, follow ? 1 : 0];
            point.y = 192 - point.y;
            var anchor = point / (RetailPixelsPerUnit * 3f) - Rendering.SpriteCells.Pivot(_renderer.sprite) / _renderer.sprite.pixelsPerUnit;
            var grip = ShieldGrip[facingRow];
            grip.y = HdStaticWeaponCellSize - grip.y;
            var handle = grip / HdKohWeaponPixelsPerUnit - Rendering.SpriteCells.Pivot(hand.sprite) / hand.sprite.pixelsPerUnit;
            hand.flipX = _renderer.flipX;
            if (hand.flipX) { anchor.x = -anchor.x; handle.x = -handle.x; }
            hand.transform.localRotation = Quaternion.identity;
            hand.transform.localPosition = anchor - handle;
            hand.sortingOrder = _renderer.sortingOrder + (follow && row is 1 or 2 or 4 ? -1 : 1);
        }

        private int _shownAttack = -1;

        private void PlaceAttackWeapon(SpriteRenderer hand, bool wand)
        {
            int row = _shownAttack / 3;
            bool followThrough = _shownAttack % 3 == 2;
            var glove = AttackGloves[row, followThrough ? 1 : 0];
            var body = _renderer.sprite;
            glove.y = 192 - glove.y;
            var anchor = glove / (RetailPixelsPerUnit * 3f) - Rendering.SpriteCells.Pivot(body) / body.pixelsPerUnit;

            // Rotate the side view around its handle, never around the feet pivot.
            var grip = wand ? WandGrip[2, 0] : new Vector2(113, 153);
            grip.y = (wand ? HdWandMotionCellSize : HdStaticWeaponCellSize) - grip.y;
            var handle = grip / HdKohWeaponPixelsPerUnit - Rendering.SpriteCells.Pivot(hand.sprite) / hand.sprite.pixelsPerUnit;
            bool mirror = hand.flipX = _renderer.flipX;
            if (mirror) { anchor.x = -anchor.x; handle.x = -handle.x; }
            float arc = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.29f, .78f, _attackProgress));
            float angle = row >= 3
                ? Mathf.Lerp(-118f, row == 3 ? -162f : -178f, arc)
                : Mathf.Lerp(-61f, 54f - row * 16f, arc);
            var rotation = Quaternion.Euler(0, 0, mirror ? -angle : angle);
            hand.transform.localRotation = rotation;
            hand.transform.localPosition = (Vector3)anchor - rotation * (Vector3)handle;
            hand.sortingOrder = _renderer.sortingOrder + (row >= 3 && !followThrough ? -1 : 1);
        }

        // A small, curved afterimage that follows the actual blade tip through the
        // attack pose. The TrailRenderer and its material are created on first use;
        // subsequent frames only update the cached tip transform and renderer state.
        private TrailRenderer _swordSwingTrail;
        private Transform _swordSwingTrailTip;
        private Material _swordSwingTrailMaterial;
        private Sprite _swordSwingTrailSprite;
        private Vector3 _swordSwingTrailLocalTip;
        private int _swordTrailElement;
        private byte _swordTrailSubtype;
        private int _appliedSwordTrailKey = -1;

        private void PresentSwordSwingTrail(SpriteRenderer hand, bool active)
        {
            if (!active || !hand || !hand.enabled || !hand.sprite)
            {
                if (_swordSwingTrail) _swordSwingTrail.emitting = false;
                return;
            }

            if (!_swordSwingTrail && !CreateSwordSwingTrail(hand)) return;
            ApplySwordSwingTrailGradient();
            if (_swordSwingTrailSprite != hand.sprite)
            {
                _swordSwingTrailSprite = hand.sprite;
                CacheSwordSwingTrailTip(hand.sprite);
            }

            // SpriteRenderer.flipX affects the sprite but not child transforms.
            // Mirror the cached blade endpoint so the trail stays on the real tip.
            var tip = _swordSwingTrailLocalTip;
            if (hand.flipX) tip.x = -tip.x;
            _swordSwingTrailTip.localPosition = tip;
            _swordSwingTrail.sortingLayerID = hand.sortingLayerID;
            _swordSwingTrail.sortingOrder = hand.sortingOrder + 1;
            _swordSwingTrail.emitting = true;
        }

        private int SwordTrailStyleKey()
        {
            if (_swordTrailSubtype == TowerGameController.DarkSword) return 4;
            if (_swordTrailSubtype is 10 or 11 or 12) return 5; // Holy Sword / Seraphim
            if ((_swordTrailElement & Element.Fire) != 0) return 1;
            if ((_swordTrailElement & Element.Water) != 0) return 2;
            if ((_swordTrailElement & Element.Wind) != 0) return 3;
            return 0;
        }

        private void ApplySwordSwingTrailGradient()
        {
            if (!_swordSwingTrail) return;
            int key = SwordTrailStyleKey();
            if (_appliedSwordTrailKey == key) return;
            _appliedSwordTrailKey = key;
            var (head, tail, peakAlpha) = key switch
            {
                1 => (new Color(1f, 0.86f, 0.36f), new Color(1f, 0.24f, 0.06f), 0.56f), // Fire
                2 => (new Color(0.80f, 0.97f, 1f), new Color(0.18f, 0.58f, 1f), 0.56f), // Water / Ice
                3 => (new Color(0.86f, 1f, 0.78f), new Color(0.22f, 0.92f, 0.48f), 0.56f), // Wind
                4 => (new Color(0.88f, 0.62f, 1f), new Color(0.42f, 0.12f, 0.68f), 0.58f), // Dark Sword
                5 => (new Color(1f, 1f, 0.92f), new Color(1f, 0.88f, 0.35f), 0.60f), // Holy / Seraphim
                _ => (new Color(1f, 0.96f, 0.72f), new Color(1f, 0.73f, 0.24f), 0.48f)
            };
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                new[]
                {
                    new GradientAlphaKey(peakAlpha, 0f),
                    new GradientAlphaKey(peakAlpha * 0.42f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            _swordSwingTrail.colorGradient = gradient;
        }

        private bool CreateSwordSwingTrail(SpriteRenderer hand)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader && hand.sharedMaterial) shader = hand.sharedMaterial.shader;
            if (!shader) return false;

            var tipObject = new GameObject("Koh sword swing trail tip");
            _swordSwingTrailTip = tipObject.transform;
            _swordSwingTrailTip.SetParent(hand.transform, false);
            _swordSwingTrail = tipObject.AddComponent<TrailRenderer>();
            _swordSwingTrailMaterial = new Material(shader) { name = "Koh sword swing trail (runtime)" };
            _swordSwingTrail.material = _swordSwingTrailMaterial;
            _swordSwingTrail.time = 0.14f;
            _swordSwingTrail.minVertexDistance = 0.025f;
            _swordSwingTrail.widthMultiplier = 0.12f;
            _swordSwingTrail.numCornerVertices = 3;
            _swordSwingTrail.numCapVertices = 2;
            _swordSwingTrail.alignment = LineAlignment.View;
            _swordSwingTrail.textureMode = LineTextureMode.Stretch;
            _swordSwingTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _swordSwingTrail.receiveShadows = false;
            _swordSwingTrail.autodestruct = false;

            _appliedSwordTrailKey = -1;
            ApplySwordSwingTrailGradient();
            _swordSwingTrail.emitting = false;
            CacheSwordSwingTrailTip(hand.sprite);
            return true;
        }

        private void CacheSwordSwingTrailTip(Sprite sprite)
        {
            if (!sprite) return;
            // Side row (2) of Sword01..11: opaque tips at x=62, y=146..152 from the top.
            var point = new Vector2(62f, HdStaticWeaponCellSize - 149f);
            _swordSwingTrailLocalTip = point / HdKohWeaponPixelsPerUnit - Rendering.SpriteCells.Pivot(sprite) / sprite.pixelsPerUnit;
        }


        private void PresentEquipment(Vector3 facing, int octant, bool walking, bool running, Camera camera)
        {
            if (_strikeCel > 0 && _usingSeraphimFrame)
            {
                if (_rightWeapon) _rightWeapon.enabled = false;
                if (_leftShield) _leftShield.enabled = false;
                if (_strikeSword) _strikeSword.enabled = false;
                PresentSwordSwingTrail(_rightWeapon, false);
                return;
            }
            var right = camera ? _renderer.transform.right : Vector3.right;
            var forward = camera ? Vector3.Cross(right, Vector3.up) : Vector3.forward;
            float side = Vector3.Dot(facing, right);
            float depth = Vector3.Dot(facing, forward);
            float stride = walking ? Mathf.Sin(_clock * (2f * Mathf.PI / FramesPerCycle)) : 0f;
            float swing = _attackProgress < 0f ? 0f : Mathf.Sin(_attackProgress * Mathf.PI);
            bool handsFree = _returnPoseTick < 0 && _sandCel < 0 && _levelUpProgress < 0f && !_ridingBike && !_wearingSwimsuit && !_sleeping && !_bathPose && _warmingPhase < 0 && !_bagPose && _pushEffort == 0f && !_swimming && !_dining;
            int facingRow = AtlasRowByOctant[octant];
            bool striking = !_inTown && _shownAttack >= 0;
            int wandIndex = striking && TowerWandEquipped
                ? ((_weaponRow - EquipmentSwords) * AtlasRows + 2) * WandPoseColumns
                : WandEquipmentIndex(facingRow, walking, running);
            var wandFrame = WandEquipmentFrame(wandIndex);
            Sprite weaponFrame = wandFrame ? wandFrame : EquipmentFrame(_weaponRow, striking ? 2 : facingRow);
            Sprite shieldFrame = EquipmentFrame(_shieldRow, facingRow);
            SetHandSprite(ref _rightWeapon, weaponFrame ? weaponFrame : _weaponIcon, "Koh right-hand weapon");
            SetHandSprite(ref _leftShield, shieldFrame ? shieldFrame : _shieldIcon, "Koh left-arm shield");
            PresentArchmageGemTint();
            PositionHand(_rightWeapon, false, weaponFrame, 0.255f, 0.20f, 0.43f,
                handsFree && !(TowerWandEquipped && LiftPoseActive) && !(walking && running), swing);
            PresentSwordSwingTrail(_rightWeapon,
                AssetMode.IsReimagined && !_inTown && striking && _equippedWeaponIsSword && IsHdKohWeaponSprite(weaponFrame));
            PositionHand(_leftShield, true, shieldFrame, 0.195f, 0.22f, 0.39f, handsFree && !LiftPoseActive && !(walking && running), 0f);
            PresentStrikeSword(octant);
            PresentSandEquipment();

            void PositionHand(SpriteRenderer hand, bool shield, bool retail, float size, float width, float height,
                bool visible, float attack)
            {
                if (!hand) return;
                hand.enabled = visible && hand.sprite;
                if (!hand.enabled) return;
                hand.color = _renderer.color;
                float anatomicalSide = shield ? 1f : -1f;
                if (retail)
                {
                    // Equipment and body use the same 64-pixel retail cell coordinates.
                    // Match their pivots so the run-frame corrections do not move the
                    // hands away from the original equipment positions.
                    hand.transform.localScale = Vector3.one;
                    if (striking && shield)
                    {
                        PlaceAttackShield(hand, facingRow);
                        return;
                    }
                    if (striking && !shield)
                    {
                        PlaceAttackWeapon(hand, wandFrame);
                        return;
                    }
                    if (PlaceTowerEquipment(hand, shield, !shield && wandFrame, octant, facingRow)) return;
                    // The HD body has its own pixel scale/anchors. Equipment still uses
                    // the corresponding original pose's 64px coordinates.
                    var bodyFrame = _renderer.sprite;
                    if (bodyFrame && _reimaginedLocomotionAtlas && bodyFrame.texture == _reimaginedLocomotionAtlas)
                        bodyFrame = _retailFrames[_locomotionPoseIndex];
                    // Action HD cels use 3x pixels; convert their pivot to the native
                    // 48-PPU equipment space before subtracting it. Locomotion above
                    // already resolves its native anchor and stays unchanged.
                    Vector2 bodyPivot = bodyFrame
                        ? Rendering.SpriteCells.Pivot(bodyFrame) * (RetailPixelsPerUnit / bodyFrame.pixelsPerUnit)
                        : new Vector2(32f, 11f);
                    Vector2 equipmentPivot = Rendering.SpriteCells.Pivot(hand.sprite);
                    if (IsHdKohWeaponSprite(hand.sprite)) equipmentPivot *= 0.25f;
                    Vector2 pixelOffset = (equipmentPivot - bodyPivot) / RetailPixelsPerUnit;
                    if (shield) pixelOffset += HdShieldForearmOffset(facingRow, octant);
                    if (!shield && wandFrame)
                    {
                        var grip = _wandHandOffsets[wandIndex];
                        var wandPivot = new Vector2(32f + grip.x, 11f + grip.y);
                        pixelOffset = (wandPivot - bodyPivot) / RetailPixelsPerUnit;
                        if (octant is >= 1 and <= 3) pixelOffset.x = -pixelOffset.x;
                    }
                    hand.transform.localPosition = new Vector3(pixelOffset.x, pixelOffset.y, 0f) + HopHandShift(shield, octant);
                    hand.transform.localRotation = Quaternion.identity;
                    // The wand's back-facing cels belong behind the arm and body.
                    // A lateral dot product alone cannot distinguish front from back.
                    // The wand uses the original draw order of each pose (KohWandEquipment.json "behind",
                    // from the part chain); the shield keeps the lateral rule.
                    bool isBehindBody = !shield && wandFrame ? _wandHandOffsets[wandIndex].behind != 0 :
                        side * anatomicalSide > 0.25f;
                    // In the HD right/front arc the shield covers Koh's forearm, including the
                    // down-right diagonal. The lateral dot rule incorrectly put it behind the arm.
                    if (shield && AssetMode.IsReimagined && octant is >= 2 and <= 4) isBehindBody = false;
                    hand.sortingOrder = _renderer.sortingOrder + (isBehindBody ? -1 : 1);
                    hand.flipX = octant is >= 1 and <= 3;
                    return;
                }

                hand.transform.localScale = Vector3.one * (size / Mathf.Max(hand.sprite.bounds.size.x, hand.sprite.bounds.size.y));
                bool farHand = side * anatomicalSide > 0.25f;
                float x = -depth * anatomicalSide * width
                    + side * (0.08f + anatomicalSide * stride * 0.075f + attack * 0.23f);
                float y = height + anatomicalSide * stride * 0.045f + attack * 0.16f;
                hand.transform.localPosition = new Vector3(x, y, 0f);
                // Equipment sheets face Koh's current direction in the retail game.
                // Keep the blade edge upright in front/rear views, and turn it into
                // profile only for side-facing views instead of mirroring the blade
                // into the character's body.
                float yaw = shield ? 75f * depth : !TowerWandEquipped && Mathf.Abs(depth) < 0.38f ? 90f : 0f;
                hand.transform.localRotation = Quaternion.Euler(0f, yaw, -side * attack * 65f);
                hand.sortingOrder = _renderer.sortingOrder + (farHand ? -1 : 1);
                bool sideProfile = Mathf.Abs(side) >= 0.92388f;
                hand.flipX = !shield && ((side < -0.25f) ^ (_equippedWeaponIsSword && sideProfile));
            }
        }

        private float _landingSquashAt = float.NegativeInfinity;
        private const float LandingSquashDuration = 0.12f;

        internal void TriggerLandingSquash()
        {
            if (AssetMode.IsReimagined) _landingSquashAt = Time.time;
        }

        private void OnDisable()
        {
            AssetMode.Changed -= LoadReimaginedLocomotion;
            AssetMode.Changed -= ResetHdKohEquipmentCache;
            StreamedTextures.Ready -= OnHdKohEquipmentStreamReady;
            if (_swordSwingTrail) { _swordSwingTrail.emitting = false; _swordSwingTrail.Clear(); }
            _landingSquashAt = float.NegativeInfinity;
            PresentStatusTint(false, false);
        }

        private void LateUpdate()
        {
            if (!_renderer) return;
            if (!_locomotion) _locomotion = GetComponent<ActorLocomotionView>();
            bool walking = !_sleeping && !_paralyzed && !_dining && LocomotionMoving();
            bool running = LocomotionRunning();
            AdvanceWalkClock();
            var camera = _gameplayCamera;
            var facing = new Vector3(_facing.x, 0f, _facing.y);
            var dodge = TickDodge(walking, ref facing);
            float angle = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            var visual = _renderer.transform;
            float idleBob = 0f;
            if (_swimming)
            {
                _swimBobRate = Mathf.MoveTowards(_swimBobRate, walking ? 7f : 3.5f, Time.deltaTime * 8f);
                _swimBobPhase = Mathf.Repeat(_swimBobPhase + Time.deltaTime * PlaybackSpeed * _swimBobRate, 2f * Mathf.PI);
                idleBob = Mathf.Sin(_swimBobPhase) * 0.035f;
            }
            // Standing-still breathing: a slow, tiny Y-axis stretch instead of moving the
            // whole sprite up and down (the old idleBob here made Koh look like he was
            // bobbing/floating in place). Koh's pivot sits near his feet (see pivotY in
            // CreateRetailBodyFrame), so scaling the sprite's own transform around that
            // pivot keeps the feet planted and concentrates the motion in what's farthest
            // from the pivot - chest and head - which reads as breathing rather than a
            // body-wide bounce. ~2.5% stretch, slow (~0.9s half-cycle) pace.
            bool breathing = !_swimming && !_dining && !_sleeping && !_paralyzed && !walking && _hopCel == 0 &&
                !_airborne && !LiftPoseActive && _pushEffort == 0f && _attackProgress < 0f && _strikeCel == 0 && _levelUpProgress < 0f;
            float breathScale = breathing ? 1f + Mathf.Sin(Time.time * PlaybackSpeed * 1.3f) * 0.012f : 1f;
            float squashY = 1f;
            float squashAge = (Time.time - _landingSquashAt) / LandingSquashDuration;
            if (AssetMode.IsReimagined && squashAge >= 0f && squashAge < 1f)
                squashY = 1f - 0.065f * Mathf.Sin(squashAge * Mathf.PI) * (1f - squashAge * 0.35f);
            if (_baseVisualScale.HasValue)
            {
                var scale = _baseVisualScale.Value * _framingScale;
                scale.y *= breathScale * squashY;
                if (squashY < 0.999f) scale.x /= Mathf.Sqrt(squashY);
                if (visual.localScale != scale) visual.localScale = scale;
            }
            Vector3 facingNorm = _pushEffort > 0f ? facing.normalized : Vector3.zero;
            if (camera)
            {
                angle -= camera.transform.eulerAngles.y;
                float lean = _pushEffort > 0f ? -12f * _pushEffort * Vector3.Dot(facingNorm, camera.transform.right) : 0f;
                var billboard = Rendering.CameraFacingSprite.Billboard(camera);
                var targetRot = lean != 0f ? billboard * Quaternion.Euler(0f, 0f, lean) : billboard;
                if (visual.rotation != targetRot) visual.rotation = targetRot;
            }
            int octant = ApplySandOctant(Mathf.RoundToInt(angle / 45f) & 7);
            float jump = 0f;
            if (_levelUpProgress >= 0f)
            {
                // The facing is latched when the action starts (no spinning, no jump in the original).
                if (_levelUpOctant < 0) _levelUpOctant = octant;
                octant = _levelUpOctant;
                walking = running = false;
                idleBob = 0f;
                jump = LevelUpHop();
            }
            _seatedOnBike = false;
            PresentBody(octant, walking, running);
            if (_ridingBike) _renderer.sortingOrder = _seatedOnBike ? Mathf.Max(1, _onFootOrder) : _onFootOrder;
            var poseOffset = facingNorm * (_pushEffort * 0.14f) + Vector3.up * (idleBob + jump - WadeDepth) + dodge;
            var offset = visual.parent.InverseTransformVector(poseOffset);
            bool swimsuitOnLand = _wearingSwimsuit && !_swimming && !_sleeping && !LiftPoseActive &&
                _renderer.sprite && _swimsuitFrames != null;
            float clearance = 0f;
            if (_renderer.sprite) _soleClearances.TryGetValue(_renderer.sprite, out clearance);
            if (!swimsuitOnLand)
                offset.y += clearance * _visualUnitsPerPixel;
            if (_ridingBike)
            {
                if (octant == 0)
                    offset.y += Mathf.Sin(Time.time * 2f * Mathf.PI * 5f) * 0.15f * _visualUnitsPerPixel;
                else if (BikeShakeOdd)
                    offset.y += BikeShakeKohReduction * _visualUnitsPerPixel;
            }
            var targetLocalPos = (_baseVisualPosition ??= visual.localPosition) + offset;
            if (visual.localPosition != targetLocalPos) visual.localPosition = targetLocalPos;
            if (_seatedOnBike)
            {
                // Both cards use the same wheel contact point even on slopes and during jumps.
                visual.position = _bikeAnchor.position;
                visual.localScale = Vector3.one * RetailTownResidentSpriteView.KohVisualScale;
            }
            else if (swimsuitOnLand && _inTown)
            {
                // Project the measured sole through the pitched billboard, then reconcile it
                // with the actual town feet anchor. A local pixel lift alone misses that offset.
                float sole = visual.TransformPoint(Vector3.down * (clearance / RetailPixelsPerUnit)).y;
                float support = transform.position.y - TowerGameController.TownActorFootOffset;
                visual.position += Vector3.up * Mathf.Max(0f, support + .035f - sole);
            }
            if (_swimming && _swimmingFrames != null && !_sleeping && !LiftPoseActive)
            {
                int row = AtlasRowByOctant[octant];
                float cellScale = Rendering.SpriteCells.Texels(_renderer.sprite).width / CellSize;
                float neckY = (CellSize - SwimmingWaterlineBounds[row].yMax) * cellScale - Rendering.SpriteCells.Pivot(_renderer.sprite).y;
                float neckWorldY = visual.TransformPoint(Vector3.up * (neckY / _renderer.sprite.pixelsPerUnit)).y;
                visual.position += Vector3.up * (_swimmingWaterHeight + 0.015f + idleBob - neckWorldY);
            }
            PresentEquipment(facing.normalized, octant, walking, running, camera);
        }

        internal Sprite CatPose { get; set; }
        internal bool CatFacingRight { get; set; }

        private void PresentBody(int octant, bool walking, bool running)
        {
            _shownAttack = -1;
            if (CatPose)
            {
                _renderer.sprite = CatPose;
                _renderer.flipX = CatFacingRight;
                return;
            }
            _returnPoseOctant=octant;
            if(PresentReturnPoseFrame(octant)) return;
            if (PresentSandFrame()) return;
            if (_bathPose)
            {
                _renderer.sprite = _bathPoseIndex >= 0
                    ? HdPoseFrame("bath", _bathPoseIndex, _bathTimings.columns, 3, 96,
                        RetailPixelsPerUnit, new Vector2(48f, 27f)) ?? _bathPose
                    : _bathPose;
                _renderer.flipX = false;
                return;
            }
            if (_ridingBike && PresentBikeFrame(octant)) return;
            if (!_sleeping && PresentWarmingFrame()) return;
            if (_dining && _diningFrames != null)
            {
                // Town Koh groups 223-227 hold the seated pose. Groups 218-222
                // supply six eating cels with six original ticks per cel.
                float elapsed = Time.unscaledTime - _diningStartedAt;
                int column = _diningEating ? 2 + Mathf.FloorToInt(elapsed * 10f) % 6 : 0;
                _renderer.flipX = octant is >= 1 and <= 3;
                int index = AtlasRowByOctant[octant] * DiningColumns + column;
                _renderer.sprite = HdPoseFrame("dining", index, DiningColumns, AtlasRows, DiningCell,
                    RetailPixelsPerUnit, new Vector2(40f, 19f)) ?? _diningFrames[index];
                return;
            }
            if (_swimming && _swimmingFrames != null && !_sleeping && !LiftPoseActive)
            {
                int total=0;foreach(int duration in _swimTimings.ticks)total+=duration;
                float tick=(Time.time-_swimmingStarted)*60f%Mathf.Max(1,total);int frame=0;
                while(frame+1<_swimTimings.columns && tick>=_swimTimings.ticks[frame])tick-=_swimTimings.ticks[frame++];
                _renderer.flipX=octant is >=1 and <=3;
                int index = AtlasRowByOctant[octant] * _swimTimings.columns + frame;
                _renderer.sprite = HdPoseFrame("swimming", index, _swimTimings.columns, AtlasRows, CellSize,
                    RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _swimmingFrames) ?? _swimmingFrames[index];
                return;
            }
            if (_wearingSwimsuit && _swimsuitFrames != null && !_sleeping && !LiftPoseActive)
            {
                int pose = walking ? 1 + (running && !_swimming ? FramesPerCycle : 0) + Mathf.Clamp((int)_clock, 0, FramesPerCycle - 1) : 0;
                _renderer.flipX = octant is >= 1 and <= 3;
                int index = AtlasRowByOctant[octant] * AtlasColumns + pose;
                _renderer.sprite = HdPoseFrame("swimsuit", index, AtlasColumns, AtlasRows, CellSize,
                    RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), null) ?? _swimsuitFrames[index];
                return;
            }
            if (_sleeping && _sleepFrames != null)
            {
                int tick = Mathf.FloorToInt((Time.unscaledTime - _sleepStartedAt) * 30f);
                int direction = octant & 7;
                int index = AtlasRowByOctant[direction] * SleepColumns + SleepFrameAt(tick);
                if ((uint)index < (uint)_sleepFrames.Length)
                {
                    _renderer.flipX = direction is >= 1 and <= 3;
                    _renderer.sprite = HdPoseFrame("sleep", index, SleepColumns, AtlasRows, CellSize,
                        RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _sleepFrames) ?? _sleepFrames[index];
                }
                return;
            }
            if (PresentStrikeFrame(octant)) return;
            float hit = _locomotion ? _locomotion.HitProgress : 1f;
            if (hit < 1f)
            {
                if (!_hitFramesRequested) LoadHitFrames();
                if (_hitFrames != null)
                {
                    int row = AtlasRowByOctant[octant & 7];
                    // The first pose anticipates the impact and the last returns to idle.
                    int column = 1 + Mathf.Min(HitColumns - 3, (int)(hit * (HitColumns - 2)));
                    _renderer.flipX = octant is >= 1 and <= 3;
                    int index = row * HitColumns + column;
                    _renderer.sprite = HdPoseFrame("hit", index, HitColumns, AtlasRows, CellSize,
                        RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _hitFrames) ?? _hitFrames[index];
                    return;
                }
            }
            if (PresentHopFrame(octant)) return;
            if (_levelUpProgress >= 0f && PresentReturnPoseCel(octant, LevelUpCel())) return;
            if (_bagPose && _retailFrames != null)
            {
                _renderer.sprite = _bagPoseHdIndex >= 0
                    ? HdPoseFrame("bag", _bagPoseHdIndex, 8, 2, 64, RetailPixelsPerUnit,
                        new Vector2(32f, 3.5f)) ?? _bagPose
                    : _bagPose;
                _renderer.flipX = _bagPoseFlip;
                return;
            }
            if (_retailFrames != null)
            {
                int column = _pushEffort > 0f ? 1 + Mathf.Min(FramesPerCycle / 2, (int)(_pushEffort * FramesPerCycle)) :
                    walking ? 1 + (running ? FramesPerCycle : 0) + (int)_clock : 0;
                _renderer.flipX = octant >= 1 && octant <= 3;
                if (LiftPoseActive && _liftFrames != null)
                {
                    float lift = _liftAttemptProgress >= 0f ? Mathf.Min(.999f, 1f - Mathf.Abs(_liftAttemptProgress * 2f - 1f)) : _paralyzed ? 1f : LiftProgress;
                    int columnWhileLifting = lift < 1f ? (int)(lift * HeldIdleColumn) :
                        walking ? HeldWalkColumns[HeldWalkStride] : HeldIdleColumn;
                    int index = AtlasRowByOctant[octant] * LiftColumns + columnWhileLifting;
                    // Classic has no frames for the second-stride columns 12..14 (the native cycle is 7..11;
                    // the derived mirrored-leg poses are not built). Repeat the native passing poses 8..10.
                    int classicIndex = columnWhileLifting is >= 12 and < PushColumn ? index - 4 : index;
                    _renderer.sprite = HdPoseFrame("lift", index, LiftColumns, AtlasRows, CellSize,
                        RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _liftFrames) ?? _liftFrames[classicIndex];
                    return;
                }
                if (_pushEffort > 0f && _liftFrames != null)
                {
                    int pushFrame = PushColumn + (_pushEffort < 0.25f ? 0 : _pushEffort < 0.5f ? 1 : 2);
                    int index = AtlasRowByOctant[octant] * LiftColumns + pushFrame;
                    _renderer.sprite = HdPoseFrame("lift", index, LiftColumns, AtlasRows, CellSize,
                        RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _liftFrames) ?? _liftFrames[index];
                    return;
                }
                if (_attackFrames != null && _attackProgress >= 0f)
                {
                    int index = _shownAttack = AtlasRowByOctant[octant] * 3 + Mathf.Min(2, Mathf.FloorToInt(_attackProgress * 3f));
                    _renderer.sprite = HdPoseFrame("attack", index, 3, AtlasRows, CellSize,
                        RetailPixelsPerUnit, new Vector2(CellSize * 0.5f, 11f), _attackFrames) ?? _attackFrames[index];
                }
                else _renderer.sprite = LocomotionFrame(AtlasRowByOctant[octant] * AtlasColumns + column, octant);
                return;
            }
            var cycle = _directionCycles != null && octant < _directionCycles.Length ? _directionCycles[octant] : null;
            var walk = cycle?.walk;
            Sprite sprite = walking && walk != null && walk.Length > 0 ? walk[(int)_clock % walk.Length] : cycle?.idle;
            _renderer.flipX = !sprite && octant >= 5;
            _renderer.sprite = sprite ? sprite : _frames[walking ? (int)_clock % _frames.Length : 0];
        }
        private void LoadHitFrames()
        {
            _hitFramesRequested = true;
            var asset = AssetMode.Load<TextAsset>("Tower/koh-retail-hit");
            if (!asset) return;

            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!atlas.LoadImage(asset.bytes, markNonReadable: true) ||
                atlas.width != HitColumns * CellSize || atlas.height != AtlasRows * CellSize)
            {
                Destroy(atlas);
                return;
            }

            _hitAtlas = atlas;
            _hitFrames = new Sprite[AtlasRows * HitColumns];
            for (int row = 0; row < AtlasRows; row++)
            for (int column = 0; column < HitColumns; column++)
            {
                int index = row * HitColumns + column;
                _hitFrames[index] = CreateRetailBodyFrame(atlas, row, column, Vector2Int.zero, null, index);
            }
        }

        private void OnDestroy()
        {
            if (_swordSwingTrail) { _swordSwingTrail.emitting = false; _swordSwingTrail.Clear(); }
            if (_swordSwingTrailMaterial) Destroy(_swordSwingTrailMaterial);
            ReleaseHdActionFrames();
            ReleaseReturnPoseFrames();
            ReleaseStrikeFrames();
            ReleaseHopFrames();
            ReleaseSandFrames();
            AssetMode.Changed -= LoadReimaginedLocomotion;
            AssetMode.Changed -= ResetHdKohEquipmentCache;
            StreamedTextures.Ready -= OnHdKohEquipmentStreamReady;
            ResetHdKohEquipmentCache();
            if (_reimaginedLocomotionFrames != null)
                foreach (var frame in _reimaginedLocomotionFrames) if (frame) { Rendering.SpriteCells.Remove(frame); Destroy(frame); }
            if(_swimmingFrames!=null)foreach(var frame in _swimmingFrames)if(frame)Destroy(frame);
            if(_swimmingAtlas)Destroy(_swimmingAtlas);
            if (_bikeRiderFrames != null)
                foreach (var frame in _bikeRiderFrames) if (frame) Destroy(frame);
            if (_bikeRiderAtlas) Destroy(_bikeRiderAtlas);
            if (_swimsuitFrames != null)
                foreach (var frame in _swimsuitFrames) if (frame) Destroy(frame);
            if (_swimsuitAtlas) Destroy(_swimsuitAtlas);
            if (_bathFrames != null)
                foreach (var frame in _bathFrames) if (frame) Destroy(frame);
            if (_bathAtlas) Destroy(_bathAtlas);
            if (_warmingFrames != null)
                foreach (var frame in _warmingFrames) if (frame) Destroy(frame);
            if (_warmingAtlas) Destroy(_warmingAtlas);
            if (_diningFrames != null)
                foreach (var frame in _diningFrames) if (frame) Destroy(frame);
            if (_diningAtlas) Destroy(_diningAtlas);
            if (_hitFrames != null)
                foreach (var frame in _hitFrames) if (frame) Destroy(frame);
            if (_hitAtlas) Destroy(_hitAtlas);
            if (_wandEquipmentFrames != null)
                foreach (var frame in _wandEquipmentFrames) if (frame) { Rendering.SpriteCells.Remove(frame); Destroy(frame); }
            if (_equipmentFrames != null)
                foreach (var frame in _equipmentFrames) if (frame) { Rendering.SpriteCells.Remove(frame); Destroy(frame); }
            foreach (var shieldFrames in _customShieldFrames)
                if (shieldFrames != null) foreach (var shieldFrame in shieldFrames) if (shieldFrame) Destroy(shieldFrame);
            if (_sleepFrames != null)
                foreach (var frame in _sleepFrames) if (frame) Destroy(frame);
            if (_sleepAtlas) Destroy(_sleepAtlas);
            if (_liftFrames != null)
                foreach (var frame in _liftFrames) if (frame) Destroy(frame);
            if (_attackFrames != null)
                foreach (var frame in _attackFrames) if (frame) Destroy(frame);
            var frames = _retailFrames ?? _frames;
            if (frames == null) return;
            foreach (var frame in frames) if (frame) Destroy(frame);
        }
    }
}
