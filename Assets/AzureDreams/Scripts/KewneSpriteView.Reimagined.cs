using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KewneSpriteView
    {
        [Serializable] private sealed class HdSequence
        {
            public int[] frames, ticks;
            [NonSerialized] public int totalTicks;
        }
        [Serializable] private sealed class HdAction
        {
            public string name;
            public HdSequence[] directions;
        }
        [Serializable] private sealed class HdRect
        {
            public int x, y, width, height;
            public float pivotX, pivotY;
        }
        [Serializable] private sealed class HdLayout
        {
            public int cellSize, columns, rows;
            public float pixelsPerUnit;
            public bool[] flipX;
            public HdRect[] frameRects;
            // Per-cel gold (R/G) and helmet (B) calibration, indexed before atlas packing.
            public Color[] frameTints;
            public HdAction[] actions;
            [NonSerialized] public bool packed; // rects already moved to the packed sheet
        }

        private static readonly string[] HdActionNames = { "idle", "walk", "attack", "magic", "sleep", "hit", "defeated" };
        private static readonly int HdSpriteId = Shader.PropertyToID("_HdSprite");
        private Sprite[] _hdFrames;
        private HdLayout _hdLayout;
        private HdAction[] _hdActions;
        private int _hdSpecies = 2;
        private MaterialPropertyBlock _hdProperties;
        private Camera _viewCamera;

        private void OnEnable()
        {
            _previousPosition = transform.position;
            AssetMode.Changed += RefreshReimaginedPresentation;
            StreamedTextures.Ready += OnStreamedTextureReady;
            RefreshReimaginedPresentation();
        }

        private void OnDisable()
        {
            AssetMode.Changed -= RefreshReimaginedPresentation;
            StreamedTextures.Ready -= OnStreamedTextureReady;
        }

        // The streamed Kewne atlas finished downloading: replace the Classic sprites.
        private void OnStreamedTextureReady(string path)
        {
            if (path.StartsWith("Monsters/HD/Kewne", System.StringComparison.Ordinal)) RefreshReimaginedPresentation();
        }

        /// <summary>In town (never in the Tower): not drawn until the redesigned sheet is ready.</summary>
        internal void HideUntilRedesigned()
        {
            StreamedTextures.RegisterLocation("Monsters/HD/Kewne", new Bounds(transform.position, Vector3.one * 4f));
            StreamedArtWait.Begin(this, _renderer, () => _hdFrames == null && StreamedTextures.Handles("Monsters/HD/Kewne") &&
                !StreamedTextures.HasTerminalFailure("Monsters/HD/Kewne"));
        }

        private void RefreshReimaginedPresentation()
        {
            if (!_renderer) return;
            if (!AssetMode.IsReimagined || _hdSpecies != 2)
            {
                ResolveDeferredClassicPalette();
                if (_hdFrames != null && _frames is { Length: > 0 }) _renderer.sprite = _frames[0];
                ReleaseReimaginedFrames();
                SetHdProperties(false);
                return;
            }
            if (_hdFrames == null)
            {
                if (!HdFramesAvailable()) { if (!HdFramesComing) ResolveDeferredClassicPalette(); return; }
                var atlas = AssetMode.Load<Texture2D>("Monsters/HD/Kewne");
                var json = AssetMode.Load<TextAsset>("Monsters/HD/Kewne");
                if (!atlas || !json) return;
                var layout = JsonUtility.FromJson<HdLayout>(json.text);
                if (layout?.frameRects != null &&
                    (atlas.width != layout.columns * layout.cellSize || atlas.height != layout.rows * layout.cellSize) &&
                    HdAtlasPack.Load("Kewne", atlas, layout.frameRects.Length) is { } corners)
                {
                    for (int i = 0; i < corners.Length; i++) { layout.frameRects[i].x = corners[i].x; layout.frameRects[i].y = corners[i].y; }
                    layout.packed = true;
                }
                if (!ValidateHdLayout(layout, atlas))
                {
                    Debug.LogWarning("Kewne HD layout mismatch; keeping original presentation.", this);
                    return;
                }
                _hdLayout = layout;
                _hdActions = new HdAction[HdActionNames.Length];
                foreach (var action in layout.actions) _hdActions[Array.IndexOf(HdActionNames, action.name)] = action;
                _hdFrames = new Sprite[layout.frameRects.Length];
                for (int i = 0; i < _hdFrames.Length; i++)
                {
                    var r = layout.frameRects[i];
                    _hdFrames[i] = Sprite.Create(atlas, new Rect(r.x, r.y, r.width, r.height),
                        new Vector2(r.pivotX, r.pivotY), layout.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    _hdFrames[i].name = "Kewne HD " + i;
                }
            }
            // Native monster_palettes.json species2: enemy/fire/water/wind
            // are identical (all64entries). Keep the approved colours verbatim.
            SetHdProperties(true);
            _renderer.sprite = _hdFrames[_hdActions[0].directions[4].frames[0]];
        }

        private MonsterPaletteVariant? _deferredPalette;
        private bool _resolvingDeferred;

        /// <summary>True when the HD atlas and layout can be shown right now (a streamed atlas may still be downloading).</summary>
        private bool HdFramesAvailable() =>
            _hdFrames != null || (AssetMode.Load<Texture2D>("Monsters/HD/Kewne") && AssetMode.Load<TextAsset>("Monsters/HD/Kewne"));

        /// <summary>
        /// Still downloading (browser). Until it arrives the plain Classic sheets are shown; loading and recolouring the
        /// Classic action sheet for those moments kept 7 MB for the rest of the climb.
        /// </summary>
        private static bool HdFramesComing => StreamedTextures.Handles("Monsters/HD/Kewne") && !StreamedTextures.IsLoaded("Monsters/HD/Kewne") &&
            !StreamedTextures.HasTerminalFailure("Monsters/HD/Kewne");

        /// <summary>Recolours the Classic sheets that SetPalette left as the source while HD was shown.</summary>
        private void ResolveDeferredClassicPalette()
        {
            if (_deferredPalette is not { } variant || _resolvingDeferred) return;
            _deferredPalette = null;
            _resolvingDeferred = true;
            try { SetPalette(2, variant); }
            finally { _resolvingDeferred = false; }
        }

        private void SetHdProperties(bool active)
        {
            if (!active && _hdProperties == null) return;
            _hdProperties ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_hdProperties);
            _hdProperties.SetFloat(HdSpriteId, active ? 1f : 0f);
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _hdProperties);
        }

        private static bool ValidateHdLayout(HdLayout layout, Texture2D atlas)
        {
            if (layout == null || layout.columns <= 0 || layout.rows <= 0 || layout.cellSize <= 0 ||
                layout.rows * layout.columns > 4096 || layout.pixelsPerUnit <= 0 ||
                !layout.packed && (atlas.width != layout.columns * layout.cellSize || atlas.height != layout.rows * layout.cellSize) ||
                layout.frameRects == null || layout.frameRects.Length != layout.rows * layout.columns ||
                layout.flipX == null || layout.flipX.Length != 8 || layout.actions == null || layout.actions.Length != 7) return false;
            foreach (var r in layout.frameRects)
                if (r == null || r.width <= 0 || r.height <= 0 || r.x < 0 || r.y < 0 || r.x + r.width > atlas.width ||
                    r.y + r.height > atlas.height || r.pivotX < 0 || r.pivotX > 1 || r.pivotY < 0 || r.pivotY > 1) return false;
            int seen = 0;
            foreach (var action in layout.actions)
            {
                int index = action == null ? -1 : Array.IndexOf(HdActionNames, action.name);
                if (index < 0 || (seen & (1 << index)) != 0 || action.directions == null || action.directions.Length != 8) return false;
                seen |= 1 << index;
                foreach (var sequence in action.directions)
                {
                    if (sequence?.frames == null || sequence.frames.Length == 0 || sequence.ticks == null || sequence.frames.Length != sequence.ticks.Length) return false;
                    sequence.totalTicks = 0;
                    for (int i = 0; i < sequence.frames.Length; i++)
                    {
                        if (sequence.frames[i] < 0 || sequence.frames[i] >= layout.frameRects.Length || sequence.ticks[i] <= 0) return false;
                        sequence.totalTicks += sequence.ticks[i];
                    }
                }
            }
            return seen == 127;
        }

        private static int HdFrameAt(HdSequence sequence, float normalized, bool loop)
        {
            float ticks = (loop ? Mathf.Repeat(normalized, 1f) : Mathf.Clamp01(normalized)) * sequence.totalTicks;
            for (int i = 0; i < sequence.frames.Length; i++)
            {
                ticks -= sequence.ticks[i];
                if (ticks < 0) return sequence.frames[i];
            }
            return sequence.frames[sequence.frames.Length - 1];
        }

        private bool PresentReimaginedFrame(int octant, bool moving, bool landingIdle, bool groundedIdle, float hit, Color statusTint)
        {
            if (_hdFrames == null || !AssetMode.IsReimagined) return false;
            int action = !_carried && hit < 1 ? 5 : !_townFlight && !_carried && _sleeping ? 4 :
                !_townFlight && !_carried && _castProgress < 1 ? 3 : !_carried && _attackProgress >= 0 ? 2 : moving ? 1 : 0;
            var sequence = _hdActions[action].directions[octant & 7];
            bool loop = action is 0 or 4;
            float progress = action switch
            {
                5 => hit,
                4 => AnimationTime * 2f / sequence.frames.Length,
                3 => _castProgress,
                2 => _attackProgress,
                1 => _townFlight ? Mathf.Repeat(AnimationTime * 5.04f, 8f) / 8f : _phase / 8f,
                _ => _carried || landingIdle ? 0 : AnimationTime * 8f / sequence.frames.Length
            };
            int index = action == 0 && groundedIdle && !_carried
                ? sequence.frames[Mathf.FloorToInt(Mathf.Repeat((_stationarySeconds - 31f) * 5f, 2f)) % sequence.frames.Length]
                : HdFrameAt(sequence, progress, loop);
            // Uphill/downhill attacks reuse the approved attack artwork; the
            // original target-height lunge is still applied by LateUpdate.
            _renderer.sprite = _hdFrames[index];
            var tints = _hdLayout.frameTints;
            _renderer.color = tints != null && tints.Length == _hdFrames.Length
                ? statusTint * tints[index] : statusTint;
            _renderer.flipX = _hdLayout.flipX[octant & 7];
            return true;
        }

        private void ReleaseReimaginedFrames()
        {
            if (_hdFrames != null) foreach (var sprite in _hdFrames) ReleaseSprite(sprite);
            _hdFrames = null;
            _hdActions = null;
            _hdLayout = null;
        }
    }
}
