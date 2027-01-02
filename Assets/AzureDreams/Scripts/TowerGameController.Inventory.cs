using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private string _inventoryBinding = "<Keyboard>/i";
        [SerializeField] private Texture2D _kohStatusFaces;
        [SerializeField] private Texture2D _kewneMenuPortrait;
        [SerializeField] private Texture2D _hatchedEggInventoryIcon;
        [SerializeField] private Texture2D _kewneStatusSheet;
        private InputAction _inventoryAction;
        private bool _inventoryOpen, _familiarStatus;
        private IReadOnlyList<DungeonItemEntry> _inventoryEntries;
        private const int InventoryRowsPerPage = 5;
        private const int InventoryPageCount = Inventory.SlotCapacity / InventoryRowsPerPage;
        private int _inventoryPage;
        private int _inventoryOffset;
        private Vector2 _inventoryFamiliarScroll;
        private int _lastVisibleFamiliarRow = int.MinValue;
        private int OccupiedInventoryPageCount => Mathf.Clamp(
            (VisibleItemCount - FamiliarInventoryCount + InventoryRowsPerPage - 1) / InventoryRowsPerPage, 0, InventoryPageCount);
        private int FirstItemRowOnPage => FamiliarInventoryCount + _inventoryPage * InventoryRowsPerPage;
        private GUIStyle _unrevealedGearStyle;
        private (Inventory Inventory, int SourceIndex, Vector2Int? GroundCell, ItemTargetMode Mode)? _itemTargetSource;
        private enum ItemTargetMode { Recharge, Identify, Restore }
        private readonly List<(int Index, DungeonItemEntry Item)> _itemTargets = new();
        private int _itemTargetSelection;
        private Vector2 _itemTargetScroll;
        private const float ItemTargetRowHeight = 46f;
        private float _itemTargetListHeight;

        private void OpenItemTargetPicker(int sourceIndex, Vector2Int? groundCell, ItemTargetMode mode)
        {
            var inventory = CarriedInventory;
            var items = inventory?.DungeonItems;
            _itemTargets.Clear();
            if (mode == ItemTargetMode.Restore)
            {
                if (_familiarDefinition && _familiarHealth <= 0) _itemTargets.Add((FamiliarInventoryRow, null));
                for (int i = 0; i < _bagFamiliars.Count; i++)
                    if (_bagFamiliars[i].Actor.Hp == 0) _itemTargets.Add((FamiliarInventoryRow - i - 1, null));
            }
            else
            {
                for (int i = 0; i < (items?.Count ?? 0); i++)
                    if (mode == ItemTargetMode.Identify ? IsUnidentifiedItem(items[i]) : CanRechargeBall(items[i]))
                        _itemTargets.Add((i, items[i]));
            }
            if (_itemTargets.Count == 0)
            {
                if (mode == ItemTargetMode.Recharge) { ReportNoAppropriateEquipment(); return; }
                _message = mode switch
                {
                    ItemTargetMode.Restore => ScrollNoEffect(),
                    ItemTargetMode.Identify => T("There are no unidentified items in the bag.", "Não há itens não identificados na bolsa."),
                    _ => T("There are no magic orbs with fewer than 99 charges in the bag.",
                        "Não há orbes mágicos com menos de 99 cargas na bolsa.")
                };
                return;
            }
            _itemTargetSource = (inventory, sourceIndex, groundCell, mode);
            _itemTargetSelection = 0;
            _itemTargetScroll = Vector2.zero;
        }

        private bool HandleItemTargetPicker()
        {
            if (!_itemTargetSource.HasValue) return false;
            if (_cancel?.WasPressedThisFrame() == true || _inventoryAction?.WasPressedThisFrame() == true)
            {
                PlayRetailSound(RetailSfx.Cancel);
                _itemTargetSource = null;
                return true;
            }
            var keyboard = Keyboard.current;
            int delta = MenuDirectionPressed(1) ? -1 :
                MenuDirectionPressed(2) ? 1 : 0;
            if (delta != 0)
            {
                int next = Mathf.Clamp(_itemTargetSelection + delta, 0, _itemTargets.Count - 1);
                if (next != _itemTargetSelection)
                {
                    _itemTargetSelection = next;
                    PlayRetailSound(RetailSfx.Cursor);
                }
                float top = _itemTargetSelection * ItemTargetRowHeight;
                _itemTargetScroll.y = Mathf.Clamp(_itemTargetScroll.y, top + ItemTargetRowHeight - _itemTargetListHeight, top);
            }
            if (_interact?.WasPressedThisFrame() == true) ConfirmItemTarget(_itemTargetSelection);
            return true;
        }

        private void ConfirmItemTarget(int selection)
        {
            if (!_itemTargetSource.HasValue) return;
            var (inventory, sourceIndex, groundCell, mode) = _itemTargetSource.Value;
            int targetIndex = _itemTargets[selection].Index;
            if (ScheduleInventoryAction(() =>
            {
                if (mode == ItemTargetMode.Restore) RestoreFamiliarFromScroll(inventory, targetIndex, sourceIndex, groundCell);
                else if (mode == ItemTargetMode.Identify) IdentifyInventoryItem(inventory, targetIndex, sourceIndex, groundCell);
                else RechargeBall(inventory, targetIndex, sourceIndex, groundCell);
            }))
                _itemTargetSource = null;
        }

        private void DrawItemTargetPicker(float width, float height)
        {
            var mode = _itemTargetSource.Value.Mode;
            string title = mode switch
            {
                ItemTargetMode.Restore => T("Choose a familiar to restore", "Escolha um familiar para restaurar"),
                ItemTargetMode.Identify => T("Choose an item to identify", "Escolha um item para identificar"),
                _ => T("Choose a magic orb", "Escolha um orbe mágico")
            };
            float panelWidth = Mathf.Min(560f, width - 24f);
            float innerWidth = panelWidth - 28f;
            var header = InventoryFitStyle(_bodyStyle, _bodyStyle.fontSize, true);
            float titleHeight = Mathf.Max(36f, CachedTextHeight(header, title, innerWidth) + 10f);
            float fixedHeight = 28f + titleHeight + 52f;
            int rows = Mathf.Clamp(Mathf.FloorToInt((height - fixedHeight - 24f) / ItemTargetRowHeight), 1, 6);
            _itemTargetListHeight = Mathf.Min(rows, _itemTargets.Count) * ItemTargetRowHeight;
            float panelHeight = fixedHeight + _itemTargetListHeight;
            var panel = new Rect((width - panelWidth) * .5f, (height - panelHeight) * .5f, panelWidth, panelHeight);
            DrawDialogueFrame(panel, pageCorner: false);
            DrawInventoryText(new Rect(panel.x + 14f, panel.y + 14f, innerWidth, titleHeight), title, header);
            var viewport = new Rect(panel.x + 14f, panel.y + 14f + titleHeight, innerWidth, _itemTargetListHeight);
            // Own row list instead of GUI.BeginScrollView, so the labels stay crisp (HudForm.cs).
            BeginHudForm(viewport, _itemTargetScroll.y, _itemTargets.Count * ItemTargetRowHeight);
            int clicked = -1;
            for (int i = 0; i < _itemTargets.Count; i++)
            {
                if (!HudFormRow(ItemTargetRowHeight, out var row, gap: 0f)) continue;
                row.height -= 4f;
                var item = _itemTargets[i].Item;
                bool focused = i == _itemTargetSelection;
                if (focused) DrawInventoryFocusBand(row);
                else if (Event.current.type == EventType.Repaint && GUI.enabled && row.Contains(Event.current.mousePosition))
                    DrawHudFill(row, new Color(0.14f, 0.24f, 0.50f, 0.24f));
                string label = mode == ItemTargetMode.Restore
                    ? ReserveForRow(_itemTargets[i].Index)?.Name ?? FamiliarDisplayName
                    : InventoryItemName(item);
                if (Event.current.type == EventType.Repaint)
                {
                    var icon = new Rect(row.x + 28f, row.center.y - 12f, 24f, 24f);
                    if (mode != ItemTargetMode.Restore) DrawInventoryItemIcon(icon, item);
                    else if (_hatchedEggInventoryIcon) GUI.DrawTexture(icon, _hatchedEggInventoryIcon, ScaleMode.ScaleToFit);
                }
                if (focused) DrawInventoryFocusMarker(row);
                var text = row;
                text.xMin += 58f;
                if (mode == ItemTargetMode.Recharge)
                {
                    var charges = text;
                    charges.xMin = text.xMax - Mathf.Min(160f, text.width * .35f);
                    text.xMax = charges.xMin - 8f;
                    DrawInventoryFittedText(charges, BallChargeText(item), _bodyStyle);
                }
                DrawInventoryFittedText(text, label, InventoryNameStyle(item));
                if (CrispButton(row, GUIContent.none, GUIStyle.none)) clicked = i;
            }
            _itemTargetScroll.y = EndHudForm(out _, ItemTargetRowHeight);
            if (DrawInventoryFittedButton(new Rect(viewport.x, viewport.yMax + 10f, viewport.width, 42f), T("Cancel", "Cancelar")))
            {
                PlayRetailSound(RetailSfx.Cancel);
                _itemTargetSource = null;
            }
            else if (clicked >= 0) ConfirmItemTarget(clicked);
        }

        private void ClampInventorySelection(int offset)
        {
            _inventoryPage = Mathf.Clamp(_inventoryPage, 0, Mathf.Max(0, OccupiedInventoryPageCount - 1));
            int first = _familiarStatus ? 0 : FirstItemRowOnPage;
            int end = _familiarStatus ? FamiliarInventoryCount :
                Mathf.Min(VisibleItemCount, first + InventoryRowsPerPage);
            _inventoryOffset = first < end ? Mathf.Clamp(offset, first, end - 1) : -1;
        }

        private void SelectInventoryPage(int page)
        {
            int previousPage = _familiarStatus ? -1 : _inventoryPage;
            _familiarStatus = false;
            _inventoryPage = Mathf.Clamp(page, 0, Mathf.Max(0, OccupiedInventoryPageCount - 1));
            ClampInventorySelection(FirstItemRowOnPage);
            if (UseCompactMobileHud) _mobileInventoryScroll = _inventoryPage * InventoryRowsPerPage * _mobileInventoryRowHeight;
            if (_inventoryPage != previousPage) PlayRetailSound(RetailSfx.Cursor);
        }

        private void StepInventoryPage(int direction)
        {
            // Keep the bag accessible even when empty, but skip an empty familiar list.
            int itemPages = Mathf.Max(1, OccupiedInventoryPageCount);
            int familiarPages = (FamiliarInventoryCount + InventoryRowsPerPage - 1) / InventoryRowsPerPage;
            int total = itemPages + familiarPages;
            int current = _familiarStatus
                ? itemPages + Mathf.Max(0, _inventoryOffset) / InventoryRowsPerPage
                : _inventoryPage;
            int next = (current + direction + total) % total;
            if (next == current) return;
            _bagDirection = direction;
            TriggerPageSlide(direction);
            if (next < itemPages)
            {
                SelectInventoryPage(next);
                return;
            }
            _familiarStatus = true;
            ClampInventorySelection((next - itemPages) * InventoryRowsPerPage);
            PlayRetailSound(RetailSfx.Cursor);
        }

        private void ToggleInventoryFamiliars()
        {
            if (_familiarStatus) SelectInventoryPage(_inventoryPage);
            else if (FamiliarInventoryCount > 0)
            {
                _familiarStatus = true;
                ClampInventorySelection(0);
                PlayRetailSound(RetailSfx.Cursor);
            }
        }

        private bool HandleTowerInventory()
        {
            if (_area == Area.Town && (_activeTownNpc || _townObjectDialogueOpen ||
                (_townFlow && _townFlow.State.Current != TownGameState.State.TownIdle))) return false;
            var keyboard = Keyboard.current;
            if (_inventoryOpen && HandleFamiliarReplacement()) return true;
            if (_inventoryOpen && HandleFamiliarInventoryPrompt()) return true;
            bool switchingWindows = keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
            if (HandleInventoryRoot(keyboard, switchingWindows)) return true;
            if (InventoryPressed(switchingWindows))
            {
                PlayRetailSound(RetailSfx.Cancel);
                _inventoryOpen = false;
                _itemCommandIndex = -1;
                return true;
            }
            if (!_inventoryOpen) return false;
            if (_cancel != null && _cancel.WasPressedThisFrame())
            {
                PlayRetailSound(RetailSfx.Cancel);
                if (_familiarOrderPicker != FamiliarOrderPicker.None)
                {
                    _fusionPreview = null;
                    _familiarOrderPicker = FamiliarOrderPicker.None;
                }
                else if (_itemCommandIndex >= 0) _itemCommandIndex = -1;
                else if (_mobileControls && _familiarStatus) SelectInventoryPage(_inventoryPage);
                else
                {
                    _inventoryOpen = false;
                    if (_area == Area.Tower) OpenInventoryRoot();
                }
                return true;
            }
            if (_inventoryActorSlot == 0 && _itemCommandIndex < 0 && !_familiarStatus && _liftAction?.WasPressedThisFrame() == true)
            { SortInventory(); return true; }
            bool confirm = _interact != null && _interact.WasPressedThisFrame();
            int delta = (MenuDirectionPressed(1) ? -1 :
                MenuDirectionPressed(2) ? 1 : 0);
            if (_itemCommandIndex >= 0)
            {
                int commandCount = _availableItemCommands.Count;
                if (commandCount == 0) { _itemCommandIndex = -1; return true; }
                int previousCommand = _itemCommandIndex;
                _itemCommandIndex = (_itemCommandIndex + delta + commandCount) % commandCount;
                if (_itemCommandIndex != previousCommand) PlayRetailSound(RetailSfx.Cursor);
                if (confirm) ExecuteItemCommand(_availableItemCommands[_itemCommandIndex]);
                return true;
            }
            int horizontal = (MenuDirectionPressed(3) ? -1 :
                MenuDirectionPressed(4) ? 1 : 0);
            if (!IsActiveInventoryActorSlot(_inventoryActorSlot))
            {
                _inventoryActorSlot = 0;
                _familiarOrderPicker = FamiliarOrderPicker.None;
            }
            var collarActor = InventoryCollarActor(InventoryActorCollar(_inventoryActorSlot));
            if (collarActor != null && _familiarOrderPicker != FamiliarOrderPicker.None)
            {
                HandleFamiliarOrders(collarActor, horizontal, delta, confirm);
                return true;
            }
            if (!confirm && _attackAction?.WasPressedThisFrame() == true && FamiliarInventoryCount > 0)
            {
                _inventoryActorSlot = 0;
                ToggleInventoryFamiliars();
                return true;
            }
            int characterDelta = InventoryCharacterDelta(keyboard);
            if (characterDelta != 0)
            {
                CycleInventoryActor(characterDelta);
                return true;
            }
            if (collarActor != null)
            {
                HandleFamiliarOrders(collarActor, 0, delta, confirm);
                return true;
            }
            if (horizontal != 0)
            {
                StepInventoryPage(horizontal);
                return true;
            }
            if (delta != 0)
            {
                int previousOffset = _inventoryOffset;
                ClampInventorySelection(_inventoryOffset + delta);
                if (_inventoryOffset != previousOffset) PlayRetailSound(RetailSfx.Cursor);
            }
            if (confirm) OpenItemCommands();
            return true;
        }

        private int InventoryCharacterDelta(Keyboard keyboard)
        {
            if (_rotateLeftAction?.WasPressedThisFrame() == true) return -1;
            if (_rotateRightAction?.WasPressedThisFrame() == true) return 1;
            // Mobile: a horizontal swipe switches between Koh and the familiars.
            return _mobileControls && _mobileControls.Gestures ? _mobileControls.Gestures.ConsumeFacingSwipe() : 0;
        }

        private string InventoryCharacterKeys => $"{BindingLabel(_rotateLeftAction) ?? "K"}/{BindingLabel(_rotateRightAction) ?? "L"}";
        private string InventoryCharacterHint => T($"{InventoryCharacterKeys}: character", $"{InventoryCharacterKeys}: personagem");

        // Only animate decoration. IMGUI layout, pointer coordinates and scroll clips stay fixed.
        private int _bagPaintFrame = -2, _bagPaintPage, _bagDirection, _markerFrame = -2;
        private float _bagChangedAt, _markerY, _markerX;
        private bool _bagOpening;

        private void DrawBagTransition(Rect items, Rect stats)
        {
            if (Event.current.type != EventType.Repaint || !AssetMode.IsReimagined) return;
            int page = _familiarStatus ? Mathf.Max(1, OccupiedInventoryPageCount) +
                Mathf.Max(0, _inventoryOffset) / InventoryRowsPerPage : _inventoryPage;
            int frame = Time.frameCount;
            bool opening = frame > _bagPaintFrame + 1;
            if (opening || page != _bagPaintPage)
            {
                _bagOpening = opening;
                _bagChangedAt = Time.unscaledTime;
                if (_bagDirection == 0) _bagDirection = page > _bagPaintPage ? 1 : -1;
                _bagPaintPage = page;
                _markerFrame = -2;
            }
            _bagPaintFrame = frame;
            float t = Mathf.Clamp01((Time.unscaledTime - _bagChangedAt) / .16f);
            if (t >= 1f) { _bagDirection = 0; return; }
            float remaining = (1f - t) * (1f - t);
            var tint = new Color(.34f,.76f,1f,.72f * remaining);
            if (_bagOpening)
            {
                DrawHudBorder(new Rect(items.x+4,items.y+4,items.width-8,items.height-8), tint, 2f);
                DrawHudBorder(new Rect(stats.x+4,stats.y+4,stats.width-8,stats.height-8), tint, 2f);
            }
            float span = Mathf.Max(0f, items.width - 24f);
            float head = _bagOpening ? .5f : _bagDirection > 0 ? 1f - remaining : remaining;
            float length = span * (_bagOpening ? 1f - remaining : .26f);
            DrawHudFill(new Rect(items.x+12f+(span-length)*head,items.y+36f,length,2f),
                new Color(.46f,.88f,1f,.92f*(1f-t)));
        }

        private void DrawTowerInventory(float width, float height)
        {
            if (_itemTargetSource.HasValue)
            {
                DrawItemTargetPicker(width, height);
                return;
            }
            if (DrawInventoryRoot(width, height)) return;
            if (!_inventoryOpen) return;
            if (_familiarReplacement != null)
            {
                DrawFamiliarReplacement(width, height);
                return;
            }
            if (_familiarPrompt.HasValue)
            {
                DrawFamiliarInventoryPrompt(width, height);
                return;
            }
            var layout = InventoryPanels(width,height,FamiliarInventoryCount,_familiarStatus);
            var items = layout.Items;
            var stats = layout.Stats;
            float panelWidth = items.width;
            DrawDialogueFrame(items, pageCorner: false);
            DrawDialogueFrame(stats, pageCorner: false);
            DrawBagTransition(items, stats);
            var collarActor = InventoryCollarActor(InventoryActorCollar(_inventoryActorSlot));
            if (collarActor != null)
            {
                DrawInventoryCollarOrders(items, stats, collarActor);
                return;
            }
            int count = VisibleItemCount;
            int itemCount = count - FamiliarInventoryCount;
            // Familiars share the same 20 slots as items (see HomeStorage's combined
            // "_townInventory.TotalItems + FamiliarInventoryCount" tally), so the header
            // counts both toward the total here too - showing only itemCount/SlotCapacity
            // understated how full the bag actually was whenever familiars were carried.
            bool showSort = !_familiarStatus && _itemCommandIndex < 0 && itemCount > 1;
            var headerStyle = InventoryEmphasisStyle(_bodyStyle);
            var prevHeaderColor = GUI.color;
            if (!_familiarStatus && count >= Inventory.SlotCapacity)
                GUI.color = prevHeaderColor * new Color(1f, 0.48f, 0.42f, 1f);
            else if (!_familiarStatus && count >= Inventory.SlotCapacity - 2)
                GUI.color = prevHeaderColor * new Color(1f, 0.86f, 0.42f, 1f);
            DrawInventoryFittedText(new Rect(items.x + 10f, items.y + 6f, panelWidth - 54f - (showSort ? 104f : 0f), 30f),
                (_familiarStatus ? T("Familiars", "Familiares") + $" {FamiliarInventoryCount}/{Inventory.SlotCapacity}" :
                    T("Items", "Itens") + $" {count}/{Inventory.SlotCapacity}") + $"   {_gold} G", headerStyle);
            GUI.color = prevHeaderColor;
            if (showSort)
            {
                var sort = new Rect(items.xMax - 136, items.y + 6, 92, 24);
                if (DrawInventoryFittedButton(sort, T("Sort", "Ordenar"))) SortInventory();
                float pulse = 1f - (Time.unscaledTime - _sortPulseAt) / .36f;
                if (pulse > 0f && AssetMode.IsReimagined)
                    DrawHudBorder(sort, new Color(1f, .85f, .35f, pulse), 2f);
            }
            DrawCornerSettingsButton(new Rect(items.xMax-49f,items.y+6f,39f,39f));
            DrawInventoryTabs(items);
            int first = _familiarStatus ? Mathf.Max(0, _inventoryOffset) / InventoryRowsPerPage * InventoryRowsPerPage :
                FirstItemRowOnPage;
            int end = _familiarStatus ? FamiliarInventoryCount : count;
            bool touchList = UseCompactMobileHud && !_familiarStatus;
            float touchRowHeight = (items.height-80f-WindowDesignSystem.Footer)/InventoryRowsPerPage;
            if (touchList)
            {
                first = FamiliarInventoryCount;
                _mobileInventoryRowHeight = touchRowHeight;
                if (_mobileInventorySelectionShown != _inventoryOffset)
                {
                    _mobileInventorySelectionShown = _inventoryOffset;
                    float top = Mathf.Max(0,_inventoryOffset-first)*touchRowHeight;
                    if (top < _mobileInventoryScroll) _mobileInventoryScroll = top;
                    else if (top+touchRowHeight > _mobileInventoryScroll+touchRowHeight*InventoryRowsPerPage)
                        _mobileInventoryScroll = top+touchRowHeight-touchRowHeight*InventoryRowsPerPage;
                }
                BeginHudForm(new Rect(items.x+10f, items.y+73f, panelWidth-20f, touchRowHeight*InventoryRowsPerPage),
                    _mobileInventoryScroll, (end-first)*touchRowHeight);
            }
            for (int i = first; i < (touchList ? end : first + InventoryRowsPerPage); i++)
            {
                float rowHeight=(items.height-80f-WindowDesignSystem.Footer)/InventoryRowsPerPage;
                var row = new Rect(items.x + 10f, items.y + 73f + (i - first) * rowHeight, panelWidth - 20f, rowHeight-2f);
                if (touchList && !HudFormRow(rowHeight-2f, out row, gap: 2f)) continue;
                if (i >= end)
                {
                    if (!_familiarStatus)
                    {
                        DrawHudFill(row, new Color(0.08f, 0.12f, 0.19f, 0.30f));
                    }
                    continue;
                }
                var item = ItemAtInventoryRow(i);
                bool familiarRow = _inventoryOrder[i] <= FamiliarInventoryRow;
                var reserve = ReserveForRow(_inventoryOrder[i]);
                string label = familiarRow
                    ? T("Familiar: ", "Familiar: ") + (reserve?.Name ?? FamiliarDisplayName)
                    : item == null ? T("Medicinal Herb", "Erva medicinal") : InventoryItemName(item);
                bool isEquipped = item != null && Equipped(item);
                bool isCursed = item != null && Inventory.IsCursedEquipment(item) && !Inventory.IsUnrevealedEquipment(item);
                if (item?.Kind == ItemKind.Ball && !SecondTowerItems.IsUnknown(item)) label += $" ({Mathf.Max(0, (int)item.Param)})";
                var hitArea = row;
                bool focused = i == _inventoryOffset;
                if (isCursed && Event.current.type == EventType.Repaint)
                    DrawHudFill(new Rect(hitArea.x, hitArea.y + 1f, 2f, Mathf.Max(0f, hitArea.height - 2f)), new Color(0.92f, 0.20f, 0.22f, 0.85f));
                if (focused) DrawInventoryFocusBand(hitArea);
                else if (Event.current.type == EventType.Repaint && _itemCommandIndex < 0 && GUI.enabled && hitArea.Contains(Event.current.mousePosition))
                    DrawHudFill(hitArea, new Color(0.14f, 0.24f, 0.50f, 0.24f));
                bool familiarInBag = familiarRow && (_area == Area.Town ||
                    (reserve != null ? reserve != _blueCollarFamiliar : !_familiar && !_carriedFamiliar));
                if (!familiarRow || familiarInBag)
                {
                    if (Event.current.type == EventType.Repaint)
                    {
                        var iconRect = new Rect(row.x, row.center.y - 10f, 20f, 20f);
                        if (familiarInBag)
                        {
                            if (_hatchedEggInventoryIcon)
                                GUI.DrawTexture(iconRect, _hatchedEggInventoryIcon, ScaleMode.ScaleToFit);
                        }
                        else DrawInventoryItemIcon(iconRect, item);
                    }
                    row.xMin += 24f;
                }
                row = DrawEquipmentCurseIcon(row, item);
                if (isEquipped)
                {
                    var eqIcon = SuppliedItemSprite("equipped");
                    if (eqIcon)
                    {
                        const float badgeSize = 18f;
                        var eqRect = new Rect(row.xMax - badgeSize - 2f, row.center.y - badgeSize * 0.5f, badgeSize, badgeSize);
                        if (Event.current.type == EventType.Repaint) DrawItemSprite(eqRect, eqIcon);
                        row.xMax = eqRect.x - 4f;
                    }
                    else label += " [E]";
                }
                var labelStyle = InventoryNameStyle(item);
                if (focused) DrawInventoryFocusMarker(hitArea);
                row.xMin = Mathf.Max(row.xMin, hitArea.x + 27f);
                if (familiarRow) DrawFamiliarInventoryName(row, label, labelStyle, reserve);
                else DrawInventoryFittedText(row, label, labelStyle);
                if (_itemCommandIndex < 0 && CrispButton(hitArea, GUIContent.none, GUIStyle.none))
                {
                    _inventoryOffset = i;
                    OpenItemCommands(); // items and familiars open their action submenu (mobile too)
                }
            }
            if (touchList) _mobileInventoryScroll = EndHudForm(out _, touchRowHeight,
                preferStick: _inventoryOffset >= FamiliarInventoryCount, allowStick: _itemCommandIndex < 0 && _giveRecipientAction == null);
            float descriptionY = layout.Description.y;
            var shortcuts = new Rect(items.x,items.yMax+10f,items.width,56f);
            // Mobile: no empty frame here, only the Confirm/Cancel touch buttons.
            if (!_mobileControls) DrawDialogueFrame(shortcuts, pageCorner: false);
            DrawInventoryFamiliarStrip(stats,layout.Description.y-10f);
            int actorRow = _familiarStatus ? SelectedRawIndex : InventoryActorRow(_inventoryActorSlot);
            bool viewingFamiliar = actorRow <= FamiliarInventoryRow;
            var actor = DrawInventoryActorStatus(stats, actorRow);
            bool showingEffect = _hoverEffect != null && _itemCommandIndex < 0;
            if (showingEffect) DrawEffectDialogue(layout.Description);
            else if (_inventoryOffset >= 0)
            {
                var description = new Rect(items.x, descriptionY, layout.Description.width, layout.Description.height);
                DrawDialogueFrame(description, pageCorner: false);
                var selected = SelectedInventoryItem(out _);
                if (SelectedRawIndex <= FamiliarInventoryRow)
                    DrawInventoryParagraph(new Rect(description.x + 10f, description.y + 6f, description.width - 20f, description.height - 12f - WindowDesignSystem.Footer),
                        T("E: Familiar actions", "E: Ações do familiar"));
                else if (selected != null)
                    DrawInventoryParagraph(new Rect(description.x + 10f, description.y + 6f, description.width - 20f, description.height - 12f - WindowDesignSystem.Footer),
                        InventoryDescription(selected));
            }

            if (_mobileControls) PlaceMobileInventoryButtons(shortcuts);
            else
            {
                if (FamiliarInventoryCount > 0 && _itemCommandIndex < 0 &&
                    DrawInventoryFittedButton(new Rect(shortcuts.x+8f,shortcuts.y+4f,shortcuts.width-16f,24f),
                        (_familiarStatus ? T("Items", "Itens") : T("Familiars", "Familiares")) + $" [{BindingLabel(_attackAction, "F")}]"))
                    ToggleInventoryFamiliars();
                DrawInventoryFittedText(new Rect(shortcuts.x+8f,shortcuts.y+30f,shortcuts.width-16f,22f),
                    T($"Left/Right: tabs · {InventoryCharacterKeys}: character", $"Esq./Dir.: abas · {InventoryCharacterKeys}: personagem"),_messageStyle);
            }
            if (!showingEffect && _familiarStatus && actor != null && _itemCommandIndex < 0)
            {
                var talents = new Rect(layout.Description.x+10f,descriptionY+33f,layout.Description.width-20f,layout.Description.height-40f);
                DrawHoverableTalents(talents, actor, _messageStyle);
            }
            DrawItemCommands(width, height);
        }

        private ActorRecord DrawInventoryActorStatus(Rect panel, int actorRow, bool showTraits = false)
        {
            bool familiar = actorRow <= FamiliarInventoryRow;
            var reserve = ReserveForRow(actorRow);
            var actor = familiar ? reserve?.Actor ?? _familiarActor : _playerActor;
            string name = familiar ? reserve?.Name ?? FamiliarDisplayName : "Koh";
            var body = _bodyStyle;
            var message = _messageStyle;
            _bodyStyle = InventoryFitStyle(body,Mathf.Max(MinTextSize, body.fontSize),false);
            _messageStyle = InventoryFitStyle(message,Mathf.Max(MinTextSize, message.fontSize),false);
            try { DrawActorStatus(panel, name, actor, familiar,
                reserve?.Actor.Hp ?? (familiar ? _familiarHealth : _health),
                reserve?.Actor.MaxHp ?? (familiar ? FamiliarMaxHealth : KohMaxHealth),
                reserve?.Actor.CurrentAttack ?? (familiar ? FamiliarWeaponDamage() : _playerActor.CurrentAttack),
                actor?.CurrentDefense ?? 0, showTraits); }
            finally { _bodyStyle=body; _messageStyle=message; }
            return actor;
        }

        private float DrawInventoryFamiliarStrip(Rect items,float bottom)
        {
            const float rowHeight = 28f;
            int count = FamiliarInventoryCount;
            var panel = new Rect(items.x, items.yMax + 10f, items.width, Mathf.Max(56f,bottom-items.yMax-10f));
            DrawDialogueFrame(panel, pageCorner: false);
            DrawInventoryText(new Rect(panel.x + 9f, panel.y + 3f, panel.width - 18f, 20f), T("Familiars", "Familiares"), _bodyStyle);
            var list = new Rect(panel.x + 9f, panel.y + 22f, panel.width - 18f - WindowDesignSystem.Footer, panel.height - 25f);
            // Own row list instead of GUI.BeginScrollView (its clip kept the names blurry); the
            // focused familiar is kept in view when the selection moves.
            if (_inventoryOffset != _lastVisibleFamiliarRow)
            {
                if (_inventoryOffset >= 0 && _inventoryOffset < count)
                    _inventoryFamiliarScroll.y = Mathf.Clamp(_inventoryFamiliarScroll.y,
                        (_inventoryOffset + 1) * rowHeight - list.height, _inventoryOffset * rowHeight);
                _lastVisibleFamiliarRow = _inventoryOffset;
            }
            BeginHudForm(list, _inventoryFamiliarScroll.y, count * rowHeight);
            int clicked = -1;
            for (int i = 0; i < count; i++)
            {
                if (!HudFormRow(rowHeight, out var row, gap: 0f)) continue;
                int raw = _inventoryOrder[i];
                var reserve = ReserveForRow(raw);
                if (i == _inventoryOffset) DrawInventoryFocusBand(row);
                else if (Event.current.type == EventType.Repaint && _itemCommandIndex < 0 && GUI.enabled && row.Contains(Event.current.mousePosition))
                    DrawHudFill(row, new Color(0.14f, 0.24f, 0.50f, 0.24f));
                if (Event.current.type == EventType.Repaint && _hatchedEggInventoryIcon)
                    GUI.DrawTexture(new Rect(row.x + 2f, row.y + 1f, 20f, 20f), _hatchedEggInventoryIcon, ScaleMode.ScaleToFit);
                var label = row;
                label.xMin += 26f;
                DrawFamiliarInventoryName(label, reserve?.Name ?? FamiliarDisplayName, _bodyStyle, reserve);
                if (_itemCommandIndex < 0 && CrispButton(row, GUIContent.none, GUIStyle.none)) clicked = i;
            }
            _inventoryFamiliarScroll.y = EndHudForm(out _, rowHeight,
                preferStick: _inventoryOffset < count, allowStick: _itemCommandIndex < 0 && _giveRecipientAction == null);
            if (clicked >= 0)
            {
                _inventoryOffset = clicked;
                OpenItemCommands();
            }
            return panel.yMax + 6f;
        }

        private void DrawInventoryTabs(Rect panel)
        {
            const float gap = 4f;
            float tabWidth = (panel.width - 20f - gap * (InventoryPageCount - 1)) / InventoryPageCount;
            for (int page = 0; page < OccupiedInventoryPageCount; page++)
            {
                var tab = new Rect(panel.x + 10f + page * (tabWidth + gap), panel.y + 42f, tabWidth, 24f);
                if (DrawInventoryButton(tab, (page + 1).ToString(), !_familiarStatus && page == _inventoryPage) && _itemCommandIndex < 0)
                    SelectInventoryPage(page);
                if (!_familiarStatus && page == _inventoryPage)
                    DrawHudFill(new Rect(tab.x + 2f, tab.yMax - 3f, tab.width - 4f, 2f),
                        new Color(0.93f, 0.78f, 0.42f));
            }
        }

        private void DrawFamiliarInventoryName(Rect row, string label, GUIStyle style, BagFamiliar reserve)
        {
            int collarSlot = _area == Area.Town ? TownCollarIcon(reserve) : 0;
            if (_area == Area.Tower)
            {
                if (reserve == null && (_familiar || _carriedFamiliar)) collarSlot = RedCollarIconSlot;
                else if (reserve != null && reserve == _blueCollarFamiliar && _blueCollarAlly?.View)
                    collarSlot = BlueCollarIconSlot;
            }

            if (collarSlot == 0)
            {
                DrawInventoryFittedText(row, label, InventoryEmphasisStyle(style));
                return;
            }

            const float badgeSize = 20f;
            var badge = new Rect(row.xMax - badgeSize, row.center.y - badgeSize * 0.5f, badgeSize, badgeSize);
            if (Event.current.type == EventType.Repaint)
            {
                bool lost = _area == Area.Tower && IsFamiliarLost(reserve?.Actor ?? _familiarActor);
                var icon = SuppliedItemSprite(lost
                    ? (collarSlot == RedCollarIconSlot ? "lost_red_collar" : "lost_blue_collar")
                    : GroundIconNames[collarSlot]);
                if (!icon) icon = RetailGroundItemSprite(collarSlot);
                if (icon) DrawItemSprite(badge, icon);
            }
            row.xMax = badge.x - 4f;
            // No clip group: the fitted style already clips to the row, and a group would force
            // the text back to the stretched (non-crisp) path.
            DrawInventoryFittedText(row, label, InventoryEmphasisStyle(style));
        }

        private void DrawInventoryText(Rect rect, string value, GUIStyle style) =>
            DrawHudText(rect, value, style, dialogue: true);

        private bool DrawInventoryButton(Rect rect, string value, bool selected = false, GUIStyle textStyle = null, bool fitText = true)
        {
            var e = Event.current;
            bool hovered = GUI.enabled && e != null && rect.Contains(e.mousePosition);
            bool pressed = hovered && UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed == true;
            if (e != null && e.type == EventType.Repaint)
            {
                Color fill = pressed ? new Color(.04f,.14f,.27f,.98f)
                    : selected ? new Color(.08f,.34f,.54f,.94f)
                    : hovered ? new Color(.10f,.28f,.48f,.91f)
                    : new Color(.035f,.09f,.20f,.84f);
                MenuPill(rect, fill, 4f);
                float rimAlpha = !GUI.enabled ? 0.28f : selected || hovered ? 0.92f : 0.48f;
                var gold = new Color(0.76f, 0.61f, 0.32f, rimAlpha);
                var topShine = new Color(1f, 0.95f, 0.80f, !GUI.enabled ? 0.04f : selected || hovered ? 0.20f : 0.08f);
                var sideGold = new Color(0.76f, 0.61f, 0.32f, rimAlpha * 0.68f);
                DrawHudFill(new Rect(rect.x + 1f, rect.y + 1f, Mathf.Max(0f, rect.width - 2f), 1f), topShine);
                DrawHudFill(new Rect(rect.x, rect.y, rect.width, 1f), gold);
                DrawHudFill(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), gold);
                DrawHudFill(new Rect(rect.x, rect.y + 1f, 1f, Mathf.Max(0f, rect.height - 2f)), sideGold);
                DrawHudFill(new Rect(rect.xMax - 1f, rect.y + 1f, 1f, Mathf.Max(0f, rect.height - 2f)), sideGold);
                // Several buttons may be selected simultaneously. Only list cursors share motion.
                if (selected && rect.height >= 12f && rect.width >= 12f)
                    MenuPill(new Rect(rect.x + 2f, rect.y + 4f, 3f, rect.height - 8f),
                        AssetMode.IsReimagined ? MenuAzure : HudGoldBright, 1.5f);
            }
            bool clicked = CrispButton(rect, GUIContent.none, GUIStyle.none);
            var text = new Rect(rect.x + 6f, rect.y + (pressed ? 1f : 0f), rect.width - 12f, rect.height);
            DrawInventoryText(text, value, fitText ? InventoryFittedStyle(text, value, textStyle ?? _bodyStyle) : textStyle ?? _bodyStyle);
            return clicked;
        }

        private static int _focusBandFrame;
        private static float _focusBandX, _focusBandY;

        private static void DrawInventoryFocusBand(Rect row)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);
            if (AssetMode.IsReimagined)
            {
                if (!ReduceMotionEnabled)
                {
                    int frame = Time.frameCount;
                    if (frame > _focusBandFrame + 1 || Mathf.Abs(_focusBandX - row.x) > 4f || Mathf.Abs(_focusBandY - row.y) > row.height * 3.5f)
                    {
                        _focusBandX = row.x;
                        _focusBandY = row.y;
                    }
                    else
                    {
                        _focusBandY = Mathf.Lerp(_focusBandY, row.y, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 28f));
                    }
                    _focusBandFrame = frame;
                    row.y = _focusBandY;
                }
                DrawHudFill(row, new Color(.08f,.32f,.61f,.62f));
                var ice = new Color(.52f,.88f,1f,.58f+.15f*pulse);
                DrawHudBorder(row, ice, 1f);
                DrawHudFill(new Rect(row.x+1f,row.y+1f,3f,row.height-2f), new Color(.76f,.96f,1f,.96f));
                return;
            }
            DrawHudFill(row, new Color(0.24f, 0.34f, 0.66f, 0.36f + 0.10f * pulse));
            var edge = new Color(0.92f, 0.78f, 0.42f, 0.36f + 0.14f * pulse);
            DrawHudFill(new Rect(row.x, row.y, row.width, 1f), edge);
            DrawHudFill(new Rect(row.x, row.yMax - 1f, row.width, 1f), edge);
            DrawHudFill(new Rect(row.x, row.y + 1f, 3f, Mathf.Max(0f, row.height - 2f)),
                new Color(0.96f, 0.82f, 0.45f, 0.80f + 0.20f * pulse));
        }

        private void DrawInventoryFocusMarker(Rect row)
        {
            if (Event.current.type != EventType.Repaint) return;
            var marker = new Rect(row.x, row.y, 26f, row.height);
            if (AssetMode.IsReimagined)
            {
                int frame = Time.frameCount;
                if (frame > _markerFrame+1 || _markerX != row.x || Mathf.Abs(_markerY-row.y) > row.height*1.6f)
                    _markerY = row.y;
                else if (frame != _markerFrame)
                    _markerY = Mathf.Lerp(_markerY,row.y,1f-Mathf.Exp(-34f*Time.unscaledDeltaTime));
                _markerFrame = frame;
                _markerX = row.x;
                marker.y = Mathf.Round(_markerY);
            }
            if (HasRetailHudFrames)
            {
                DrawFramePart(marker, 0, 40, 80, 32, 32);
                return;
            }

            var gold = new Color(0.93f, 0.78f, 0.42f);
            DrawHudFill(new Rect(marker.x, marker.y, marker.width, 2f), gold);
            DrawHudFill(new Rect(marker.x, marker.y, 2f, marker.height), gold);
        }

        private GUIStyle InventoryNameStyle(DungeonItemEntry item)
        {
            if (!Inventory.IsUnrevealedEquipment(item)) return _bodyStyle;
            if (_unrevealedGearStyle == null)
            {
                _unrevealedGearStyle = new GUIStyle(_bodyStyle) { fontStyle = FontStyle.BoldAndItalic };
            }
            return _unrevealedGearStyle;
        }

        private Rect DrawEquipmentCurseIcon(Rect row, DungeonItemEntry item)
        {
            if (!Inventory.IsCursedEquipment(item) || Inventory.IsUnrevealedEquipment(item)) return row;
            if (Event.current.type == EventType.Repaint)
            {
                var icon = SuppliedItemSprite("cursed");
                if (icon) DrawItemSprite(new Rect(row.x, row.center.y - 8f, 16f, 16f), icon);
            }
            row.xMin += 19f;
            return row;
        }

        private void DrawInventoryItemIcon(Rect rect, DungeonItemEntry item)
        {
            var icon = item == null
                ? ItemDisplaySprite(ItemSystem.Kind.Herb, 1)
                : ItemDisplaySprite(item);
            if (!icon && item != null) icon = ItemDisplaySprite(item.Kind, 1);
            if (!icon)
            {
                DrawInventoryText(rect, "?", _bodyStyle);
                return;
            }
            DrawItemSprite(rect, icon);
        }

        private static void DrawItemSprite(Rect rect, Sprite icon)
        {
            var texture = icon.texture;
            var pixels = icon.textureRect;
            float scale = Mathf.Min(rect.width / pixels.width, rect.height / pixels.height);
            var size = pixels.size * scale;
            var destination = new Rect(rect.center - size * 0.5f, size);
            GUI.DrawTextureWithTexCoords(destination, texture, new Rect(
                pixels.x / texture.width, pixels.y / texture.height,
                pixels.width / texture.width, pixels.height / texture.height));
        }

        private void DrawActorStatus(Rect panel, string name, ActorRecord actor, bool familiar,
            int health, int maxHp, int attack, int defense, bool showTraits = false)
        {
            if ((_inventoryOpen || _inventoryMenu != InventoryMenu.Closed) && DrawStatusCloseButton(panel))
            {
                _inventoryOpen = false;
                _inventoryMenu = InventoryMenu.Closed;
                _itemCommandIndex = -1;
                _familiarOrderPicker = FamiliarOrderPicker.None;
                _fusionPreview = null;
                _redOrderDraft = null;
                PlayRetailSound(RetailSfx.Cancel);
                return;
            }
            if (actor == null)
            {
                DrawInventoryFittedText(new Rect(panel.x + 12f, panel.y + 12f, panel.width - 24f, 40f), name, _bodyStyle);
                return;
            }
            // Reserve real font height (including accents/descenders) instead of the former
            // 17/19px rectangles. Current/maximum stats share a row; no scrolling is used.
            var textStyle = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), false);
            var headingStyle = InventoryFitStyle(_bodyStyle, Mathf.Max(MinTextSize, _bodyStyle.fontSize), true);
            float rowHeight = Mathf.Max(26f, CachedTextHeight(textStyle, "Ágj 999/999", 280f) + 2f);
            var viewport = new Rect(panel.x + 8f, panel.y + 8f, Mathf.Max(1f, panel.width - 16f), Mathf.Max(1f, panel.height - 16f));
            float width = viewport.width;
            float nameX = familiar ? 97.25f : 72f;
            string species = familiar ? FindEggSpecies(actor.Species)?.name ?? ((MonsterSpecies)actor.Species).ToString() : T("TAMER", "DOMADOR");
            if (familiar && actor.Species == 0) species = name;
            if (familiar && name == species) name = GameLanguage.Localize(name); // no nickname given
            species = GameLanguage.Localize(species.ToUpperInvariant());
            string displayName = familiar ? ((actor.Flags14 & LevaFusionProtection) != 0 ? name + " [Continuum]" : name) : HeroName;
            string level = T("LV ", "NÍV ") + Mathf.Max(1, actor.Level);
            float levelWidth = Mathf.Max(86f, CachedTextSize(textStyle, level).x + 12f);
            float nameHeight = Mathf.Max(rowHeight, CachedTextHeight(headingStyle, displayName, width - nameX - 38f) + 2f);
            float speciesWidth = Mathf.Max(60f, width - 72f - levelWidth - 10f);
            float speciesHeight = Mathf.Max(rowHeight, CachedTextHeight(headingStyle, species, speciesWidth) + 2f);
            float headerHeight = Mathf.Max(60f, nameHeight + speciesHeight) + 6f;
            bool heldFruit = familiar && HasLevaFruit(actor);
            bool hasHeldItem = familiar && (actor.Weapon != null || heldFruit);
            var set = familiar ? EquipmentSet.None : ActiveEquipmentSet();
            string setName = EquipmentSetLabel(set);
            string activeStatuses = _area == Area.Tower ? FormatActiveConditions(actor) : null;
            float statusHeight = string.IsNullOrEmpty(activeStatuses) ? 0f
                : Mathf.Max(rowHeight, CachedTextHeight(textStyle, T("Status: ", "Status: ") + activeStatuses, width) + 2f);
            float heldHeight = hasHeldItem ? Mathf.Max(rowHeight, CachedTextHeight(headingStyle,
                actor.Weapon != null ? InventoryItemName(actor.Weapon) : T("Continuum Fruit", "Fruta Continuum"), width - 26f) + 2f) : 0f;
            float setHeight = string.IsNullOrEmpty(setName) ? 0f : Mathf.Max(rowHeight, CachedTextHeight(headingStyle, setName, width) + 2f);
            float spellRowHeight = rowHeight;
            int spellCount = familiar ? PrepareStatusSpells(actor) : 0;
            if (familiar)
            {
                float spellLevelWidth = Mathf.Max(64f, CachedTextSize(textStyle, T("LV ", "NÍV ") + "99").x + 6f);
                foreach (var spell in _statusSpells)
                    spellRowHeight = Mathf.Max(spellRowHeight, CachedTextHeight(headingStyle,
                        $"{GameLanguage.Localize(CommandSpellName(spell.Id))} {MpCostTag(actor, NativeSpellCost(spell.Id))}",
                        width - spellLevelWidth - 35f) + 2f);
            }
            float contentHeight = headerHeight + rowHeight * (familiar ? 3f : 4f) + statusHeight + heldHeight + setHeight +
                (familiar ? spellRowHeight * Mathf.Max(1, spellCount) : 0f);
            // The other windows list the traits below the status themselves.
            string traits = showTraits && familiar ? T("Talents: ", "Talentos: ") + DescribeTalents(actor) : null;
            if (traits != null) contentHeight += CachedTextHeight(InventoryFitStyle(textStyle, textStyle.fontSize, true), traits, width) + 6f;
            bool compactSpells = familiar && spellCount > 1 && contentHeight > viewport.height;
            float spellGridRowHeight = rowHeight;
            if (compactSpells)
                foreach (var spell in _statusSpells)
                    spellGridRowHeight = Mathf.Max(spellGridRowHeight, CachedTextHeight(headingStyle,
                        $"{GameLanguage.Localize(CommandSpellName(spell.Id))} {MpCostTag(actor, NativeSpellCost(spell.Id))} {Mathf.Clamp(spell.Level, 1, 99)}",
                        (width - 12f) * .5f - 23f) + 2f);
            var previousMatrix = GUI.matrix;
            GUI.matrix = previousMatrix * Matrix4x4.Translate(new Vector3(viewport.x, viewport.y, 0f));
            try
            {
                var portrait = new Rect(0f, 0f, 60f, 60f); // 48 * 1.25
                if (Event.current.type == EventType.Repaint)
                {
                    if (familiar)
                    {
                        var color = GUI.color;
                        if (Combat.HasStatus(actor, StatusId.ANGER)) GUI.color = color * new Color(1f, .62f, .62f);
                        DrawFamiliarStatusPortrait(portrait, actor, species);
                        GUI.color = color;
                    }
                    else if (IsFrog(actor))
                    {
                        var frog = FamiliarStatusTexture("Tower/portrait_koh_frog");
                        if (frog) GUI.DrawTexture(portrait, frog, ScaleMode.ScaleToFit);
                    }
                    else if (KohHastePortrait() is { } haste)
                        GUI.DrawTexture(portrait, haste, ScaleMode.ScaleToFit, true);
                    else if (KohStatusFacesTexture() is { } faces)
                    {
                        int face = Mathf.Min(9, KohStatusFace()), x = face % 5 * 32, y = face / 5 * 32;
                        GUI.DrawTextureWithTexCoords(portrait, faces, new Rect(x / 160f, 1f - (y + 32f) / 64f, .2f, .5f));
                    }
                    if (_area == Area.Tower) DrawFamiliarConditions(portrait, actor);
                }
                if (familiar) DrawFamiliarStatusIcon(new Rect(72f, 5f, 21.25f, 21.25f), FamiliarGenusIcon(UnitElement(actor)));
                var nameRect = new Rect(nameX, 0f, width - nameX - 38f, nameHeight);
                if (heldFruit && EffectHovered(nameRect)) _hoverEffect = ItemDescription(new DungeonItemEntry(4, ItemKind.Fruit, 0, 0));
                DrawHudText(nameRect, displayName, headingStyle, dialogue: true);
                DrawHudText(new Rect(72f, nameHeight, speciesWidth, speciesHeight), species, headingStyle, dialogue: true);
                DrawInventoryFittedText(new Rect(width - levelWidth, nameHeight, levelWidth, speciesHeight), level, textStyle);
                float nextY = headerHeight;
                if (familiar)
                {
                    DrawVital(0f, "hp", $"{Mathf.Max(0, health)}/{maxHp}", width * .5f - 8f);
                    DrawVital(width * .5f + 8f, "mp", $"{actor.CurrentMp}/{actor.MaxMp}", width * .5f - 8f);
                    nextY += rowHeight;
                }
                else
                {
                    DrawVital(0f, "hp", T("HP ", "PV ") + $"{Mathf.Max(0, health)}/{maxHp}", width);
                    nextY += rowHeight;
                    DrawGear(0f, false);
                    DrawGear(width * .5f, true);
                    nextY += rowHeight;
                }
                int rageBonus = RageBonus(actor);
                int hardbackBonus = HardbackBonus(actor);
                int defShown = IsFrog(actor) ? Mathf.Max(1, defense / 2) : defense;
                string atkText = rageBonus > 0 ? $"{attack}+{rageBonus}/{actor.EffectiveAttack}" : $"{attack}/{actor.EffectiveAttack}";
                string defText = hardbackBonus > 0 ? $"{defShown}+{hardbackBonus}/{actor.EffectiveDefense}" : $"{defShown}/{actor.EffectiveDefense}";
                DrawPair(T("ATK", "ATQ"), atkText, T("DEF", "DEF"), defText);
                float expWidth = Mathf.Max(52f, CachedTextSize(textStyle, "EXP").x + 12f);
                DrawInventoryFittedText(new Rect(0f, nextY, expWidth, rowHeight), "EXP", textStyle);
                DrawExperienceStars(new Rect(expWidth, nextY + (rowHeight - 16.25f) * .5f, width - expWidth, 16.25f), ExperienceHalfStars(actor.Level, actor.Experience));
                nextY += rowHeight;
                if (!string.IsNullOrEmpty(activeStatuses))
                {
                    DrawHudText(new Rect(0f, nextY, width, statusHeight), "Status: " + activeStatuses, textStyle, dialogue: true);
                    nextY += statusHeight;
                }
                if (hasHeldItem)
                {
                    var held = actor.Weapon ?? new DungeonItemEntry(4, ItemKind.Fruit, 0, 0);
                    var heldRect = new Rect(0f, nextY, width, heldHeight);
                    if (EffectHovered(heldRect)) _hoverEffect = ItemDescription(held);
                    DrawInventoryItemIcon(new Rect(0f, nextY + (rowHeight - 17.5f) * .5f, 17.5f, 17.5f), held);
                    DrawHudText(new Rect(26f, nextY, width - 26f, heldHeight), actor.Weapon != null ? InventoryItemName(actor.Weapon) : T("Continuum Fruit", "Fruta Continuum"), headingStyle, dialogue: true);
                    nextY += heldHeight;
                }
                if (compactSpells)
                {
                    float columnWidth = (width - 12f) * .5f;
                    for (int i = 0; i < _statusSpells.Count; i++)
                    {
                        var spell = _statusSpells[i];
                        float x = (i % 2) * (columnWidth + 12f), y = nextY + (i / 2) * spellGridRowHeight;
                        int element = spell.Id == 49 ? Element.Water : (spell.Id - 1) % 3 == 0 ? Element.Fire :
                            (spell.Id - 1) % 3 == 1 ? Element.Water : Element.Wind;
                        if (EffectHovered(new Rect(x, y, columnWidth, spellGridRowHeight))) _hoverEffect = SpellEffect(spell.Id);
                        DrawFamiliarStatusIcon(new Rect(x, y + 4f, 16.25f, 16.25f), FamiliarGenusIcon(element));
                        DrawInventoryFittedText(new Rect(x + 23f, y, columnWidth - 23f, spellGridRowHeight),
                            $"{GameLanguage.Localize(CommandSpellName(spell.Id))} {MpCostTag(actor, NativeSpellCost(spell.Id))} {Mathf.Clamp(spell.Level, 1, 99)}", headingStyle);
                    }
                }
                else if (familiar) DrawFamiliarSpells(new Rect(0f, nextY, width, spellRowHeight * Mathf.Max(1, spellCount)), actor);
                else if (!string.IsNullOrEmpty(setName))
                {
                    var setRow = new Rect(0f, nextY, width, setHeight);
                    if (EffectHovered(setRow)) _hoverEffect = EquipmentEffect(set);
                    DrawHudText(setRow, setName, headingStyle, dialogue: true);
                }
                if (traits != null)
                {
                    nextY += compactSpells ? spellGridRowHeight * ((spellCount + 1) / 2) : spellRowHeight * Mathf.Max(1, spellCount);
                    float room = Mathf.Max(1f, viewport.height - nextY - 6f);
                    DrawHoverableTalents(new Rect(0f, nextY + 6f, width, room), actor, textStyle);
                }

                void DrawVital(float x, string icon, string value, float available)
                {
                    DrawFamiliarStatusIcon(new Rect(x, nextY + (rowHeight - 17.5f) * .5f, 17.5f, 17.5f), icon);
                    DrawInventoryFittedText(new Rect(x + 23f, nextY, available - 23f, rowHeight), value, textStyle);
                }
                void DrawGear(float x, bool shield)
                {
                    var equipped = CarriedInventory?.EquippedItem(PlayerEquipped, shield);
                    var rect = new Rect(x, nextY + (rowHeight - 17.5f) * .5f, 17.5f, 17.5f);
                    if (Event.current.type == EventType.Repaint)
                    {
                        var icon = equipped == null ? ItemDisplaySprite(shield ? ItemKind.Shield : ItemKind.Sword, 1) : ItemDisplaySprite(equipped);
                        if (icon) DrawItemSprite(rect, icon);
                    }
                    int strength = IsFrog(actor) ? 0 : shield ? PlayerShieldDefense() : PlayerGearAttack();
                    DrawInventoryFittedText(new Rect(x + 26f, nextY, width * .5f - 36f, rowHeight), strength.ToString(), textStyle);
                }
                void DrawPair(string a, string av, string b, string bv)
                {
                    float column = (width - 12f) * .5f;
                    DrawInventoryFittedText(new Rect(0f, nextY, column, rowHeight), a + " " + av, textStyle);
                    DrawInventoryFittedText(new Rect(column + 12f, nextY, column, rowHeight), b + " " + bv, textStyle);
                    nextY += rowHeight;
                }
            }
            finally { GUI.matrix = previousMatrix; }
        }

        private readonly Dictionary<string, Texture2D> _familiarStatusTextures = new();

        private bool DrawStatusCloseButton(Rect panel)
        {
            var button = new Rect(panel.xMax - 38f, panel.y + 4f, 34f, 34f);
            bool clicked = PointerButton(button, GUIContent.none, GUIStyle.none);
            if (Event.current.type == EventType.Repaint)
            {
                bool hovered = GUI.enabled && button.Contains(Event.current.mousePosition);
                DrawHudFill(button, hovered ? new Color(0.32f, 0.08f, 0.10f, 0.88f) : new Color(0.03f, 0.045f, 0.14f, 0.78f));
                DrawHudBorder(button, hovered ? new Color(1f, 0.78f, 0.42f, 0.95f) : new Color(0.76f, 0.61f, 0.32f, 0.65f), 1f);
                var matrix = GUI.matrix;
                try
                {
                    GUIUtility.RotateAroundPivot(45f, GUIUtility.GUIToScreenPoint(button.center));
                    var red = hovered ? new Color(1f, 0.34f, 0.28f, 1f) : new Color(1f, .16f, .13f, 1f);
                    DrawHudFill(new Rect(button.center.x - 10f, button.center.y - 2f, 20f, 4f), red);
                    DrawHudFill(new Rect(button.center.x - 2f, button.center.y - 10f, 4f, 20f), red);
                }
                finally { GUI.matrix = matrix; }
            }
            return clicked;
        }

        private Texture2D FamiliarStatusTexture(string path)
        {
            if (!_familiarStatusTextures.TryGetValue(path, out var texture))
                _familiarStatusTextures[path] = texture = AssetMode.Load<Texture2D>(path);
            return texture;
        }

        private Texture2D KohStatusFacesTexture()
        {
            if (AssetMode.IsClassic) return _kohStatusFaces;
            return FamiliarStatusTexture("Tower/KohStatusFaces") ?? _kohStatusFaces;
        }

        private void DrawFamiliarStatus(Rect panel, string name, ActorRecord actor, int health, int maxHp, int attack, int defense) =>
            DrawActorStatus(panel, name, actor, true, health, maxHp, attack, defense);

        private Texture2D _monsterPortraitSheet;
        private MonsterStatusPortraitCatalog _monsterStatusPortraits;

        private Texture2D MonsterStatusPortrait(ActorRecord actor)
        {
            int column = UnitElement(actor) switch { Element.Water => 1, Element.Wind => 2, _ => 0 };
            return MonsterStatusPortrait(IsFrog(actor) ? (byte)MonsterSpecies.FROG : actor.Species, column);
        }

        /// <summary>genusColumn: 0 fire, 1 water, 2 wind.</summary>
        private Texture2D MonsterStatusPortrait(byte species, int genusColumn)
        {
            if (!_monsterStatusPortraits)
                _monsterStatusPortraits = AssetMode.Load<MonsterStatusPortraitCatalog>("Tower/MonsterStatusPortraits");
            return _monsterStatusPortraits ? _monsterStatusPortraits.Get(species, genusColumn) : null;
        }

        private void DrawFamiliarStatusPortrait(Rect portrait, ActorRecord actor, string species)
        {
            var statusPortrait = MonsterStatusPortrait(actor);
            if (statusPortrait)
            {
                GUI.DrawTexture(portrait, PortraitShade(statusPortrait), ScaleMode.ScaleToFit);
                return;
            }
            if (actor.Species == (byte)MonsterSpecies.KEWNE && !IsFrog(actor) && KewneStatusSheet() is { } kewneSheet)
            {
                float width = portrait.height * 93f / 140f;
                var region = new Rect(portrait.center.x - width * 0.5f, portrait.y, width, portrait.height);
                GUI.DrawTextureWithTexCoords(region, PortraitShade(kewneSheet), new Rect(28f / 319f, 1f - 181f / 273f, 93f / 319f, 140f / 273f));
                return;
            }
            // Status portraits are the drawn genus portraits (Spriters "Monster Portraits": three 30x32 columns
            // fire/water/wind under a 16 px genus header, one row per species from Dragon to Maximum).
            if (!IsFrog(actor) && actor.Species >= (byte)MonsterSpecies.DRAGON && actor.Species <= (byte)MonsterSpecies.MAXIMUM)
            {
                _monsterPortraitSheet ??= AssetMode.Load<Texture2D>("Tower/MonsterPortraits");
                if (_monsterPortraitSheet)
                {
                    if (Event.current.type != EventType.Repaint) return;
                    int column = UnitElement(actor) switch { Element.Water => 1, Element.Wind => 2, _ => 0 };
                    int row = actor.Species - (byte)MonsterSpecies.DRAGON;
                    float sheetWidth = _monsterPortraitSheet.width, sheetHeight = _monsterPortraitSheet.height;
                    var cell = new Rect(column * 30f / sheetWidth, 1f - (16f + (row + 1) * 32f) / sheetHeight,
                        30f / sheetWidth, 32f / sheetHeight);
                    float width = portrait.height * 30f / 32f;
                    GUI.DrawTextureWithTexCoords(new Rect(portrait.center.x - width * 0.5f, portrait.y, width, portrait.height),
                        PortraitShade(_monsterPortraitSheet), cell);
                    return;
                }
            }
            _weedyBook ??= AssetMode.Load<TextAsset>("Town/WeedyBook/pages") is { } book
                ? JsonUtility.FromJson<MonsterBook>(book.text) : null;
            var page = _weedyBook?.pages == null ? null : System.Array.Find(_weedyBook.pages,
                entry => string.Equals(entry.name, species, System.StringComparison.OrdinalIgnoreCase));
            var texture = IsFrog(actor) ? FamiliarStatusTexture("Tower/portrait_monster_frog") :
                actor.Species == (byte)MonsterSpecies.KEWNE && _kewneMenuPortrait ? _kewneMenuPortrait :
                page != null ? StreamPortrait("Book/" + page.portrait) : null;
            if (texture) GUI.DrawTexture(portrait, texture, ScaleMode.ScaleToFit);
        }

        private static int ExperienceHalfStars(int level, int experience)
        {
            level = Mathf.Clamp(level, 1, Leveling.MaxLevel);
            if (level == Leveling.MaxLevel) return 20;
            int start = ExperienceThresholds[level - 1], end = ExperienceThresholds[level];
            return (int)((long)Mathf.Clamp(experience - start, 0, end - start) * 20 / (end - start));
        }

        private void DrawExperienceStars(Rect rect, int halfStars)
        {
            if (Event.current.type != EventType.Repaint) return;
            var texture = FamiliarStatusTexture("Tower/Familiar_exp_star");
            if (!texture) return;
            float step = Mathf.Min(18.75f, rect.width / 10f);
            float size = Mathf.Min(rect.height, step);
            var previous = GUI.color;
            for (int star = 0; star < 10; star++)
            {
                var icon = new Rect(rect.x + star * step, rect.y, size, size);
                GUI.color = previous * new Color(0.40f, 0.40f, 0.40f, 0.7f);
                GUI.DrawTexture(icon, texture);
                GUI.color = previous;
                float fill = Mathf.Clamp(halfStars - star * 2, 0, 2) * 0.5f;
                if (fill > 0f)
                {
                    icon.width *= fill;
                    GUI.DrawTextureWithTexCoords(icon, texture, new Rect(0f, 0f, fill, 1f));
                }
            }
        }

        private static string FamiliarGenusIcon(int element) => element switch
        {
            Element.Fire => "genus_fire", Element.Water => "genus_water", Element.Wind => "genus_wind", _ => "genus_tri"
        };

        private void DrawFamiliarStatusIcon(Rect rect, string name)
        {
            if (Event.current.type != EventType.Repaint) return;
            var icon = FamiliarStatusTexture("Tower/Familiar_" + name);
            if (icon) GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit);
        }

        private readonly List<(int Id, int Level)> _statusSpells = new(3);

        private int PrepareStatusSpells(ActorRecord actor)
        {
            _statusSpells.Clear();
            if (actor.Spells != null)
                foreach (var spell in actor.Spells)
                    if (spell != null) Add(spell.SpellId, spell.StoredLevel);
            for (int slot = 0; slot < 3; slot++)
            {
                int offset = 8 + slot * 3;
                Add(actor.U8(offset), actor.U8(offset + 1));
            }
            if (_statusSpells.Count == 0) Add(SpellForElement(SpeciesSpell(actor.Species), UnitElement(actor)), actor.Level);
            return _statusSpells.Count;

            void Add(int id, int level)
            {
                int family = SpellFamily(id);
                if (_statusSpells.Count >= 3 || family < 0) return;
                foreach (var existing in _statusSpells)
                    if (SpellFamily(existing.Id) == family) return;
                _statusSpells.Add((id, level));
            }
        }

        private void DrawHoverableTalents(Rect area, ActorRecord actor, GUIStyle baseStyle)
        {
            if (area.width <= 0f || area.height <= 0f || actor == null) return;
            var talents = GetProgression()?.talents;
            int size = baseStyle.fontSize;
            string prefix = T("Talents: ", "Talentos: ");
            string fallback = prefix + DescribeTalents(actor);
            var style = InventoryFitStyle(baseStyle, size, false);
            var wrapStyle = InventoryFitStyle(baseStyle, size, true);
            while (size > LastResortTextSize && CachedTextHeight(wrapStyle, fallback, area.width) > area.height)
            {
                size--;
                style = InventoryFitStyle(baseStyle, size, false);
                wrapStyle = InventoryFitStyle(baseStyle, size, true);
            }
            if (talents == null || actor.StatusFlags == 0)
            {
                DrawHudText(area, fallback, wrapStyle, dialogue: true);
                return;
            }
            var active = new List<TalentText>();
            foreach (var t in talents)
                if (HasTalent(actor, t.talentId)) active.Add(t);
            if (active.Count == 0)
            {
                DrawHudText(area, fallback, wrapStyle, dialogue: true);
                return;
            }
            float lineH = Mathf.Max(14f, style.lineHeight + 2f);
            float x = area.x, y = area.y;
            float prefixW = CachedTextSize(style, prefix).x;
            DrawHudText(new Rect(x, y, prefixW, lineH), prefix, style, dialogue: true);
            x += prefixW;
            for (int i = 0; i < active.Count; i++)
            {
                var talent = active[i];
                string label = T(talent.name, talent.ptBr);
                string sep = i < active.Count - 1 ? ", " : string.Empty;
                float itemW = CachedTextSize(style, label).x + 2f;
                float sepW = string.IsNullOrEmpty(sep) ? 0f : CachedTextSize(style, sep).x;
                if (x > area.x && x + itemW > area.xMax)
                {
                    x = area.x;
                    y += lineH;
                }
                if (y + lineH > area.yMax + lineH * 0.5f) break;
                float drawW = Mathf.Min(itemW, Mathf.Max(1f, area.xMax - x));
                var rect = new Rect(x, y, drawW, lineH);
                bool talentHovered = EffectHovered(rect);
                if (talentHovered)
                {
                    string effect = TalentEffect(talent.talentId);
                    if (!string.IsNullOrEmpty(effect)) _hoverEffect = effect;
                    if (Event.current.type == EventType.Repaint)
                    {
                        DrawHudFill(rect, new Color(0.92f, 0.78f, 0.42f, 0.20f));
                        DrawHudFill(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), new Color(0.96f, 0.84f, 0.48f, 0.85f));
                    }
                }
                DrawHudText(rect, label, style, dialogue: true);
                x += itemW;
                if (!string.IsNullOrEmpty(sep))
                {
                    DrawHudText(new Rect(x - 2f, y, sepW + 2f, lineH), sep, style, dialogue: true);
                    x += sepW;
                }
            }
        }

        private void DrawFamiliarSpells(Rect panel, ActorRecord actor)
        {
            int count = PrepareStatusSpells(actor);
            var style = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), false);
            float rowHeight = panel.height / Mathf.Max(1, count);
            float levelWidth = Mathf.Max(64f, CachedTextSize(style, T("LV ", "NÍV ") + "99").x + 6f);
            if (count == 0) DrawInventoryFittedText(new Rect(panel.x, panel.y, panel.width, rowHeight), T("No spells", "Sem magias"), style);
            for (int row = 0; row < count; row++)
            {
                var spell = _statusSpells[row];
                int id = spell.Id;
                float y = panel.y + row * rowHeight;
                if (EffectHovered(new Rect(panel.x, y, panel.width, rowHeight))) _hoverEffect = SpellEffect(id);
                int element = id == 49 ? Element.Water : (id - 1) % 3 == 0 ? Element.Fire :
                    (id - 1) % 3 == 1 ? Element.Water : Element.Wind;
                DrawFamiliarStatusIcon(new Rect(panel.x, y + (rowHeight - 16.25f) * .5f, 16.25f, 16.25f), FamiliarGenusIcon(element));
                string label = $"{GameLanguage.Localize(CommandSpellName(id))} {MpCostTag(actor, NativeSpellCost(id))}";
                DrawInventoryFittedText(new Rect(panel.x + 25f, y, panel.width - levelWidth - 35f, rowHeight), label, style);
                DrawInventoryFittedText(new Rect(panel.xMax - levelWidth, y, levelWidth, rowHeight), T("LV ", "NÍV ") + Mathf.Clamp(spell.Level, 1, 99), style);
            }
        }

        private int KohStatusFace()
        {
            if (Combat.HasStatus(_playerActor, StatusId.FROG)) return 0;
            if (Combat.HasStatus(_playerActor, StatusId.SLEEP)) return 7;
            if (KohIsParalyzed) return 5;
            if (Combat.HasStatus(_playerActor, StatusId.POISON)) return 2;
            if (KohIsBlind) return 4;
            if (KohIsConfused) return 6;
            if (Combat.HasStatus(_playerActor, StatusId.ANGER)) return 8;
            int speed = MovementSpeedTurns(_playerActor);
            if (speed != 0) return speed > 0 ? 10 : 3;
            // Status effects above take precedence over the low-health expression.
            return (long)Mathf.Max(0, _health) * 10 <= (long)Mathf.Max(1, KohMaxHealth) * 3 ? 1 : 9;
        }

        private Texture2D KohHastePortrait() => !AssetMode.IsClassic && KohStatusFace() == 10
            ? FamiliarStatusTexture("Tower/StatusPortraits/portrait_koh_haste") : null;

        private string InventoryDescription(DungeonItemEntry item) =>
            ItemDescription(item) + (item.Kind == ItemKind.Ball && !SecondTowerItems.IsUnknown(item) ?
            "  " + BallChargeText(item) + (TeachesFamiliar(item)
                ? T(" · A familiar learns it at Lv. ", " · Um familiar aprende no nív. ") + BallSpellLevel(item.Param)
                : "") : EquipmentChange(item) is { Length: > 0 } change ? "\n" + change : "");

        private string ItemDescription(DungeonItemEntry item)
        {
            if (Inventory.IsUnrevealedEquipment(item))
                return T("The properties of this equipment are unknown.", "As propriedades deste equipamento são desconhecidas.");
            if (IsUnidentifiedItem(item))
                return T("An unidentified item. Use it or look at it through Truth Glasses to learn what it is.",
                    "Um item não identificado. Use-o ou examine-o com os Óculos da Verdade para descobrir o que é.");
            var text = InventoryText.Find(item);
            if (text == null) return InventoryItemName(item);
            string description = T(text.descriptionEn, text.descriptionPtBr);
            if (!Equipment(item)) return description;

            int effectiveStat = Inventory.EquipmentStat(item, text);
            if (effectiveStat == text.gear) return description;

            string statLabel = item.Kind == ItemKind.Shield ? T("DEF", "DEF") : T("ATK", "ATQ");
            string baseStat = $"{statLabel} {text.gear}.";
            return description.EndsWith(baseStat, System.StringComparison.Ordinal)
                ? description.Substring(0, description.Length - baseStat.Length) + $"{statLabel} {effectiveStat}."
                : description;
        }

        private static string BallChargeText(DungeonItemEntry ball) =>
            T("Charges: ", "Cargas: ") + Mathf.Max(0, (int)ball.Param);

        private void ShowItemPickup(DungeonItemEntry item)
        {
            string name = InventoryItemName(item);
            _message = T($"You pick up {name}.", $"Você recolhe: {name}.");
        }

        private string InventoryItemName(DungeonItemEntry item)
        {
            if (item.Kind == MonsterEgg.Kind) return DescribeEgg(item);
            if (item.Kind == ItemKind.Familiar) return FindEggSpecies(item.Subtype)?.name ?? T("Familiar", "Familiar");
            if (SecondTowerItems.IsUnknown(item)) return SecondTowerItems.AppearanceName(item);
            if (Inventory.IsUnrevealedEquipment(item))
                return item.Kind switch
                {
                    ItemKind.Shield => T("Unidentified shield", "Escudo não identificado"),
                    ItemKind.Wand => T("Unidentified wand", "Cajado não identificado"),
                    _ => T("Unidentified sword", "Espada não identificada")
                };
            var text = InventoryText.Find(item);
            string name = text != null ? T(text.en, text.ptBr)
                : T($"Unknown item ({item.Kind:X2}:{item.Subtype:X2})", $"Item desconhecido ({item.Kind:X2}:{item.Subtype:X2})");
            int modifier = Equipment(item) ? ItemSystem.GetEquipmentModifier(item) : 0;
            return modifier == 0 ? name : $"{name} {modifier:+0;-0}";
        }
    }
}
