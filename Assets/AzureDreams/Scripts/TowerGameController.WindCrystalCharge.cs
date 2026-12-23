using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Owner rule, 2026-12-11 (not a claim about the original game's mode 2):
        // ten completed turns AFTER activation; another use saves one additional turn.
        private const int WindCrystalChargeTurns = 10;
        private int _windCrystalReturnTurn;
        private int WindCrystalChargeRemaining => _windCrystalReturnTurn > 0
            ? Mathf.Clamp(_windCrystalReturnTurn - _completedTowerTurns, 0, WindCrystalChargeTurns) : 0;

        private void ChargeSecondTowerWindCrystal()
        {
            if (_windCrystalReturnTurn == 0)
                _windCrystalReturnTurn = _completedTowerTurns + WindCrystalChargeTurns + 1;
            else
                _windCrystalReturnTurn = Mathf.Max(1, _windCrystalReturnTurn - 1);
            _message = T("The crystal is charging", "O cristal está carregando");
            PlayRetailSound(RetailSfx.ReturnCircle);
        }

        // Called only after TickTowerVitals in the final actor phase. An item use
        // consumes its normal turn; a repeated use ALSO moves the deadline by one.
        private void TickWindCrystalCharge()
        {
            if (_windCrystalReturnTurn == 0) return;
            if (!InSecondTower || _health <= 0) { ResetWindCrystalCharge(); return; }
            if (_completedTowerTurns < _windCrystalReturnTurn || IsCaptured(_playerActor)) return; // waits for the release
            ResetWindCrystalCharge();
            _returnWithCrystal = true;
        }

        private void ResetWindCrystalCharge() => _windCrystalReturnTurn = 0;

        private void RestoreWindCrystalCharge(int remaining)
        {
            ResetWindCrystalCharge();
            if (InSecondTower && remaining > 0)
                _windCrystalReturnTurn = _completedTowerTurns + Mathf.Clamp(remaining, 1, WindCrystalChargeTurns);
        }
    }
}
