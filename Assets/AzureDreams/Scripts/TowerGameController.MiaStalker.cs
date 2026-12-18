using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Mia's "following" stage outside (MiaFollowing / MiaFollowingReady). Owner request (2026-12-17), not decoded
    /// from the disc: instead of waiting at a fixed cell she trails Koh and keeps to the edge of the screen, so she
    /// is only ever seen from the corner of the eye. When Koh looks straight at her she scurries back to the edge;
    /// once he gets close she freezes ("you caught me") and can be talked to.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float MiaStalkWalkSpeed = 3.2f, MiaStalkRunSpeed = 6f;
        private const float MiaStalkCaughtDistance = 2.4f, MiaStalkNearest = 3.5f, MiaStalkFarthest = 11f;
        private const float MiaStalkEdge = 0.16f;
        private static readonly float[] MiaStalkRows = { 0.48f, 0.38f, 0.58f, 0.30f, 0.66f };
        private static readonly float[] MiaStalkColumns = { 0.06f, 0.10f };

        private NPCController _miaStalker;
        private ActorLocomotionView _miaStalkerView;
        private Vector3? _miaStalkTarget;
        private bool _miaStalkRunning;
        private float _miaStalkCycle, _miaStalkNextLookup, _miaStalkNextPick;

        private bool MiaStalkActive =>
            _area == Area.Town && !_interior && UsingRetailTown && _player && _gameCamera &&
            StoryStage("mia") is MiaFollowing or MiaFollowingReady;

        private void TickMiaStalker()
        {
            if (!MiaStalkActive) { _miaStalker = null; _miaStalkTarget = null; return; }
            if (!_miaStalker && Time.unscaledTime >= _miaStalkNextLookup)
            {
                _miaStalkNextLookup = Time.unscaledTime + 0.5f;
                _miaStalker = FindStoryActor("mia");
                _miaStalkerView = _miaStalker ? _miaStalker.GetComponent<ActorLocomotionView>() : null;
                _miaStalkTarget = null;
            }
            var mia = _miaStalker;
            if (!mia || !mia.gameObject.activeInHierarchy || mia.IsTalking) return;
            if (IsDialogueWindowActive || _inventoryOpen || _settingsOpen) return;

            Vector3 koh = _player.transform.position, here = mia.transform.position;
            Vector3 toKoh = koh - here;
            toKoh.y = 0f;
            float distance = toKoh.magnitude;
            if (distance <= MiaStalkCaughtDistance)
            {
                // Caught: she stops and waits for Koh to speak to her.
                _miaStalkTarget = null;
                _miaStalkerView?.Present(toKoh, 0f, false);
                return;
            }

            if (_miaStalkTarget.HasValue)
            {
                Vector3 target = _miaStalkTarget.Value, step = target - here;
                step.y = 0f;
                float speed = _miaStalkRunning ? MiaStalkRunSpeed : MiaStalkWalkSpeed;
                float advance = speed * Time.deltaTime;
                if (step.magnitude <= advance)
                {
                    mia.transform.position = target;
                    _miaStalkTarget = null;
                    _miaStalkerView?.Present(toKoh, 0f, false);
                    return;
                }
                Vector3 next = RetailTownActorPosition(here + step.normalized * advance, 0f);
                if (!TownPositionOpen(next, ignored: mia.transform))
                {
                    _miaStalkTarget = null; // blocked: pick another spot next check
                    return;
                }
                mia.transform.position = next;
                _miaStalkCycle += Time.deltaTime * (_miaStalkRunning ? 6f : 4f);
                _miaStalkerView?.Present(step, _miaStalkCycle, true, _miaStalkRunning);
                return;
            }

            Vector3 seen = _gameCamera.WorldToViewportPoint(here + Vector3.up * 0.8f);
            bool onScreen = seen.z > 0f && seen.x >= 0f && seen.x <= 1f && seen.y >= 0f && seen.y <= 1f;
            bool atEdge = onScreen && (seen.x < MiaStalkEdge || seen.x > 1f - MiaStalkEdge) && seen.y > 0.15f && seen.y < 0.85f;
            if (atEdge && distance <= MiaStalkFarthest + 1f)
            {
                _miaStalkerView?.Present(toKoh, 0f, false); // peeking at Koh
                return;
            }
            if (Time.unscaledTime < _miaStalkNextPick) return;
            _miaStalkNextPick = Time.unscaledTime + 0.25f;

            bool preferLeft = onScreen ? seen.x < 0.5f : Random.value < 0.5f;
            if (!TryPickMiaStalkSpot(mia, koh, preferLeft, out Vector3 spot)) return;
            if (!onScreen || distance > MiaStalkFarthest * 1.6f)
            {
                // Out of sight: she simply turns up at the edge of the view.
                mia.transform.position = spot;
                _miaStalkerView?.Present(koh - spot, 0f, false);
                return;
            }
            // Koh is looking right at her: she scurries back to the edge.
            _miaStalkTarget = spot;
            _miaStalkRunning = seen.x > MiaStalkEdge && seen.x < 1f - MiaStalkEdge;
        }

        private bool TryPickMiaStalkSpot(NPCController mia, Vector3 koh, bool preferLeft, out Vector3 spot)
        {
            float ground = koh.y - TownActorFootOffset;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0 ? preferLeft : !preferLeft;
                foreach (float column in MiaStalkColumns)
                foreach (float row in MiaStalkRows)
                {
                    var ray = _gameCamera.ViewportPointToRay(new Vector3(left ? column : 1f - column, row, 0f));
                    if (Mathf.Abs(ray.direction.y) < 0.01f) continue;
                    float t = (ground - ray.origin.y) / ray.direction.y;
                    if (t <= 0f) continue;
                    Vector3 candidate = RetailTownActorPosition(ray.origin + ray.direction * t, 0f);
                    if (Mathf.Abs(candidate.y - ground) > 1.2f) continue; // rooftops, ledges, holes
                    Vector3 flat = candidate - koh;
                    flat.y = 0f;
                    float distance = flat.magnitude;
                    if (distance < MiaStalkNearest || distance > MiaStalkFarthest) continue;
                    if (!TownPositionOpen(candidate, ignored: mia.transform)) continue;
                    spot = candidate;
                    return true;
                }
            }
            spot = default;
            return false;
        }
    }
}
