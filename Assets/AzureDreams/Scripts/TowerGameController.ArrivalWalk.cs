using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Owner request: whenever Kewne is the familiar entering the tower he walks in beside Koh,
        // already summoned, instead of being taken out of the bag after the gate.
        private bool TowerEntryKewneWalks => _familiarDefinition && !_familiarDefeated &&
            (_starterJoinedThisRun ? _familiarDefinition == _kewneDefinition : IsKewneRecord(_familiarDefinition, _familiarActor));

        /// <summary>A healthy Kewne waiting in the bag becomes the entering familiar (the previous one goes to the bag).</summary>
        private void PreferKewneForTowerEntry()
        {
            if (_familiarDefinition && IsKewneRecord(_familiarDefinition, _familiarActor)) return;
            var kewne = _bagFamiliars.Find(familiar => !familiar.Temporary && !familiar.Defeated &&
                familiar.Actor != null && familiar.Actor.Hp > 0 && IsKewneRecord(familiar.Definition, familiar.Actor));
            if (kewne != null) ActivateBagFamiliar(kewne);
        }

        // User-requested staging: three grid steps inside the first-floor gate.
        private List<Vector2Int> TowerArrivalWalkPath()
        {
            var path = new List<Vector2Int>(4) { _towerEntranceEdge };
            var forward = _towerEntranceInward;
            var left = new Vector2Int(-forward.y, forward.x);
            var directions = new[] { forward, left, -left, -forward };
            Extend(path[0], 3);
            return path;

            bool Extend(Vector2Int from, int remaining)
            {
                if (remaining == 0) return true;
                foreach (var direction in directions)
                {
                    var next = from + direction;
                    if (path.Contains(next) || !CanTowerStep(from, direction) || next == _stairCell ||
                        CreatureAt(next) >= 0 || TrapAt(next)?.IsActive == true ||
                        (_familiar && _familiarCell == next) ||
                        _thrownEggs.Exists(ally => ally.View && ally.Cell == next)) continue;
                    path.Add(next);
                    if (Extend(next, remaining - 1)) return true;
                    path.RemoveAt(path.Count - 1);
                }
                return false;
            }
        }

        private Vector3 TowerArrivalWalkPosition(List<Vector2Int> path, Vector3 start,
            float approachDistance, float distance, out Vector3 facing)
        {
            facing = new Vector3(_towerEntranceInward.x, 0f, _towerEntranceInward.y);
            if (distance < approachDistance)
                return Vector3.Lerp(start, CellPosition(path[0]), distance / approachDistance);
            float along = Mathf.Max(0f, distance - approachDistance);
            for (int i = 1; i < path.Count; i++)
            {
                var step = path[i] - path[i - 1];
                facing = new Vector3(step.x, 0f, step.y);
                if (along <= 1f) return Vector3.Lerp(CellPosition(path[i - 1]), CellPosition(path[i]), along);
                along -= 1f;
            }
            return CellPosition(path[path.Count - 1]);
        }
    }
}
