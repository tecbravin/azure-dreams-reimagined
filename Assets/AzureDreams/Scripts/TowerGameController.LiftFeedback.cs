using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private bool _failedLiftTurn;
        private float _townLiftAttemptStarted = -1f;
        private bool TownLiftAttemptActive => _area == Area.Town && _townLiftAttemptStarted >= 0f &&
            Time.unscaledTime - _townLiftAttemptStarted < .28f;

        private bool FailTowerLift()
        {
            if (!TryTowerAction(Vector2Int.zero)) return false;
            _failedLiftTurn = true;
            if (_kohSprite) _kohSprite.PresentLiftAttempt(0f);
            PlayRetailSound(RetailSfx.LiftFail);
            return true;
        }

        /// <summary>"Resisted" over a monster that does not let itself be lifted (owner, 2026-12-29).</summary>
        private bool ResistTowerLift(AzureDreams.Core.ActorRecord actor)
        {
            if (!FailTowerLift()) return false;
            GuardFeedback(actor, false);
            return true;
        }

        private void FailTownLift()
        {
            if (_area != Area.Town || !_player || _townJumpHeight > 0f || _ridingAuraBike || TownLiftAttemptActive) return;
            _townLiftAttemptStarted = Time.unscaledTime;
            if (_playerLocomotion) _playerLocomotion.Present(Vector3.zero, 0f, false);
            if (_kohSprite) _kohSprite.PresentLiftAttempt(0f);
            PlayRetailSound(RetailSfx.LiftFail);
        }

        private void TickTownLiftAttempt()
        {
            if (_townLiftAttemptStarted < 0f) return;
            if (!TownLiftAttemptActive || _heldTownPot || _carriedView || _health <= 0)
            { ClearLiftAttempt(); return; }
            if (_kohSprite) _kohSprite.PresentLiftAttempt((Time.unscaledTime - _townLiftAttemptStarted) / .28f);
        }

        private void ClearLiftAttempt()
        {
            _failedLiftTurn = false; _townLiftAttemptStarted = -1f;
            if (_kohSprite) _kohSprite.PresentLiftAttempt(-1f);
        }
    }
}
