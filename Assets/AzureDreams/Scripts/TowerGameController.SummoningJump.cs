using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // update_familiar_summoning.c case4: 0x10 retail ticks (30 Hz).
        private const float FamiliarBagJumpDuration = 16f / 30f;

        private static Vector3 FamiliarBagArc(Vector3 launch, Vector3 landing, float t) =>
            Vector3.Lerp(launch, landing, t) + Vector3.up * (.65f * 4f * t * (1f - t));

        private static void ApplyFamiliarBagJump(Transform familiar, Vector3 launch, Vector3 landing,
            Vector3 normalScale, float progress)
        {
            float t = Mathf.Clamp01(progress);
            float horiz = AssetMode.IsReimagined ? Mathf.Lerp(t, Mathf.SmoothStep(0f, 1f, t), 0.35f) : t;
            float scaleT = AssetMode.IsReimagined ? Mathf.Sin(t * Mathf.PI * 0.5f) : t;
            // Endpoint/half-scale staging comes from retail case3; curvature and growth
            // interpolation adapt the original fixed-point actor motion to Unity presentation.
            familiar.position = Vector3.Lerp(launch, landing, horiz) + Vector3.up * (.65f * 4f * t * (1f - t));
            familiar.localScale = normalScale * Mathf.Lerp(.5f, 1f, scaleT);
        }
    }
}
