using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private bool _storingFamiliarInBag;
        private int _waitingBagSummons;

        private IEnumerator PresentFamiliarStoring(GameObject familiar)
        {
            if (!familiar) yield break;
            var koh = _kohSprite;
            if (!koh) { RemoveGenerated(familiar); yield break; }
            _storingFamiliarInBag = _pullingFamiliarFromBag = true;
            var normalScale = familiar.transform.localScale;
            var start = familiar.transform.position;
            GameObject effect = null;
            try
            {
                _pullBagFrames ??= CreateBagPoseFrames(70, 158);
                _closeBagFrames ??= CreateBagPoseFrames(422, 512);
                var right = _gameCamera ? _gameCamera.transform.right : Vector3.right;
                bool flip = Vector3.Dot(right, start - koh.transform.position) > 0f;
                for (float elapsed = 0; elapsed < .56f && koh && familiar; elapsed += TowerAnimationDelta)
                {
                    int frame = Mathf.Min((int)(elapsed / .07f), 7);
                    koh.SetBagPose(_pullBagFrames[frame], flip, frame);
                    yield return null;
                }
                if (!koh || !familiar) yield break;
                // store_recalled_familiar.c calls play_sound_if_enabled(0x704),
                // after update_familiar_deployment_change.c's initial 16-tick wait.
                PlayRetailSound(RetailSfx.Summon, at: familiar.transform.position);
                var frames = FamiliarLightFrames();
                SpriteRenderer light = null;
                if (frames != null && frames.Length > 0)
                {
                    effect = new GameObject("Familiar returning to bag light");
                    effect.transform.SetParent(transform, false);
                    effect.transform.position = koh.transform.position - Vector3.up * TownActorFootOffset;
                    light = effect.AddComponent<SpriteRenderer>();
                    light.sortingOrder = 2;
                    effect.AddComponent<Rendering.CameraFacingSprite>();
                }
                // Travel/scale interpolation adapts retail's recalled-actor removal to Unity.
                var bag = koh.transform.position + Vector3.up * .5f;
                for (float elapsed = 0; elapsed < FamiliarBagJumpDuration && koh && familiar; elapsed += TowerAnimationDelta)
                {
                    float t = Mathf.Clamp01(elapsed / FamiliarBagJumpDuration);
                    ApplyFamiliarBagStore(familiar.transform, start, bag, normalScale, t);
                    if (light) light.sprite = frames[Mathf.Clamp(3 - (int)(t * 4), 0, 3)];
                    yield return null;
                }
                if (familiar) familiar.SetActive(false);
                if (light) light.enabled = false;
                for (float elapsed = 0; elapsed < .48f && koh; elapsed += TowerAnimationDelta)
                {
                    int frame = Mathf.Min((int)(elapsed / .06f), 7);
                    koh.SetBagPose(_closeBagFrames[frame], flip, 8 + frame);
                    yield return null;
                }
            }
            finally
            {
                if (koh) koh.SetBagPose(null, false);
                if (effect) Destroy(effect);
                if (familiar) RemoveGenerated(familiar);
                _storingFamiliarInBag = false;
                if (ReferenceEquals(koh, _kohSprite)) _pullingFamiliarFromBag = _waitingBagSummons > 0;
            }
        }

        private static void ApplyFamiliarBagStore(Transform familiar, Vector3 start, Vector3 bag,
            Vector3 normalScale, float progress)
        {
            float t = Mathf.Clamp01(progress);
            float horiz = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, t) : t;
            float shrink = AssetMode.IsReimagined ? t * t : t;
            familiar.position = Vector3.Lerp(start, bag, horiz) + Vector3.up * (.25f * 4f * t * (1f - t));
            familiar.localScale = normalScale * Mathf.Lerp(1f, .05f, shrink);
        }
    }
}
