using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Floor 40 retains the retail combat bank (Tools/extract_beldo_boss.py) for its special forms:
    /// the HD sheet has neither Kewne's arm nor the sword. Retail keeps one actor with several forms (human, Kewne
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
            if (!UseRetailBeldo()) return false;
            BeldoStand(form);
            return true;
        }

        /// <summary>The planted sword of Guy, a pose of the same retail bank (animation 158).</summary>
        internal bool TryGetBeldoSword(out Sprite sword)
        {
            if (_beldoSprites != null && _beldoClips == null) RebuildRetailBeldo();
            sword = _beldoSprites != null && _beldoClips != null ? _beldoSprites[_beldoClips["sword"][0].frames[0]] : null;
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

        internal void BeldoShake(bool shaking) => _beldoShaking = shaking;

        private void PlayBeldoAction(string clip, int frames, BeldoForm formAfter)
        {
            if (_beldoSprites == null || (_beldoClips == null && !RebuildRetailBeldo())) return;
            _beldoAction = _beldoClips[clip];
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
            int direction = (octant + 4) & 7;
            _renderer.flipX = false;
            ShakeRetailBeldo();
            if (_beldoAction != null)
            {
                float elapsed = Time.unscaledTime - _beldoActionStarted;
                if (elapsed < _beldoActionSeconds)
                {
                    _beldoNextLaugh = _beldoLaughStarted = -1f;
                    SetBeldoHdPresentation(false);
                    ShowBeldoFrame(_beldoAction[_beldoAction.Length == 1 ? 0 : direction], elapsed * BeldoTicksPerSecond);
                    return;
                }
                _beldoAction = null;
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
            SetBeldoHdPresentation(false);
            bool acting = !hit && _progress < 1f;
            bool walking = !hit && !acting && _walking;
            bool fused = _beldoForm != BeldoForm.Human;
            string clip = BeldoStandClip(_beldoForm);
            float ticks = 0f;
            if (acting && fused)
            {
                clip = _beldoForm == BeldoForm.KewneArm ? "attack2" : _casting ? "spell3" : "attack3";
                var sequence = _beldoClips[clip][direction];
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
            ShowBeldoFrame(_beldoClips[clip][direction], ticks);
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

        private void ShowBeldoFrame(BeldoSequence sequence, float ticks)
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
            _renderer.sprite = _beldoSprites[frame];
        }

        // Retail script command 0xD8: one pixel to each side on alternate frames.
        private void ShakeRetailBeldo()
        {
            var offset = Vector3.zero;
            var camera = Camera.main;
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
            if (_beldoSprites == null) return;
            foreach (var sprite in _beldoSprites) ReleaseSprite(sprite);
            _beldoSprites = null;
        }
    }
}
