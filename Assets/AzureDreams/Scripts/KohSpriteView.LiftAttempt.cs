using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        private float _liftAttemptProgress = -1f;
        private bool LiftPoseActive => _lifting || _liftAttemptProgress >= 0f;
        internal void PresentLiftAttempt(float progress) => _liftAttemptProgress = progress < 0f ? -1f : Mathf.Clamp01(progress);
    }
}
