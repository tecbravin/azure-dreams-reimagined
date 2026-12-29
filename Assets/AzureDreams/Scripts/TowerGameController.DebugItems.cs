using System.Collections.Generic;
using System.Globalization;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const float DebugItemRowHeight = 26f;
        private readonly List<(byte kind, byte id, string label)> _debugItems = new();
        private bool _debugItemPickerOpen, _debugItemPlacementFailed;
        private int _debugItemSelection;
        private Vector2 _debugItemScroll;
        private static readonly TowerTrapEffect[] DebugTrapEffects =
            (TowerTrapEffect[])System.Enum.GetValues(typeof(TowerTrapEffect));
        private bool _debugTrapPickerOpen, _debugTrapPlacementFailed;
        private int _debugTrapSelection;
        private Vector2 _debugTrapScroll;
        private readonly List<(MonsterSpecies species, string label)> _debugMonsters = new();
        private bool _debugMonsterPickerOpen;
        private int _debugMonsterSelection;
        private Vector2 _debugMonsterScroll;
        private string _debugMonsterLevel = "1", _debugMonsterFeedback;

        private bool TryOpenDebugMonsterPicker()
        {
            if (DebugKeyboard?.numpad4Key.wasPressedThisFrame != true || _area != Area.Tower ||
                !_player || _turnBusy || _inventoryOpen || _inventoryMenu != InventoryMenu.Closed ||
                _towerRun?.CurrentState != TowerRunManager.State.InTower) return false;
            _debugMonsters.Clear();
            var species = GetEggCatalog()?.species;
            if (species != null)
                foreach (var entry in species)
                    _debugMonsters.Add(((MonsterSpecies)entry.id, entry.name));
            if (!_debugMonsters.Exists(entry => entry.species == BeldoBossSpecies))
                _debugMonsters.Add((BeldoBossSpecies, "Beldo"));
            _debugMonsters.Sort((a, b) => string.Compare(a.label, b.label, System.StringComparison.OrdinalIgnoreCase));
            _debugMonsterSelection = 0;
            _debugMonsterScroll = Vector2.zero;
            _debugMonsterLevel = "1";
            _debugMonsterFeedback = null;
            _debugMonsterPickerOpen = true;
            return true;
        }

        private void HandleDebugMonsterPickerInput()
        {
            var keyboard = Keyboard.current;
            // Num 4 also enters a digit in the level field; close with Cancel or the button.
            if (_area != Area.Tower || _cancel?.WasPressedThisFrame() == true)
            {
                _debugMonsterPickerOpen = false;
                return;
            }
            int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
            if (step != 0)
            {
                _debugMonsterSelection = Mathf.Clamp(_debugMonsterSelection + step, 0, _debugMonsters.Count - 1);
                float top = _debugMonsterSelection * DebugItemRowHeight;
                _debugMonsterScroll.y = Mathf.Clamp(_debugMonsterScroll.y,
                    top - DebugMonsterListHeight + DebugItemRowHeight, top);
            }
            if (keyboard?.enterKey.wasPressedThisFrame == true || keyboard?.numpadEnterKey.wasPressedThisFrame == true)
                SpawnDebugMonster();
        }

        private static float DebugMonsterListHeight => Mathf.Max(78f, DebugItemViewportHeight - 64f);

        private void DrawDebugMonsterPicker(float width, float height)
        {
            float listHeight = DebugMonsterListHeight;
            var panel = new Rect((width - 424f) * .5f, (height - listHeight - 128f) * .5f, 424f, listHeight + 128f);
            DrawHudPanel(panel);
            CrispLabel(new Rect(panel.x + 12f, panel.y + 6f, 310f, 24f), T("Spawn monster [Num 4]", "Gerar monstro [Num 4]"));
            if (CrispButton(new Rect(panel.xMax - 90f, panel.y + 6f, 78f, 24f), T("Close", "Fechar")))
                _debugMonsterPickerOpen = false;
            var viewport = new Rect(panel.x + 12f, panel.y + 34f, panel.width - 24f, listHeight);
            BeginHudForm(viewport, _debugMonsterScroll.y, _debugMonsters.Count * DebugItemRowHeight);
            for (int i = 0; i < _debugMonsters.Count; i++)
            {
                if (!HudFormRow(DebugItemRowHeight, out var row, gap: 0f)) continue;
                row.height -= 2f;
                if (PickerRow(row, PickerList.Monster, i, (i == _debugMonsterSelection ? "> " : "") + _debugMonsters[i].label))
                    _debugMonsterSelection = i;
            }
            _debugMonsterScroll.y = EndHudForm(out _, DebugItemRowHeight);
            float y = viewport.yMax + 6f;
            CrispLabel(new Rect(panel.x + 12f, y, 140f, 26f), T("Level (1–99):", "Nível (1–99):"));
            string draft = GUI.TextField(new Rect(panel.x + 154f, y, 60f, 26f), _debugMonsterLevel, 2);
            // Reject non-digits while allowing an empty field during editing.
            if (draft != _debugMonsterLevel && (draft.Length == 0 ||
                (draft[0] >= '0' && draft[0] <= '9' && (draft.Length == 1 || (draft[1] >= '0' && draft[1] <= '9')))))
            {
                _debugMonsterLevel = draft;
                _debugMonsterFeedback = null;
            }
            if (CrispButton(new Rect(panel.x + 226f, y, 186f, 26f), T("Spawn / Enter", "Gerar / Enter"))) SpawnDebugMonster();
            CrispLabel(new Rect(panel.x + 12f, y + 30f, panel.width - 24f, 48f), _debugMonsterFeedback ??
                T("Choose a monster and type its level.", "Escolha o monstro e digite o nível."));
        }

        private bool DebugMonsterCellOpen(Vector2Int cell) => InsideMap(cell) && !_walls.Contains(cell) &&
            !_npcCells.Contains(cell) && (_towerFloorLayout == null || _towerFloorLayout.IsWalkable(cell.x, cell.y)) &&
            !BellCellOccupied(cell) && (!_beldoVision || cell != _beldoVisionCell);

        private bool TryFindDebugMonsterCell(out Vector2Int destination)
        {
            var visited = new HashSet<Vector2Int> { _playerCell };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(_playerCell);
            while (queue.Count > 0)
            {
                var origin = queue.Dequeue();
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    if (x == 0 && y == 0) continue;
                    var cell = origin + new Vector2Int(x, y);
                    if (visited.Contains(cell) || !DebugMonsterCellOpen(cell)) continue;
                    if (x != 0 && y != 0 && (!DebugMonsterCellOpen(origin + new Vector2Int(x, 0)) ||
                        !DebugMonsterCellOpen(origin + new Vector2Int(0, y)))) continue;
                    visited.Add(cell);
                    if (cell != _stairCell && (_towerFloorLayout == null || cell != _towerFloorLayout.StairsDownCell) &&
                        !_itemMarkers.ContainsKey(cell) && _towerItemTraps?.GetItemAt(cell) == null &&
                        TrapAt(cell) == null && !IsSacredTile(cell))
                    {
                        destination = cell;
                        return true;
                    }
                    queue.Enqueue(cell);
                }
            }
            destination = default;
            return false;
        }

        private void SpawnDebugMonster()
        {
            if (_area != Area.Tower || !_player || (uint)_debugMonsterSelection >= (uint)_debugMonsters.Count) return;
            if (!int.TryParse(_debugMonsterLevel, out int level) || level < 1 || level > MaximumActorLevel)
            {
                _debugMonsterFeedback = T("Enter a level from 1 to 99.", "Digite um nível de 1 a 99.");
                return;
            }
            if (!TryFindDebugMonsterCell(out var cell))
            {
                _debugMonsterFeedback = T("No reachable empty tile is available.", "Não há um espaço vazio acessível disponível.");
                return;
            }
            SpawnManagedCreature(cell, _debugMonsters[_debugMonsterSelection].species, levelOverride: level, allowSpawnSleep: false);
            _debugMonsterPickerOpen = false;
            UpdateMinimap();
        }

        private bool TryOpenDebugTrapPicker()
        {
            if (_area != Area.Tower || !_player || _turnBusy || _inventoryOpen ||
                _inventoryMenu != InventoryMenu.Closed ||
                _towerRun?.CurrentState != TowerRunManager.State.InTower ||
                DebugKeyboard?.numpad2Key.wasPressedThisFrame != true) return false;
            _debugTrapSelection = 0;
            _debugTrapScroll = Vector2.zero;
            _debugTrapPlacementFailed = false;
            _debugTrapPickerOpen = true;
            return true;
        }

        private void HandleDebugTrapPickerInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard?.numpad2Key.wasPressedThisFrame == true || _cancel?.WasPressedThisFrame() == true)
            {
                _debugTrapPickerOpen = false;
                return;
            }
            int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
            if (step != 0)
            {
                _debugTrapSelection = Mathf.Clamp(_debugTrapSelection + step, 0, DebugTrapEffects.Length - 1);
                float top = _debugTrapSelection * DebugItemRowHeight;
                _debugTrapScroll.y = Mathf.Clamp(_debugTrapScroll.y, top - DebugItemViewportHeight + DebugItemRowHeight, top);
            }
            if (_interact?.WasPressedThisFrame() == true || keyboard?.enterKey.wasPressedThisFrame == true ||
                keyboard?.numpadEnterKey.wasPressedThisFrame == true)
                SpawnDebugTrap(_debugTrapSelection);
        }

        private void DrawDebugTrapPicker(float width, float height)
        {
            float panelWidth = Mathf.Min(424f, width - 20f);
            float listHeight = DebugItemViewportHeight;
            var panel = new Rect((width - panelWidth) * .5f, (height - listHeight - 72f) * .5f, panelWidth, listHeight + 72f);
            DrawHudPanel(panel);
            CrispLabel(new Rect(panel.x + 12f, panel.y + 6f, panel.width - 106f, 24f),
                T("Spawn inactive trap [Num 2]", "Gerar armadilha desativada [Num 2]"));
            if (CrispButton(new Rect(panel.xMax - 90f, panel.y + 6f, 78f, 24f), T("Close", "Fechar")))
                _debugTrapPickerOpen = false;
            var viewport = new Rect(panel.x + 12f, panel.y + 34f, panel.width - 24f, listHeight);
            // Own row list instead of GUI.BeginScrollView, so the labels stay crisp (HudForm.cs).
            BeginHudForm(viewport, _debugTrapScroll.y, DebugTrapEffects.Length * DebugItemRowHeight);
            int clicked = -1;
            for (int i = 0; i < DebugTrapEffects.Length; i++)
            {
                if (!HudFormRow(DebugItemRowHeight, out var row, gap: 0f)) continue;
                row.height -= 2f;
                if (PickerRow(row, PickerList.Trap, i, (i == _debugTrapSelection ? "> " : "") + TrapDisplayName(DebugTrapEffects[i]))) clicked = i;
            }
            _debugTrapScroll.y = EndHudForm(out _, DebugItemRowHeight);
            CrispLabel(new Rect(panel.x + 12f, viewport.yMax + 4f, panel.width - 24f, 26f),
                _debugTrapPlacementFailed ? T("Cannot place a trap here.", "Não é possível colocar uma armadilha aqui.") :
                T("Click a trap or use the arrows and Enter.", "Clique em uma armadilha ou use as setas e Enter."));
            if (clicked >= 0) SpawnDebugTrap(clicked);
        }

        private void SpawnDebugTrap(int index)
        {
            if (_area != Area.Tower || !_player || (uint)index >= (uint)DebugTrapEffects.Length) return;
            Vector2Int cell = _playerCell;
            var effect = DebugTrapEffects[index];
            if (_towerItemTraps != null)
            {
                if (!_towerItemTraps.PlaceDebugDisarmedTrap(cell, effect)) { _debugTrapPlacementFailed = true; return; }
            }
            else
            {
                var trap = new TowerTrapState { Effect = effect };
                trap.Reveal();
                trap.Disarm(out _);
                _demoTraps[cell] = trap;
            }
            if (_trapMarkers.TryGetValue(cell, out var marker))
            {
                _trapVisuals.Remove(cell);
                _trapMarkers.Remove(cell);
                if (marker) RemoveGenerated(marker);
            }
            _sprungGoUpTraps.Remove(cell);
            CreateTrapMarker(cell);
            _debugTrapPickerOpen = false;
        }

        private bool TryOpenDebugItemPicker()
        {
            if (DebugKeyboard?.numpad0Key.wasPressedThisFrame != true || !_player) return false;
            if (_area == Area.Town && (_townDoorOpening || _townJumpHeight > 0f || _townJumpVelocity != 0f ||
                _activeTownNpc || _townObjectDialogueOpen ||
                (_townFlow && _townFlow.State.Current != TownGameState.State.TownIdle))) return false;

            _debugItems.Clear();
            foreach (var entry in InventoryText.Entries)
                _debugItems.Add(((byte)entry.kind, (byte)entry.id, T(entry.en, entry.ptBr)));
            var species = GetEggCatalog()?.species;
            if (species != null)
                foreach (var entry in species)
                    if (HasOwnEgg(entry.id)) _debugItems.Add((MonsterEgg.Kind, (byte)entry.id, T($"{entry.name} Egg", $"Ovo de {entry.name}")));

            if (_debugItems.Count == 0)
            {
                Debug.LogError("Debug item catalogs could not be loaded from Resources/Town/Retail.");
                return false;
            }

            var compare = CultureInfo.GetCultureInfo(GameLanguage.CurrentCode).CompareInfo;
            _debugItems.Sort((a, b) =>
            {
                int byName = compare.Compare(a.label, b.label, CompareOptions.IgnoreCase);
                return byName != 0 ? byName : (a.kind * 256 + a.id).CompareTo(b.kind * 256 + b.id);
            });
            _debugItemScroll = Vector2.zero;
            _debugItemSelection = 0;
            _debugItemPlacementFailed = false;
            _debugItemPickerOpen = true;
            return true;
        }

        private void HandleDebugItemPickerInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard?.numpad0Key.wasPressedThisFrame == true || _cancel?.WasPressedThisFrame() == true)
            {
                _debugItemPickerOpen = false;
                return;
            }
            if (keyboard == null || _debugItems.Count == 0) return;
            int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
            if (step != 0)
            {
                _debugItemSelection = Mathf.Clamp(_debugItemSelection + step, 0, _debugItems.Count - 1);
                float top = _debugItemSelection * DebugItemRowHeight;
                _debugItemScroll.y = Mathf.Clamp(_debugItemScroll.y, top - DebugItemViewportHeight + DebugItemRowHeight, top);
            }
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                SpawnDebugItem(_debugItemSelection);
        }

        private static float DebugItemViewportHeight
        {
            get
            {
                float scale = Mathf.Max(0.5f, Mathf.Min(Screen.width / 640f, Screen.height / 480f));
                return Mathf.Min(360f, Screen.height / scale - 92f);
            }
        }

        private void DrawDebugItemPicker(float width, float height)
        {
            float panelWidth = Mathf.Min(424f, width - 20f);
            float listHeight = DebugItemViewportHeight;
            float panelHeight = listHeight + 72f;
            var panel = new Rect((width - panelWidth) * 0.5f, (height - panelHeight) * 0.5f, panelWidth, panelHeight);
            DrawHudPanel(panel);
            CrispLabel(new Rect(panel.x + 12f, panel.y + 6f, panel.width - 106f, 24f),
                T("Spawn item [Numpad 0]", "Gerar item [Num 0]"));
            if (CrispButton(new Rect(panel.xMax - 90f, panel.y + 6f, 78f, 24f), T("Close", "Fechar")))
                _debugItemPickerOpen = false;
            var viewport = new Rect(panel.x + 12f, panel.y + 34f, panel.width - 24f, listHeight);
            // Own row list instead of GUI.BeginScrollView, so the labels stay crisp (HudForm.cs).
            // Only the rows around the viewport are visited; the rest are skipped in one step.
            BeginHudForm(viewport, _debugItemScroll.y, _debugItems.Count * DebugItemRowHeight);
            int clicked = -1;
            int first = Mathf.Clamp(Mathf.FloorToInt(_debugItemScroll.y / DebugItemRowHeight), 0, _debugItems.Count);
            int last = Mathf.Min(_debugItems.Count, first + Mathf.CeilToInt(listHeight / DebugItemRowHeight) + 1);
            HudFormSkip(first * DebugItemRowHeight);
            for (int i = first; i < last; i++)
            {
                if (!HudFormRow(DebugItemRowHeight, out var row, gap: 0f)) continue;
                row.height -= 2f;
                var item = _debugItems[i];
                string prefix = i == _debugItemSelection ? "> " : "";
                if (PickerRow(row, PickerList.Item, i, $"{prefix}{item.label}  [{item.kind:X2}:{item.id:X2}]")) clicked = i;
            }
            HudFormSkip((_debugItems.Count - last) * DebugItemRowHeight);
            _debugItemScroll.y = EndHudForm(out _, DebugItemRowHeight);

            CrispLabel(new Rect(panel.x + 12f, viewport.yMax + 4f, panel.width - 24f, 26f),
                _debugItemPlacementFailed
                    ? T("No reachable free tile is available for this item.", "Não há um piso livre acessível para este item.")
                    : T("Click an item or use the arrow keys and Enter.", "Clique em um item ou use as setas e Enter."));
            if (clicked >= 0) SpawnDebugItem(clicked);
        }

        private void SpawnDebugItem(int index)
        {
            var (kind, id, _) = _debugItems[index];
            var item = kind == MonsterEgg.Kind
                ? MonsterEgg.Create(id, identified: true)
                : ItemSystem.CreateFloorItem(id, kind, kind == ItemSystem.Kind.Ball ? (sbyte)5 : (sbyte)0);
            if (_area == Area.Tower && kind is ItemSystem.Kind.Sword or ItemSystem.Kind.Shield or ItemSystem.Kind.Wand)
                item = TowerItemTrapManager.CreateTowerEquipment(kind, id, Random.Range(0, 1024));
            else if (kind == ItemSystem.Kind.Sword && id == DarkSword)
                item.Flags |= Inventory.CursedEquipmentFlag;

            // Reuse normal discard placement: a debug item must still be
            // creatable when Koh is standing on another dropped item.
            if (!TryFindDiscardCell(_playerCell, out var destination) || !PlaceInventoryItem(destination, item))
            {
                _debugItemPlacementFailed = true;
                return;
            }

            if (_area == Area.Tower && destination == _playerCell) _discardedUnderKoh = destination;
            _debugItemPickerOpen = false;
        }
    }
}
