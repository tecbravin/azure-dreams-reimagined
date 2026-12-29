using System.Collections;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Remake-only epilogue (the retail game has none): after "Betrayal is never forgiven", Kewne lies on floor 40
    /// with no MP on the following tower trips. A thrown herb or fruit restores him; he thanks Koh and joins the
    /// bag, or an empty monster hut slot when the bag is full.
    /// </summary>
    public sealed partial class TowerGameController
    {
        // The encoded record of the Kewne who left, so his level, stats and nickname come back with him.
        private const string DepartedKewneRecordKey = "tower.kewne_departed_record";
        // The expression Kewne wears in the forgiving answer of the finale.
        private const int KewneThanksPortrait = 10;

        private GameObject _fallenKewne;
        private ActorRecord _fallenKewneActor;
        private Vector2Int _fallenKewneCell;
        private bool _fallenKewneRevived;

        private bool KewneCanBeFound => TownSaveVariables.GetBool(BeldoClearedKey) && KewneDeparted;
        private bool FamiliarBagHasRoom => _runInventory != null &&
            _runInventory.TotalItems + FamiliarInventoryCount < Inventory.SlotCapacity;

        private static int FreeHutSlot()
        {
            int slot = ReadHutRoster().FindIndex(entry => entry == EmptyHutSlot);
            return slot < HutPads.Length ? slot : -1;
        }

        /// <summary>Called before the departing Kewne is erased. The starter Kewne wins over any other one.</summary>
        private void RememberDepartedKewne()
        {
            string record = null;
            bool starter = false;
            void Keep(ActorDefinition definition, string encoded)
            {
                if (record != null && (starter || definition != _kewneDefinition)) return;
                record = encoded;
                starter = definition == _kewneDefinition;
            }

            if (_familiarDefinition && IsKewneRecord(_familiarDefinition, _familiarActor))
                Keep(_familiarDefinition, EncodeTravelingFamiliar());
            foreach (var familiar in _bagFamiliars)
                if (!familiar.Temporary && IsKewneRecord(familiar.Definition, familiar.Actor))
                    Keep(familiar.Definition,
                        EncodeFamiliar(familiar.Definition, familiar.Species, familiar.Actor, familiar.Nickname));
            foreach (var slot in ReadHutRoster())
            {
                var definition = HutDefinition(slot);
                if (definition && (FamiliarSlotId(slot) == "kewne" ||
                    ReadHatchedSlot(slot) == (int)MonsterSpecies.KEWNE ||
                    IsKewneRecord(definition, ReadStoredFamiliarActor(slot, definition))))
                    Keep(definition, slot);
            }
            TownSaveVariables.SetString(DepartedKewneRecordKey, record ?? "");
        }

        private void ResetFallenKewne()
        {
            _fallenKewne = null;
            _fallenKewneActor = null;
            _fallenKewneRevived = false;
        }

        private void PlaceFallenKewne()
        {
            if (_floor != TowerFloorRules.BeldoFloor || !_kewnePrefab || !KewneCanBeFound) return;
            // Where Beldo stood, at the head of the arena.
            var home = _towerFloorLayout.Retail != null ? new Vector2Int(32, 24) : new Vector2Int(32, 22);
            if (!TryFindFallenKewneCell(home, out _fallenKewneCell)) return;
            _towerItemTraps.RemoveTrapAt(_fallenKewneCell);
            string record = TownSaveVariables.GetString(DepartedKewneRecordKey);
            var definition = string.IsNullOrEmpty(record) ? null : HutDefinition(record);
            var stored = definition ? ReadStoredFamiliarActor(record, definition) : null;
            const int species = (int)MonsterSpecies.KEWNE;
            _fallenKewne = SpawnActor(_kewnePrefab, _fallenKewneCell, "Fallen Kewne - 40F", species: species,
                palette: FamiliarPalette(species, stored));
            // A stand-in target for thrown items: it takes no turns and no damage.
            _fallenKewneActor = new ActorRecord { Species = species };
            if (_fallenKewne.TryGetComponent<KewneSpriteView>(out var view))
            {
                view.Face(Vector2.down);
                view.SetDowned(true);
            }
            AddNpcCell(_fallenKewneCell);
        }

        private bool TryFindFallenKewneCell(Vector2Int home, out Vector2Int cell)
        {
            for (int radius = 0; radius <= 6; radius++)
                for (int y = -radius; y <= radius; y++)
                    for (int x = -radius; x <= radius; x++)
                    {
                        cell = home + new Vector2Int(x, y);
                        if (InsideMap(cell) && _towerFloorLayout.IsWalkable(cell.x, cell.y) &&
                            cell != _playerCell && cell != _stairCell && _towerItemTraps.GetItemAt(cell) == null)
                            return true;
                    }
            cell = default;
            return false;
        }

        private void AddFallenKewneHint()
        {
            if (_fallenKewne && !_fallenKewneRevived)
                _message = T("Kewne lies on the floor, out of MP.", "Kewne está caído no chão, sem MP.");
        }

        /// <summary>
        /// A thrown herb or fruit reaches the fallen Kewne. His cell blocks every other throw like any resident's,
        /// so it is opened only while this path is traced. Returns false to let the normal throw run.
        /// </summary>
        private bool TryThrowAtFallenKewne(Vector2Int direction, out bool thrown)
        {
            thrown = false;
            if (!_fallenKewne || _fallenKewneRevived || _carriedItem == null ||
                _carriedItem.Kind is not (ItemKind.Herb or ItemKind.Fruit)) return false;
            if (!RemoveNpcCell(_fallenKewneCell)) return false;
            bool reaches = false;
            Vector3 end = CellPosition(_fallenKewneCell) -
                new Vector3(direction.x, 0f, direction.y).normalized * 0.33f;
            var previous = _playerCell;
            for (int distance = 1; distance <= PlayerThrowRange; distance++)
            {
                if (!PlayerThrowPassage(previous, direction)) break;
                var cell = previous + direction;
                if (cell == _fallenKewneCell)
                {
                    reaches = true;
                    break;
                }
                // A unit in front of him takes the hit instead.
                if (CreatureAt(cell) >= 0 || (_familiar && cell == _familiarCell) ||
                    (_blueCollarAlly?.View && _blueCollarAlly.Cell == cell) ||
                    _thrownEggs.Exists(ally => ally.View && ally.Turns > 0 && ally.Cell == cell)) break;
                previous = cell;
            }
            if (reaches)
            {
                if (!FamiliarBagHasRoom && FreeHutSlot() < 0)
                    _message = T("There is no room for Kewne in your bag or in the monster hut.",
                        "Não há espaço para o Kewne na bolsa nem na Monster Hut.");
                else
                    thrown = ThrowInventoryItem(_fallenKewneActor, _fallenKewneCell, _fallenKewneCell, end);
            }
            AddNpcCell(_fallenKewneCell);
            return reaches;
        }

        private void ReviveFallenKewne()
        {
            if (!_fallenKewne || _fallenKewneRevived) return;
            _fallenKewneRevived = true;
            if (_fallenKewne.TryGetComponent<KewneSpriteView>(out var view))
            {
                view.SetDowned(false);
                view.PresentStatus(false, false, false);
                view.Face(_playerCell - _fallenKewneCell);
            }
            PlayRetailSound(RetailSfx.Eat);
            SpawnFx(_fxMagic, CellPosition(_fallenKewneCell));
            _message = T("Kewne recovered his MP.", "Kewne recuperou o MP.");
        }

        /// <summary>Keeps him lying down and opens his thanks once the throwing turn has finished.</summary>
        private bool HandleFallenKewne()
        {
            if (!_fallenKewne) return false;
            if (!_fallenKewneRevived)
            {
                // Retail's own look for a monster out of MP: asleep on the floor and flashing blue.
                if (_fallenKewne.TryGetComponent<KewneSpriteView>(out var view)) view.PresentStatus(true, true, false);
                return false;
            }
            if (_turnBusy || _beldoScene != BeldoScene.None) return false;
            _message = "";
            StartBeldoScene(BeldoScene.Reunion, KewneReturnScript(_beldoGeneration));
            return true;
        }

        private IEnumerator KewneReturnScript(int scene)
        {
            yield return BeldoWait(15);
            yield return BeldoSay(scene, "Kewne", KewneFace(KewneThanksPortrait),
                "I knew you would come back! Thank you so much!", "Eu sabia que você ia voltar! Muito obrigado!");
            if (scene != _beldoGeneration) yield break;
            BeldoCloseWindow();
            BeldoEndScene();
            JoinReturnedKewne();
        }

        private void JoinReturnedKewne()
        {
            if (!_fallenKewne) return;
            int hutSlot = FamiliarBagHasRoom ? -1 : FreeHutSlot();
            if (!FamiliarBagHasRoom && hutSlot < 0) return;

            string record = TownSaveVariables.GetString(DepartedKewneRecordKey);
            var definition = string.IsNullOrEmpty(record) ? null : HutDefinition(record);
            int hatched = 0;
            string nickname = "";
            ActorRecord actor;
            if (definition)
            {
                actor = ReadStoredFamiliarActor(record, definition);
                hatched = ReadHatchedSlot(record);
                nickname = HutFamiliarNickname(record);
            }
            else
            {
                // Saves made before the record was kept: he returns as he first joined, at level 1.
                definition = _kewneDefinition;
                actor = new ActorRecord { Species = (byte)MonsterSpecies.KEWNE };
                if (TryGetLevelStats((int)MonsterSpecies.KEWNE, 1, out var stats)) ApplyFreshStats(actor, stats);
            }
            RestoreConditions(actor);
            RestoreTownFamiliarVitals(actor);

            if (hutSlot < 0)
            {
                _bagFamiliars.Add(new BagFamiliar
                    { Definition = definition, Species = hatched, Actor = actor, Nickname = nickname });
                _message = T("Kewne joined your bag.", "Kewne entrou na sua bolsa.");
            }
            else
            {
                var roster = ReadHutRoster();
                roster[hutSlot] = EncodeFamiliar(definition, hatched, actor, nickname);
                TownSaveVariables.SetString(HutRosterKey, string.Join("|", roster));
                _message = T("Your bag is full. Kewne went to the monster hut.",
                    "Sua bolsa está cheia. Kewne foi para a Monster Hut.");
            }

            TownRetailScriptFlags.CreatePersistent().ClearBit(KewneDepartedFlag);
            TownSaveVariables.SetString(DepartedKewneRecordKey, "");
            PlayRetailSound(RetailSfx.Summon);
            SpawnFx(_fxMagic, CellPosition(_fallenKewneCell));
            RemoveNpcCell(_fallenKewneCell);
            RemoveGenerated(_fallenKewne);
            ResetFallenKewne();
            RefreshInventoryCommands();
            PersistTownProgress();
        }
    }
}
