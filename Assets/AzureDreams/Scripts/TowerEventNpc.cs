using UnityEngine;

namespace AzureDreamsReimagined
{
    [RequireComponent(typeof(Rendering.ActorSpriteDepth))]
    public sealed class TowerEventNpc : MonoBehaviour
    {
        private Vector3 _anchor;
        private Vector3 _approach;
        private Vector3 _depart;

        private MonsterTurnSpriteView _sprite;
        private ActorLocomotionView _locomotion;
        private RetailTownResidentSpriteView _retail;
        private Rendering.CameraFacingSprite _billboard;

        // Selfi shook badly while stepping in the floor-2 argument: smaller steps and almost no hop.
        private const float CalmDistanceScale = 0.35f, CalmHopScale = 0.15f;
        private bool _calm;
        internal void SetCalm(bool calm)
        {
            _calm = calm;
            if (_sprite) _sprite.HopScale = calm ? CalmHopScale : 1f;
        }

        // Floor-2 argument: the actor stays planted and only turns toward whoever
        // she is addressing, instead of stepping (which made her spin).
        private bool _turnOnly;
        internal void SetTurnOnly(bool turnOnly) => _turnOnly = turnOnly;

        private void Awake()
        {
            _retail=GetComponent<RetailTownResidentSpriteView>();
            _sprite = _retail ? null : GetComponentInChildren<MonsterTurnSpriteView>();
            _locomotion = GetComponent<ActorLocomotionView>();
            _billboard = _retail ? null : GetComponentInChildren<Rendering.CameraFacingSprite>();
        }

        public bool HasSpoken { get; private set; }

        internal void MarkSpoken() => HasSpoken = true;

        public void SetStage(Vector3 playerPosition)
        {
            _anchor = transform.position;
            Vector3 direction = playerPosition - _anchor;
            direction.y = 0f;
            direction.Normalize();
            float distanceScale = _calm ? CalmDistanceScale : 1f;
            _approach = _anchor + direction * (0.25f * distanceScale);
            _depart = _anchor - direction * (0.40f * distanceScale);
            Face(playerPosition);
        }

        public void Approach(float progress) => Move(_anchor, _approach, progress);
        public void Depart(float progress) => Move(_approach, _depart, progress);

        public void Face(Vector3 point)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.001f) return;
            transform.rotation = Quaternion.LookRotation(direction);
            if(_retail) _retail.Present(direction,false);
            if (_sprite) _sprite.Face(new Vector2Int(Mathf.RoundToInt(direction.normalized.x), Mathf.RoundToInt(direction.normalized.z)));
            if (_billboard) _billboard.FaceMonster(direction);
        }

        private void Move(Vector3 from, Vector3 to, float progress)
        {
            if (_turnOnly) return;
            float smooth = Mathf.SmoothStep(0f, 1f, progress);
            transform.position = Vector3.Lerp(from, to, smooth) + Vector3.up * (0.10f * (_calm ? CalmHopScale : 1f) * Mathf.Sin(progress * Mathf.PI));
            var direction = to - from;
            direction.y = 0f;
            bool walking = progress < 1f;
            if (_retail) _retail.Present(direction,walking);
            if (_sprite) _sprite.PresentMovement(direction, progress, walking);
            if (_locomotion) _locomotion.Present(direction, progress, walking);
        }
    }
}
