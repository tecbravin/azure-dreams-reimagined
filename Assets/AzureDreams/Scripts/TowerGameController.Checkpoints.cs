using System;
using System.Collections;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum CheckpointMenu { Closed, Ascend, SaveBeforeAscend, SaveSlots, Overwrite }
        private CheckpointMenu _checkpointMenu;
        private bool _elevatorDeclined;
        private bool _saveAtElevator;
        private int _checkpointSelection;
        private GUIStyle _checkpointQuestionStyle;
        private GUIContent _checkpointQuestionContent;

        private bool HandleCheckpointInput()
        {
            if (_checkpointMenu == CheckpointMenu.Closed) return false;
            if (HandleSecondTowerExitMenuInput()) return true;
            if ((_cancel?.WasPressedThisFrame() == true)) CancelCheckpointMenu();
            else if (_checkpointMenu == CheckpointMenu.SaveBeforeAscend && _attackAction?.WasPressedThisFrame() == true)
            { PlayRetailSound(RetailSfx.Confirm); OpenSaveSlots(true); } // shortcut for the first row
            else if (_checkpointMenu == CheckpointMenu.SaveSlots)
            {
                int delta = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
                int previous = _checkpointSelection;
                _checkpointSelection = Mathf.Clamp(_checkpointSelection + delta, 0, SaveSystem.SlotCount - 1);
                if (_checkpointSelection != previous) PlayRetailSound(RetailSfx.Cursor);
                if (_skipAction?.WasPressedThisFrame() == true) { PlayRetailSound(RetailSfx.Confirm); OpenTransfer(); }
                else if (_interact != null && _interact.WasPressedThisFrame()) SelectCheckpoint(_checkpointSelection);
            }
            else
            {
                int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
                if (step != 0)
                {
                    SetCheckpointRow((CheckpointRow + step + CheckpointRowCount) % CheckpointRowCount);
                    PlayRetailSound(RetailSfx.Cursor);
                }
                else if (ConfirmPressed) ChooseCheckpointRow(CheckpointRow);
            }
            return true;
        }

        // Yes/No, Save/Go up without saving/Back and Overwrite/Back. The row belongs to the menu that set it, so
        // every menu opens on its usual answer: confirming twice at the elevator still goes up without saving.
        private CheckpointMenu _checkpointRowMenu;
        private int _checkpointRow;
        private int CheckpointRowCount => _checkpointMenu == CheckpointMenu.SaveBeforeAscend ? 3 : 2;
        private int CheckpointRow => _checkpointRowMenu == _checkpointMenu ? _checkpointRow :
            _checkpointMenu == CheckpointMenu.SaveBeforeAscend ? 1 : 0;

        private void SetCheckpointRow(int row)
        {
            _checkpointRowMenu = _checkpointMenu;
            _checkpointRow = row;
        }

        private void ChooseCheckpointRow(int row)
        {
            var menu = _checkpointMenu;
            _checkpointRowMenu = CheckpointMenu.Closed;
            if (row == CheckpointRowCount - 1) { CancelCheckpointMenu(); return; }
            switch (menu)
            {
                case CheckpointMenu.Ascend: PlayRetailSound(RetailSfx.Confirm); _checkpointMenu = CheckpointMenu.SaveBeforeAscend; break;
                case CheckpointMenu.SaveBeforeAscend when row == 0: PlayRetailSound(RetailSfx.Confirm); OpenSaveSlots(true); break;
                case CheckpointMenu.SaveBeforeAscend: AscendFromElevator(); break;
                case CheckpointMenu.Overwrite: PlayRetailSound(RetailSfx.Confirm); WriteCheckpoint(_checkpointSelection); break;
            }
        }

        private void OpenSaveSlots(bool elevator)
        {
            _saveAtElevator = elevator;
            _checkpointSelection = 0;
            RefreshCheckpointSlots();
            _checkpointMenu = CheckpointMenu.SaveSlots;
        }

        private void CancelCheckpointMenu()
        {
            PlayRetailSound(RetailSfx.Cancel);
            switch (_checkpointMenu)
            {
                case CheckpointMenu.Overwrite: _checkpointMenu = CheckpointMenu.SaveSlots; break;
                case CheckpointMenu.SaveSlots:
                    _checkpointSelection = 0;
                    _checkpointMenu = _saveAtElevator ? CheckpointMenu.SaveBeforeAscend : CheckpointMenu.Closed;
                    if (!_saveAtElevator) ReturnToWreathServices();
                    break;
                case CheckpointMenu.SaveBeforeAscend: _checkpointMenu = CheckpointMenu.Ascend; break;
                case CheckpointMenu.Ascend:
                    _elevatorDeclined = true;
                    _checkpointMenu = CheckpointMenu.Closed;
                    break;
                default: _checkpointMenu = CheckpointMenu.Closed; break;
            }
        }

        private void SelectCheckpoint(int slot)
        {
            PlayRetailSound(RetailSfx.Confirm);
            _checkpointSelection = slot;
            if (!SaveSystem.SlotHasData(slot)) WriteCheckpoint(slot);
            else _checkpointMenu = CheckpointMenu.Overwrite;
        }

        private static byte[] CaptureActor(ActorRecord actor)
        {
            var data = new byte[ActorRecord.Size + (actor.Weapon != null || actor.Shield != null ? 10 : 0)];
            for (int i = 0; i < ActorRecord.Size; i++) data[i] = actor.U8(i);
            if (data.Length > ActorRecord.Size)
            {
                int start = ActorRecord.Size;
                data[start] = 0xAD; data[start + 1] = 1;
                WriteGear(actor.Weapon, start + 2); WriteGear(actor.Shield, start + 6);
            }
            return data;
            void WriteGear(DungeonItemEntry item, int offset)
            {
                if (item == null) return;
                data[offset] = item.Subtype; data[offset + 1] = item.Kind;
                data[offset + 2] = unchecked((byte)item.Param); data[offset + 3] = item.Flags;
            }
        }

        private static bool ValidActorSnapshot(byte[] data) => data != null && (data.Length == ActorRecord.Size ||
            (data.Length == ActorRecord.Size + 10 && data[ActorRecord.Size] == 0xAD && data[ActorRecord.Size + 1] == 1));

        private static void RestoreActor(ActorRecord actor, byte[] data)
        {
            if (!ValidActorSnapshot(data)) return;
            for (int i = 0; i < ActorRecord.Size; i++) actor.SetRaw(i, data[i]);
            actor.Weapon = data.Length > ActorRecord.Size ? ReadGear(ActorRecord.Size + 2) : null;
            actor.Shield = data.Length > ActorRecord.Size ? ReadGear(ActorRecord.Size + 6) : null;
            ClampPermanentAttributes(actor);
            AddGuestTraits(actor);
            DungeonItemEntry ReadGear(int offset) => data[offset] == 0 ? null : new DungeonItemEntry(
                Inventory.CurrentSubtype(data[offset + 1], data[offset]), data[offset + 1], unchecked((sbyte)data[offset + 2]), data[offset + 3]);
        }

        private void WriteCheckpoint(int slot)
        {
            var carried = _saveAtElevator ? _runInventory : _townInventory;
            if (carried == null) return;
            if (_carriedItem != null)
            {
                _checkpointMenu = CheckpointMenu.Closed;
                _message = T("Put down what you are holding before saving.", "Coloque no chão o que está segurando antes de salvar.");
                return;
            }
            var parked = _parkedFamiliarActor != null;
            RecordPlayTime();
            int saveCount = TownSaveVariables.GetInt(ManualSaveCountKey);
            TownSaveVariables.SetInt(ManualSaveCountKey, saveCount < int.MaxValue ? saveCount + 1 : saveCount);
            SaveBagRoster(includeTemporary: _saveAtElevator);
            SaveSystem.WriteSlot(slot, new SaveSystem.Checkpoint
            {
                gold = _gold, townLevel = _townLevel,
                familiar = _familiarDefinition ? _familiarDefinition.DisplayName : string.Empty,
                familiarSpecies = _hatchedSpecies,
                familiarDefeated = _saveAtElevator && _familiarDefeated,
                familiarInBag = _saveAtElevator && _familiarInBag,
                blueCollarRosterSlot = _saveAtElevator && _blueCollarFamiliar != null
                    ? _bagFamiliars.IndexOf(_blueCollarFamiliar) + 1 : 0,
                primaryFamiliarOrder = _saveAtElevator ? CaptureFamiliarOrder(_familiarActor) : default,
                reserveFamiliarOrders = _saveAtElevator
                    ? _bagFamiliars.ConvertAll(familiar => CaptureFamiliarOrder(familiar.Actor)).ToArray() : null,
                towerHatchedNickname = parked ? _towerHatchedNickname : null,
                actor = _saveAtElevator ? CaptureActor(_playerActor) : null,
                familiarActor = CaptureActor(_familiarActor),
                parkedActor = parked ? CaptureActor(_parkedFamiliarActor) : null,
                parkedFamiliar = parked && _parkedFamiliarDefinition ? _parkedFamiliarDefinition.DisplayName : string.Empty,
                parkedSpecies = _parkedFamiliarSpecies,
                carried = carried.SaveDungeonItems(), stored = _townStorage.SaveDungeonItems(),
                potions = _potionItem ? carried.GetCount(_potionItem) : 0,
                storedPotions = _potionItem ? _townStorage.GetCount(_potionItem) : 0,
                town = TownSaveVariables.Capture(),
                floor = _saveAtElevator ? NextElevatorFloor : 0,
                rng = _saveAtElevator ? unchecked((int)_towerRun.Rng.Seed) : 0,
                loot = _saveAtElevator ? _towerRun.RunLoot : 0,
                turns = _saveAtElevator ? _completedTowerTurns : 0,
                windCrystalCharge = _saveAtElevator ? WindCrystalChargeRemaining : 0,
                seedTowerSeconds = _saveAtElevator ? _seedTowerSeconds : 0f,
                generated = _useGeneratedTowerFloors, starterJoined = _saveAtElevator && _starterJoinedThisRun
            });
            if (_saveAtElevator) AscendFromElevator();
            else _checkpointMenu = CheckpointMenu.Closed;
            _message = T($"Saved in slot {slot + 1}.", $"Jogo salvo no espaço {slot + 1}.");
            // Success chime on every completed save (new slot or overwrite). No save sound was found in the
            // decomp's memory-card code; 0x702 is the retail success jingle used for records and prizes.
            PlayRetailSound(RetailSfx.Restore);
            if (!_saveAtElevator) ReturnToWreathServices();
        }

        private ActorDefinition RestoreCheckpointFamiliar(string name, int species, byte[] data)
        {
            if (species > 0 && EquipHatchedFamiliar(species, 1))
            {
                RestoreActor(_familiarActor, data);
                return _familiarDefinition;
            }
            RestoreActor(_familiarActor, data);
            if (_kewneDefinition && name == _kewneDefinition.DisplayName) return _kewneDefinition;
            return _creatureDefinition && name == _creatureDefinition.DisplayName ? _creatureDefinition : null;
        }

        private IEnumerator LoadCheckpoint(SaveSystem.Checkpoint data)
        {
            _checkpointMenu = CheckpointMenu.Closed;
            _changingInterior = true;
            if (data.floor > 0)
            {
                yield return WebDeferredResources.LoadPack(WebDeferredResources.Tower);
                if (!WebDeferredResources.Ready(WebDeferredResources.Tower))
                {
                    _changingInterior = false;
                    _webPackFailed = true;
                    if (!_player) ShowTitle(skipOpening: true);
                    yield break;
                }
            }
            var interior = _interior ? _interior.gameObject.scene : default;
            _interior = null;
            if (interior.IsValid() && interior.isLoaded && interior != gameObject.scene)
                yield return SceneManager.UnloadSceneAsync(interior);
            ResetWindCrystalCharge();
            _thrownEggs.Clear();
            _mpProtection.Clear();
            _doubleMpCost.Clear();
            _unsavedPlaySeconds = 0f;
            TownSaveVariables.Restore(data.town);
            LoadBagRoster();
            _blueCollarFamiliar = data.blueCollarRosterSlot > 0 && data.blueCollarRosterSlot <= _bagFamiliars.Count
                ? _bagFamiliars[data.blueCollarRosterSlot - 1] : null;
            _gold = data.gold; _townLevel = data.townLevel;
            var discarded = new Inventory();
            _townInventory.TransferTo(discarded);
            _townStorage.TransferTo(discarded);
            _townInventory.RestoreDungeonItems(data.carried);
            _townStorage.RestoreDungeonItems(data.stored);
            if (!_potionItem) _potionItem = CreatePotionDefinition();
            _townInventory.AddItem(_potionItem, data.potions);
            _townStorage.AddItem(_potionItem, data.storedPotions);
            _tutorialRun = false;
            _starterJoinedThisRun = data.starterJoined;
            _tutorialDialogue = 0;
            _parkedFamiliarActor = null;
            _towerHatchedNickname = data.towerHatchedNickname ?? "";
            _familiarInBag = data.familiarInBag;
            if (ValidActorSnapshot(data.parkedActor))
            {
                _familiarActor = new ActorRecord();
                _parkedFamiliarDefinition = RestoreCheckpointFamiliar(data.parkedFamiliar, data.parkedSpecies, data.parkedActor);
                _parkedFamiliarActor = _familiarActor;
                _parkedFamiliarSpecies = data.parkedSpecies;
                ExposeParkedFamiliar();
            }
            _familiarActor = new ActorRecord();
            _hatchedSpecies = data.familiarSpecies;
            _familiarDefinition = RestoreCheckpointFamiliar(data.familiar, data.familiarSpecies, data.familiarActor);
            _familiarHealth = _familiarActor.Hp;
            if (data.floor == 0) ReadChosenAi(_familiarActor, TownSaveVariables.GetString("traveling_familiar_record"));
            ReadEntryCollars();
            if (data.floor == 0)
            {
                EnterTown();
                StartFirstFloorPreload();
                PersistTownProgress();
            }
            else
            {
                _area = Area.Tower;
                TurnSystem.SetMode(TurnSystem.Mode.TurnBased);
                _useGeneratedTowerFloors = data.generated;
                _floor = data.floor;
                BeginManagedTowerRun();
                RestoreFamiliarOrder(_familiarActor, data.primaryFamiliarOrder);
                if (data.reserveFamiliarOrders != null)
                    for (int i = 0; i < Mathf.Min(_bagFamiliars.Count, data.reserveFamiliarOrders.Length); i++)
                        RestoreFamiliarOrder(_bagFamiliars[i].Actor, data.reserveFamiliarOrders[i]);
                _towerRun.Rng.Seed = unchecked((uint)data.rng);
                _towerRun.AddLoot(data.loot);
                _runLoot = data.loot;
                _completedTowerTurns = data.turns;
                RestoreWindCrystalCharge(data.windCrystalCharge);
                ResetSeedClock(data.seedTowerSeconds);
                RestoreActor(_playerActor, data.actor);
                _health = _playerActor.Hp;
                _towerRun.SetHealth(_health);
                _familiarDefeated = data.familiarDefeated;
                BuildTowerFloor();
                TownEventBus.Publish(TownEventBus.EventId.PlayerEnteredTower);
            }
            _changingInterior = false;
            _message = string.Empty;
            if (_area == Area.Town && BeldoHomecomingPending) StartBeldoHomecoming();
        }

        private void AscendFromElevator()
        {
            _checkpointMenu = CheckpointMenu.Closed;
            bool secondTower = _ascendToSecondTower && OnSecondTowerElevator && SecondTowerElevatorUnsealed;
            if (_elevatorAscending || !_player || _turnBusy || ItemImmobilized(_playerActor) || RefuseCapturedExit() ||
                _towerRun?.CurrentState != TowerRunManager.State.InTower ||
                (_playerCell != _stairCell && !secondTower) || (!secondTower && (!CanAscendFromFloor || BossLocksElevator)))
            {
                _ascendToSecondTower = false;
                return;
            }
            if (secondTower) _elevatorPlatform = _secondTowerElevator;
            else _ascendToSecondTower = false;
            BeginElevatorAscent();
        }

        private void CompleteElevatorAscent()
        {
            if (InSecondTower && AtSecondTowerTop)
            {
                _message = T("The elevator leaves the tower behind. You are back in town.",
                    "O elevador deixa a torre para trás. Você está de volta à cidade.");
                ReturnToTown(true);
                return;
            }
            AdvanceTowerFloorForElevator();
            _floor = _towerRun.Floor;
            BuildTowerFloor();
            _towerRun.CompleteFloorTransition();
            _message = T($"You reach {TowerFloorLabel(_floor)}.", $"Você chega ao {TowerFloorLabel(_floor)}.");
            AddBossFloorHint();
            AddKewneFloorHint();
            AddFallenKewneHint();
            TryPlayTowerTopMovie();
        }

        private void DrawCheckpointMenu(float width, float height)
        {
            if (_checkpointMenu == CheckpointMenu.Closed) return;
            if (DrawSecondTowerExitMenu(width, height)) return;
            if (_checkpointMenu == CheckpointMenu.SaveSlots)
            {
                DrawSaveSlotList(width, height, T("Save game", "Salvar jogo"),
                    _checkpointSlots, _checkpointSelection, false, SelectCheckpoint, CancelCheckpointMenu,
                    openTransfer: () => { PlayRetailSound(RetailSfx.Confirm); OpenTransfer(); });
                return;
            }
            string question = _checkpointMenu switch
            {
                CheckpointMenu.Ascend => T("Do you want to go up?", "Quer subir?"),
                CheckpointMenu.SaveBeforeAscend => T("Save before going up?", "Quer salvar antes de subir?"),
                _ => T("Overwrite this saved game?", "Quer substituir este jogo salvo?"),
            };
            bool elevator = _checkpointMenu is CheckpointMenu.Ascend or CheckpointMenu.SaveBeforeAscend;
            float panelWidth = Mathf.Min(width - 24f, elevator ? 640f : 500f);
            float buttonHeight = elevator ? 46f : 38f;
            float contentWidth = panelWidth - WindowDesignSystem.Padding * 2f;
            _checkpointQuestionStyle ??= new GUIStyle(_bodyStyle)
                { wordWrap = true, alignment = TextAnchor.MiddleCenter };
            _checkpointQuestionContent ??= new GUIContent();
            _checkpointQuestionContent.text = question;
            float questionHeight = Mathf.Max(38f, _checkpointQuestionStyle.CalcHeight(_checkpointQuestionContent, contentWidth) + 8f);
            int buttonCount = _checkpointMenu == CheckpointMenu.SaveBeforeAscend ? 3 : 2;
            float panelHeight = Mathf.Min(height - 24f,
                WindowDesignSystem.Padding * 2f + WindowDesignSystem.Footer + questionHeight + 10f + buttonCount * buttonHeight + (buttonCount - 1) * 8f);
            var rect = new Rect((width - panelWidth) * 0.5f, (height - panelHeight) * 0.5f,
                panelWidth, panelHeight);
            DrawDialogueFrame(rect, pageCorner: false);
            // HUD controls in place of a GUILayout area (its clip kept the text stretched/blurry).
            var content = WindowDesignSystem.Content(rect, footer: true);
            var row = new Rect(content.x, content.y, content.width, questionHeight);
            DrawInventoryText(row, question, _checkpointQuestionStyle);
            row.y += row.height + 10f;
            row.height = buttonHeight;
            int drawn = 0;
            // The confirm button's name (E, Cross, A...) is shown on the selected row only.
            bool Button(string label)
            {
                bool selected = drawn == CheckpointRow;
                if (selected) label = WithInteractHint(label, label);
                bool clicked = HudFormButton(row, label, selected, confirmSound: false);
                if (clicked) ChooseCheckpointRow(drawn);
                drawn++;
                row.y += row.height + 8f;
                return clicked;
            }
            switch (_checkpointMenu)
            {
                case CheckpointMenu.Ascend:
                    if (Button(T("Yes", "Sim")) || Button(T("No", "Não"))) return;
                    break;
                case CheckpointMenu.SaveBeforeAscend:
                    string save = CheckpointRow == 0 ? T("Save", "Salvar")
                        : T($"Save [{BindingLabel(_attackAction)}]", $"Salvar [{BindingLabel(_attackAction)}]");
                    if (Button(save) || Button(T("Go up without saving", "Subir sem salvar")) || Button(T("Back", "Voltar"))) return;
                    break;
                case CheckpointMenu.Overwrite:
                    if (Button(T("Overwrite", "Substituir")) || Button(T("Back", "Voltar"))) return;
                    break;
            }
        }
    }
}
