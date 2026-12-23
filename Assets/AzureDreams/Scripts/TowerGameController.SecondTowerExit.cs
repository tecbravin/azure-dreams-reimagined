using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Owner rule, 2026-12-11: use DISPLAYED second-tower floor, not internal 41..140.
        // 2026-12-15: floors ending in 9 (9, 19 ... 99), plus the top one, which has nowhere else to go.
        private bool SecondTowerExitFloor => InSecondTower && _floor <= SecondTowerTopFloor &&
            (SecondTowerFloorNumber % 10 == 9 || _floor == SecondTowerTopFloor);
        private bool CanUseFloorElevator => CanAscendFromFloor || SecondTowerExitFloor;
        private bool SecondTowerExitMenu => _checkpointMenu == CheckpointMenu.Ascend &&
            SecondTowerExitFloor && _playerCell == _stairCell && !_ascendToSecondTower;
        private int _secondTowerElevatorSelection;
        private int SecondTowerElevatorOptionCount => CanAscendFromFloor ? 3 : 2;

        private void OpenFloorElevatorMenu()
        {
            if (BossLocksElevator) { RefuseSealedElevator(); return; }
            if (RefuseCapturedExit()) return;
            _ascendToSecondTower = false;
            _secondTowerElevatorSelection = 0;
            _checkpointMenu = CheckpointMenu.Ascend;
        }

        private bool HandleSecondTowerExitMenuInput()
        {
            if (!SecondTowerExitMenu) return false;
            if (_cancel?.WasPressedThisFrame() == true) { CancelCheckpointMenu(); return true; }
            int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
            int count = SecondTowerElevatorOptionCount;
            _secondTowerElevatorSelection = Mathf.Clamp(_secondTowerElevatorSelection, 0, count - 1);
            if (step != 0)
            {
                _secondTowerElevatorSelection = (_secondTowerElevatorSelection + step + count) % count;
                PlayRetailSound(RetailSfx.Cursor);
            }
            if (ConfirmPressed) SelectSecondTowerElevatorOption(_secondTowerElevatorSelection);
            return true;
        }

        private void SelectSecondTowerElevatorOption(int row)
        {
            if (!SecondTowerExitMenu) return;
            if (row == SecondTowerElevatorOptionCount - 1) { CancelCheckpointMenu(); return; }
            PlayRetailSound(RetailSfx.Confirm);
            bool canLeave = _player && !_turnBusy && !_elevatorAscending && !_carriedView &&
                !ItemImmobilized(_playerActor) && _health > 0 && !_returnMagicPlaying;
            if (row == 0 && CanAscendFromFloor)
                _checkpointMenu = CheckpointMenu.SaveBeforeAscend;
            else if (canLeave)
            {
                _checkpointMenu = CheckpointMenu.Closed;
                // The top floor's elevator rises out of the tower: CompleteElevatorAscent ends in town.
                if (AtSecondTowerTop) BeginElevatorAscent();
                else StartReturnMagic();
            }
        }

        private bool DrawSecondTowerExitMenu(float width, float height)
        {
            if (!SecondTowerExitMenu) return false;
            int count = SecondTowerElevatorOptionCount;
            float panelHeight = 64f + count * 36f;
            var panel = new Rect(width * .5f - 180f, height * .5f - panelHeight * .5f, 360f, panelHeight);
            DrawDialogueFrame(panel);
            var row = new Rect(panel.x + 14f, panel.y + 8f, panel.width - 28f, 28f);
            DrawHudText(row, T("What would you like to do?", "O que deseja fazer?"), _bodyStyle);
            row.y += 34f;
            for (int i = 0; i < count; i++)
            {
                string label = i == count - 1 ? T("Cancel", "Cancelar") :
                    i == 0 && (CanAscendFromFloor || AtSecondTowerTop) ? T("Go up", "Subir") : T("Leave tower", "Sair da torre");
                if (i == _secondTowerElevatorSelection) label = WithInteractHint(label, label);
                if (HudFormButton(row, label, i == _secondTowerElevatorSelection, confirmSound: false))
                { SelectSecondTowerElevatorOption(i); break; }
                row.y += 36f;
            }
            return true;
        }
    }
}
