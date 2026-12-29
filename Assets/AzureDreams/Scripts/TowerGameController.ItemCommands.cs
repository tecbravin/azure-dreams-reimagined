using System;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum ItemCommand { Use, UseOnSelf, Equip, Unequip, Drop, Hold, Give, Warm, Select, Deselect, Return, Rename, EntryRed, EntryBlue }
        private const byte PlayerEquipped = 0x80;
        private const byte FamiliarEquipped = 0x40;
        private const byte BlueFamiliarEquipped = 0x20;

        private static bool IsTrollWeapon(DungeonItemEntry item) =>
            item?.Kind == ItemKind.Sword && item.Subtype is >= 13 and <= 15;

        private static bool IsTroll(ActorRecord actor) => actor?.Species == (byte)MonsterSpecies.TROLL;
        private int _itemCommandIndex = -1;
        private Action _pendingItemCommand;
        private Vector2Int? _discardedUnderKoh;
        private readonly Dictionary<Vector2Int, (DungeonItemEntry item, GameObject view)> _townDroppedItems = new();
        private readonly List<ItemCommand> _availableItemCommands = new();
        private Inventory CarriedInventory => _area == Area.Tower ? _runInventory : _townInventory;
        private readonly List<int> _inventoryOrder = new();
        private bool _inventoryAlphabetical;
        private const int FamiliarInventoryRow = -2;
        private int VisibleItemCount => _inventoryOrder.Count;
        private int FamiliarInventoryCount => _bagFamiliars.Count + (_familiarDefinition ? 1 : 0);
        private int SelectedRawIndex => _inventoryOffset >= 0 && _inventoryOffset < VisibleItemCount
            ? _inventoryOrder[_inventoryOffset] : -1;

        private DungeonItemEntry ItemAtInventoryRow(int row)
        {
            int rawIndex = _inventoryOrder[row];
            return rawIndex >= 0 && rawIndex < (_inventoryEntries?.Count ?? 0) ? _inventoryEntries[rawIndex] : null;
        }

        private void SortInventory()
        {
            if (AssetMode.IsReimagined) _sortPulseAt = Time.unscaledTime;
            _inventoryAlphabetical = true;
            _inventoryPage = 0;
            _inventoryOffset = 0;
            RefreshInventoryCommands();
        }

        private DungeonItemEntry SelectedInventoryItem(out bool authoredHerb)
        {
            int rawCount = _inventoryEntries?.Count ?? 0;
            int rawIndex = SelectedRawIndex;
            authoredHerb = rawIndex >= rawCount;
            if (authoredHerb) return ItemSystem.CreateFloorItem(1, ItemKind.Herb, (sbyte)Mathf.Clamp(_potionItem.Value, 1, 127));
            return rawIndex >= 0 ? _inventoryEntries[rawIndex] : null;
        }

        private static bool Equipment(DungeonItemEntry item) => Inventory.IsGear(item);
        private static bool Equipped(DungeonItemEntry item) => Equipment(item) && (item.Flags & Inventory.WornMask) != 0;
        private static DungeonItemEntry WithFlags(DungeonItemEntry item, byte flags) => new(item.Subtype, item.Kind, item.Param, flags);
        private static DungeonItemEntry OffBody(DungeonItemEntry item) => Equipment(item)
            ? WithFlags(item, (byte)(item.Flags & ~Inventory.WornMask)) : item;

        private int EquipmentBonus(Inventory inventory, byte wearer, bool shield)
        {
            return inventory == null ? 0 : inventory.EquippedBonus(wearer, shield);
        }

        private int PlayerWeaponDamage() => Mathf.Max(1,
            (_area == Area.Tower && _playerActor.Level > 0 ? _playerActor.CurrentAttack : _playerDefinition ? _playerDefinition.AttackDamage : 3) +
            PlayerGearAttack());
        // The weapon's attack plus what the Spike Shield adds.
        private int PlayerGearAttack() => EquipmentBonus(CarriedInventory, PlayerEquipped, false) +
            (CarriedInventory?.EquippedItem(PlayerEquipped, true) is { Subtype: SpikeShield } && !IsFrog(_playerActor) ? SpikeShieldAttack : 0);
        private int PlayerShieldDefense() => Mathf.Max(0, EquipmentBonus(CarriedInventory, PlayerEquipped, true));
        private int FamiliarWeaponDamage() => Mathf.Max(1,
            _familiarActor.Species > 0 ? _familiarActor.CurrentAttack : _familiarDefinition ? _familiarDefinition.AttackDamage : 2);

        private void RefreshInventoryCommands()
        {
            var inventory = CarriedInventory;
            MigrateFamiliarEquipment(inventory);
            _inventoryEntries = inventory?.DungeonItems;
            int rawCount = _inventoryEntries?.Count ?? 0;
            int herbCount = _potionItem && inventory != null ? inventory.GetCount(_potionItem) : 0;
            _inventoryOrder.Clear();
            for (int i = 0; i < rawCount + herbCount; i++) _inventoryOrder.Add(i);
            if (_inventoryAlphabetical)
            {
                var compare = System.Globalization.CultureInfo.GetCultureInfo(GameLanguage.CurrentCode).CompareInfo;
                string Name(int i) => i < rawCount ? InventoryItemName(_inventoryEntries[i]) : T("Medicinal Herb", "Erva medicinal");
                _inventoryOrder.Sort((left, right) =>
                {
                    int order = compare.Compare(Name(left), Name(right), System.Globalization.CompareOptions.IgnoreCase);
                    return order != 0 ? order : left.CompareTo(right);
                });
            }
            // Familiars are stored separately from carried items.
            for (int i = _bagFamiliars.Count - 1; i >= 0; i--) _inventoryOrder.Insert(0, FamiliarInventoryRow - i - 1);
            if (_familiarDefinition) _inventoryOrder.Insert(0, FamiliarInventoryRow);
            if (_familiarStatus && FamiliarInventoryCount == 0) _familiarStatus = false;
            ClampInventorySelection(_inventoryOffset);
            _itemCommandIndex = -1;
            _availableItemCommands.Clear();
        }

        private bool CanFeedCarriedFamiliar(DungeonItemEntry item) =>
            _carriedFamiliar && item.Kind == ItemKind.Fruit && item.Subtype is 3 or 7;

        private bool IsGiveableToFamiliar(DungeonItemEntry item) =>
            item != null && item.Kind switch
            {
                ItemKind.Herb => true,
                ItemKind.Seed => true,
                ItemKind.Fruit => true,
                // The Acid Rain ball can never be handed to a familiar.
                ItemKind.Ball => !IsAcidRainBall(item),
                _ => !IsKeptFromFamiliar(item)
            };

        private bool CanGiveToFamiliar(DungeonItemEntry item) =>
            (_area==Area.Town && _bagFamiliars.Exists(f=>GiveRecipientAvailable(f.Actor))) ||
            (_area == Area.Town && _familiarDefinition && item != null &&
                (item.Kind != ItemKind.Ball || TeachesFamiliar(item))) ||
            _familiar != null ||
            (item != null && IsGiveableToFamiliar(item) && CanFeedCarriedFamiliar(item)) ||
            GiveRecipientAvailable(_blueCollarAlly?.Actor);

        private void OpenItemCommands()
        {
            if (SelectedRawIndex <= FamiliarInventoryRow)
            {
                _availableItemCommands.Clear();
                var reserve = ReserveForRow(SelectedRawIndex);
                bool lost = _area == Area.Tower && IsFamiliarLost(reserve?.Actor ?? _familiarActor);
                if (_area == Area.Town)
                {
                    _availableItemCommands.Add(ItemCommand.EntryRed);
                    if (HasBlueCollar) _availableItemCommands.Add(ItemCommand.EntryBlue);
                }
                if (_area == Area.Tower && !_carriedFamiliar && !lost)
                    _availableItemCommands.Add((reserve == null && _familiar) || (reserve != null && reserve == _blueCollarFamiliar) ? ItemCommand.Deselect : ItemCommand.Select);
                if (!lost && (reserve != null ? !reserve.Temporary && reserve != _blueCollarFamiliar : _parkedFamiliarActor == null))
                    _availableItemCommands.Add(ItemCommand.Return);
                _availableItemCommands.Add(ItemCommand.Rename);
                _itemCommandIndex = 0;
                PlayRetailSound(RetailSfx.Confirm);
                return;
            }
            var item = SelectedInventoryItem(out _);
            if (item == null || item.Kind == ItemKind.Familiar) return;
            _availableItemCommands.Clear();
            if (Equipment(item)) _availableItemCommands.Add(Equipped(item) ? ItemCommand.Unequip : ItemCommand.Equip);
            else if (item.Kind == MonsterEgg.Kind && _area == Area.Tower) _availableItemCommands.Add(ItemCommand.Warm);
            else if (!IsPitaFruit(item) && (!IsOctopusDumplings(item) || _area == Area.Tower)) _availableItemCommands.Add(ItemCommand.Use);
            if (_area == Area.Tower && IsCureOrb(item)) _availableItemCommands.Add(ItemCommand.UseOnSelf);
            _availableItemCommands.Add(ItemCommand.Drop);
            _availableItemCommands.Add(ItemCommand.Hold);
            if (IsGiveableToFamiliar(item) && CanGiveToFamiliar(item))
                _availableItemCommands.Add(ItemCommand.Give);
            _itemCommandIndex = 0;
            PlayRetailSound(RetailSfx.Confirm);
        }

        private string CommandText(ItemCommand command) => command switch
        {
            ItemCommand.Use => T("Use", "Usar"),
            ItemCommand.UseOnSelf => T("Use on myself", "Usar em mim"),
            ItemCommand.Equip => T("Equip", "Equipar"),
            ItemCommand.Unequip => T("Unequip", "Desequipar"),
            ItemCommand.Drop => T("Place on floor", "Colocar no chão"),
            ItemCommand.Hold => T("Hold", "Segurar"),
            ItemCommand.Give => T("Give to familiar", "Dar para o familiar"),
            ItemCommand.EntryRed => TownCollarIcon(ReserveForRow(SelectedRawIndex)) == RedCollarIconSlot
                ? T("Remove red collar", "Tirar colar vermelho") : T("Red collar", "Colar vermelho"),
            ItemCommand.EntryBlue => TownCollarIcon(ReserveForRow(SelectedRawIndex)) == BlueCollarIconSlot
                ? T("Remove blue collar", "Tirar colar azul") : T("Blue collar", "Colar azul"),
            ItemCommand.Select => T("Select", "Selecionar"),
            ItemCommand.Deselect => T("Deselect", "Desselecionar"),
            ItemCommand.Return => GameLanguage.Sense("Return", "Enviar ao alojamento", "小屋へ帰す", "送回小屋", "Manda alla capanna", "Отправить в хижину"),
            ItemCommand.Rename => T("Rename", "Renomear"),
            _ => T("Use (warm)", "Usar (aquecer)")
        };

        private void DrawItemCommands(float width, float height)
        {
            if (!_inventoryOpen || _itemCommandIndex < 0) return;
            float panelWidth=Mathf.Min(310f,width-32f);
            const float rowHeight=36f, gap=4f;
            float panelHeight=44f+_availableItemCommands.Count*(rowHeight+gap);
            float x=Mathf.Min(width/2f+10f,width-panelWidth-16f);
            float y=Mathf.Max(16f,(height-panelHeight)*.5f);
            DrawDialogueFrame(new Rect(x,y,panelWidth,panelHeight));
            DrawInventoryFittedText(new Rect(x+10f,y+6f,panelWidth-20f,30f),SelectedRawIndex<=FamiliarInventoryRow ?
                T("Familiar actions","Ações do familiar") : T("Item actions","Ações do item"),_bodyStyle);
            for(int i=0;i<_availableItemCommands.Count;i++)
                if(DrawInventoryFittedButton(new Rect(x+10f,y+40f+i*(rowHeight+gap),panelWidth-20f,rowHeight),
                    CommandText(_availableItemCommands[i]),i==_itemCommandIndex))
                { ExecuteItemCommand(_availableItemCommands[i]); break; }
        }

        private bool ScheduleInventoryAction(Action action, bool familiarCasting = false, Vector2Int? summonCell = null,
            bool curesImmobilization = false, bool windCrystal = false)
        {
            if (_area == Area.Tower)
            {
                bool canAct = (curesImmobilization || !ItemImmobilized(_playerActor)) &&
                    !SlowBlocksAction(_playerActor) && (!familiarCasting || !SlowBlocksAction(_familiarActor));
                // First-tower Wind Crystal departs before actor planning: no enemy/familiar gets an action,
                // movement, MP expense or deferred command on the departure turn.
                if (canAct && windCrystal && !InSecondTower)
                {
                    if (_turnBusy || _returnMagicPlaying) return false;
                    action();
                    if (!_returnWithCrystal) return false; // Consumption/effect failed; keep the menu.
                    _returnWithCrystal = false;
                    _inventoryOpen = false;
                    _itemCommandIndex = -1;
                    StartReturnMagic();
                    return true;
                }
                if (!CommitTowerTurn(Vector2Int.zero, null, Vector2Int.zero, canAct && familiarCasting,
                    canAct ? summonCell : null)) return false;
                if (canAct) _pendingItemCommand = action;
                _inventoryOpen = false;
            }
            else
            {
                action();
                PersistTownProgress();
            }
            _itemCommandIndex = -1;
            return true;
        }

        private void ResolveItemCommand()
        {
            var action = _pendingItemCommand;
            _pendingItemCommand = null;
            action?.Invoke();
        }

        private void ResetInventoryCommands()
        {
            _familiarReplacement = null;
            _familiarReplacementNotice = null;
            _giveRecipientAction=null;
            _giveRecipients.Clear();
            _pendingItemCommand = null;
            _fusionPreview = null;
            _itemTargetSource = null;
            _discardedUnderKoh = null;
            PoolTownDroppedItems();
            _townDroppedItems.Clear();
            _townItemStacks.Clear();
            _itemCommandIndex = -1;
            _thrownEggs.RemoveAll(ally => !ally.Salamander || _area != Area.Tower || ally.Turns <= 0);
            _blueCollarAlly = null;
            _iceBlocks.Clear();
            _sacredTiles.Clear();
            _maliciousTiles.Clear();
            _demoItemsConvertedToGold = false;
            _returnWithCrystal = false;
            if (_area != Area.Tower) ResetWindCrystalCharge();
            _reflectionTurns = _holyBellTurns = 0;
            foreach (var timer in new[] { _mpProtection, _doubleMpCost })
            {
                if (_area != Area.Tower) timer.Clear();
                else
                    foreach (var actor in new List<ActorRecord>(timer.Keys))
                        if (actor != _playerActor && actor != _familiarActor &&
                            !_bagFamiliars.Exists(reserve => reserve.Actor == actor)) timer.Remove(actor);
            }
            _revertedActors.Clear();
            ResetSpeciesActions();
        }

        private void ExecuteItemCommand(ItemCommand command)
        {
            if (SelectedRawIndex <= FamiliarInventoryRow)
            {
                PlayRetailSound(command is ItemCommand.EntryRed or ItemCommand.EntryBlue ? RetailSfx.Equip : RetailSfx.Confirm);
                ExecuteFamiliarCommand(command);
                return;
            }
            var item = SelectedInventoryItem(out bool authoredHerb);
            var inventory = CarriedInventory;
            int index = SelectedRawIndex;
            if (item == null || inventory == null || item.Kind == ItemKind.Familiar) return;
            PlayRetailSound(RetailSfx.Confirm);
            if (command == ItemCommand.Warm) { WarmSelectedEgg(); _itemCommandIndex = -1; return; }
            bool Remove() => authoredHerb ? inventory.RemoveItem(_potionItem) : inventory.ConsumeDungeonItem(index, item.Kind);
            bool inTower = _area == Area.Tower;
            if (inTower && Inventory.IsLockedEquipment(item))
            {
                ShowLockedEquipmentMessage();
                return;
            }

            if (command is ItemCommand.Equip or ItemCommand.Unequip)
            {
                if (command == ItemCommand.Equip && IsTrollWeapon(item))
                { _message = T("Only Troll types can equip this.", "Só monstros do tipo Troll podem equipar isso."); return; }
                byte wearer = command == ItemCommand.Equip ? PlayerEquipped : (byte)0;
                if (!inventory.CanSetEquipped(index, wearer, inTower))
                {
                    ShowLockedEquipmentMessage();
                    return;
                }
                ScheduleInventoryAction(() =>
                {
                    var previousSet = ActiveEquipmentSet();
                    if (!inventory.SetEquipped(index, wearer, inTower)) return;
                    if (wearer == PlayerEquipped) PlayRetailSound(RetailSfx.Equip);
                    else PlayRetailSound(RetailSfx.PutDown, 0.45f);
                    if (inTower && wearer == PlayerEquipped && Inventory.IsCursedEquipment(inventory.DungeonItems[index]))
                        Status(_playerActor, StatusId.CURSE, 1);
                    if (inTower && HasHolySwordProtection(_playerActor))
                        Status(_playerActor, StatusId.CONFUSION, 0);
                    _message = CommandText(command) + ": " + InventoryItemName(inventory.DungeonItems[index]);
                    var activeSet = ActiveEquipmentSet();
                    if (wearer == PlayerEquipped && activeSet != EquipmentSet.None && activeSet != previousSet)
                    {
                        string power = EquipmentSetLabel(activeSet);
                        string effect = EquipmentEffect(activeSet);
                        _message = T($"{HeroName} gained the power of {power}, {effect}",
                            $"{HeroName} adquiriu o poder de {power}, {effect}");
                    }
                    RefreshInventoryCommands();
                });
                return;
            }
            bool giving = command == ItemCommand.Give;
            if(giving)
            {
                OpenGiveRecipientPicker(item,actor=>GiveItemToRecipient(inventory,index,item,actor,Remove,RefreshInventoryCommands));
                return;
            }
            if (giving && IsTrollWeapon(item))
            {
                bool redTroll = (_familiar || (!inTower && _familiarDefinition)) && IsTroll(_familiarActor);
                bool blueTroll = IsTroll(_blueCollarAlly?.Actor);
                bool useBlue = blueTroll && (!redTroll ||
                    (_familiarActor.Weapon != null && _blueCollarAlly.Actor.Weapon == null));
                if (redTroll || blueTroll)
                {
                    var recipient = useBlue ? _blueCollarAlly.Actor : _familiarActor;
                    if (Inventory.IsCursedEquipment(recipient.Weapon))
                    {
                        ShowLockedEquipmentMessage();
                        return;
                    }
                    ScheduleInventoryAction(() =>
                    {
                        bool active = useBlue ? _blueCollarAlly?.Actor == recipient && recipient.Hp > 0 :
                            (_familiar || (!inTower && _familiarDefinition)) && _familiarActor == recipient && recipient.Hp > 0;
                        if (!active || !GiveTrollWeapon(inventory, index, recipient, lockCursed: true)) return;
                        _message = T($"{TowerCombatName(recipient)} equipped {InventoryItemName(item)}.",
                            $"{TowerCombatName(recipient)} equipou {InventoryItemName(item)}.");
                        RefreshInventoryCommands();
                    });
                    return;
                }
            }
            // A ball with 10+ charges teaches its spell instead of being cast.
            if (giving && TryGiveBallToLearn(inventory, index, item, Remove)) return;
            if (giving && !_familiar && (inTower || !_familiarDefinition) && !CanFeedCarriedFamiliar(item)) return;
            if (giving && Equipment(item)) command = ItemCommand.Drop;
            if (command == ItemCommand.Drop)
            {
                Vector2Int cell = giving ? _familiarCell : _playerCell;
                if (giving ? !CanPlaceInventoryItem(cell) : !TryFindDropCell(cell, out _))
                {
                    _message = T("There is no room to drop the item.", "Não há espaço para descartar o item.");
                    return;
                }
                ScheduleInventoryAction(() =>
                {
                    if (giving && !_familiar) return;
                    Vector2Int destination = giving ? _familiarCell : cell;
                    if ((!giving && !TryFindDropCell(cell, out destination)) ||
                        !PlaceInventoryItem(destination, OffBody(item)))
                    {
                        _message = T("There is no room to drop the item.", "Não há espaço para descartar o item.");
                        return;
                    }
                    if (!Remove())
                    {
                        if (_area == Area.Tower) ConsumeGroundItem(destination);
                        else if (RemoveTownGroundItem(destination, out var drop)) RemoveGenerated(drop.view);
                        return;
                    }
                    if (!giving && _area == Area.Tower && destination == _playerCell) _discardedUnderKoh = destination;
                    _message = T("Item dropped.", "Item descartado.");
                    RefreshInventoryCommands();
                });
                return;
            }
            if (command == ItemCommand.Hold)
            {
                if (_carriedView || _heldTownPot) { _message = T("Your hands are full.", "Suas mãos estão ocupadas."); return; }
                System.Action hold = () =>
                {
                    if (!Remove()) return;
                    _carriedItem = OffBody(item);
                    _carriedView = CreateGroundItemView(_playerCell, _carriedItem);
                    _inventoryOpen = false;
                    if (_area == Area.Tower) PresentCarry(0f);
                    else PresentTownInventoryItem();
                    RefreshInventoryCommands();
                };
                if (_area == Area.Tower) hold();
                else ScheduleInventoryAction(hold);
                return;
            }
            if (_area == Area.Town && item.Kind == MonsterEgg.Kind)
            {
                _message = T("Place the egg in the monster hut to hatch it.",
                    "Coloque o ovo no alojamento para chocá-lo.");
                return;
            }
            var target = giving ? _familiarActor : _playerActor;
            if (giving && RefusesLevaFruit(item, target)) return;
            if (giving && item.Kind == ItemKind.Ball && MonsterExhausted(target))
            { _message = T("The familiar is out of MP.", "O familiar está sem PM."); return; }
            if (!CanUseInventoryEffect(item, giving))
            {
                _message = T("That item has no supported effect here.", "Esse item não tem um efeito disponível aqui.");
                return;
            }
            if (IsWhiteSand(item) || IsTruthGlasses(item) || IsRestoreScroll(item))
            {
                OpenItemTargetPicker(index, null, IsRestoreScroll(item) ? ItemTargetMode.Restore :
                            IsTruthGlasses(item) ? ItemTargetMode.Identify : ItemTargetMode.Recharge);
                return;
            }
            // Captured by a Gonphanto: no magic takes Koh away (the second tower's crystal only starts to charge).
            if (_area == Area.Tower && !giving && (item.Kind == ItemKind.Crystal && item.Subtype == 3 && !InSecondTower ||
                item.Kind == ItemKind.Fruit && item.Subtype == 9) && RefuseCapturedExit()) return;
            bool usingSand = item.Kind == ItemKind.Sand;
            if (usingSand && SandUpgradeTarget(item) == null) { ReportNoAppropriateEquipment(); return; }
            bool curesImmobilization = !giving && item.Kind == ItemKind.Herb &&
                (item.Subtype == 5 || (item.Subtype == 4 && Combat.HasStatus(_playerActor, StatusId.SLEEP)));
            ScheduleInventoryAction(() =>
            {
                if (giving && (_familiarActor != target || (!_familiar &&
                    (inTower || !_familiarDefinition) && !CanFeedCarriedFamiliar(item)))) return;
                if (giving && item.Kind == ItemKind.Fruit && item.Subtype == 7 && !CanRevertToEgg(target)) return;
                if (giving && RefusesLevaFruit(item, target)) return;
                if (item.Kind == ItemKind.Crystal && item.Subtype == 1 && !TryFindHatchCell(out _)) return;
                var upgradeTarget = usingSand ? SandUpgradeTarget(item) : null;
                if (usingSand && upgradeTarget == null) return;
                if (item.Kind == ItemKind.Ball && item.Param > 1)
                {
                    if (!inventory.ReplaceDungeonItem(index, ItemKind.Ball,
                        new DungeonItemEntry(item.Subtype, item.Kind, (sbyte)(item.Param - 1), item.Flags))) return;
                }
                else if (!Remove()) return;
                if (upgradeTarget != null) UseSand(upgradeTarget);
                else
                {
                    _cureOrbOnSelf = command == ItemCommand.UseOnSelf;
                    ApplyInventoryEffect(item, target);
                }
                RefreshInventoryCommands();
            }, familiarCasting: giving && item.Kind == ItemKind.Ball, curesImmobilization: curesImmobilization,
                windCrystal: item.Kind == ItemKind.Crystal && item.Subtype == 3);
        }

        private void ShowLockedEquipmentMessage()
        {
            PlayRetailSound(RetailSfx.LiftFail); // the game's "can't do that" sound
            _message = T("Cursed equipment is stuck. Use a De-curse Scroll.",
                "O equipamento amaldiçoado está preso. Use um pergaminho de purificação.");
        }

        private void RestoreFamiliarFromScroll(Inventory inventory, int row, int sourceIndex, Vector2Int? groundCell)
        {
            var reserve = ReserveForRow(row);
            bool current = row == FamiliarInventoryRow;
            var actor = current && _familiarDefinition && _familiarHealth <= 0 ? _familiarActor : reserve?.Actor;
            if (actor == null || (!current && actor.Hp != 0)) return;
            if (groundCell.HasValue)
            {
                if (groundCell.Value != _playerCell || !IsRestoreScroll(_towerItemTraps?.GetItemAt(groundCell.Value))) return;
                ConsumeGroundItem(groundCell.Value);
            }
            else
            {
                var items = inventory.DungeonItems;
                if (sourceIndex < 0 || sourceIndex >= items.Count || !IsRestoreScroll(items[sourceIndex]) ||
                    !inventory.ConsumeDungeonItem(sourceIndex, ItemKind.Scroll)) return;
            }

            actor.Hp = StatByte((current ? FamiliarMaxHealth : actor.MaxHp) / 2 + 1);
            PlayRetailSound(RetailSfx.Restore);
            string name = reserve?.Name ?? FamiliarDisplayName;
            if (current)
            {
                _familiarHealth = actor.Hp;
                _familiarDefeated = false;
                _familiarInBag = true;
            }
            else reserve.Defeated = false;
            _message = T($"{name} has recovered from fainting.", $"{name} recuperou a consciência.");
            RefreshInventoryCommands();
        }

        private void IdentifyInventoryItem(Inventory inventory, int targetIndex, int sourceIndex, Vector2Int? groundCell)
        {
            var items = inventory.DungeonItems;
            if (targetIndex < 0 || targetIndex >= items.Count || !IsUnidentifiedItem(items[targetIndex])) return;
            if (groundCell.HasValue)
            {
                if (groundCell.Value != _playerCell || !IsTruthGlasses(_towerItemTraps?.GetItemAt(groundCell.Value))) return;
            }
            else if (sourceIndex < 0 || sourceIndex >= items.Count || !IsTruthGlasses(items[sourceIndex])) return;

            var glasses = groundCell.HasValue ? _towerItemTraps?.GetItemAt(groundCell.Value) : items[sourceIndex];
            var item = items[targetIndex];
            SecondTowerItems.Learn(item);
            SecondTowerItems.Learn(glasses);
            var identified = item.Kind == MonsterEgg.Kind ? MonsterEgg.Identify(item) :
                new DungeonItemEntry(item.Subtype, item.Kind, item.Param, (byte)(item.Flags & ~Inventory.UnrevealedEquipmentFlag));
            if (!inventory.ReplaceDungeonItem(targetIndex, item.Kind, identified)) return;
            if (groundCell.HasValue) ConsumeGroundItem(groundCell.Value);
            else inventory.ConsumeDungeonItem(sourceIndex, ItemKind.Glasses);
            PlayRetailSound(RetailSfx.Spell);
            string name = InventoryItemName(identified);
            _message = T($"Identified: {name}.", $"Item identificado: {name}.");
            RefreshInventoryCommands();
        }

        private void RechargeBall(Inventory inventory, int ballIndex, int sandIndex, Vector2Int? groundCell)
        {
            var items = inventory.DungeonItems;
            if (ballIndex < 0 || ballIndex >= items.Count || !CanRechargeBall(items[ballIndex])) return;
            if (groundCell.HasValue)
            {
                if (groundCell.Value != _playerCell || !IsWhiteSand(_towerItemTraps?.GetItemAt(groundCell.Value))) return;
            }
            else if (sandIndex < 0 || sandIndex >= items.Count || !IsWhiteSand(items[sandIndex])) return;

            var ball = items[ballIndex];
            ball.Param++;
            if (!inventory.ReplaceDungeonItem(ballIndex, ItemKind.Ball, ball)) return;
            if (groundCell.HasValue) ConsumeGroundItem(groundCell.Value);
            else inventory.ConsumeDungeonItem(sandIndex, ItemKind.Sand);
            PlayRetailSound(RetailSfx.ScrollFlash); // use_item_to_increase_ball_charges: 0x80F
            _message = $"{InventoryItemName(ball)} — {BallChargeText(ball)}";
            RefreshInventoryCommands();
        }

        /// <summary>Discarding (owner's rule): the tile in front of Koh, else the closest empty one, and under him only when
        /// there is no other.</summary>
        private bool TryFindDropCell(Vector2Int koh, out Vector2Int destination) =>
            TryFindDiscardCell(koh, out destination, discarding: true) || TryFindDiscardCell(koh, out destination);

        private bool TryFindDiscardCell(Vector2Int origin, out Vector2Int destination, bool discarding = false,
            bool forThrow = false)
        {
            if (!discarding && DiscardCellHasRoom(origin))
            {
                destination = origin;
                return true;
            }

            Vector2 facing = _area == Area.Tower ? _towerFacing : _townFacing;
            var front = Mathf.Abs(facing.x) > Mathf.Abs(facing.y)
                ? new Vector2Int(facing.x >= 0f ? 1 : -1, 0)
                : new Vector2Int(0, facing.y >= 0f ? 1 : -1);
            var left = new Vector2Int(-front.y, front.x);
            var preferredSteps = new[] { front, -front, left, -left };
            if (discarding && _area == Area.Tower)
            {
                // All eight neighbours are one step away: the faced one first, then the ones nearest to it.
                preferredSteps = (Vector2Int[])TowerNeighbours.Clone();
                System.Array.Sort(preferredSteps, (a, b) => Vector2.Angle(facing, a).CompareTo(Vector2.Angle(facing, b)));
            }

            if (_area == Area.Tower)
            {
                // Search outward over walkable tower tiles so distant free spots are
                // reachable without placing the item through a wall or onto a unit.
                var visited = new HashSet<Vector2Int> { origin };
                var pending = new Queue<Vector2Int>();
                pending.Enqueue(origin);
                while (pending.Count > 0)
                {
                    var cell = pending.Dequeue();
                    foreach (var step in preferredSteps)
                    {
                        var next = cell + step;
                        if (forThrow && !WithinThrowRange(next)) continue;
                        if (!visited.Add(next) || !CanTowerStep(cell, step)) continue;
                        if (DiscardCellHasRoom(next) && CanLandObject(next) && !(_blueCollarAlly?.View && next == _blueCollarAlly.Cell))
                        {
                            destination = next;
                            return true;
                        }
                        if (CreatureAt(next) >= 0 || (_familiar && next == _familiarCell) ||
                            (_blueCollarAlly?.View && next == _blueCollarAlly.Cell) ||
                            _thrownEggs.Exists(ally => ally.View && ally.Turns > 0 && ally.Cell == next)) continue;
                        pending.Enqueue(next);
                    }
                }
            }
            else
            {
                // Town layouts are authored in world cells, so inspect each Manhattan
                // ring and choose the first open cell, preserving facing as a tie-break.
                int maxRadius = UsingRetailTown ? RetailTownSize : MapSize;
                for (int radius = 1; radius <= maxRadius; radius++)
                {
                    var candidates = new List<Vector2Int>(radius * 4);
                    for (int x = -radius; x <= radius; x++)
                    {
                        int y = radius - Mathf.Abs(x);
                        candidates.Add(origin + new Vector2Int(x, y));
                        if (y != 0) candidates.Add(origin + new Vector2Int(x, -y));
                    }
                    candidates.Sort((a, b) => FacingPreference(a - origin, b - origin, front));
                    foreach (var cell in candidates)
                    {
                        if (!DiscardCellHasRoom(cell) || !TownPositionOpen(CellPosition(cell)) ||
                            discarding && _townDroppedItems.ContainsKey(cell)) continue;
                        destination = cell;
                        return true;
                    }
                }
            }

            destination = default;
            return false;
        }

        private static readonly Vector2Int[] TowerNeighbours =
        {
            new(0, 1), new(1, 1), new(1, 0), new(1, -1), new(0, -1), new(-1, -1), new(-1, 0), new(-1, 1)
        };

        private static int FacingPreference(Vector2Int a, Vector2Int b, Vector2Int front)
        {
            int aForward = a.x * front.x + a.y * front.y;
            int bForward = b.x * front.x + b.y * front.y;
            if (aForward != bForward) return bForward.CompareTo(aForward);
            int aSide = a.x * -front.y + a.y * front.x;
            int bSide = b.x * -front.y + b.y * front.x;
            return aSide.CompareTo(bSide);
        }

        private bool DiscardCellHasRoom(Vector2Int cell) =>
            CanPlaceInventoryItem(cell) && (_area == Area.Tower
                ? _towerItemTraps.GetItemAt(cell) == null && (!_hasLoot || cell != _lootCell)
                : !_townPickups.Exists(pickup => pickup &&
                    Mathf.RoundToInt(pickup.transform.position.x) == cell.x &&
                    Mathf.RoundToInt(pickup.transform.position.z) == cell.y));

        private bool CanPlaceInventoryItem(Vector2Int cell) => _area == Area.Tower
            ? _towerItemTraps != null && !_itemMarkers.ContainsKey(cell) && cell != _stairCell &&
              !(HasSecondTowerElevator && cell == SecondTowerElevatorCell)
            : true;

        private bool PlaceInventoryItem(Vector2Int cell, DungeonItemEntry item)
        {
            if (!CanPlaceInventoryItem(cell)) return false;
            if (_area == Area.Tower)
            {
                if (!_towerItemTraps.TryPlaceItem(cell, item)) return false;
                _itemMarkers[cell] = CreateGroundItemView(cell, item);
            }
            else
            {
                var view = CreateGroundItemView(cell, item);
                if (UsingRetailTown) view.transform.position = RetailTownActorPosition(view.transform.position, WorldItemHeight);
                view = MakeTownItemBlock(cell, view);
                _townDroppedItems[cell] = (item, view);
            }
            return true;
        }

        private bool TryCollectDroppedTownItem()
        {
            if (!TryTownGroundItemCell(out var cell) || !_townDroppedItems.TryGetValue(cell, out var drop) ||
                (drop.item.Kind != ItemKind.Coin && !_townInventory.HasSpace())) return false;
            PlayRetailSound(drop.item.Kind == ItemKind.Coin ? RetailSfx.CoinPickup : RetailSfx.Pickup);
            RemoveTownGroundItem(cell, out _);
            var item = drop.item.Kind == MonsterEgg.Kind ? MonsterEgg.Identify(drop.item) : drop.item;
            if (!CreditCoinPickup(item))
            {
                _townInventory.AddDungeonItem(item);
                ShowItemPickup(item);
            }
            RemoveGenerated(drop.view);
            PersistTownProgress();
            return true;
        }

        private void PresentTownInventoryItem()
        {
            if (_area != Area.Town || _carriedItem == null || !_carriedView || !_player) return;
            PlaceHeldView(_carriedView);
        }

        private void ReleaseTownInventoryItem(bool throwing)
        {
            if (_carriedItem == null) return;
            Vector2Int cell = _playerCell + new Vector2Int(Mathf.RoundToInt(_townFacing.x), Mathf.RoundToInt(_townFacing.y));
            if (throwing)
            {
                var step = new Vector2Int(Mathf.RoundToInt(_townFacing.x), Mathf.RoundToInt(_townFacing.y));
                for (int distance = 1; distance <= PlayerThrowRange; distance++)
                {
                    var next = _playerCell + step * distance;
                    if (!TownPositionOpen(CellPosition(next))) break;
                    if (CanPlaceInventoryItem(next)) cell = next;
                }
            }
            var target = CellPosition(cell);
            float support = Mathf.Max(TownTerrainHeight(target), TownItemTop(target, 0f, null));
            if (!TownPositionOpen(target, support)) return;
            if (!PlaceInventoryItem(cell, _carriedItem)) return;
            PlayRetailSound(throwing ? RetailSfx.Throw : RetailSfx.PutDown);
            if (throwing && _carriedView)
                StartCoroutine(AnimateThrownTownItem(_townDroppedItems[cell].view, _carriedView.transform.position));
            RemoveGenerated(_carriedView);
            _carriedView = null;
            _carriedItem = null;
            PersistTownProgress();
        }

        private System.Collections.IEnumerator AnimateThrownTownItem(GameObject view, Vector3 from)
        {
            Vector3 destination = view.transform.position;
            float duration = ThrowFlightDuration(from, destination);
            float elapsed = 0f;
            view.transform.position = from;
            while (view && elapsed < duration)
            {
                yield return null;
                if (!view) yield break;
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                view.transform.position = Vector3.Lerp(from, destination, progress)
                    + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 0.9f);
            }
            if (view) view.transform.position = destination;
        }
    }
}
