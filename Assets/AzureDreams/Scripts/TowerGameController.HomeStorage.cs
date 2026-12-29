using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Shelf fronts from the three captured house interiors, facing +Z.
        private static readonly (float Left, float Right)[] StorageShelfWidths =
        {
            (17f, 18f), (24f, 27f), (47f, 51f)
        };
        private const float StorageShelfFront = 9.5f;
        private const int StorageRowsPerPage = 7;
        private static readonly int[] HomeStorageSlots = { 10, 30, 60 };
        private int HomeStorageCapacity => HomeStorageSlots[HouseIndex >= 0 ? HouseIndex : CurrentHomeRank];
        private bool _homeStorageOpen, _storageFromWreath, _storageSelectDepot;
        private int _storageRow;
        private string _storageFeedback;
        private IReadOnlyList<DungeonItemEntry> _storageBagRows, _storageDepotRows;

        private bool TryHomeStorageShelf()
        {
            int house = HouseIndex;
            if (house < 0 || _townFacing.y > -0.35f || _townJumpHeight > TownGroundTolerance) return false;
            var position = _player.transform.position;
            var (left, right) = StorageShelfWidths[house];
            if (position.x < left - 0.2f || position.x > right + 0.2f ||
                position.z < StorageShelfFront || position.z > StorageShelfFront + 1.2f) return false;
            OpenHomeStorage(fromWreath: false);
            return true;
        }

        private void OpenHomeStorage(bool fromWreath)
        {
            _checkpointMenu = CheckpointMenu.Closed;
            _homeStorageOpen = true;
            _storageFromWreath = fromWreath;
            _storageSelectDepot = _townInventory.TotalItems == 0 && _townStorage.TotalItems > 0;
            _storageRow = 0;
            _storageFeedback = null;
            if (!fromWreath) PlayInteriorDoorSound(entering: true);
            RefreshHomeStorageRows();
        }

        private void CloseHomeStorage()
        {
            _homeStorageOpen = false;
            _storageBagRows = _storageDepotRows = null;
            if (!_storageFromWreath)
            {
                PlayInteriorDoorSound(entering: false);
                return;
            }
            _storageFromWreath = false;
            ReturnToWreathServices();
        }

        private void RefreshHomeStorageRows()
        {
            _storageBagRows = _townInventory.DungeonItems;
            _storageDepotRows = _townStorage.DungeonItems;
        }

        private Inventory StorageSide(bool depot) => depot ? _townStorage : _townInventory;
        private IReadOnlyList<DungeonItemEntry> StorageRows(bool depot) => depot ? _storageDepotRows : _storageBagRows;
        private int StorageCount(bool depot) => StorageRows(depot).Count + StorageSide(depot).GetCount(_potionItem);
        private string StorageItemName(DungeonItemEntry item) =>
            item == null ? T("Medicinal Herb", "Erva Medicinal") : InventoryItemName(item);

        private bool HandleHomeStorageInput()
        {
            if (!_homeStorageOpen) return false;
            if (_cancel?.WasPressedThisFrame() == true) { CloseHomeStorage(); return true; }
            if (InputAvailable)
            {
                bool moveLeft = MenuDirectionPressed(3);
                bool moveRight = MenuDirectionPressed(4);
                bool moveUp = MenuDirectionPressed(1);
                bool moveDown = MenuDirectionPressed(2);

                if (moveLeft) SelectStorageSide(false);
                else if (moveRight) SelectStorageSide(true);

                int prevRow = _storageRow;
                if (moveUp) _storageRow = Mathf.Clamp(_storageRow - 1, 0, Mathf.Max(0, StorageCount(_storageSelectDepot) - 1));
                else if (moveDown) _storageRow = Mathf.Clamp(_storageRow + 1, 0, Mathf.Max(0, StorageCount(_storageSelectDepot) - 1));
                if (_storageRow != prevRow) PlayRetailSound(RetailSfx.Cursor);
            }
            if (_liftAction?.WasPressedThisFrame() == true) SortHomeStorage();
            if (_interact?.WasPressedThisFrame() == true) TransferHomeStorageItem();
            return true;
        }

        private void SelectStorageSide(bool depot)
        {
            if (_storageSelectDepot == depot) return;
            _storageSelectDepot = depot;
            _storageRow = 0;
            _storageFeedback = null;
            PlayRetailSound(RetailSfx.Cursor);
        }

        private void TransferHomeStorageItem()
        {
            bool withdrawing = _storageSelectDepot;
            if (_storageRow >= StorageCount(withdrawing)) return;
            if (withdrawing && _townInventory.TotalItems + FamiliarInventoryCount >= Inventory.SlotCapacity)
            {
                _storageFeedback = T("Your bag is full.", "Sua sacola está cheia.");
                PlayRetailSound(RetailSfx.LiftFail);
                return;
            }

            if (!withdrawing && _townStorage.TotalItems >= HomeStorageCapacity)
            {
                _storageFeedback = T("The item storage is full.", "O depósito de itens está cheio.");
                PlayRetailSound(RetailSfx.LiftFail);
                return;
            }

            var source = StorageSide(withdrawing);
            var destination = StorageSide(!withdrawing);
            var rows = StorageRows(withdrawing);
            var item = _storageRow < rows.Count ? rows[_storageRow] : null;
            if (item == null)
            {
                if (!source.RemoveItem(_potionItem)) return;
                destination.AddItem(_potionItem);
            }
            else
            {
                if (item.Kind == ItemSystem.Kind.Familiar)
                {
                    _storageFeedback = T("Familiars stay in the monster hut.", "Os familiares ficam no alojamento de monstros.");
                    PlayRetailSound(RetailSfx.LiftFail);
                    return;
                }
                if (!source.ConsumeDungeonItem(_storageRow, item.Kind)) return;
                destination.AddDungeonItem(OffBody(item));
            }

            string name = StorageItemName(item);
            PlayRetailSound(withdrawing ? RetailSfx.Pickup : RetailSfx.PutDown, 0.55f);
            _storageFeedback = withdrawing ? T($"Took {name}.", $"Retirou {name}.") : T($"Stored {name}.", $"Guardou {name}.");
            RefreshHomeStorageRows();
            _storageRow = Mathf.Clamp(_storageRow, 0, Mathf.Max(0, StorageCount(withdrawing) - 1));
            PersistTownProgress();
        }

        private void SortHomeStorage()
        {
            var side = StorageSide(_storageSelectDepot);
            if (side.DungeonItems.Count <= 1) { PlayRetailSound(RetailSfx.LiftFail, 0.35f); return; }
            side.SortDungeonItems((a, b) =>
            {
                int byKind = a.Kind.CompareTo(b.Kind);
                if (byKind != 0) return byKind;
                int byName = System.StringComparer.OrdinalIgnoreCase.Compare(StorageLabel(a), StorageLabel(b));
                if (byName != 0) return byName;
                int bySubtype = a.Subtype.CompareTo(b.Subtype);
                return bySubtype != 0 ? bySubtype : b.Param.CompareTo(a.Param);
            });
            _storageRow = 0;
            RefreshHomeStorageRows();
            PlayRetailSound(RetailSfx.Confirm);
            _storageFeedback = _storageSelectDepot
                ? T("Storage sorted.", "Depósito reordenado.")
                : T("Bag sorted.", "Sacola reordenada.");
            PersistTownProgress();
        }

        private void GiveHomeStorageItem()
        {
            bool withdrawing = _storageSelectDepot;
            if (_storageRow < 0 || _storageRow >= StorageCount(withdrawing)) return;
            var source = StorageSide(withdrawing);
            var rows = StorageRows(withdrawing);
            var item = _storageRow < rows.Count ? rows[_storageRow] : null;
            if(item==null || !IsGiveableToFamiliar(item) || item.Kind==ItemKind.Ball) return;
            int index=_storageRow;
            OpenGiveRecipientPicker(item,actor=>GiveItemToRecipient(source,index,item,actor,
                ()=>source.ConsumeDungeonItem(index,item.Kind),()=>
                {
                    _storageFeedback=T("Item given to familiar.","Item entregue ao familiar.");
                    RefreshHomeStorageRows();
                    _storageRow=Mathf.Clamp(_storageRow,0,Mathf.Max(0,StorageCount(withdrawing)-1));
                    PersistTownProgress();
                }));
        }

        private void DrawHomeStorage(float width, float height)
        {
            float panelWidth = Mathf.Min(820f, width - 20f);
            float innerWidth = panelWidth - 28f;
            float column = (innerWidth - 10f) * .5f;
            string help = GameLanguage.Localize(_storageFeedback ?? T("Select an item to move it between the bag and storage.", "Selecione um item para mover entre a sacola e o depósito."));
            var helpStyle = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), true);
            float helpHeight = CachedTextHeight(helpStyle, help, innerWidth) + 10f;
            float rowHeight = 32f;
            for (int side = 0; side < 2; side++)
            {
                bool depot = side == 1;
                var items = StorageRows(depot);
                for (int i = 0; i < StorageCount(depot); i++)
                {
                    var item = i < items.Count ? items[i] : null;
                    float textWidth = column - 32f;
                    if (item != null && IsGiveableToFamiliar(item)) textWidth -= 58f;
                    if (item != null && Inventory.IsCursedEquipment(item) && !Inventory.IsUnrevealedEquipment(item)) textWidth -= 19f;
                    rowHeight = Mathf.Max(rowHeight, CachedTextHeight(StorageLabelStyle(item), StorageLabel(item), Mathf.Max(1f, textWidth)) + 10f);
                }
            }
            float fixedHeight = 174f + helpHeight;
            int perPage = Mathf.Clamp(Mathf.FloorToInt((height - 16f - fixedHeight) / (rowHeight + 4f)), 1, StorageRowsPerPage);
            float panelHeight = fixedHeight + perPage * (rowHeight + 4f);
            var panel = new Rect((width - panelWidth) / 2f, (height - panelHeight) / 2f, panelWidth, panelHeight);
            DrawDialogueFrame(panel);
            float left = panel.x + 14f, right = left + column + 10f;
            DrawInventoryFittedText(new Rect(left, panel.y + 8f, innerWidth, 34f), T("Koh's item storage", "Depósito de itens do Koh"), _bodyStyle);
            DrawStorageColumn(false, left, panel.y + 45f, column, rowHeight, perPage);
            DrawStorageColumn(true, right, panel.y + 45f, column, rowHeight, perPage);
            string action = _storageSelectDepot ? WithInteractHint("Take", "Retirar") : WithInteractHint("Store", "Guardar");
            float buttonsY = panel.yMax - 43f;
            float buttonWidth = (innerWidth - 16f) / 3f;
            DrawHudText(new Rect(left, buttonsY - helpHeight - 4f, innerWidth, helpHeight), help, helpStyle, dialogue: true);
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && StorageCount(_storageSelectDepot) > 0;
            if (CrispButton(new Rect(left, buttonsY, buttonWidth, 32f), action)) TransferHomeStorageItem();
            GUI.enabled = previousEnabled && StorageRows(_storageSelectDepot).Count > 1;
            if (CrispButton(new Rect(left + buttonWidth + 8f, buttonsY, buttonWidth, 32f), T("Sort", "Reordenar"))) SortHomeStorage();
            GUI.enabled = previousEnabled;
            if (CrispButton(new Rect(left + (buttonWidth + 8f) * 2f, buttonsY, buttonWidth, 32f), T("Back", "Voltar"))) CloseHomeStorage();
        }

        private GUIStyle StorageLabelStyle(DungeonItemEntry item)
        {
            var style = item == null ? _messageStyle : InventoryNameStyle(item);
            return InventoryFitStyle(style, Mathf.Max(MinTextSize, style.fontSize), true);
        }

        private string StorageLabel(DungeonItemEntry item)
        {
            string name = GameLanguage.Localize(StorageItemName(item));
            return item?.Kind == ItemSystem.Kind.Ball ? name + $" ({Mathf.Max(0, (int)item.Param)})" : name;
        }

        private void DrawStorageColumn(bool depot, float x, float y, float column, float rowHeight, int perPage)
        {
            int count = StorageCount(depot);
            bool active = _storageSelectDepot == depot;
            int page = active ? _storageRow / perPage : 0;
            int first = page * perPage;
            var items = StorageRows(depot);
            string title = depot ? T("Storage", "Depósito") : T("Bag", "Sacola");
            string tally = depot ? $"{_townStorage.TotalItems}/{HomeStorageCapacity}" : $"{_townInventory.TotalItems + FamiliarInventoryCount}/{Inventory.SlotCapacity}";
            if (CrispButton(new Rect(x, y, column, 30f), $"{(active ? "› " : "")}{title} · {tally}")) SelectStorageSide(depot);
            if (count == 0)
                DrawHudText(new Rect(x + 8f, y + 34f, column - 16f, rowHeight), T("Empty", "Vazio"), _messageStyle);
            for (int i = first; i < Mathf.Min(count, first + perPage); i++)
            {
                var item = i < items.Count ? items[i] : null;
                var row = new Rect(x, y + 34f + (i - first) * (rowHeight + 4f), column, rowHeight);
                bool give = item != null && IsGiveableToFamiliar(item) && active && _storageRow == i;
                var hit = row;
                if (give) hit.xMax -= 58f;
                if (CrispButton(hit, GUIContent.none))
                {
                    SelectStorageSide(depot);
                    _storageRow = i;
                    _storageFeedback = null;
                }
                if (active && _storageRow == i) DrawHudFill(row, new Color(0.2f, 0.34f, 0.68f, 0.35f));
                DrawInventoryItemIcon(new Rect(row.x + 5f, row.center.y - 8.5f, 17f, 17f), item);
                row.xMin += 26f;
                if (item != null) row = DrawEquipmentCurseIcon(row, item);
                if (give)
                {
                    if (CrispButton(new Rect(row.xMax - 54f, row.center.y - 15f, 52f, 30f), T("Give", "Dar")))
                        GiveHomeStorageItem();
                    row.xMax -= 58f;
                }
                row.xMax -= 6f;
                DrawHudText(row, StorageLabel(item), StorageLabelStyle(item), dialogue: true);
            }
            float pagerY = y + 34f + perPage * (rowHeight + 4f);
            float half = (column - 4f) * .5f;
            if (first > 0 && CrispButton(new Rect(x, pagerY, half, 30f), T("Previous", "Anterior")))
                _storageRow = first - perPage;
            if (first + perPage < count &&
                CrispButton(new Rect(x + half + 4f, pagerY, half, 30f), T("Next", "Próxima")))
            {
                SelectStorageSide(depot);
                _storageRow = first + perPage;
            }
        }
    }
}
