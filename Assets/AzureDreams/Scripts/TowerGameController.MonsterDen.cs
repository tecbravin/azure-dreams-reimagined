using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const float MonsterDenDropDuration = 0.55f;
        private const float MonsterDenDropInterval = 0.045f;
        private readonly List<(GameObject View, Vector3 Ground)> _monsterDenDrops = new();
        private Vector2Int? _monsterDenTrigger;
        private int _monsterDenRoom = -1;
        private int _monsterDenAttempts;
        private float _monsterDenElapsed;
        private bool MonsterDenPlaying => _monsterDenDrops.Count != 0;

        private static int MonsterDenAttempts(int roomArea, int bonus) => Mathf.Min((roomArea >> 2) + bonus, 28) + 1;

        private void PlanMonsterDen()
        {
            if (InTowerTutorial || _beldoVision || SeedSurvivalHall || !TowerFloorRules.AllowsRandomMonsters(_floor)) return;
            int seedRule = Seed[SeedOption.MonsterDen];
            if (seedRule == 1 || seedRule == 2 && RollSpawnRange(2) == 0) return;
            var retail = _towerFloorLayout.Retail;
            if (retail == null) return;
            // generate.c choose_random_region_feature: roll1/256 with the shared1/2/4 lock.
            // initialize_random_room_slot stores the trigger and the inclusive spawn counter.
            foreach (var den in retail.Dens)
            {
                int room = BellRoomAt(den.Cell);
                if (room < 0 || !InsideMap(den.Cell) || _walls.Contains(den.Cell)) continue;
                _monsterDenRoom = room;
                _monsterDenTrigger = den.Cell;
                _monsterDenAttempts = den.Size + 1;
                return;
            }
            if (seedRule == 4 && TryPlanSeedDen(out int extra, out var trigger, out int attempts))
            {
                _monsterDenRoom = extra;
                _monsterDenTrigger = trigger;
                _monsterDenAttempts = attempts;
            }
        }

        private List<Vector2Int> MonsterDenCells(int roomIndex)
        {
            var room = _towerFloorLayout.Dungeon.Rooms[roomIndex];
            var cells = new List<Vector2Int>();
            for (int y = room.Y; y < room.Y + room.Height; y++)
            for (int x = room.X; x < room.X + room.Width; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!InsideMap(cell) || _walls.Contains(cell) || _npcCells.Contains(cell) ||
                    cell == _stairCell || cell == _towerFloorLayout.StairsDownCell ||
                    BellCellOccupied(cell) || _itemMarkers.ContainsKey(cell) || TrapAt(cell) != null ||
                    IsSacredTile(cell)) continue;
                cells.Add(cell);
            }
            return cells;
        }

        private void TryStartMonsterDen()
        {
            // Runs in the last phase of the turn, where _playerFrom is already the tile Koh arrived on.
            if (_monsterDenTrigger != _playerCell || !EnteredTowerCell(_towerTurnPlayerFrom, _playerCell)) return;
            _monsterDenTrigger = null;

            StartMonsterDen(_monsterDenRoom, _monsterDenAttempts);
        }

        private bool TrySpawnDebugMonsterDen()
        {
            if (DebugKeyboard?.numpad3Key.wasPressedThisFrame != true ||
                _area != Area.Tower || !_player || _turnBusy || MonsterDenPlaying ||
                _inventoryOpen || _inventoryMenu != InventoryMenu.Closed ||
                _towerRun?.CurrentState != TowerRunManager.State.InTower ||
                InTowerTutorial || _beldoVision || !TowerFloorRules.AllowsRandomMonsters(_floor)) return false;

            int roomIndex = BellRoomAt(_playerCell);
            if (roomIndex < 0)
            {
                _message = T("Enter a room to spawn a Monster Den.", "Entre em uma sala para gerar um covil de monstros.");
                return true;
            }

            var room = _towerFloorLayout.Dungeon.Rooms[roomIndex];
            StartMonsterDen(roomIndex, MonsterDenAttempts(room.Width * room.Height, RollSpawnRange(8)));
            if (!MonsterDenPlaying)
                _message = T("No space for a Monster Den in this room.", "Não há espaço para um covil de monstros nesta sala.");
            return true;
        }

        private void StartMonsterDen(int roomIndex, int attempts)
        {
            var room = _towerFloorLayout.Dungeon.Rooms[roomIndex];
            // trap.c advance_monster_den_sequence: counter down through zero,16 random
            // coordinate attempts per monster. Failed placement loses that monster.
            for (int i = 0; i < attempts; i++)
            {
                var species = RollTowerSpecies();
                Vector2Int cell = default;
                bool found = false;
                for (int retry = 0; retry < 16; retry++)
                {
                    cell = new Vector2Int(room.X + RollSpawnRange(room.Width), room.Y + RollSpawnRange(room.Height));
                    if (!InsideMap(cell) || _walls.Contains(cell) || _npcCells.Contains(cell) ||
                        cell == _playerCell || (_familiar && cell == _familiarCell) || CreatureAt(cell) >= 0 || IsSacredTile(cell)) continue;
                    found = true;
                    break;
                }
                if (!found) continue;
                var view = SpawnManagedCreature(cell, species, allowSpawnSleep: false);
                var ground = view.transform.position;
                view.transform.position = ground + Vector3.up * 3.5f;
                _monsterDenDrops.Add((view, ground));
            }
            if (!MonsterDenPlaying) return;
            _monsterDenElapsed = 0f;
            _towerShakeStartedAt = Time.time;
            int combatLines = _combatMessageLines;
            _message = JoinTowerMessages(T("It's a Monster Den!", "É um covil de monstros!"),
                combatLines > 0 ? _message : null);
            if (combatLines > 0) _combatMessageLines = combatLines + 1;
        }

        private void TickMonsterDen(float deltaTime)
        {
            float previous = _monsterDenElapsed;
            _monsterDenElapsed += deltaTime;
            for (int i = 0; i < _monsterDenDrops.Count; i++)
            {
                var (view, ground) = _monsterDenDrops[i];
                if (!view) continue;
                float delay = i * MonsterDenDropInterval;
                float progress = Mathf.Clamp01((_monsterDenElapsed - delay) / MonsterDenDropDuration);
                view.transform.position = ground + Vector3.up * (3.5f * (1f - progress * progress));
                float landing = delay + MonsterDenDropDuration;
                if (previous < landing && _monsterDenElapsed >= landing) SpawnFx(_fxDust, ground);
            }

            if (_monsterDenElapsed >= MonsterDenDropDuration + (_monsterDenDrops.Count - 1) * MonsterDenDropInterval)
                _monsterDenDrops.Clear();
        }

        private void ResetMonsterDen()
        {
            _monsterDenTrigger = null;
            _monsterDenRoom = -1;
            _monsterDenAttempts = 0;
            _monsterDenElapsed = 0f;
            _monsterDenDrops.Clear();
        }
    }
}
