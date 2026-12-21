using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // dungeon/item/update_return_magic_sacrifice.c: states 1 and 17.
        private const int OleemFadeTicks = 0x10, OleemWaitTicks = 0x3c;
        private ActorRecord _oleemTarget, _oleemRemoved;
        private MonsterTurnSpriteView _oleemFamiliar;
        private ReturnMagicShow _oleemShow, _oleemTail;
        private Coroutine _oleemTailRoutine;
        private bool _oleemReturnHome, _oleemDeparture;
        private float _oleemTime;
        private int _oleemTick;

        private void UseOleem(ActorRecord target, bool returnHome)
        {
            var view = ActorView(target);
            if (!view && target == _familiarActor && _carriedFamiliar) view = _carriedView;
            if (!view)
                foreach (var ally in _thrownEggs)
                    if (ally.Actor == target) { view = ally.View; break; }

            if (!_turnBusy || _area != Area.Tower || AssetMode.IsClassic || !view ||
                FruitTargetCell(target) is not { } cell)
            {
                if (RemoveFruitTarget(target, out bool familiar) && familiar && returnHome)
                    _returnWithCrystal = true;
                return;
            }

            _oleemTarget = target;
            _oleemReturnHome = returnHome;
            _oleemTime = 0;
            _oleemTick = 0;
            if (target == _familiarActor || target == _blueCollarAlly?.Actor)
            {
                _oleemFamiliar = view.GetComponentInChildren<MonsterTurnSpriteView>();
                return;
            }

            // 800C27F0 links the victim to 800C0404, the same streaks as Koh's ascent.
            _oleemShow = new ReturnMagicShow(CellPosition(cell) - Vector3.up * ReturnMagicShow.FeetOffset,
                view, new List<(GameObject, int)>(0), oleem: true);
            PlayRetailSound(RetailSfx.ReturnCircle);
        }

        private bool AdvanceOleem(float deltaTime)
        {
            int end = _oleemShow == null ? OleemFadeTicks : OleemWaitTicks;
            _oleemTime = Mathf.Min(end, _oleemTime + deltaTime * RetailFrameRate);
            if (_oleemShow != null)
            {
                var random = Random.state;
                while (_oleemTick + 1 <= _oleemTime)
                {
                    if (++_oleemTick == ReturnMagicShow.CircleCompleteTick) PlayRetailSound(RetailSfx.ReturnBeam);
                    _oleemShow.Tick(_oleemTick);
                }
                Random.state = random;
                _oleemShow.Follow(_oleemTime, _gameCamera);
            }
            else if (_oleemFamiliar) _oleemFamiliar.SetGhost(1f - Mathf.Floor(_oleemTime) / end);
            if (_oleemTime < end) return false;

            if (RemoveFruitTarget(_oleemTarget, out bool familiar))
            {
                if (familiar && _oleemReturnHome) _returnWithCrystal = _oleemDeparture = true;
                if (!familiar) _oleemRemoved = _oleemTarget;
            }
            if (_oleemShow != null)
            {
                _oleemShow.EndVictim();
                // Release the turn at tick 60. The shafts finish independently.
                ReleaseOleemTail();
                if (isActiveAndEnabled && Application.isPlaying && deltaTime != float.MaxValue)
                {
                    _oleemTail = _oleemShow;
                    _oleemTailRoutine = StartCoroutine(AnimateCircleTail(_oleemTail, OleemWaitTicks));
                }
                else _oleemShow.Release();
                _oleemShow = null;
            }
            _oleemTarget = null;
            _oleemFamiliar = null;
            return true;
        }

        private void ReleaseOleemTail()
        {
            if (_oleemTailRoutine != null) StopCoroutine(_oleemTailRoutine);
            _oleemTailRoutine = null;
            _oleemTail?.Release();
            _oleemTail = null;
        }

        private void ClearOleem()
        {
            ReleaseOleemTail();
            if (_oleemFamiliar) _oleemFamiliar.SetGhost(_invisibleActors.Contains(_oleemTarget) ? .3f : 1f);
            _oleemShow?.Release();
            _oleemShow = null;
            _oleemTarget = _oleemRemoved = null;
            _oleemFamiliar = null;
            _oleemDeparture = false;
        }

        private sealed partial class ReturnMagicShow
        {
            internal void EndVictim()
            {
                foreach (var ghost in _ghosts) ghost.View.enabled = false;
            }
        }
    }
}
