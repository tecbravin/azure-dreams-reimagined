using System;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// "How many?" window of the services that improve something step by step (Barry's Temper, the Master's Magic
    /// Infusion, Shiela's orb charges): never offers more steps than the gold, or the item's own limit, allows.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private sealed class UpgradeAmount
        {
            internal string Title;
            internal Func<int, string> Question; // what the chosen amount does and costs
            internal string ActionEn, ActionPt;
            internal int Max, Count = 1;
            internal Action<int> Confirm;
            internal Action Back;
            internal DungeonItemEntry Cursed;
        }

        private const int AmountLess = 1, AmountMore = 2, AmountMost = 3;
        private UpgradeAmount _upgradeAmount;

        /// <summary>Steps that fit in the gold when step n (from 1) costs price(n).</summary>
        private static int AffordableSteps(int gold, int limit, Func<int, int> price)
        {
            int steps = 0;
            while (steps < limit && gold >= price(steps + 1)) gold -= price(++steps);
            return steps;
        }

        private bool HandleUpgradeAmountInput()
        {
            if (_upgradeAmount == null) return false;
            if (_area != Area.Town || !_interior) { _upgradeAmount = null; return false; }
            if (_cancel?.WasPressedThisFrame() == true) CloseUpgradeAmount();
            else if (_interact?.WasPressedThisFrame() == true) ConfirmUpgradeAmount();
            else if (MenuDirectionPressed(4) || MenuDirectionPressed(1)) StepUpgradeAmount(1);
            else if (MenuDirectionPressed(3) || MenuDirectionPressed(2)) StepUpgradeAmount(-1);
            return true;
        }

        private void StepUpgradeAmount(int step)
        {
            int next = Mathf.Clamp(_upgradeAmount.Count + step, 1, _upgradeAmount.Max);
            if (next == _upgradeAmount.Count) return;
            _upgradeAmount.Count = next;
            PlayRetailSound(RetailSfx.Cursor);
        }

        private void ConfirmUpgradeAmount()
        {
            var amount = _upgradeAmount;
            _upgradeAmount = null;
            amount.Confirm(amount.Count);
        }

        private void CloseUpgradeAmount()
        {
            var amount = _upgradeAmount;
            _upgradeAmount = null;
            PlayRetailSound(RetailSfx.Cancel);
            amount.Back?.Invoke();
        }

        private void DrawUpgradeAmount(float width, float height)
        {
            if (_upgradeAmount == null) return;
            var amount = _upgradeAmount;
            FlexBegin(amount.Title);
            FlexText(amount.Question(amount.Count), cursed: amount.Cursed);
            FlexText(T($"At most {amount.Max} now. You have {_gold} G.", $"No máximo {amount.Max} agora. Você tem {_gold} G."));
            FlexPair(AmountLess, "-1", AmountMore, "+1", leftEnabled: amount.Count > 1, rightEnabled: amount.Count < amount.Max);
            if (amount.Max > 2) FlexButton(AmountMost, T($"Maximum ({amount.Max})", $"Máximo ({amount.Max})"));
            FlexPair(0, WithInteractHint(amount.ActionEn, amount.ActionPt), FlexBack, WithCancelHint("Back", "Voltar"), selectedIndex: 0);
            switch (FlexShowCentered(width, height))
            {
                case 0: ConfirmUpgradeAmount(); break;
                case AmountLess: StepUpgradeAmount(-1); break;
                case AmountMore: StepUpgradeAmount(1); break;
                case AmountMost: StepUpgradeAmount(amount.Max); break;
                case FlexBack: CloseUpgradeAmount(); break;
            }
        }
    }
}
