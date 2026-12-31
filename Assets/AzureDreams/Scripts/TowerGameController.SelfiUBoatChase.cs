using System.Collections;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Selfi's U-Boat rescue on floor 2 (route stage SelfiUBoatRescue). Original script, NTSC DUNGEON.BIN
    /// 0x7D2600–0x7D2A40: Koh "?", "!!", "!!!!!!", "Woahhhhh...!" while a U-Boat comes after him, then
    /// "Oh!", "Selfi!?", "S...Selfi." when Selfi arrives to help, and her "Puffy lips... Are you OK?".
    /// The motion opcodes between those lines are not decoded: the U-Boat surfaces two cells from Koh and closes in,
    /// Koh runs, Selfi runs in and blasts it away. Selfi stays hidden until then (the remake used to show her
    /// waiting, with the U-Boat appearing next to her).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private bool _uBoatChaseBusy;
        private bool _uBoatChasing;   // Koh runs free while the U-Boat follows (set after "Woahhhhh...!")
        private bool _uBoatArmed;     // Koh has run far enough that coming back through the start cell triggers Selfi
        private const int UBoatArmDistance = 7;
        private bool IsUBoatChase => _visitorEvent == VisitorEvent.Selfi && _selfiVisitorStory == SelfiUBoatRescue;

        private bool TryStartUBoatChase()
        {
            if (!IsUBoatChase) return false;
            _visitorLine = 0;
            _visitorReply = false;
            _visitorTime = 0f;
            _visitorFocus = _player.transform.position;
            _visitorFocus.y = 0f;
            _visitorStage = VisitorStage.Dialogue;
            SpawnUBoatNearKoh();
            PlayAreaMusic(TowerMusicCue(_floor));
            ShowVisitorLine();
            return true;
        }

        private void SpawnUBoatNearKoh()
        {
            var behind = -_towerFacing;
            var spawnSteps = new System.Collections.Generic.List<Vector2Int> { behind };
            foreach (var candidate in VisitorSteps)
                if (candidate != behind) spawnSteps.Add(candidate);
            foreach (var step in spawnSteps)
            {
                var near = _playerCell + step;
                var cell = near + step;
                if (!CanTowerStep(_playerCell, step) || !CanTowerStep(near, step) || BellCellOccupied(near) ||
                    BellCellOccupied(cell)) continue;
                SpawnManagedCreature(cell, MonsterSpecies.U_BOAT, levelOverride: 2, allowSpawnSleep: false);
                int index = CreatureAt(cell);
                if (index < 0) continue;
                _selfiEncounterMonster = _creatures[index].Actor;
                SpawnFx(_fxMagic, CellPosition(cell));
                FaceUBoat();
                return;
            }
        }

        // Called before each new line of the scene: runs the action that precedes it, then shows the line.
        private bool PlayUBoatChaseBeat(int line)
        {
            if (!IsUBoatChase || _visitorScriptOverride != null) return false;
            IEnumerator beat = line switch
            {
                1 or 2 => UBoatCloseIn(),
                3 => KohFleesUBoat(),
                4 => BeginUBoatPursuit(),
                _ => null
            };
            if (beat == null) return false;
            StartCoroutine(RunUBoatBeat(beat));
            return true;
        }

        private IEnumerator RunUBoatBeat(IEnumerator beat)
        {
            _uBoatChaseBusy = true;
            _message = string.Empty;
            _dialogueLine = null;
            try { yield return beat; }
            finally { _uBoatChaseBusy = false; }
            if (_visitorStage == VisitorStage.Dialogue) ShowVisitorLine();
        }

        private int UBoatIndex() => _selfiEncounterMonster == null ? -1 : CreatureIndexOf(_selfiEncounterMonster);

        private void FaceUBoat()
        {
            int index = UBoatIndex();
            if (index < 0) return;
            var delta = _creatures[index].Cell - _playerCell;
            TryTowerFace(new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y)));
        }

        // The U-Boat moves one cell toward Koh (never onto him).
        private IEnumerator UBoatCloseIn()
        {
            int index = UBoatIndex();
            if (index < 0) yield break;
            var creature = _creatures[index];
            var delta = _playerCell - creature.Cell;
            var step = new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y));
            var next = creature.Cell + step;
            if (next == _playerCell || !CanTowerStep(creature.Cell, step) || BellCellOccupied(next))
            {
                yield return new WaitForSecondsRealtime(0.35f);
                yield break;
            }
            yield return MoveCreatureCell(index, next, 0.45f);
            FaceUBoat();
        }

        // Koh runs two cells away from the U-Boat, and it follows.
        private IEnumerator KohFleesUBoat(int distance = 2)
        {
            var route = new System.Collections.Generic.List<Vector2Int>();
            var visited = new System.Collections.Generic.HashSet<Vector2Int> { _playerCell };
            var longest = new System.Collections.Generic.List<Vector2Int>();
            int budget = 20000;
            if (!BuildUBoatFlightRoute(_playerCell, distance, route, longest, visited, ref budget))
                route = longest;
            for (int i = 0; i < route.Count; i++)
            {
                int index = UBoatIndex();
                if (!_player || !IsUBoatChase || index < 0) yield break;
                var step = route[i] - _playerCell;
                var from = _playerCell;
                var kohTo = from + step;
                TryTowerFace(step);
                // The U-Boat takes the cell Koh leaves.
                if (index >= 0) StartCoroutine(MoveCreatureCell(index, from, 0.3f));
                for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
                {
                    _player.transform.position = Vector3.Lerp(CellPosition(from), CellPosition(kohTo), EaseCutsceneWalk(t / 0.3f));
                    _visitorFocus = _player.transform.position;
                    _visitorFocus.y = 0f;
                    _playerLocomotion?.Present(new Vector3(step.x, 0f, step.y), t * 6f, true, true);
                    yield return null;
                }
                _player.transform.position = CellPosition(kohTo);
                _playerCell = kohTo;
                SetActorCell(_playerActor, _playerCell);
            }
            _playerLocomotion?.Present(Vector3.zero, 0f, false);
            FaceUBoat();
            yield return new WaitForSecondsRealtime(0.15f);
        }

        // User-authored staging: seek a continuous 50-cell escape, never through walls/actors.
        private bool BuildUBoatFlightRoute(Vector2Int cell, int remaining,
            System.Collections.Generic.List<Vector2Int> route,
            System.Collections.Generic.List<Vector2Int> longest,
            System.Collections.Generic.HashSet<Vector2Int> visited, ref int budget)
        {
            if (remaining == 0) return true;
            if (route.Count > longest.Count) { longest.Clear(); longest.AddRange(route); }
            if (--budget <= 0) return false;
            foreach (var step in UBoatSteps)
            {
                var next = cell + step;
                if (visited.Contains(next) || !CanTowerStep(cell, step) || BellCellOccupied(next)) continue;
                visited.Add(next);
                route.Add(next);
                if (BuildUBoatFlightRoute(next, remaining - 1, route, longest, visited, ref budget)) return true;
                route.RemoveAt(route.Count - 1);
                visited.Remove(next);
            }
            return false;
        }

        // User-requested automatic pursuit: two opening cells plus 48 here.
        // Selfi intervenes at the end; no return-to-start or player input required.
        private IEnumerator BeginUBoatPursuit()
        {
            // Keep the scene in Dialogue so gameplay cannot resume mid-pursuit.
            yield return KohFleesUBoat(48);
            if (!_player || !IsUBoatChase) yield break;
            yield return SelfiLeapsInFront();
            _uBoatChasing = false;
            _uBoatArmed = false;
            _visitorStage = VisitorStage.Dialogue;
            _message = string.Empty;
            _dialogueLine = null;
            yield return null;
        }

        private static readonly Vector2Int[] UBoatSteps =
        {
            new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)
        };

        // Breadth-first step toward Koh; stays next to him instead of attacking.
        private Vector2Int PlanUBoatStep(ActorRecord actor, Vector2Int from, Vector2Int koh)
        {
            if (TileDistance(from, koh) <= 1) return Vector2Int.zero;
            var previous = new System.Collections.Generic.Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var queue = new System.Collections.Generic.Queue<Vector2Int>();
            queue.Enqueue(from);
            Vector2Int goal = from;
            while (queue.Count > 0 && previous.Count < 1200)
            {
                var cell = queue.Dequeue();
                if (cell != from && TileDistance(cell, koh) <= 1) { goal = cell; break; }
                foreach (var step in UBoatSteps)
                {
                    var next = cell + step;
                    if (next == koh || previous.ContainsKey(next) || !CanTowerStep(cell, step) || IsSacredTile(next)) continue;
                    previous[next] = cell;
                    queue.Enqueue(next);
                }
            }
            if (goal == from) return Vector2Int.zero;
            var first = goal;
            while (previous[first] != from) first = previous[first];
            return CellClaimed(first, actor) ? Vector2Int.zero : first - from;
        }

        // Called from TryTowerEventInteraction whenever Koh stands near the start cell while the chase runs.
        private bool TryUBoatRescue()
        {
            // Not armed until he has really left: standing at the start must not fire it at once.
            if (!_uBoatArmed) return false;
            _uBoatChasing = false;
            _uBoatArmed = false;
            _visitorStage = VisitorStage.Dialogue;
            _visitorLine = 4;
            _visitorReply = false;
            _visitorTime = 0f;
            StartCoroutine(RunUBoatBeat(SelfiLeapsInFront()));
            return true;
        }

        private void TickUBoatArming()
        {
            if (!_uBoatChasing || _uBoatArmed || !IsUBoatChase) return;
            if (TileDistance(_playerCell, FloorTwoVisitorCell) >= UBoatArmDistance) _uBoatArmed = true;
        }

        // Selfi throws herself between Koh and the U-Boat and blasts it.
        private IEnumerator SelfiLeapsInFront()
        {
            int index = UBoatIndex();
            var kohPosition = _player.transform.position;
            Vector3 toBoat = index >= 0 && _creatures[index].View
                ? _creatures[index].View.transform.position - kohPosition : Vector3.forward;
            toBoat.y = 0f;
            if (toBoat.sqrMagnitude < 0.01f) toBoat = Vector3.forward;
            toBoat.Normalize();
            if (index >= 0) FaceUBoat();
            if (_towerEventSelfi)
            {
                var side = Vector3.Cross(Vector3.up, toBoat);
                var land = kohPosition + toBoat * 0.6f;
                var start = land + side * 3.2f - toBoat * 0.5f;
                land.y = start.y = kohPosition.y;
                _towerEventSelfi.gameObject.SetActive(true);
                PlayAreaMusic(SelfiMusicCue);
                _towerEventSelfi.transform.position = start;
                _towerEventSelfi.Face(land);
                _visitorFocus = Vector3.Lerp(kohPosition, land, 0.5f);
                _visitorFocus.y = 0f;
                PlayRetailSound(RetailSfx.Jump);
                const float flight = 0.5f;
                for (float t = 0f; t < flight; t += Time.unscaledDeltaTime)
                {
                    float k = t / flight;
                    var p = Vector3.Lerp(start, land, k);
                    p.y = kohPosition.y + Mathf.Sin(k * Mathf.PI) * 1.4f;
                    _towerEventSelfi.transform.position = p;
                    yield return null;
                }
                _towerEventSelfi.transform.position = land;
                _towerEventSelfi.Face(land + toBoat);
            }
            index = UBoatIndex();
            if (index >= 0 && _creatures[index].View)
            {
                var creature = _creatures[index];
                if (_towerEventSelfi)
                {
                    var strikeStart = _towerEventSelfi.transform.position;
                    for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
                    {
                        if (!_towerEventSelfi) yield break;
                        _towerEventSelfi.transform.position = strikeStart + toBoat * (Mathf.Sin(t / 0.2f * Mathf.PI) * 0.4f);
                        yield return null;
                    }
                    _towerEventSelfi.transform.position = strikeStart;
                }
                PlayRetailSound(RetailSfx.Hit);
                SpawnFx(_fxMagic, creature.View.transform.position);
                yield return new WaitForSecondsRealtime(0.3f);
                if (creature.View) ActorSpriteDepthFlash(creature.View);
                // Knocked back a little before it disappears.
                var from = creature.View ? creature.View.transform.position : kohPosition;
                for (float t = 0f; t < 0.3f && creature.View; t += Time.unscaledDeltaTime)
                {
                    creature.View.transform.position = from + toBoat * (t / 0.3f) * 1.2f;
                    yield return null;
                }
            }
            index = UBoatIndex();
            if (index >= 0)
            {
                SpawnFx(_fxMagic, _creatures[index].View ? _creatures[index].View.transform.position : CellPosition(_creatures[index].Cell));
                RemoveGenerated(_creatures[index].View);
                _creatures.RemoveAt(index);
            }
            _selfiEncounterMonster = null;
            if (_towerEventSelfi)
            {
                _towerEventSelfi.SetStage(_player.transform.position);
                _towerEventSelfi.Approach(1f);
                _towerEventSelfi.Face(_player.transform.position);
                var delta = _towerEventSelfi.transform.position - _player.transform.position;
                TryTowerFace(new Vector2Int(System.Math.Sign(Mathf.RoundToInt(delta.x)), System.Math.Sign(Mathf.RoundToInt(delta.z))));
                _visitorFocus = Vector3.Lerp(_player.transform.position, _towerEventSelfi.transform.position, 0.5f);
                _visitorFocus.y = 0f;
            }
            yield return new WaitForSecondsRealtime(0.3f);
        }

        private static void ActorSpriteDepthFlash(GameObject view) =>
            Rendering.ActorSpriteDepth.Flash(view, new Color(1f, 0.25f, 0.2f));

        private IEnumerator MoveCreatureCell(int index, Vector2Int to, float duration)
        {
            if (index < 0 || index >= _creatures.Count) yield break;
            var creature = _creatures[index];
            var from = creature.Cell;
            creature.Cell = to;
            _creatures[index] = creature;
            SetActorCell(creature.Actor, to);
            var direction = new Vector3(to.x - from.x, 0f, to.y - from.y);
            for (float t = 0f; t < duration && creature.View; t += Time.unscaledDeltaTime)
            {
                creature.View.transform.position = Vector3.Lerp(CellPosition(from), CellPosition(to), EaseCutsceneWalk(t / duration));
                creature.Locomotion?.Present(direction, t * 4f, true);
                yield return null;
            }
            if (!creature.View) yield break;
            creature.View.transform.position = CellPosition(to);
            creature.Locomotion?.Present(direction, 0f, false);
        }
    }
}
