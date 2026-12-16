namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private LoadingWorkBudget.Registration _loadingWorkRegistration;
        private void RegisterLoadingCoverage() =>
            _loadingWorkRegistration = LoadingWorkBudget.Register(this, DestinationScreenIsOpaque);
        private void ReleaseLoadingCoverage()
        {
            _loadingWorkRegistration?.Dispose(); _loadingWorkRegistration = null;
            ClearDestinationPreload();
        }
        private bool DestinationScreenIsOpaque() => isActiveAndEnabled &&
            ((_changingInterior && ((_doorCovering && _doorFade >= 1f) || _towerReturnCover ||
                _fadeToBlack >= 1f)) ||
             (_prologue == Prologue.Transition && _prologueBlack >= 1f) ||
             ((_townDoorOpening || _towerArrivalPlaying) && _entranceFade >= 1f) ||
             (_elevatorAscending && ElevatorTravelTime >= ElevatorAscentDuration));
    }
}
