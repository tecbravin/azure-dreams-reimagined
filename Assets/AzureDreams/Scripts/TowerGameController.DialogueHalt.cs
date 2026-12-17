using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// When a dialogue window opens while Koh is walking in town, his walk cycle stops (user request): movement
    /// input is no longer processed while the window is up, but the locomotion view kept its last "moving" state.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private bool TownDialogueOpen => (_area == Area.Town &&
            (_activeTownNpc || _storySpeaker || KewneMeetingSpeaking || _townObjectDialogueOpen || TowerTreeTalkOpen)) || IsShowingVisitorDialogue;

        private void HaltKohWalkDuringDialogue()
        {
            // Scripted scenes own locomotion even while their dialogue state is held.
            if (_uBoatChaseBusy || _poolSceneAnimating) return;
            if (!TownDialogueOpen || !_playerLocomotion || !_playerLocomotion.IsMoving) return;
            _townMomentum = Vector2.zero;
            _playerLocomotion.Present(new Vector3(_townFacing.x, 0f, _townFacing.y), 0f, false);
        }
    }
}
