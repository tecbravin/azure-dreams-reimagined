using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Local presentation for monsters kept in town; never a tower combat actor.</summary>
    [DisallowMultipleComponent]
    public sealed class TownDisplayMonster : MonoBehaviour
    {
        private ActorLocomotionView _locomotion;
        private Vector3[] _points;
        private int _target;
        private float _wait, _cycle;
        internal string PlacementId { get; private set; }
        /// <summary>Outdoors the floor is the town terrain: keeps the feet on it while the monster paces (set by the spawner).</summary>
        internal System.Func<Vector3, float> GroundHeight;
        internal float FootOffset;

        internal void Configure(string placementId, Vector3 center, Vector2 halfExtents, float delay)
        {
            PlacementId = placementId;
            _locomotion = GetComponent<ActorLocomotionView>();
            if (!TryGetComponent<Rendering.ActorGroundShadow>(out _)) gameObject.AddComponent<Rendering.ActorGroundShadow>();
            _points = new[]
            {
                center + new Vector3(-halfExtents.x, 0, -halfExtents.y),
                center + new Vector3(halfExtents.x, 0, -halfExtents.y),
                center + new Vector3(halfExtents.x, 0, halfExtents.y),
                center + new Vector3(-halfExtents.x, 0, halfExtents.y)
            };
            transform.position = center;
            _target = delay > 0.5f ? 2 : 0;
            _wait = delay;
            _locomotion?.Present(Vector3.back, 0f, false);
        }

        private void Update()
        {
            if (_points == null || !_locomotion) return;
            if (!Rendering.ActorVisualBudget.IsVisible(new Bounds(transform.position, Vector3.one * 4f))) return;
            if (_wait > 0f)
            {
                _wait -= Time.deltaTime;
                _locomotion.Present(Vector3.zero, _cycle, false);
                return;
            }
            Vector3 before = transform.position;
            Vector3 next = Vector3.MoveTowards(before, _points[_target], 0.35f * Time.deltaTime);
            if (GroundHeight != null)
                next.y = GroundHeight(next) + FootOffset;
            transform.position = next;
            Vector3 movement = next - before;
            float moveSq = movement.sqrMagnitude;
            bool moving = moveSq > 0.00000001f;
            if (moving) _cycle += Mathf.Sqrt(moveSq);
            _locomotion.Present(movement, _cycle, moving);
            if ((next - _points[_target]).sqrMagnitude < 0.000001f)
            {
                _target = (_target + 1) % _points.Length;
                _wait = 0.8f;
            }
        }

        private void OnDisable()
        {
            if (_locomotion) _locomotion.Present(Vector3.zero, _cycle, false);
        }
    }
}
