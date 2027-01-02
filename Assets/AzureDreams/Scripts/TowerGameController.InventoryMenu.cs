using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum InventoryMenu { Closed, Main, Ground, Commands, Direction, Messages }
        private enum ManualOrder { Attack, Magic, Assist, Move, Wait, Species, Scout, Learned, RevertForm, SecondarySpecies }
        private InventoryMenu _inventoryMenu;
        private int _inventoryMenuRow, _commandCollar;
        private Vector2Int _commandDirection;
        private ManualOrder _selectedManualOrder;
        private (ActorRecord Actor, ManualOrder Order, Vector2Int Direction)? _redOrderDraft;
        private readonly Dictionary<ActorRecord, (ManualOrder Order, Vector2Int Direction)> _pendingFamiliarCommands = new();

        private void OpenInventoryRoot()
        {
            TriggerPanelOpen();
            _redOrderDraft = null;
            _inventoryMenu = InventoryMenu.Main;
            _inventoryActorSlot = 0;
            _inventoryMenuRow = FirstEnabledMainMenuRow();
        }

        private void OpenInventoryItems()
        {
            TriggerPanelOpen();
            _inventoryMenu = InventoryMenu.Closed;
            _inventoryOpen = true;
            _inventoryActorSlot = _inventoryPage = _inventoryOffset = 0;
            _inventoryFamiliarScroll = Vector2.zero;
            _familiarOrderPicker = FamiliarOrderPicker.None;
            _familiarStatus = false;
            RefreshInventoryCommands();
        }

        private static int ReadFamiliarAiNumber(Keyboard keys)
        {
            if (keys == null) return 0;
            if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) return 1;
            if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) return 2;
            if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) return 3;
            if (keys.digit4Key.wasPressedThisFrame || keys.numpad4Key.wasPressedThisFrame) return 4;
            if (keys.digit5Key.wasPressedThisFrame || keys.numpad5Key.wasPressedThisFrame) return 5;
            if (keys.digit6Key.wasPressedThisFrame || keys.numpad6Key.wasPressedThisFrame) return 6;
            return 0;
        }

        private ActorRecord RootFamiliar => _inventoryMenu == InventoryMenu.Main
            ? InventoryCollarActor(InventoryActorCollar(_inventoryActorSlot)) : null;

        private ActorRecord CommandableFamiliar(int collar)
        {
            var actor = InventoryCollarActor(collar);
            return actor is { Hp: > 0 } && (collar != 1 || _familiar) && !IsFamiliarLost(actor) ? actor : null;
        }

        private int FirstCommandCollar => CommandableFamiliar(1) != null ? 1 : CommandableFamiliar(2) != null ? 2 : 0;

        private void BeginManualOrders()
        {
            int collar = FirstCommandCollar;
            if (collar == 0) return;
            _redOrderDraft = null;
            _commandSingleCollar = false;
            OpenManualOrderList(collar);
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void OpenManualOrderList(int collar)
        {
            _commandCollar = collar;
            var actor = InventoryCollarActor(collar);
            FillFamiliarSpellList(actor, _commandSpells);
            RebuildCommandBaseOrders(actor);
            _selectedCommandSpell = 0;
            _inventoryMenu = InventoryMenu.Commands;
            _inventoryMenuRow = 0;
        }

        private bool HandleInventoryRoot(Keyboard keyboard, bool switchingWindows)
        {
            CloseAiMenuFromCoin();
            if (!_inventoryOpen && InventoryPressed(switchingWindows))
            {
                PlayRetailSound(_inventoryMenu == InventoryMenu.Closed ? RetailSfx.Confirm : RetailSfx.Cancel);
                if (_area == Area.Town) OpenInventoryItems();
                else if (_inventoryMenu == InventoryMenu.Closed) OpenInventoryRoot();
                else
                {
                    _redOrderDraft = null;
                    _inventoryMenu = InventoryMenu.Closed;
                }
                return true;
            }
            if (_inventoryMenu == InventoryMenu.Closed) return false;
            if (_cancel?.WasPressedThisFrame() == true)
            {
                if (_familiarOrderPicker != FamiliarOrderPicker.None)
                {
                    PlayRetailSound(RetailSfx.Cancel);
                    _familiarOrderPicker = FamiliarOrderPicker.None;
                    _fusionPreview = null;
                }
                else BackInventoryMenu();
                return true;
            }
            if (_inventoryMenu == InventoryMenu.Main && _familiarOrderPicker == FamiliarOrderPicker.None)
            {
                int characterDelta = InventoryCharacterDelta(keyboard);
                if (characterDelta == 0)
                    characterDelta = MenuDirectionPressed(3) ? -1 : MenuDirectionPressed(4) ? 1 : 0;
                if (characterDelta != 0)
                {
                    CycleInventoryActor(characterDelta);
                    _inventoryMenuRow = FirstEnabledMainMenuRow();
                    return true;
                }
            }
            if (_inventoryMenu == InventoryMenu.Direction)
            {
                if (CommandableFamiliar(_commandCollar) == null)
                {
                    _redOrderDraft = null;
                    _inventoryMenu = InventoryMenu.Main;
                    _inventoryMenuRow = 0;
                    return true;
                }
                var direction = ReadMovementDirection();
                if (direction.sqrMagnitude >= 0.5f)
                {
                    var next = Vector2Int.RoundToInt(direction.normalized);
                    if (next != _commandDirection)
                    {
                        _commandDirection = next;
                        PlayRetailSound(RetailSfx.Cursor);
                    }
                }
                if (_interact?.WasPressedThisFrame() == true) ConfirmManualOrder();
                return true;
            }
            int vertical = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
            if (_inventoryMenu == InventoryMenu.Messages)
            {
                HandleFloorMessageHistoryInput(vertical);
                return true;
            }
            if (RootFamiliar is { } selected && _familiarOrderPicker != FamiliarOrderPicker.None)
            {
                int horizontal = MenuDirectionPressed(3) ? -1 : MenuDirectionPressed(4) ? 1 : 0;
                HandleFamiliarOrders(selected, horizontal, vertical, _interact?.WasPressedThisFrame() == true);
                return true;
            }
            int count = InventoryMenuRowCount();
            if (count > 0)
            {
                int previousRow = _inventoryMenuRow;
                _inventoryMenuRow = _inventoryMenu == InventoryMenu.Main
                    ? NextMainMenuRow(_inventoryMenuRow, vertical, count)
                    : Mathf.Clamp(_inventoryMenuRow + vertical, 0, count - 1);
                if (_inventoryMenuRow != previousRow) PlayRetailSound(RetailSfx.Cursor);
                if (_interact?.WasPressedThisFrame() == true) SelectInventoryMenuRow(_inventoryMenuRow);
            }
            return true;
        }

        private void BackInventoryMenu()
        {
            PlayRetailSound(RetailSfx.Cancel);
            if (_inventoryMenu == InventoryMenu.Commands && _redOrderDraft.HasValue)
            {
                _redOrderDraft = null;
                OpenManualOrderList(1);
                return;
            }
            if (_inventoryMenu == InventoryMenu.Direction)
            {
                _inventoryMenu = InventoryMenu.Commands;
                return;
            }
            _inventoryMenu = _inventoryMenu switch
            {
                InventoryMenu.Main => InventoryMenu.Closed,
                _ => InventoryMenu.Main
            };
            _inventoryMenuRow = _inventoryMenu == InventoryMenu.Main ? FirstEnabledMainMenuRow() : 0;
        }

        private int InventoryMenuRowCount() => _inventoryMenu switch
        {
            InventoryMenu.Main => RootFamiliar != null ? (TrollCanUnequip(RootFamiliar) ? 5 : 4) : (_area == Area.Tower ? 4 : 3),
            InventoryMenu.Commands => SpellCommandCount,
            InventoryMenu.Ground => CanRearmUnderKoh ? 1 : 0,
            _ => 0
        };

        private void SelectInventoryMenuRow(int row)
        {
            if (_inventoryMenu == InventoryMenu.Main && !IsMainMenuRowEnabled(row)) return;
            switch (_inventoryMenu)
            {
                case InventoryMenu.Main when RootFamiliar is { } selected:
                    if (TrollCanUnequip(selected))
                    {
                        if (row == 0)
                        {
                            if (!IsFamiliarLost(selected)) UnequipActiveTroll(selected);
                            return;
                        }
                        row--;
                    }
                    if (row == 0)
                    {
                        BeginManualOrders();
                        return;
                    }
                    if (IsFamiliarLost(selected)) return;
                    if (row == 1)
                    {
                        _familiarAiCursor = FirstSelectableAi(selected, OrdersFor(selected).Ai);
                        _familiarOrderPicker = FamiliarOrderPicker.Ai;
                    }
                    else if (row == 3)
                        OpenFamiliarFormation(selected);
                    else if (row == 2 && HasBlueCollar)
                        OpenTowerFusion();
                    break;
                case InventoryMenu.Main:
                    if (row == 0)
                        OpenInventoryItems();
                    else if (row == 1)
                    {
                        BeginManualOrders();
                        return;
                    }
                    else if (row == 3)
                    {
                        OpenFloorMessageHistory();
                        return;
                    }
                    else if (_area == Area.Tower && TryOpenElevatorFromGround())
                    {
                        _inventoryMenu = InventoryMenu.Closed;
                        PlayRetailSound(RetailSfx.Confirm);
                        return;
                    }
                    else
                    {
                        if ((_area == Area.Tower && TryInspectGroundItem()) ||
                            (_area == Area.Town && ItemUnderKoh(_playerCell) != null))
                        {
                            _inventoryMenu = InventoryMenu.Closed;
                            if (_area == Area.Town) _groundItemPrompt = _playerCell;
                            _groundItemActionsOpen = _groundItemPrompt.HasValue;
                            _groundItemSelection = GroundItemAction.Use;
                        }
                        else _inventoryMenu = InventoryMenu.Ground;
                    }
                    _inventoryMenuRow = 0;
                    PlayRetailSound(RetailSfx.Confirm);
                    break;
                case InventoryMenu.Commands:
                    var actor = CommandableFamiliar(_commandCollar);
                    if (actor == null) return;
                    _selectedManualOrder = CommandOrderAt(row);
                    _selectedCommandSpell = CommandSpellAt(row);
                    // A cure starts on the familiar itself (zero); a direction aims it at somebody else.
                    _commandDirection = CommandCanTargetSelf ? Vector2Int.zero : _towerFacing == Vector2Int.zero ? Vector2Int.up : _towerFacing;
                    if (ManualOrderNeedsDirection(actor, _selectedManualOrder))
                    {
                        _inventoryMenu = InventoryMenu.Direction;
                        PlayRetailSound(RetailSfx.Confirm);
                    }
                    else ConfirmManualOrder();
                    break;
                case InventoryMenu.Ground:
                    if (CanRearmUnderKoh)
                    {
                        PlayRetailSound(RetailSfx.Confirm);
                        _inventoryMenu = InventoryMenu.Closed;
                        _trapRearmCell = _playerCell;
                    }
                    break;
            }
        }

        /// <summary>Ground on an elevator tile: the same Ascend menu as stepping or interacting on it.</summary>
        private bool TryOpenElevatorFromGround()
        {
            if (_carriedView || _turnBusy) return false;
            if (CanUseFloorElevator && _playerCell == _stairCell)
            {
                OpenFloorElevatorMenu();
                return true;
            }
            return TrySecondTowerElevator(fromInteract: true);
        }

        private void ConfirmManualOrder()
        {
            var actor = CommandableFamiliar(_commandCollar);
            if (_turnBusy || actor == null) return;
            var from = CommandFamiliarCell;
            if (_selectedManualOrder == ManualOrder.Assist && FamiliarMixSpell(actor) == 0) { PlayRetailSound(RetailSfx.LiftFail); return; }
            if (ManualOrderNeedsDirection(actor, _selectedManualOrder) && !InsideMap(from + _commandDirection)) { PlayRetailSound(RetailSfx.LiftFail); return; }
            if (_selectedManualOrder == ManualOrder.Species &&
                (!HasSpeciesCommand(actor) || (IsDirectionalSpecies(actor) &&
                    !CanAimSpecies(actor, from, _commandDirection)))) { PlayRetailSound(RetailSfx.LiftFail); return; }
            if (_selectedManualOrder == ManualOrder.SecondarySpecies &&
                (EffectiveSpecies(actor) != (byte)MonsterSpecies.CAPRAN ||
                 TouchedEnemy(actor, from, _commandDirection).Actor == null)) { PlayRetailSound(RetailSfx.LiftFail); return; }
            if (_selectedManualOrder == ManualOrder.Learned && !CanUseLearnedSkill(actor, from)) { PlayRetailSound(RetailSfx.LiftFail); return; }
            if (_selectedManualOrder == ManualOrder.Move &&
                !CanMoveCommandedFamiliar(actor, from, _commandDirection, _playerCell, null, DraftRedDestination)) { PlayRetailSound(RetailSfx.LiftFail); return; }
            PlayRetailSound(RetailSfx.Confirm);
            if (_commandCollar == 1 && CommandableFamiliar(2) != null && !_commandSingleCollar)
            {
                _redOrderDraft = (actor, _selectedManualOrder, _commandDirection);
                _redDraftSpell = _selectedCommandSpell;
                OpenManualOrderList(2);
                return;
            }
            if (_redOrderDraft is { } red && CommandableFamiliar(1) == red.Actor)
            {
                OrdersFor(red.Actor).MovementOverride = 0;
                _pendingFamiliarCommands[red.Actor] = (red.Order, red.Direction);
                _pendingFamiliarSpells[red.Actor] = _redDraftSpell;
            }
            _redOrderDraft = null;
            OrdersFor(actor).MovementOverride = 0;
            _pendingFamiliarCommands[actor] = (_selectedManualOrder, _commandDirection);
            _pendingFamiliarSpells[actor] = _selectedCommandSpell;
            _inventoryMenu = InventoryMenu.Closed;
        }

        private Vector2Int CommandFamiliarCell => _commandCollar == 1 ? _familiarCell : _blueCollarAlly.Cell;

        private Vector2Int? DraftRedDestination => _redOrderDraft is { Order: ManualOrder.Move } draft
            ? _familiarCell + draft.Direction : null;

        private bool CanMoveCommandedFamiliar(ActorRecord actor, Vector2Int from, Vector2Int step,
            Vector2Int kohDestination, Vector2Int? reserved, Vector2Int? otherDestination) =>
            step != Vector2Int.zero && Mathf.Abs(step.x) <= 1 && Mathf.Abs(step.y) <= 1 &&
            CanTowerStep(from, step) &&
            FamiliarOrderCellOpen(actor, from + step, kohDestination, reserved, otherDestination, avoidTraps: false);

        private bool ManualOrderNeedsDirection(ActorRecord actor, ManualOrder order) =>
            order is ManualOrder.Attack or ManualOrder.Magic or ManualOrder.Move or ManualOrder.SecondarySpecies ||
            (order == ManualOrder.Species && IsDirectionalSpecies(actor));

        private string ManualOrderLabel(ManualOrder order) => order switch
        {
            ManualOrder.Attack => T("Attack", "Atacar"),
            ManualOrder.Magic => T("Use magic", "Usar magia"),
            ManualOrder.Assist => "Mix Magic",
            ManualOrder.Move => T("Move", "Andar"),
            ManualOrder.Species when InventoryCollarActor(_commandCollar) is { } actor =>
                $"{SpeciesCommandLabel(actor)} {MpCostTag(actor, SpeciesCommandMp(actor) * 256)}",
            ManualOrder.SecondarySpecies =>
                $"{T("Bloodsucking", "Sugar sangue")} {MpCostTag(InventoryCollarActor(_commandCollar), BloodsuckingMp * 256)}",
            ManualOrder.Scout =>
                $"{T("Scout", "Explorar")} {MpCostTag(InventoryCollarActor(_commandCollar), 16 * 256)}",
            ManualOrder.Learned when InventoryCollarActor(_commandCollar) is { } skilled =>
                $"{LearnedSkillLabel(skilled)} {MpCostTag(skilled, LearnedSkillMp(skilled) * 256)}",
            ManualOrder.RevertForm =>
                $"{T("Revert Form", "Forma Original")} {MpCostTag(InventoryCollarActor(_commandCollar), 0)}",
            _ => T("Wait 1 turn", "Esperar 1 turno")
        };

        private string CommandFamiliarLabel() => _commandCollar == 1
            ? T($"Red collar: {FamiliarDisplayName}", $"Colar vermelho: {FamiliarDisplayName}")
            : T($"Blue collar: {_blueCollarFamiliar?.Name}", $"Colar azul: {_blueCollarFamiliar?.Name}");

        private struct MenuReveal
        {
            private int _last, _page;
            private float _start;
            private bool _shown;

            internal void Paint(Rect panel, int page)
            {
                if (Event.current.type != EventType.Repaint || !AssetMode.IsReimagined) return;
                int frame = Time.frameCount;
                if (!_shown || frame > _last + 1 || page != _page)
                {
                    _shown = true;
                    _page = page;
                    _start = Time.unscaledTime;
                }
                _last = frame;
                float t = (Time.unscaledTime - _start) / .18f;
                if (t >= 1f || panel.width < 32f) return;
                float width = (panel.width-20f) * (1f-(1f-t)*(1f-t));
                var edge = new Color(.57f,.89f,1f,.85f*(1f-t));
                DrawHudFill(new Rect(panel.center.x-width*.5f,panel.y+4f,width,2f),edge);
                DrawHudFill(new Rect(panel.center.x-width*.5f,panel.yMax-6f,width,2f),edge);
            }
        }

        private MenuReveal _commandReveal, _settingsReveal, _storageReveal;

        private bool DrawInventoryRoot(float width, float height)
        {
            CloseAiMenuFromCoin();
            if (_inventoryMenu == InventoryMenu.Closed) return false;
            if (_inventoryMenu == InventoryMenu.Direction)
            {
                DrawManualDirection(width, height);
                return true;
            }
            if (_inventoryMenu == InventoryMenu.Messages)
            {
                DrawFloorMessageHistory(width, height);
                return true;
            }
            _familiarMenuHeight = height;
            int count = InventoryMenuRowCount();
            bool choosingCommand = _inventoryMenu == InventoryMenu.Commands;
            float headerHeight = choosingCommand ? 28f : 0f;
            string emptyText = count == 0 ? T("Nothing to use here.", "Não há nada para usar aqui.") : null;
            float panelWidth = choosingCommand ? Mathf.Min(390f, width - 36f) : count == 0 ? 220f : 185f;
            var panel = new Rect(18f, height * 0.20f, panelWidth,
                count == 0 ? CachedTextHeight(_messageStyle, emptyText, panelWidth - 24f) + 24f : 16f + headerHeight + count * 30f);
            if (_familiarOrderPicker is FamiliarOrderPicker.Formation or FamiliarOrderPicker.Fusion)
                panel.height = Mathf.Max(panel.height, 200f);
            else if (_familiarOrderPicker == FamiliarOrderPicker.Ai)
                panel.height = Mathf.Max(panel.height, FamiliarAiPanelHeight);
            DrawDialogueFrame(panel, pageCorner: false);
            _commandReveal.Paint(panel, (int)_inventoryMenu);
            if (choosingCommand && CommandableFamiliar(_commandCollar) != null)
            {
                DrawInventoryFittedText(new Rect(panel.x + 8f, panel.y + 6f, panel.width - 16f, 22f),
                    CommandFamiliarLabel(), _bodyStyle);
                if (Event.current.type == EventType.Repaint)
                {
                    var collarColor = _commandCollar == 1
                        ? new Color(0.95f, 0.38f, 0.32f, 0.85f)
                        : new Color(0.36f, 0.74f, 0.98f, 0.85f);
                    DrawHudFill(new Rect(panel.x + 8f, panel.y + 30f, panel.width - 16f, 2f), collarColor);
                }
            }
            // A familiar's page also lists its traits: it is wider and starts near the top of the screen.
            bool familiarPage = InventoryActorRow(choosingCommand ? _commandCollar : _inventoryActorSlot) <= FamiliarInventoryRow;
            float statusWidth = Mathf.Min(familiarPage ? 430f : 320f, width - panel.xMax - 36f);
            if (statusWidth >= 140f)
            {
                string controlsHelp = RootFamiliar != null && _familiarOrderPicker != FamiliarOrderPicker.None
                    ? FamiliarControlsHelp : _inventoryMenu == InventoryMenu.Main
                        ? T("Left/Right: character", "Esq./Dir.: personagem") : InventoryCharacterHint;
                float helpHeight = !_mobileControls && _inventoryMenu != InventoryMenu.Ground
                    ? FamiliarMenuHelpHeight(controlsHelp, statusWidth - 20f) : 0f;
                float statusTop = familiarPage ? Mathf.Min(18f, panel.y) : panel.y;
                var status = new Rect(width - statusWidth - 18f, statusTop, statusWidth,
                    Mathf.Min(familiarPage ? 420f : 380f, Mathf.Max(0f, height - statusTop - helpHeight - 22f)));
                DrawDialogueFrame(status, pageCorner: false);
                if (RootFamiliar is { } familiar && _familiarOrderPicker != FamiliarOrderPicker.None)
                {
                    DrawInventoryCollarOrders(panel, status, familiar);
                    return true;
                }
                DrawInventoryActorStatus(status, InventoryActorRow(choosingCommand ? _commandCollar : _inventoryActorSlot), showTraits: true);
                // The character hint means nothing on the Ground page (it is about the tile under Koh).
                if (!choosingCommand && !_mobileControls && _inventoryMenu != InventoryMenu.Ground)
                    DrawFamiliarMenuHelp(new Rect(status.x + 10f, status.yMax + 3f, status.width - 20f, helpHeight), controlsHelp);
            }
            if (count == 0)
                DrawInventoryText(new Rect(panel.x + 12f, panel.y + 10f, panel.width - 24f, panel.height - 20f), emptyText, _messageStyle);
            string selectedCommandEffect = null;
            for (int row = 0; row < count; row++)
            {
                string label = _inventoryMenu switch
                {
                    InventoryMenu.Main when RootFamiliar != null => FamiliarRootActionLabel(row),
                    InventoryMenu.Main => row == 0 ? T("Items", "Itens") : row == 1 ? T("Command", "Comandar") : row == 2 ? T("Ground", "Chão") : T("Messages", "Mensagens"),
                    InventoryMenu.Commands => SpellCommandLabel(CommandOrderAt(row), CommandSpellAt(row)),
                    _ => T("Rearm", "Reativar")
                };
                var button = new Rect(panel.x + 8f, panel.y + 8f + headerHeight + row * 30f, panel.width - 16f, 27f);
                bool enabled = GUI.enabled;
                var color = GUI.color;
                if (_inventoryMenu == InventoryMenu.Main)
                    GUI.enabled = enabled && IsMainMenuRowEnabled(row);
                if (_inventoryMenu == InventoryMenu.Commands && CommandOrderAt(row) is ManualOrder.Magic or ManualOrder.Assist)
                    GUI.enabled = enabled && CommandSpellAt(row) != 0 &&
                        (CommandOrderAt(row) != ManualOrder.Assist || MixtureFor(CommandSpellAt(row)).Type != Mixture.None);
                if (!GUI.enabled) GUI.color = color * new Color(1f, 1f, 1f, 0.48f);
                if (_inventoryMenu == InventoryMenu.Commands)
                {
                    string effect = CommandDescription(CommandOrderAt(row), CommandSpellAt(row), InventoryCollarActor(_commandCollar));
                    if (!string.IsNullOrEmpty(effect))
                    {
                        if (EffectHovered(button)) _hoverEffect = effect;
                        if (row == _inventoryMenuRow) selectedCommandEffect = effect;
                    }
                }
                bool clicked = DrawInventoryButton(button, label, GUI.enabled && row == _inventoryMenuRow);
                GUI.enabled = enabled;
                GUI.color = color;
                if (clicked) { SelectInventoryMenuRow(row); break; }
            }
            if (_inventoryMenu == InventoryMenu.Commands && _hoverEffect == null && selectedCommandEffect != null)
                _hoverEffect = selectedCommandEffect;
            return true;
        }

        private void DrawManualDirection(float width, float height)
        {
            var actor = CommandableFamiliar(_commandCollar);
            if (actor == null || !_gameCamera) return;
            var from = CommandFamiliarCell;
            DrawManualOrderAoEPreview(actor, from, width, height);
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    var step = new Vector2Int(x, y);
                    if (step == Vector2Int.zero && !CommandCanTargetSelf || (_selectedManualOrder == ManualOrder.Move &&
                        !CanMoveCommandedFamiliar(actor, from, step, _playerCell, null, DraftRedDestination))) continue;
                    if (!InsideMap(from + step) ||
                        (_selectedManualOrder == ManualOrder.Species && !CanAimSpecies(actor, from, step))) continue;
                    Vector3 point = _gameCamera.WorldToScreenPoint(CellPosition(from + step) - Vector3.up * 0.5f);
                    if (point.z <= 0f) continue;
                    var tile = new Rect(point.x * width / Screen.width - 13f,
                        (1f - point.y / Screen.height) * height - 10f, 26f, 20f);
                    if (Event.current.type == EventType.Repaint)
                    {
                        bool active = step == _commandDirection;
                        bool hovered = tile.Contains(Event.current.mousePosition);
                        DrawHudFill(tile, active ? new Color(0.28f, 0.72f, 1f, 0.92f)
                            : hovered ? new Color(0.45f, 0.84f, 1f, 0.72f)
                            : new Color(0.24f, 0.56f, 0.88f, 0.45f));
                        DrawHudBorder(tile, active ? new Color(0.76f, 0.95f, 1f, 1f)
                            : hovered ? new Color(0.68f, 0.92f, 1f, 0.95f)
                            : new Color(0.38f, 0.72f, 0.96f, 0.70f), 1.5f);
                        if (active || hovered)
                            DrawHudFill(new Rect(tile.center.x - 3f, tile.center.y - 3f, 6f, 6f),
                                active ? new Color(0.92f, 0.98f, 1f, 1f) : new Color(0.85f, 0.96f, 1f, 0.85f));
                    }
                    if (CrispButton(tile, GUIContent.none, GUIStyle.none))
                    {
                        _commandDirection = step;
                        ConfirmManualOrder();
                        return;
                    }
                }
            string order = SpellCommandLabel(_selectedManualOrder, _selectedCommandSpell);
            if (_commandDirection == Vector2Int.zero) order += " - " + T("on itself", "em si mesmo");
            string controls = WithInteractHint(order, order) + "   " + WithCancelHint("Back", "Voltar");
            float hintWidth = Mathf.Min(390f, width - 36f);
            float controlsHeight = !_mobileControls ? FamiliarMenuHelpHeight(controls, hintWidth - 16f) : 0f;
            var hint = new Rect(18f, 76f, hintWidth, 36f + controlsHeight);
            DrawDialogueFrame(hint, pageCorner: false);
            DrawInventoryFittedText(new Rect(hint.x + 8f, hint.y + 5f, hint.width - 16f, 24f),
                CommandFamiliarLabel(), _bodyStyle);
            if (!_mobileControls) DrawFamiliarMenuHelp(new Rect(hint.x + 8f, hint.y + 31f, hint.width - 16f, controlsHeight), controls);
        }

        private (Vector2Int Step, int Attack) PlanManualFamiliarOrder(ActorRecord actor, GameObject view, Vector2Int from,
            Vector2Int direction, ManualOrder order, Vector2Int kohDestination, Vector2Int? reserved, Vector2Int? otherDestination)
        {
            var wait = (Vector2Int.zero, -1);
            if (IsFamiliarLost(actor) || MonsterExhausted(actor) || ItemImmobilized(actor) || SlowBlocksAction(actor) || IsWithdrawn(actor) ||
                Combat.HasStatus(actor, StatusId.CONFUSION) || (actor == _familiarActor && _landingFamiliar))
                return wait;
            if (order == ManualOrder.Wait) return wait;
            if (order == ManualOrder.Move)
                return CanMoveCommandedFamiliar(actor, from, direction, kohDestination, reserved, otherDestination)
                    ? (direction, -1) : wait;
            if (IsFrog(actor)) return wait;
            if (order == ManualOrder.RevertForm)
            {
                if (!RevertManoevaCopy(actor))
                    AddSpeciesMessage(T("There is nothing to revert.", "Não há nada para desfazer."));
                return wait;
            }
            if (order == ManualOrder.Scout)
            {
                if (EffectiveSpecies(actor) != (byte)MonsterSpecies.U_BOAT) return wait;
                if (IsSubmerged(actor)) Surface(actor, from);
                if (!TryScoutTowerFloor(actor, view, direction))
                    AddSpeciesMessage(T("Not enough MP to scout.", "MP insuficiente para explorar."));
                return wait;
            }
            if (order == ManualOrder.Learned)
            {
                if (!UseLearnedSkill(actor, view, from))
                    AddSpeciesMessage(T("The familiar could not use that ability.", "O familiar não conseguiu usar a habilidade."));
                return wait;
            }
            if (order == ManualOrder.SecondarySpecies)
            {
                if (EffectiveSpecies(actor) != (byte)MonsterSpecies.CAPRAN ||
                    !QueueBloodsucking(actor, view, from, direction, TouchedEnemy(actor, from, direction)))
                    AddSpeciesMessage(T("The familiar could not use that ability.", "O familiar não conseguiu usar a habilidade."));
                return wait;
            }
            if (order == ManualOrder.Species)
            {
                int species = EffectiveSpecies(actor);
                if (species == (byte)MonsterSpecies.U_BOAT)
                {
                    if (IsSubmerged(actor)) Surface(actor, from);
                    else Dive(actor, view, from);
                }
                else if (species == (byte)MonsterSpecies.MANOEVA)
                {
                    if (!QueueManoevaCopy(actor, view, from, direction))
                        AddSpeciesMessage(T("The familiar could not copy that target.", "O familiar não conseguiu copiar esse alvo."));
                }
                else if (species == (byte)MonsterSpecies.VOLCANO)
                {
                    if (!TryQueueSpeciesObstacle(actor, view, from, direction))
                        AddSpeciesMessage(T("The familiar could not place the obstacle.", "O familiar não conseguiu criar o obstáculo."));
                }
                else TryFamiliarSpeciesAbility(actor, view, from, direction);
                return wait;
            }
            if (IsSubmerged(actor))
            {
                Surface(actor, from);
                return wait;
            }
            if (order == ManualOrder.Attack)
            {
                var targetCell = from + direction;
                int enemy = FamiliarHasSight(from, targetCell) ? CreatureAt(targetCell) : -1;
                if (enemy >= 0) return (Vector2Int.zero, enemy);
                if (CanActorCutPlant(actor, from, targetCell)) _plantToCut = targetCell;
                if (SpendMonsterMp(actor, 256)) QueueMonsterSpriteAction(view, direction, targetHeight: 0);
                return wait;
            }
            if (!CanCastMagic(actor)) return wait;
            var profile = UnitProfile(actor.Species);
            int spell = OrderedFamiliarSpell(actor);
            if (spell == 0) return wait;
            if (spell == CutterSpell)
            {
                CastCutter(actor, view, from, FamiliarSpellLevel(actor, spell)); // spends its own MP
                return wait;
            }

            int cost = NativeSpellCost(spell);
            if (actor.MpRaw < ConservedMpCost(actor, cost) && !_mpProtection.ContainsKey(actor) ||
                !SpendMonsterMp(actor, cost)) return wait;
            int family = SpellFamily(spell);
            var end = from;
            ActorRecord target = null;
            if (IsBoostSpell(spell) || IsAreaOrb(spell)) target = actor;
            else if (family == 15) target = _playerActor;
            else if (family is 5 or 6) target = WardRecipient(actor, from, direction, out end);
            else
            {
                for (int i = 1; i <= WildSpellRange[spell] && direction != Vector2Int.zero; i++)
                {
                    var next = from + direction * i;
                    if (!FamiliarHasSight(end, next)) break;
                    end = next;
                    int enemy = CreatureAt(end);
                    if (enemy >= 0) { if (family != SalalFamily) target = _creatures[enemy].Actor; break; } // never cures an enemy
                    if (end == _playerCell) { target = _playerActor; break; }
                    if (_familiar && end == _familiarCell) { target = _familiarActor; break; }
                    if (_blueCollarAlly?.Cell == end) { target = _blueCollarAlly.Actor; break; }
                    if (BellCellOccupied(end)) break;
                }
                if (target == null && family is 8 or 9 or SalalFamily) { target = actor; end = from; }
            }
            int element = UnitElement(actor);
            var facing = direction != Vector2Int.zero ? direction : new Vector2Int(System.Math.Sign(kohDestination.x - from.x), System.Math.Sign(kohDestination.y - from.y));
            QueueMonsterSpriteAction(view, facing == Vector2Int.zero ? Vector2Int.up : facing, casting: true);
            bool reflected = target != null && target != actor && (DirectSpellPower(spell) > 0 || DirectSpellStatus(spell) != 0 || family == 13) &&
                ReflectMonsterSpell(target, element);
            var destination = reflected ? from : end;
            if (IsAreaOrb(spell)) QueueAreaOrbCues(spell, actor, from);
            else QueueSpellCue(spell, element, from, destination, reflected ? end : null);
            int level = FamiliarSpellLevel(actor, spell);
            _spellImpactAction += () => ResolveCrystalBall(spell, element, actor, reflected ? actor : target, from, destination, direction,
                family == 7 && end != from && target == null ? end : from, level);
            return wait;
        }
    }
}
