using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    // Double click / double tap on a familiar's AI coin opens the "Change AI" menu of that familiar (owner, 2026-12-29).
    // The first click acts at once, as always; the second one takes it back and opens the menu instead.
    public sealed partial class TowerGameController
    {
        private const float CoinDoubleClickSeconds = .35f;
        private (int Collar, ActorRecord Actor, float Time, int Turn, FamiliarAi Ai, int Override, bool Waiting,
            (ManualOrder Order, Vector2Int Direction)? Command, string Message) _coinClick;
        private bool _aiMenuFromCoin;

        private void ClickCollarCoin(int collar)
        {
            var actor = ActiveCollarFamiliar(collar);
            if (actor == null) return;
            var last = _coinClick;
            _coinClick = default;
            if (last.Collar == collar && last.Actor == actor && last.Turn == _completedTowerTurns && !_turnBusy &&
                Time.unscaledTime - last.Time <= CoinDoubleClickSeconds && CommandableFamiliar(collar) != null)
            {
                UndoCoinClick(last);
                OpenAiMenuFromCoin(collar, actor);
                return;
            }
            var orders = OrdersFor(actor);
            var before = (collar, actor, Time.unscaledTime, _completedTowerTurns, orders.Ai, orders.MovementOverride, _familiarWaiting,
                _pendingFamiliarCommands.TryGetValue(actor, out var command) ? command : ((ManualOrder, Vector2Int)?)null, string.Empty);
            ToggleCollarMovementOverride(collar);
            _coinClick = before;
            _coinClick.Message = _message;
        }

        private void UndoCoinClick((int Collar, ActorRecord Actor, float Time, int Turn, FamiliarAi Ai, int Override, bool Waiting,
            (ManualOrder Order, Vector2Int Direction)? Command, string Message) click)
        {
            var orders = OrdersFor(click.Actor);
            if (orders.Ai != click.Ai) SetFamiliarAi(click.Actor, click.Ai);
            orders.MovementOverride = click.Override;
            if (click.Collar == 1) _familiarWaiting = click.Waiting;
            if (click.Command is { } command) _pendingFamiliarCommands[click.Actor] = command;
            // Its "stay here" line would now be wrong.
            int last = _messageStack.Count - 1;
            if (last >= 0 && _messageStack[last] == click.Message)
            {
                _messageStack.RemoveAt(last);
                _messageScroll = Mathf.Max(0, last - 1);
                _messageRevision++;
                int line = _floorMessageHistory.Count - 1;
                if (line >= 0 && _floorMessageHistory[line] == click.Message) _floorMessageHistory.RemoveAt(line);
            }
            RefreshMobileFamiliarCollars();
        }

        private void OpenAiMenuFromCoin(int collar, ActorRecord actor)
        {
            OpenInventoryRoot();
            _inventoryActorSlot = collar;
            _inventoryMenuRow = FirstEnabledMainMenuRow();
            _familiarAiCursor = FirstSelectableAi(actor, OrdersFor(actor).Ai);
            _familiarOrderPicker = FamiliarOrderPicker.Ai;
            _aiMenuFromCoin = true;
            PlayRetailSound(RetailSfx.Confirm);
        }

        /// <summary>Opened from the coin: choosing or going back returns to the game, not to the main menu.</summary>
        private void CloseAiMenuFromCoin()
        {
            if (!_aiMenuFromCoin || (_inventoryMenu == InventoryMenu.Main && _familiarOrderPicker == FamiliarOrderPicker.Ai)) return;
            _aiMenuFromCoin = false;
            if (_inventoryMenu == InventoryMenu.Main) _inventoryMenu = InventoryMenu.Closed;
        }
    }
}
