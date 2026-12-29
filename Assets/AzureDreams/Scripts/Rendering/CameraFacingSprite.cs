using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    [DefaultExecutionOrder(5)]
    public sealed class CameraFacingSprite : MonoBehaviour
    {
        /// <summary>
        /// Screen roll in degrees (180 while the Reversal trap turns the tower view upside down). Billboards normally
        /// cancel the camera roll; adding it back turns every sprite upside down together with the world.
        /// </summary>
        internal static float ScreenRoll;
        internal static Quaternion Billboard(Camera camera) =>
            ScreenRoll == 0f ? camera.transform.rotation : camera.transform.rotation * Quaternion.Euler(0f, 0f, ScreenRoll);

        private Vector3 _monsterDirection;
        private SpriteRenderer _sprite;
        private MeshRenderer _card;

        internal void FaceMonster(Vector3 direction)
        {
            if (direction.sqrMagnitude <= 0.0001f) return;
            _monsterDirection = direction;
            if (!_sprite) _sprite = GetComponent<SpriteRenderer>();
            if (!_card) _card = GetComponent<MeshRenderer>();
        }

        private void LateUpdate()
        {
            var camera = ActorVisualBudget.Camera;
            if (!camera) camera = Camera.main;
            if (!camera) return;
            transform.rotation = Billboard(camera);
            if (_monsterDirection == Vector3.zero) return;
            float side = Vector3.Dot(camera.transform.right, _monsterDirection.normalized);
            if (Mathf.Abs(side) < 0.05f) return;
            bool flip = side > 0f;
            if (_card && _card.enabled)
            {
                var scale = transform.localScale;
                scale.x = Mathf.Abs(scale.x) * (flip ? -1f : 1f);
                transform.localScale = scale;
            }
            else if (_sprite && _sprite.sprite) _sprite.flipX = flip;
        }
    }
}
