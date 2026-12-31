using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private TownPotView _heldTownPot;
        private readonly List<TownPotView> _townPots = new();

        private float TownPotTop(Vector3 position, float radius, Transform ignored = null)
        {
            float top = float.NegativeInfinity;
            foreach (var pot in _townPots)
            {
                if (!pot || !pot.IsSolid || pot.transform == ignored) continue;
                var bounds = pot.ObstacleBounds;
                float dx = Mathf.Max(0f, Mathf.Max(bounds.min.x - position.x, position.x - bounds.max.x));
                float dz = Mathf.Max(0f, Mathf.Max(bounds.min.z - position.z, position.z - bounds.max.z));
                if (dx * dx + dz * dz <= radius * radius)
                    top = Mathf.Max(top, bounds.max.y);
            }
            return top;
        }

        private bool TryTownPotLift()
        {
            if (_area != Area.Town || !_player || _townDoorOpening || _activeTownNpc) return false;
            if (_heldTownPot)
            {
                Vector3 target = _player.transform.position + new Vector3(_townFacing.x, 0f, _townFacing.y) * 0.9f;
                float potRadius = _heldTownPot.ObstacleBounds.extents.x;
                Vector3 placed = UsingRetailTown ? RetailTownActorPosition(target, 0f) : new Vector3(target.x, 0f, target.z);
                if (!TownPositionOpen(target, radius: potRadius))
                {
                    // Another pot or item already there: stack the pot on top of it instead of refusing.
                    float objectTop = TownStackTop(target, potRadius, _heldTownPot.transform);
                    if (float.IsNegativeInfinity(objectTop) ||
                        !TownPositionOpen(target, objectTop, _heldTownPot.transform, potRadius))
                    { _message = T("There is no room to put the pot down.", "Não há espaço para colocar o vaso no chão."); return true; }
                    placed = new Vector3(target.x, objectTop, target.z);
                }
                _heldTownPot.transform.position = placed;
                _heldTownPot.SetSolid(true);
                PlayRetailSound(RetailSfx.PutDown);
                _heldTownPot = null;
                return true;
            }

            Vector3 facing = new Vector3(_townFacing.x, 0f, _townFacing.y);
            float closest = 1.3f;
            TownPotView selected = null;
            foreach (var pot in _townPots)
            {
                if (!pot || !pot.IsSolid) continue;
                Vector3 delta = pot.transform.position - _player.transform.position;
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance >= closest || (distance > 0.35f && Vector3.Dot(delta.normalized, facing) < 0.5f)) continue;
                selected = pot;
                closest = distance;
            }
            if (!selected) return false;
            _heldTownPot = selected;
            selected.SetSolid(false);
            PlayRetailSound(RetailSfx.Lift);
            PresentTownPot();
            return true;
        }

        private void ThrowTownPot()
        {
            if (!_heldTownPot) return;
            var pot = _heldTownPot;
            _heldTownPot = null;
            PlayRetailSound(RetailSfx.Throw);
            StartCoroutine(AnimateThrownTownPot(pot));
        }

        /// <summary>Top of the pots and dropped items under a point (what another object can rest on).</summary>
        private float TownStackTop(Vector3 position, float radius, Transform ignored) =>
            Mathf.Max(TownPotTop(position, radius, ignored), TownItemTop(position, radius, ignored));

        // Throw flight, stepped at 30 Hz like the PS1 game logic (no interpolation between ticks): constant
        // forward speed, a small upward kick and gravity. The tower/town throw routine of the original is not
        // decoded, so these constants are a fit, not extracted values.
        private const float ThrowTick = 1f / 30f;
        private const float ThrowForwardStep = 0.25f;
        private const float ThrowLift = 0.06f;
        private const float ThrowGravity = 0.012f;

        private System.Collections.IEnumerator AnimateThrownTownPot(TownPotView pot)
        {
            Vector3 direction = new Vector3(_townFacing.x, 0f, _townFacing.y).normalized;
            float radius = pot.ObstacleBounds.extents.x;
            // Logic advances in 30 Hz ticks (collision, landing, breaking); the view is interpolated between
            // the previous and the current tick every rendered frame, so the flight is not shown frame by frame.
            Vector3 previous = pot.transform.position, current = previous;
            Vector3 lastFree = _player.transform.position;
            float rise = ThrowLift;
            float clock = 0f;
            int ticks = 0;
            bool hit = false, landed = false;
            while (pot && !hit && !landed)
            {
                clock += Time.deltaTime;
                while (clock >= ThrowTick && !hit && !landed)
                {
                    clock -= ThrowTick;
                    previous = current;
                    Vector3 next = current + direction * ThrowForwardStep + Vector3.up * rise;
                    rise -= ThrowGravity;
                    float ground = Mathf.Max(TownTerrainHeight(next), TownStackTop(next, radius, pot.transform));
                    var cell = new Vector2Int(Mathf.RoundToInt(next.x), Mathf.RoundToInt(next.z));
                    bool blocked = _walls.Contains(cell) || !TownPositionOpen(next, next.y, pot.transform, radius);
                    if (blocked && next.y > ground + TownGroundTolerance)
                    {
                        hit = true;
                        current = new Vector3(next.x, current.y, next.z);
                    }
                    else if (next.y <= ground || ++ticks >= 60)
                    {
                        landed = true;
                        if (next.y > ground) ground = Mathf.Max(TownTerrainHeight(next), TownStackTop(next, radius, pot.transform));
                        current = new Vector3(next.x, ground, next.z);
                    }
                    else
                    {
                        current = next;
                        lastFree = next;
                    }
                }
                if (!pot) yield break;
                pot.transform.position = hit || landed ? current : Vector3.Lerp(previous, current, clock / ThrowTick);
                if (!hit && !landed) yield return null;
            }
            if (!pot) yield break;
            if (landed)
            {
                if (AssetMode.IsReimagined)
                {
                    const float settleDuration = 0.08f;
                    for (float elapsed = 0f; pot && elapsed < settleDuration; elapsed += Time.deltaTime)
                    {
                        float t = Mathf.Clamp01(elapsed / settleDuration);
                        pot.transform.position = current + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.045f);
                        yield return null;
                    }
                    if (!pot) yield break;
                    pot.transform.position = current;
                }
                pot.SetSolid(true);
                yield break;
            }
            if (!TownContactInWater(current + Vector3.up * TownActorFootOffset)) SpawnFx(_fxDust, current);
            PlayPotBreakSound(current);
            if (pot.ShardFrames != null)
            {
                float shardGround = Mathf.Max(TownTerrainHeight(lastFree), TownStackTop(lastFree, radius, pot.transform));
                StartCoroutine(PlayPotShards(pot.ShardFrames, new Vector3(lastFree.x, shardGround, lastFree.z)));
            }
            ReleasePooledTownItem(lastFree);
            _townPots.Remove(pot);
            RemoveGenerated(pot.gameObject);
        }

        private void PresentTownPot()
        {
            if (!_heldTownPot || !_player) return;
            PlaceHeldView(_heldTownPot.gameObject);
        }
    }
}
