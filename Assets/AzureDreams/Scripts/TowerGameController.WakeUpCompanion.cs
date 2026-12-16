using System;
using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private NPCController _weedyWakeUpCompanion;
        private Vector3 _weedyWakeUpHomePosition, _weedyWakeUpBedside;
        private Quaternion _weedyWakeUpHomeRotation;
        private bool _weedyWakeUpAtBedside, _weedyWakeUpTransition, _weedyWakeUpSpawned;
        private int _weedyWakeUpVersion;

        // Only scenes containing her morning reply get a second visitor.
        private static bool ShouldAccompanyWakeUp(string visitor, bool survived, bool nicoPow,
            bool specialNico, bool beldoCleared) => survived &&
            (visitor == "wreath" ? beldoCleared : visitor == "nico" && (nicoPow || !specialNico));

        private void PrepareWeedyWakeUpCompanion(NPCController visitor)
        {
            ResetWeedyWakeUpCompanion();
            if (!visitor || (visitor.npcId != "nico" && visitor.npcId != "wreath")) return;
            var weedy = FindStoryActor("weedy");
            if (!weedy || !weedy.gameObject.activeInHierarchy)
            {
                var prefab = FindStoryResidentPrefab("weedy");
                if (!prefab) return;
                weedy = Spawn(prefab, Vector2Int.RoundToInt(new Vector2(_wakeUpApproachStart.x,
                    _wakeUpApproachStart.z)), "Wake-up companion - Weedy").GetComponent<NPCController>();
                _weedyWakeUpSpawned = true;
            }
            _weedyWakeUpCompanion = weedy;
            _weedyWakeUpHomePosition = weedy.transform.position;
            _weedyWakeUpHomeRotation = weedy.transform.rotation;
            weedy.transform.position = _wakeUpApproachStart + Vector3.back * 0.7f;
        }

        private IEnumerator WalkWakeUpVisitorsTogether(NPCController visitor, Vector3 destination)
        {
            int version = _weedyWakeUpVersion;
            var room = _interior;
            var companion = _weedyWakeUpCompanion;
            var cell = FindWakeUpCell(Vector2Int.RoundToInt(new Vector2(destination.x, destination.z)), MattressHeight);
            _weedyWakeUpBedside = cell.x >= 0 ? RetailTownActorPosition(CellPosition(cell), 0f) : destination + Vector3.right;
            var first = WalkWakeUpVisitor(visitor, destination);
            var second = companion ? WalkWakeUpVisitor(companion, _weedyWakeUpBedside) : null;
            try
            {
                bool firstMoving = true, secondMoving = second != null;
                while (version == _weedyWakeUpVersion && room == _interior && visitor)
                {
                    if (firstMoving) firstMoving = first.MoveNext();
                    if (secondMoving) secondMoving = second.MoveNext();
                    if (!firstMoving && !secondMoving) break;
                    yield return null;
                }
                if (version == _weedyWakeUpVersion && room == _interior)
                    _weedyWakeUpAtBedside = companion;
            }
            finally { (first as IDisposable)?.Dispose(); (second as IDisposable)?.Dispose(); }
        }

        private IEnumerator WeedyWakeUpReply(string english, string portuguese, Action next) =>
            PlayWeedyWakeUpReply(english, portuguese, next, leaveAfterReply: true);

        private IEnumerator PlayWeedyWakeUpReply(string english, string portuguese, Action next, bool leaveAfterReply)
        {
            int version = _weedyWakeUpVersion;
            _weedyWakeUpTransition = true;
            _wakeUpVisitorArriving = true;
            if (!_weedyWakeUpAtBedside)
            {
                if (_weedyWakeUpCompanion) _weedyWakeUpCompanion.gameObject.SetActive(true);
                yield return WalkWakeUpVisitor(_weedyWakeUpCompanion, _wakeUpApproachStart);
                if (version != _weedyWakeUpVersion) yield break;
                yield return WalkWakeUpVisitor(_weedyWakeUpCompanion, _weedyWakeUpBedside);
            }
            if (version != _weedyWakeUpVersion) yield break;
            _weedyWakeUpAtBedside = _weedyWakeUpCompanion;
            _weedyWakeUpTransition = false;
            _wakeUpVisitorArriving = false;
            if (!_weedyWakeUpCompanion) { next?.Invoke(); yield break; }
            var facing = _player.transform.position - _weedyWakeUpCompanion.transform.position;
            facing.y = 0f;
            if (facing.sqrMagnitude > .0001f) _weedyWakeUpCompanion.transform.rotation = Quaternion.LookRotation(facing);
            _weedyWakeUpCompanion.GetComponent<ActorLocomotionView>()?.Present(facing, 0f, false);
            StoryTalk(_weedyWakeUpCompanion, english, portuguese, WeedyPortrait,
                () =>
                {
                    if (version != _weedyWakeUpVersion) return;
                    if (leaveAfterReply) StartCoroutine(FinishWeedyWakeUpReply(version, next));
                    else next?.Invoke();
                });
        }

        private IEnumerator FinishWeedyWakeUpReply(int version, Action next)
        {
            if (version != _weedyWakeUpVersion) yield break;
            _weedyWakeUpTransition = true;
            _wakeUpVisitorArriving = true;
            yield return ReturnWeedyWakeUpCompanion();
            if (version != _weedyWakeUpVersion) yield break;
            _weedyWakeUpTransition = false;
            _wakeUpVisitorArriving = false;
            next?.Invoke();
            if (!_storySpeaker) FinishWakeUpVisit();
        }

        private IEnumerator ReturnWeedyWakeUpCompanion()
        {
            int version = _weedyWakeUpVersion;
            yield return WalkWakeUpVisitor(_weedyWakeUpCompanion, _wakeUpApproachStart);
            if (version != _weedyWakeUpVersion) yield break;
            if (!_weedyWakeUpSpawned)
                yield return WalkWakeUpVisitor(_weedyWakeUpCompanion, _weedyWakeUpHomePosition);
            if (version != _weedyWakeUpVersion) yield break;
            if (_weedyWakeUpCompanion)
            {
                _weedyWakeUpCompanion.transform.rotation = _weedyWakeUpHomeRotation;
                _weedyWakeUpCompanion.GetComponent<ActorLocomotionView>()?.Present(
                    _weedyWakeUpHomeRotation * Vector3.forward, 0f, false);
            }
            if (_weedyWakeUpSpawned && _weedyWakeUpCompanion) _weedyWakeUpCompanion.gameObject.SetActive(false);
            _weedyWakeUpAtBedside = false;
        }

        private void ResetWeedyWakeUpCompanion()
        {
            _weedyWakeUpVersion++;
            if (_weedyWakeUpCompanion)
            {
                if (_weedyWakeUpSpawned) RemoveGenerated(_weedyWakeUpCompanion.gameObject);
                else
                {
                    _weedyWakeUpCompanion.transform.SetPositionAndRotation(_weedyWakeUpHomePosition, _weedyWakeUpHomeRotation);
                    _weedyWakeUpCompanion.GetComponent<ActorLocomotionView>()?.Present(
                        _weedyWakeUpHomeRotation * Vector3.forward, 0f, false);
                }
            }
            _weedyWakeUpCompanion = null;
            _weedyWakeUpAtBedside = _weedyWakeUpTransition = _weedyWakeUpSpawned = false;
        }
    }
}
