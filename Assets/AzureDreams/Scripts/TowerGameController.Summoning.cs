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
            // 256x712 (8x the native frame). Never used by the Monster Hut light (StoredFamiliarBeamSprite).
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

        private Sprite _storedFamiliarBeamSprite;

        // Retail's Monster Hut shows a stored familiar (or egg) glowing under a plain light ray, with no
        // bag underneath it. frames[^1] from FamiliarLightFrames is the bag-pulling animation's last frame,
        // which has the brown pot/bag baked into its lower third (correct for PresentFamiliarSummoning, the
        // only other place that uses those frames) -- using it here left a floating pot under every stored
        // familiar and egg. Crop just the beam, stopping at the frame's own transparent gap above the pot.
        private Sprite StoredFamiliarBeamSprite()
        {
            float scale = SummoningSheetScale;
            if (scale <= 0f) return null;
            if (_storedFamiliarBeamSprite) return _storedFamiliarBeamSprite;
            const int frame = 3; // fully grown beam, same frame FamiliarLightFrames used for this.
            var rect = new Rect((256 + frame * 64) * scale, _summoningSheet.height - 314 * scale, 64 * scale, 90 * scale);
            _storedFamiliarBeamSprite = Sprite.Create(_summoningSheet, rect, new Vector2(27f / 64f, 0.05f),
                96f * scale, 0, SpriteMeshType.FullRect);
            return _storedFamiliarBeamSprite;
        }

        private void AddStoredFamiliarLight(GameObject target)
        {
            var beamSprite = StoredFamiliarBeamSprite();
            if (!target || !beamSprite) return;

            var beam = new GameObject("Stored familiar light");
            beam.transform.SetParent(target.transform, false);
            float parentScale = target.transform.localScale.x;
            if (parentScale != 0f) beam.transform.localScale = Vector3.one / parentScale;
            var classic = new GameObject("Classic light");
            classic.transform.SetParent(beam.transform, false);
            var sprite = classic.AddComponent<SpriteRenderer>();
            sprite.sprite = beamSprite;
            sprite.sortingOrder = -2;
            classic.AddComponent<AzureDreamsReimagined.Rendering.CameraFacingSprite>();
            var aura = beam.AddComponent<StoredFamiliarAura>();
            aura.Configure(sprite);
            var floorPosition = target.transform.position;
            floorPosition.y = RetailTownHeight(floorPosition) + .015f;
            aura.AnchorAt(floorPosition);
        }

        private IEnumerator PresentFamiliarSummoning(GameObject familiar, bool pullFromBag)
        {
            if (!familiar) yield break;
            var summoningFrames = FamiliarLightFrames();
            if (summoningFrames == null)
            {
                if (pullFromBag) PlayRetailSound(RetailSfx.Summon);
                yield break;
            }
            var effect = new GameObject("Familiar summoning light");
            effect.transform.SetParent(familiar.transform, false);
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
            if (pullFromBag) _pullingFamiliarFromBag = true;
            try
            {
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
                PlayRetailSound(RetailSfx.Summon);
                for (float elapsed = 0f; elapsed < 0.48f && familiar && sprite; elapsed += TowerAnimationDelta)
                {
                    sprite.sprite = summoningFrames[Mathf.Min((int)(elapsed / 0.12f), 3)];
                    yield return null;
                }
                if (sprite) sprite.enabled = false;
                RestoreFamiliarRenderers();
                if (koh)
                    for (float elapsed = 0f; elapsed < 0.48f && koh && familiar; elapsed += TowerAnimationDelta)
                    {
                        int frame = Mathf.Min((int)(elapsed / 0.06f), 7);
                        koh.SetBagPose(_closeBagFrames[frame], flip, 8 + frame);
                        yield return null;
                    }
            }
            finally
            {
                if (koh) koh.SetBagPose(null, false);
                RestoreFamiliarRenderers();
                if (effect) Destroy(effect);
                if (pullFromBag && ReferenceEquals(koh, _kohSprite)) _pullingFamiliarFromBag = false;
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
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(_summoningSheet,
                    new Rect(i * 64 * scale, _summoningSheet.height - bottom * scale, 64 * scale, height * scale),
                    new Vector2(26f / 64f, 3f / height), 96f * scale, 0, SpriteMeshType.FullRect);
            return frames;
        }
    }
}
