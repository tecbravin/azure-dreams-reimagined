using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Floor 40 uses the retail combat layout (Tools/extract_beldo_boss.py) for its special forms,
    /// with an optional complete BossHD art bank. Retail keeps one actor with several forms (human, Kewne
    /// fused to the arm, arm and sword) and, while a fused form stands idle, plays its laugh from time to time
    /// (update_multi_form_actor_control).
    /// </summary>
    public sealed partial class MonsterTurnSpriteView
    {
        internal enum BeldoForm { Human, KewneArm, Sword }

        [Serializable] private sealed class BeldoLayout
        {
            public float pixelsPerUnit;
            public int ticksPerSecond;
            public int[] authoredFrames;
            public BeldoCel[] frames;
            public BeldoClip[] clips;
        }
        [Serializable] private sealed class BeldoCel
        {
            public int pose, x, y, w, h;
            public float px, py;
        }
        [Serializable] private sealed class BeldoClip
        {
            public string name;
            public BeldoSequence[] directions;
        }
        [Serializable] private sealed class BeldoSequence
        {
            public int[] frames, ticks;
            public bool loop;
        }

        private const float BeldoTicksPerSecond = 60f, BeldoFramesPerSecond = 30f;
        // Retail 30 Hz game frames: the wait between laughs is (rand & 0x3F) + 0x3C, a laugh lasts 18.
        private const int BeldoLaughShortestWait = 60, BeldoLaughWaitRange = 64, BeldoLaughFrames = 18;
        private static readonly System.Random BeldoRandom = new();

        private Sprite[] _beldoSprites;
        private Dictionary<string, BeldoSequence[]> _beldoClips;
        // Optional, independent Redesigned bank. It becomes active only when every native clip is present.
        private Sprite[] _beldoHdSprites;
        private Dictionary<string, BeldoSequence[]> _beldoHdClips;
        private Texture2D _beldoHdAtlas;
        private string _beldoActionName;
        private int _beldoLastOctant;
        private BeldoForm _beldoForm, _beldoFormAfter;
        private BeldoSequence[] _beldoAction;
        private float _beldoActionStarted, _beldoActionSeconds;
        private float _beldoNextLaugh = -1f, _beldoLaughStarted = -1f;
        private bool _beldoShaking;
        private bool _beldoShowingHd;
        private Vector3 _beldoShakeOffset;

        /// <summary>A story script drives the actor: it never laughs on its own meanwhile.</summary>
        internal bool BeldoScripted { get; set; }
        internal BeldoForm RetailBeldoForm => _beldoAction != null ? _beldoFormAfter : _beldoForm;

        /// <summary>Switches this view to the retail fight art. False leaves the current presentation.</summary>
        internal bool UseRetailBeldo()
        {
            if (_beldoSprites != null && _beldoClips != null) return true;
            var atlas = AssetMode.Load<Texture2D>("Tower/Retail/Beldo/Boss");
            var json = AssetMode.Load<TextAsset>("Tower/Retail/Beldo/Boss");
            if (!atlas || !json) return false;
            var layout = JsonUtility.FromJson<BeldoLayout>(json.text);
            if (layout?.frames == null || layout.clips == null || layout.pixelsPerUnit <= 0f) return false;
            var clips = new Dictionary<string, BeldoSequence[]>(StringComparer.Ordinal);
            foreach (var clip in layout.clips) clips[clip.name] = clip.directions;
            foreach (var name in new[] { "stand0", "stand2", "stand3", "walk3", "spell3", "attack2", "attack3",
                "laugh2", "laugh3", "fusion", "summon", "sword" })
                if (!clips.ContainsKey(name)) return false;
            atlas.filterMode = FilterMode.Point;
            var sprites = new Sprite[layout.frames.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                var cel = layout.frames[i];
                sprites[i] = Sprite.Create(atlas, new Rect(cel.x, cel.y, cel.w, cel.h), new Vector2(cel.px, cel.py),
                    layout.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                sprites[i].name = "Beldo " + cel.pose;
            }
            _renderer = GetComponent<SpriteRenderer>();
            SetHdPaletteProperties(false);
            _beldoSprites = sprites;
            _beldoClips = clips;
            TryLoadBeldoHdBank();
            var position = transform.localPosition;
            position.y = -0.55f;
            transform.localPosition = position;
            _baseLocalY = position.y;
            BeldoStand(BeldoForm.Human);
            RefreshReimaginedPresentation(56);
            return true;
        }

        private bool RebuildRetailBeldo()
        {
            var form = _beldoAction != null ? _beldoFormAfter : _beldoForm;
            _beldoSprites = null;
            _beldoAction = null;
            _beldoActionName = null;
            if (!UseRetailBeldo()) return false;
            BeldoStand(form);
            return true;
        }

        /// <summary>The planted sword of Guy, a pose of the same retail bank (animation 158).</summary>
        internal bool TryGetBeldoSword(out Sprite sword)
        {
            if (_beldoSprites != null && _beldoClips == null) RebuildRetailBeldo();
            bool hd = AssetMode.IsReimagined && _beldoHdSprites is { Length: > 0 } && _beldoHdClips != null;
            var frames = hd ? _beldoHdSprites : _beldoSprites;
            var clips = hd ? _beldoHdClips : _beldoClips;
            sword = frames != null && clips != null ? frames[clips["sword"][0].frames[0]] : null;
            return sword;
        }

        /// <summary>Puts the actor in a standing form at once.</summary>
        internal void BeldoStand(BeldoForm form)
        {
            if (_beldoSprites == null || (_beldoClips == null && !RebuildRetailBeldo())) return;
            _beldoForm = _beldoFormAfter = form;
            _beldoAction = null;
            _beldoNextLaugh = _beldoLaughStarted = -1f;
            if (form == BeldoForm.Human && AssetMode.IsReimagined && _hdFrames != null)
            {
                SetBeldoHdPresentation(true);
                PresentReimaginedFrame(4, false, 0f);
            }
            else if (form != BeldoForm.Human && HasBeldoHdBank)
            {
                SetBeldoHdPresentation(true);
                ShowBeldoFrame(_beldoHdClips[BeldoStandClip(form)][0], 0f, _beldoHdSprites);
            }
            else
            {
                SetBeldoHdPresentation(false);
                ShowBeldoFrame(_beldoClips[BeldoStandClip(form)][0], 0f);
            }
        }

        /// <summary>Kewne joins Beldo's arm (animation 153, 40 frames).</summary>
        internal void BeldoFuse() => PlayBeldoAction("fusion", 40, BeldoForm.KewneArm);

        /// <summary>The sword summon (animation 154); after 44 frames he stands holding the sword.</summary>
        internal void BeldoSummonSword() => PlayBeldoAction("summon", 44, BeldoForm.Sword);

        /// <summary>The arm swung during "The blood is yours" (attack of the fused form).</summary>
        internal void BeldoGesture() => PlayBeldoAction("attack2", 18, BeldoForm.KewneArm);

        internal bool BeginBeldoKneel()
        {
            // The directional kneeling poses belong to the human bank, even after a sword duel.
            if (_hdAssetName != "Beldo" || !TryBeginReimaginedDefeat(out _)) return false;
            BeldoScripted = true;
            BeldoShake(false);
            BeldoStand(BeldoForm.Human);
            PresentReimaginedFrame(CurrentBeldoOctant(), false, 0f);
            return true;
        }

        internal void BeldoShake(bool shaking) => _beldoShaking = shaking;

        private void PlayBeldoAction(string clip, int frames, BeldoForm formAfter)
        {
            // A form transition is a safe point to adopt the fused atlas after a slow floor reveal.
            if (_holdCurrentStreamedArt && formAfter != _beldoForm && TryLoadBeldoHdBank())
                _holdCurrentStreamedArt = false;
            if (_beldoSprites == null || (_beldoClips == null && !RebuildRetailBeldo())) return;
            _beldoActionName = clip;
            bool hd = HasBeldoHdBank && _beldoHdClips.ContainsKey(clip);
            var clips = hd ? _beldoHdClips : _beldoClips;
            _beldoAction = clips[clip];
            _beldoActionStarted = Time.unscaledTime;
            _beldoActionSeconds = frames / BeldoFramesPerSecond;
            _beldoFormAfter = formAfter;
        }

        private static string BeldoStandClip(BeldoForm form) => form switch
        {
            BeldoForm.KewneArm => "stand2",
            BeldoForm.Sword => "stand3",
            _ => "stand0"
        };

        private void PresentRetailBeldo(int octant)
        {
            // A script reload during Play keeps the Sprite[] (Unity serializes it) but drops the Dictionary of clips:
            // rebuild the retail presentation, keeping the current form.
            if (_beldoClips == null && !RebuildRetailBeldo()) return;
            // Retail bank order: 0 faces the camera, 2 screen left, 4 away, 6 screen right.
            _beldoLastOctant = octant & 7; // Cache the camera-relative direction used by LateUpdate.
            octant = _beldoLastOctant;
            int direction = (octant + 4) & 7;
            _renderer.flipX = false;
            ShakeRetailBeldo();
            if (_beldoAction != null)
            {
                float elapsed = Time.unscaledTime - _beldoActionStarted;
                if (elapsed < _beldoActionSeconds)
                {
                    _beldoNextLaugh = _beldoLaughStarted = -1f;
                    bool hd = HasBeldoHdBank && _beldoHdClips.ContainsKey(_beldoActionName);
                    SetBeldoHdPresentation(hd);
                    var clips = hd ? _beldoHdClips : _beldoClips;
                    var frames = hd ? _beldoHdSprites : _beldoSprites;
                    var sequence = clips[_beldoActionName];
                    ShowBeldoFrame(sequence[sequence.Length == 1 ? 0 : direction], elapsed * BeldoTicksPerSecond, frames);
                    return;
                }
                _beldoAction = null;
                _beldoActionName = null;
                _beldoForm = _beldoFormAfter;
            }
            bool hit = _locomotion && _locomotion.HitProgress < 1f;
            // The normal HD bank is valid for the human form, including the floor-40 introduction.
            // Fusion/arm/sword keep their authored bank until matching HD clips are installed.
            if (_beldoForm == BeldoForm.Human && AssetMode.IsReimagined && _hdFrames != null)
            {
                SetBeldoHdPresentation(true);
                if (PresentReimaginedFrame(octant, hit, 0f)) return;
            }
            bool acting = !hit && _progress < 1f;
            bool walking = !hit && !acting && _walking;
            bool fused = _beldoForm != BeldoForm.Human;
            bool fusedHd = fused && HasBeldoHdBank;
            SetBeldoHdPresentation(fusedHd);
            var activeClips = fusedHd ? _beldoHdClips : _beldoClips;
            var activeFrames = fusedHd ? _beldoHdSprites : _beldoSprites;
            string clip = BeldoStandClip(_beldoForm);
            float ticks = 0f;
            if (acting && fused)
            {
                clip = _beldoForm == BeldoForm.KewneArm ? "attack2" : _casting ? "spell3" : "attack3";
                var sequence = activeClips[clip][direction];
                float total = 0f;
                foreach (int duration in sequence.ticks) total += duration;
                ticks = Mathf.Clamp01(_progress) * Mathf.Max(0f, total - 0.01f);
            }
            else if (walking && _beldoForm == BeldoForm.Sword)
            {
                clip = "walk3";
                ticks = AnimationTime * BeldoTicksPerSecond;
            }
            bool idle = fused && !BeldoScripted && !hit && !acting && !walking && !_sleeping && !_paralyzed && !_defeated;
            if (!idle) _beldoNextLaugh = _beldoLaughStarted = -1f;
            else
            {
                if (_beldoNextLaugh < 0f) _beldoNextLaugh = Time.time + BeldoLaughWait();
                if (Time.time >= _beldoNextLaugh)
                {
                    _beldoLaughStarted = Time.time;
                    _beldoNextLaugh = Time.time + BeldoLaughFrames / BeldoFramesPerSecond + BeldoLaughWait();
                }
                float laughing = Time.time - _beldoLaughStarted;
                if (_beldoLaughStarted >= 0f && laughing < BeldoLaughFrames / BeldoFramesPerSecond)
                {
                    clip = _beldoForm == BeldoForm.KewneArm ? "laugh2" : "laugh3";
                    ticks = laughing * BeldoTicksPerSecond;
                }
            }
            ShowBeldoFrame(activeClips[clip][direction], ticks, activeFrames);
        }

        private bool HasBeldoHdBank => AssetMode.IsReimagined && _beldoHdSprites is { Length: > 0 } && _beldoHdClips != null;

        private int CurrentBeldoOctant() => _beldoLastOctant;

        private static readonly string[] RequiredBeldoHdClips =
        {
            "stand2", "attack2", "laugh2", "fusion", "summon", "stand3", "walk3", "attack3", "laugh3", "spell3", "sword"
        };

        /// <summary>
        /// Reads the complete Redesigned fused/sword bank. Asset key is
        /// Resources/Reimagined/Tower/Retail/Beldo/BossHD (atlas plus same-stem JSON).
        /// The retail Boss bank remains the gameplay fallback until every required clip validates.
        /// </summary>
        private bool TryLoadBeldoHdBank()
        {
            // OnEnable can run after a domain reload with sprites but no dictionaries.
            // Let RebuildRetailBeldo restore the retail clips before validating HD.
            if (!AssetMode.IsReimagined || _beldoSprites == null || _beldoClips == null) return false;
            const string key = "Tower/Retail/Beldo/BossHD";
            if (StreamedTextures.Handles(key) && !StreamedTextures.Get(key)) return false;
            var atlas = AssetMode.Load<Texture2D>(key);
            var json = AssetMode.Load<TextAsset>(key);
            if (!atlas || !json) return false;
            if (_beldoHdAtlas == atlas && _beldoHdClips != null && _beldoHdSprites is { Length: > 0 } && _beldoHdSprites[0]) return true;
            var layout = JsonUtility.FromJson<BeldoLayout>(json.text);
            if (!ValidateBeldoHdLayout(layout, atlas) || layout.frames.Length != _beldoSprites.Length) return false;
            var clips = new Dictionary<string, BeldoSequence[]>(StringComparer.Ordinal);
            foreach (var clip in layout.clips)
            {
                if (string.IsNullOrEmpty(clip.name) || clips.ContainsKey(clip.name)) return false;
                clips.Add(clip.name, clip.directions);
            }
            foreach (var name in RequiredBeldoHdClips)
            {
                if (!clips.TryGetValue(name, out var hdDirections) || !_beldoClips.TryGetValue(name, out var retailDirections) ||
                    hdDirections.Length != retailDirections.Length) return false;
                for (int direction = 0; direction < hdDirections.Length; direction++)
                {
                    var hd = hdDirections[direction];
                    var retail = retailDirections[direction];
                    if (hd?.frames == null || retail?.frames == null || hd.frames.Length != retail.frames.Length ||
                        hd.ticks == null || retail.ticks == null || hd.ticks.Length != retail.ticks.Length || hd.loop != retail.loop) return false;
                    for (int frame = 0; frame < hd.frames.Length; frame++)
                    {
                        int id = hd.frames[frame];
                        // Require every cel actually referenced by the native clips; unused native slots may be 1x1 transparent.
                        if (id != retail.frames[frame] || id < 0 || id >= layout.frames.Length ||
                            layout.frames[id].w == 1 && layout.frames[id].h == 1 ||
                            hd.ticks[frame] != retail.ticks[frame]) return false;
                        if (layout.authoredFrames == null || Array.IndexOf(layout.authoredFrames, id) < 0) return false;
                    }
                }
            }

            ReleaseBeldoHdBank();
            atlas.filterMode = FilterMode.Bilinear;
            var sprites = new Sprite[layout.frames.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                var cel = layout.frames[i];
                sprites[i] = Sprite.Create(atlas, new Rect(cel.x, cel.y, cel.w, cel.h),
                    new Vector2(cel.px, cel.py), layout.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                sprites[i].name = "Beldo HD " + cel.pose;
            }
            _beldoHdAtlas = atlas;
            _beldoHdSprites = sprites;
            _beldoHdClips = clips;
            return true;
        }

        private static bool ValidateBeldoHdLayout(BeldoLayout layout, Texture2D atlas)
        {
            if (layout?.frames == null || layout.frames.Length == 0 || layout.clips == null ||
                float.IsNaN(layout.pixelsPerUnit) || float.IsInfinity(layout.pixelsPerUnit) ||
                layout.pixelsPerUnit <= 0f || layout.ticksPerSecond != (int)BeldoTicksPerSecond || layout.frames.Length > 4096) return false;
            foreach (var cel in layout.frames)
                if (cel == null || cel.w <= 0 || cel.h <= 0 || cel.x < 0 || cel.y < 0 ||
                    cel.x + cel.w > atlas.width || cel.y + cel.h > atlas.height ||
                    float.IsNaN(cel.px) || float.IsInfinity(cel.px) || float.IsNaN(cel.py) || float.IsInfinity(cel.py)) return false;
            foreach (var clip in layout.clips)
            {
                if (clip?.directions == null || clip.directions.Length == 0 || clip.directions.Length > 8) return false;
                foreach (var direction in clip.directions)
                {
                    if (direction?.frames == null || direction.frames.Length == 0 || direction.ticks == null ||
                        direction.frames.Length != direction.ticks.Length) return false;
                    foreach (int frame in direction.frames)
                        if (frame < 0 || frame >= layout.frames.Length) return false;
                    foreach (int tick in direction.ticks)
                        if (tick <= 0) return false;
                }
            }
            return true;
        }

        private void ReleaseBeldoHdBank()
        {
            if (_beldoHdSprites != null)
                foreach (var sprite in _beldoHdSprites) ReleaseSprite(sprite);
            _beldoHdSprites = null;
            _beldoHdClips = null;
            _beldoHdAtlas = null;
        }

        private void SetBeldoHdPresentation(bool active)
        {
            if (_beldoShowingHd == active) return;
            _beldoShowingHd = active;
            SetHdPaletteProperties(active);
            if (!active) ResetHdIdleBreathing();
        }

        private static float BeldoLaughWait() =>
            (BeldoLaughShortestWait + BeldoRandom.Next(BeldoLaughWaitRange)) / BeldoFramesPerSecond;

        private void ShowBeldoFrame(BeldoSequence sequence, float ticks, Sprite[] source = null)
        {
            int total = 0;
            foreach (int duration in sequence.ticks) total += duration;
            if (sequence.loop && total > 0) ticks = Mathf.Repeat(ticks, total);
            int frame = sequence.frames[sequence.frames.Length - 1];
            for (int i = 0; i < sequence.frames.Length; i++)
            {
                ticks -= sequence.ticks[i];
                if (ticks >= 0f) continue;
                frame = sequence.frames[i];
                break;
            }
            _renderer.sprite = (source ?? _beldoSprites)[frame];
        }

        // Retail script command 0xD8: one pixel to each side on alternate frames.
        private void ShakeRetailBeldo()
        {
            var offset = Vector3.zero;
            var camera = Rendering.ActorVisualBudget.Camera;
            if (!camera) camera = Camera.main;
            if (_beldoShaking && camera && transform.parent)
            {
                float side = (Mathf.FloorToInt(Time.unscaledTime * BeldoFramesPerSecond) & 1) == 0 ? 1f : -1f;
                offset = transform.parent.InverseTransformVector(
                    camera.transform.right * (side * transform.lossyScale.x / 64f));
            }
            if (offset == _beldoShakeOffset) return;
            transform.localPosition += offset - _beldoShakeOffset;
            _beldoShakeOffset = offset;
        }

        private void ReleaseRetailBeldo()
        {
            if (_beldoSprites != null)
                foreach (var sprite in _beldoSprites) ReleaseSprite(sprite);
            _beldoSprites = null;
            ReleaseBeldoHdBank();
        }
    }
}
