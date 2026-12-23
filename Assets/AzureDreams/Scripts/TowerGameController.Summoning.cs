using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private Texture2D _summoningSheet;
        private Sprite[] _summoningFrames, _summoningFramesHd;
        private Sprite[] _pullBagFrames;
        private Sprite[] _closeBagFrames;
        private bool _pullingFamiliarFromBag;

        // The sheet is the Spriters Resource "Tower - OpenBag" layout (Resources/Tower/SummoningSheet),
        // either at its native 256 px or upscaled to 512 px; rectangles are authored for 512.
        private float SummoningSheetScale
        {
            get
            {
                if (!_summoningSheet) _summoningSheet = AssetMode.Load<Texture2D>("Tower/SummoningSheet");
                if (!_summoningSheet || _summoningSheet.width != _summoningSheet.height ||
                    (_summoningSheet.width != 256 && _summoningSheet.width != 512)) return 0f;
                return _summoningSheet.width / 512f;
            }
        }

        private Sprite[] FamiliarLightFrames()
        {
            // Reimagined: HD blue beam over the retail bag (Tools/build_bag_light_hd.py), 4 growth stages of
            // 256x712 (8x the native frame). The Monster Hut aura uses its own mesh/material path.
            bool hd = AssetMode.IsReimagined;
            var hdSheet = hd ? AssetMode.Load<Texture2D>("Tower/SummoningLightHD") : null;
            if (hdSheet && hdSheet.width == 1024 && hdSheet.height == 712)
            {
                if (_summoningFramesHd?.Length == 4 && _summoningFramesHd[0] && _summoningFramesHd[0].texture == hdSheet)
                    return _summoningFramesHd;
                hdSheet.wrapMode = TextureWrapMode.Clamp;
                var hdFrames = new Sprite[4];
                for (int i = 0; i < hdFrames.Length; i++)
                    hdFrames[i] = Sprite.Create(hdSheet, new Rect(i * 256, 0, 256, 712),
                        new Vector2(27f / 64f, 6f / 178f), 384f, 0, SpriteMeshType.FullRect);
                _summoningFramesHd = hdFrames;
                return _summoningFramesHd;
            }

            float scale = SummoningSheetScale;
            if (scale <= 0f) return null;
            if (_summoningFrames?.Length == 4) return _summoningFrames;

            var frames = new Sprite[4];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(_summoningSheet,
                    new Rect((256 + i * 64) * scale, _summoningSheet.height - 338 * scale, 64 * scale, 178 * scale),
                    new Vector2(27f / 64f, 6f / 178f), 96f * scale, 0, SpriteMeshType.FullRect);
            _summoningFrames = frames;
            return _summoningFrames;
        }

        private void AddStoredFamiliarLight(GameObject target)
        {
            if (!target) return;

            var auraObject = new GameObject("Stored familiar aura");
            auraObject.transform.SetParent(target.transform, false);
            float parentScale = target.transform.localScale.x;
            if (parentScale != 0f) auraObject.transform.localScale = Vector3.one / parentScale;
            var aura = auraObject.AddComponent<StoredFamiliarAura>();
            aura.Configure();
            var floorPosition = target.transform.position;
            floorPosition.y = RetailTownHeight(floorPosition) + .015f;
            aura.AnchorAt(floorPosition);
        }

        // The HD sheet has the bag below row 184 (from the bottom). Keep its
        // feet planted and animate the column independently from its mouth.
        private sealed class BagReleaseLight
        {
            private readonly SpriteRenderer _bag, _beam, _core, _star;
            private readonly SpriteRenderer[] _sparks;
            private readonly Transform _root;
            private readonly Vector3 _mouth = new Vector3(0f, 160f / 384f, -.025f);

            internal BagReleaseLight(SpriteRenderer bag, Sprite pouch, Sprite column, Sprite glow, bool particles)
            {
                _root = bag.transform;
                _bag = bag;
                bag.sprite = pouch;
                _beam = Layer("Rising light", column, 3);
                _core = Layer("Light core", column, 4);
                _core.flipX = true;
                _star = Layer("Release flash", glow, 5);
                _sparks = new SpriteRenderer[particles ? 8 : 0];
                for (int i = 0; i < _sparks.Length; ++i)
                    _sparks[i] = Layer("Summon spark", glow, 6);
                Charge(0f);
            }

            private SpriteRenderer Layer(string name, Sprite image, int order)
            {
                var layer = new GameObject(name).AddComponent<SpriteRenderer>();
                layer.transform.SetParent(_root, false);
                layer.sprite = image;
                layer.sortingOrder = order;
                return layer;
            }

            internal void Charge(float t)
            {
                float rise = Mathf.SmoothStep(0f, 1f, t / .78f);
                float pulse = Mathf.Sin(t * 13f);
                float burst = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, 1f, t));
                Column(.12f + .88f * rise, (.62f + .32f * rise + .1f * pulse) * (1f - .35f * burst),
                    t, Mathf.SmoothStep(0f, 1f, t * 5f));
                Glint(_star, _mouth + Vector3.up * (.1f * rise), .16f + .38f * rise + .6f * burst, t * 85f, 1f);
                for (int i = 0; i < _sparks.Length; i++)
                {
                    float u = Mathf.Clamp01((t - .055f * i) / .615f);
                    float a = i * 2.4f + u * 5f;
                    float r = .13f + .21f * Mathf.Sin(u * Mathf.PI);
                    Glint(_sparks[i], _mouth + new Vector3(r * Mathf.Cos(a), u * (.78f + .14f * (i % 3)),
                        .09f * Mathf.Sin(a)), .22f * Mathf.Sin(u * Mathf.PI), a * 35f, 1f);
                }
            }

            private void Column(float height, float width, float t, float alpha)
            {
                _beam.transform.localPosition = _core.transform.localPosition = _mouth;
                _beam.transform.localScale = new Vector3(width, height * (1f + .07f * Mathf.Sin(19f * t)), 1f);
                _beam.color = new Color(1f, 1f, 1f, .82f * alpha);
                _core.transform.localScale = new Vector3(width * (.43f + .14f * Mathf.Sin(21f * t)),
                    height * (.78f + .18f * Mathf.Cos(16f * t)), 1f);
                _core.color = new Color(.8f, 1f, 1f, alpha);
            }

            internal void Jump(float t, Vector3 launch, Vector3 landing)
            {
                float fade = Mathf.SmoothStep(1f, 0f, t * 2.7f);
                Column(1f + .26f * (1f - fade), .58f * fade, 1f + t, fade);
                _bag.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, t * 2f));
                Glint(_star, _mouth + Vector3.up * (.1f + t), 1.14f + t, 85f + t * 90f, fade);
                for (int i = 0; i < _sparks.Length; i++)
                {
                    float u = Mathf.Clamp01(t - .046f * (i + 1));
                    var point = FamiliarBagArc(launch, landing, u) + Vector3.up * .17f;
                    float life = Mathf.Sin(Mathf.PI * u) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.73f, 1f, t));
                    Glint(_sparks[i], _root.InverseTransformPoint(point) + Vector3.right * (.06f * Mathf.Sin(i * 4f + t * 9f)),
                        (.29f - .018f * i) * life, i * 37f + t * 90f, .87f);
                }
            }

            internal void Land(float t, Vector3 ground)
            {
                if (_bag.enabled)
                {
                    _bag.enabled = _beam.enabled = _core.enabled = false;
                }
                var origin = _root.InverseTransformPoint(ground);
                float spread = 1f - (1f - t) * (1f - t);
                Glint(_star, origin, .35f + spread, 0f, .72f * (1f - t));
                _star.transform.localScale = Vector3.Scale(_star.transform.localScale, new Vector3(1f, .28f, 1f));
                for (int i = 0; i < _sparks.Length; i++)
                {
                    float a = i * 2.4f;
                    var offset = new Vector3(.47f * Mathf.Cos(a) * spread,
                        (.12f + .11f * (i % 3)) * 4f * t * (1f - t) + .08f * Mathf.Sin(a) * spread, 0f);
                    Glint(_sparks[i], origin + offset, .2f * (1f - t), a * 55f + t * 90f, 1f - t);
                }
            }

            private static void Glint(SpriteRenderer star, Vector3 position, float diameter, float angle, float alpha)
            {
                star.transform.localPosition = position;
                star.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                star.transform.localScale = Vector3.one * (Mathf.Max(0f, diameter) * .25f);
                star.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private IEnumerator PresentFamiliarSummoning(GameObject familiar, bool pullFromBag)
        {
            if (!familiar) yield break;
            var summoningFrames = FamiliarLightFrames();
            if (summoningFrames == null)
            {
                if (pullFromBag) PlayRetailSound(RetailSfx.Summon, at: familiar.transform.position);
                yield break;
            }
            var effect = new GameObject("Familiar summoning light");
            effect.transform.SetParent(transform, false);
            effect.transform.position = new Vector3(familiar.transform.position.x,
                TowerGroundY(new Vector2Int(Mathf.RoundToInt(familiar.transform.position.x),
                    Mathf.RoundToInt(familiar.transform.position.z))), familiar.transform.position.z);
            var sprite = effect.AddComponent<SpriteRenderer>();
            effect.AddComponent<AzureDreamsReimagined.Rendering.CameraFacingSprite>();
            sprite.sortingOrder = 2;
            var bodyRenderers = familiar.GetComponentsInChildren<Renderer>();
            var wasEnabled = new bool[bodyRenderers.Length];
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                var renderer = bodyRenderers[i];
                wasEnabled[i] = renderer.enabled;
                if (renderer != sprite) renderer.enabled = false;
            }
            var koh = pullFromBag ? _kohSprite : null;
            Vector3 landingPosition = familiar.transform.position;
            Vector3 originalScale = familiar.transform.localScale;
            var ground = effect.transform.position;
            Sprite pouch = null, column = null;
            BagReleaseLight release = null;
            bool jumping = false;
            bool waitingForBag = false;
            if (koh)
                effect.transform.position = koh.transform.position - Vector3.up * TownActorFootOffset;
            if (pullFromBag) _pullingFamiliarFromBag = true;
            try
            {
                if (pullFromBag && _storingFamiliarInBag)
                {
                    waitingForBag = true;
                    _waitingBagSummons++;
                    while (_storingFamiliarInBag && familiar && koh) yield return null;
                    _waitingBagSummons = Mathf.Max(0, _waitingBagSummons - 1);
                    waitingForBag = false;
                }
                if (!familiar) yield break;
                bool flip = false;
                if (koh)
                {
                    _pullBagFrames ??= CreateBagPoseFrames(70, 158);
                    _closeBagFrames ??= CreateBagPoseFrames(422, 512);
                    var right = _gameCamera ? _gameCamera.transform.right : Vector3.right;
                    flip = Vector3.Dot(right, familiar.transform.position - koh.transform.position) > 0f;
                    for (float elapsed = 0f; elapsed < 0.56f && koh && familiar; elapsed += TowerAnimationDelta)
                    {
                        int frame = Mathf.Min((int)(elapsed / 0.07f), 7);
                        koh.SetBagPose(_pullBagFrames[frame], flip, frame);
                        yield return null;
                    }
                }
                if (!familiar) yield break;
                if (koh && summoningFrames == _summoningFramesHd)
                {
                    var sheet = summoningFrames[2].texture;
                    pouch = Sprite.Create(sheet, new Rect(512, 0, 256, 184), new Vector2(108f / 256f, 24f / 184f),
                        384f, 0, SpriteMeshType.FullRect);
                    column = Sprite.Create(sheet, new Rect(512, 184, 256, 528), new Vector2(108f / 256f, 0f),
                        384f, 0, SpriteMeshType.FullRect);
                    release = new BagReleaseLight(sprite, pouch, column, EntranceGlowSprite(), ParticlesEnabled);
                }
                PlayRetailSound(RetailSfx.Summon, at: familiar.transform.position);
                for (float elapsed = 0f; elapsed < 0.48f && familiar && sprite; elapsed += TowerAnimationDelta)
                {
                    if (release != null) release.Charge(elapsed / .48f);
                    else sprite.sprite = summoningFrames[Mathf.Min((int)(elapsed / 0.12f), 3)];
                    yield return null;
                }
                if (sprite && release == null) sprite.enabled = false;
                RestoreFamiliarRenderers();
                if (koh)
                {
                    // Retail update_familiar_summoning case3: half-size familiar at Koh,
                    // elevated by 0x10; case4 waits 16 ticks before the closing pose.
                    // The smooth arc between these endpoints is a presentation adaptation.
                    Vector3 launchPosition = koh.transform.position + Vector3.up * .5f;
                    Vector3 jumpDirection = landingPosition - launchPosition;
                    var kewneView = familiar.GetComponent<KewneSpriteView>();
                    if (kewneView) kewneView.Face(new Vector2(jumpDirection.x, jumpDirection.z));
                    var monsterView = familiar.GetComponentInChildren<MonsterTurnSpriteView>();
                    if (monsterView) monsterView.FaceDirection(new Vector2(jumpDirection.x, jumpDirection.z));
                    jumping = true;
                    for (float elapsed = 0f; elapsed < FamiliarBagJumpDuration && koh && familiar; elapsed += TowerAnimationDelta)
                    {
                        float progress = elapsed / FamiliarBagJumpDuration;
                        ApplyFamiliarBagJump(familiar.transform, launchPosition, landingPosition, originalScale, progress);
                        release?.Jump(progress, launchPosition, landingPosition);
                        yield return null;
                    }
                    if (familiar)
                    {
                        familiar.transform.position = landingPosition;
                        familiar.transform.localScale = originalScale;
                    }
                    for (float elapsed = 0f; elapsed < .48f && koh && familiar; elapsed += TowerAnimationDelta)
                    {
                        int frame = Mathf.Min((int)(elapsed / .06f), 7);
                        release?.Land(elapsed / .48f, ground);
                        koh.SetBagPose(_closeBagFrames[frame], flip, 8 + frame);
                        yield return null;
                    }
                }
            }
            finally
            {
                if (jumping && familiar)
                {
                    familiar.transform.position = landingPosition;
                    familiar.transform.localScale = originalScale;
                }
                if (koh) koh.SetBagPose(null, false);
                RestoreFamiliarRenderers();
                if (effect) Destroy(effect);
                if (pouch) Destroy(pouch);
                if (column) Destroy(column);
                if (waitingForBag) _waitingBagSummons = Mathf.Max(0, _waitingBagSummons - 1);
                if (pullFromBag && ReferenceEquals(koh, _kohSprite))
                    _pullingFamiliarFromBag = _storingFamiliarInBag || _waitingBagSummons > 0;
            }

            void RestoreFamiliarRenderers()
            {
                for (int i = 0; i < bodyRenderers.Length; i++)
                    if (bodyRenderers[i] && bodyRenderers[i] != sprite) bodyRenderers[i].enabled = wasEnabled[i];
            }
        }

        private Sprite[] CreateBagPoseFrames(int top, int bottom)
        {
            var frames = new Sprite[8];
            float scale = Mathf.Max(0.5f, SummoningSheetScale);
            float height = bottom - top;
            // SummoningSheet.png (256px): pull soles reach row79 exclusive;
            // close soles reach255, one row above the crop edge. Rects here are
            // authored at2x. The former3px pivot put both poses below the floor.
            float soleInset = top == 70 && bottom == 158 ? 0f :
                top == 422 && bottom == 512 ? 2f : 3f;
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(_summoningSheet,
                    new Rect(i * 64 * scale, _summoningSheet.height - bottom * scale, 64 * scale, height * scale),
                    new Vector2(26f / 64f, soleInset / height), 96f * scale, 0, SpriteMeshType.FullRect);
            return frames;
        }
    }
}
