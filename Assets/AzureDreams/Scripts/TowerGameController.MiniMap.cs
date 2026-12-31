using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum MapView { Sidebar, Preview, Full }

        private const float MapHoldSeconds = 0.55f;
        private const float MapTransitionSeconds = 0.22f;

        [SerializeField] private string _mapBinding = "<Keyboard>/m";

        private InputAction _mapAction;
        private Texture2D _mapTexture;
        private bool _seeAllItems;
        private bool _seeMonsters;
        private bool _seeElevator;
        private bool _starMapRevealed;
        private readonly Plane[] _itemVisibilityPlanes = new Plane[6];
        private readonly Dictionary<Vector2Int, GameObject> _revealedMapItems = new();
        public void ActivateSeeAllLoupe() => _seeAllItems = true;

        private void DiscoverMinimapItems()
        {
            // The entrance camera orbits the whole first floor. Wait for gameplay framing
            // before permanently recording which items Koh has actually seen.
            if (_area != Area.Tower || KohIsBlind || _towerArrivalPlaying || (!_seeAllItems && !_gameCamera)) return;
            // Frustum tests for every unseen item: every 3rd frame is plenty for the minimap
            // (a ~0.05 s delay), and avoids GetComponentInChildren per item per frame.
            if (Time.frameCount % 3 != 0) return;
            var planes = !_seeAllItems ? Rendering.ActorVisualBudget.GetFrustumPlanes(_gameCamera, _itemVisibilityPlanes) : null;
            foreach (var pair in _itemMarkers)
                DiscoverItem(pair.Key, pair.Value);
            if (_hasLoot) DiscoverItem(_lootCell, _salvageMarker);

            void DiscoverItem(Vector2Int cell, GameObject view)
            {
                if (!view || !view.activeInHierarchy) return;
                if (_revealedMapItems.TryGetValue(cell, out var known) && known == view) return;
                if (!_seeAllItems)
                {
                    var itemBounds = new Bounds(view.transform.position + Vector3.up * 0.4f, Vector3.one);
                    if (!GeometryUtility.TestPlanesAABB(planes, itemBounds)) return;
                }
                _revealedMapItems[cell] = view;
            }
        }

        private void DrawVisibleMapItems(Rect map, float opacity)
        {
            var color = new Color(0.1f, 0.45f, 1f, opacity);
            foreach (var pair in _itemMarkers)
                if (IsKnown(pair.Key, pair.Value)) DrawMinimapMarker(map, pair.Key, color, MapMarkerShape.Circle);
            if (_hasLoot && IsKnown(_lootCell, _salvageMarker)) DrawMinimapMarker(map, _lootCell, color, MapMarkerShape.Circle);

            bool IsKnown(Vector2Int cell, GameObject view) => InMapWindow(cell) && view && view.activeInHierarchy &&
                (_seeAllItems || (_revealedMapItems.TryGetValue(cell, out var known) && known == view));
        }

        private readonly Plane[] _monsterVisibilityPlanes = new Plane[6];

        private Plane[] _activeMonsterVisibilityPlanes;

        private bool IsEnemyKnownOnMinimap(CreatureState enemy)
        {
            if (enemy.Health <= 0 || !enemy.View || !enemy.View.activeInHierarchy) return false;
            // Monster Loupe reveals live enemies throughout this floor, including off-screen rooms.
            if (_seeMonsters) return true;
            if (!_gameCamera || _towerArrivalPlaying || IsInvisible(enemy.Actor)) return false;
            if (!MinimapHasSight(enemy.Cell)) return false;
            // Use a cell-sized body volume: no renderer searches or allocations while drawing UI.
            var body = new Bounds(enemy.View.transform.position + Vector3.up * .5f, Vector3.one);
            return GeometryUtility.TestPlanesAABB(_activeMonsterVisibilityPlanes ?? _monsterVisibilityPlanes, body);
        }

        private MapView _mapView;
        private float _mapHeldSeconds;
        private float _mapExpansion;
        private float _mapBlackout;

        // DUNGEON.BIN 0xF7CA4: Focus and Monster both request the red marker (0x800BF5A4).
        // Keep the remake's additional Focus discoveries independent of this presentation.
        private readonly List<Vector2Int> _loupeCells = new();
        private Texture2D _loupeGlow;
        private Color _loupeColor;
        private float _loupeStart = -10f;
        private bool _loupeChime;

        private void StartLoupeMarkers(int subtype)
        {
            _loupeCells.Clear();
            // draw_green_type_two_markers / draw_purple_entry_markers /
            // draw_red_active_entry_markers / draw_blue_enabled_entry_markers, neutral = 0x80.
            switch (subtype)
            {
                case 1:
                    _loupeColor = new Color(.25f, 1f, .25f);
                    _loupeCells.Add(_stairCell);
                    if (_floor == 2) _loupeCells.Add(SecondTowerElevatorCell);
                    break;
                case 2:
                    _loupeColor = new Color(1f, .25f, 1f);
                    foreach (var cell in _trapMarkers.Keys)
                        if (TrapAt(cell) is { IsActive: true }) _loupeCells.Add(cell);
                    break;
                case 3:
                case 4:
                    _loupeColor = new Color(1f, .25f, .25f);
                    foreach (var enemy in _creatures)
                        if (enemy.Health > 0 && enemy.View) _loupeCells.Add(enemy.Cell);
                    break;
                case 5:
                    _loupeColor = new Color(.25f, .25f, 1f);
                    foreach (var pair in _itemMarkers)
                        if (pair.Value) _loupeCells.Add(pair.Key);
                    if (_hasLoot && _salvageMarker) _loupeCells.Add(_lootCell);
                    break;
                default: return;
            }
            _loupeStart = Time.unscaledTime;
            _loupeChime = _loupeCells.Count > 0;
            if (!_loupeChime || _loupeGlow) return;
            // submit_activation_command, D_800DD80C: 32x32, radius 16, neutral center to black.
            _loupeGlow = new Texture2D(32, 32, TextureFormat.RGBA32, false)
                { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float radius = new Vector2(x - 15.5f, y - 15.5f).magnitude;
                    _loupeGlow.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - radius / 16f)));
                }
            _loupeGlow.Apply(false, true);
        }

        private void DrawLoupeMarkers(Rect map)
        {
            // create_transformed_render_object / interpolate_delayed_target_values:
            // wait 8 ticks, tint over 8, contract the 2x sprite over 16.
            float tick = (Time.unscaledTime - _loupeStart) * 30f;
            if (tick < 8f || tick >= 32f || !_loupeGlow) return;
            float size = map.width * (64f / 224f) * Mathf.Clamp01((32f - tick) / 16f);
            var color = Color.Lerp(Color.white, _loupeColor, (tick - 8f) / 8f);
            foreach (var cell in _loupeCells)
            {
                if (!TryMapPoint(map, cell, out float x, out float y, out _)) continue;
                GUI.DrawTexture(new Rect(x - size / 2, y - size / 2, size, size),
                    _loupeGlow, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
            }
        }

        private void UpdateMinimap()
        {
            if (_area != Area.Tower || !_player || _mapAction == null) return;
            if (KohIsBlind)
            {
                CloseMinimap();
                if (_mapAction.WasPressedThisFrame())
                {
                    _message = T("Koh is blind and cannot see the map.", "Koh está cego e não consegue ver o mapa.");
                    PlayRetailSound(RetailSfx.LiftFail);
                }
                return;
            }

            // update_viewport_transition: eight ticks to expand, thirty on hold, eight to return.
            float tick = (Time.unscaledTime - _loupeStart) * 30f;
            if (_loupeChime && tick >= 8f)
            {
                _loupeChime = false;
                if (tick < 32f) PlayRetailSound(RetailSfx.ScrollFlash);
            }
            if (tick < 46f)
            {
                _mapExpansion = _mapView == MapView.Full ? 1f :
                    Mathf.Clamp01(Mathf.Min(tick, 46f - tick) / 8f);
                return;
            }

            var previousMapView = _mapView;
            if (_mapAction.WasPressedThisFrame())
            {
                _mapView = _mapView == MapView.Full ? MapView.Sidebar : MapView.Preview;
                _mapHeldSeconds = 0f;
            }
            else if (TryMinimapPointerTap(out bool onMap))
            {
                // Tapping/clicking the minimap opens the full map, the same as holding the
                // map key; with the full map open, any tap closes it like pressing the key again.
                if (_mapView == MapView.Full) _mapView = MapView.Sidebar;
                else if (onMap) _mapView = MapView.Full;
            }

            float delta = Time.unscaledDeltaTime;
            if (_mapView == MapView.Preview)
            {
                if (!_mapAction.IsPressed())
                    _mapView = MapView.Sidebar;
                else if ((_mapHeldSeconds += delta) >= MapHoldSeconds)
                    _mapView = MapView.Full;
            }
            if (_mapView != previousMapView && (previousMapView == MapView.Sidebar || _mapView == MapView.Sidebar))
                PlayMapPaperSound(opening: _mapView != MapView.Sidebar);

            _mapExpansion = Mathf.MoveTowards(_mapExpansion, _mapView == MapView.Sidebar ? 0f : 1f,
                delta / MapTransitionSeconds);
            _mapBlackout = Mathf.MoveTowards(_mapBlackout, _mapView == MapView.Full ? 1f : 0f,
                delta / MapTransitionSeconds);
        }

        private const int CorridorRevealSteps = 6;
        private static readonly Vector2Int[] MinimapSteps =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        private static readonly Color32 MapFloorColor = new Color32(65, 190, 94, 255);
        private readonly Queue<(Vector2Int Cell, int Steps)> _mapSearch = new();
        private readonly HashSet<Vector2Int> _mapSearchSeen = new();
        private readonly HashSet<int> _revealedMapRooms = new();
        private Vector2Int? _mapLastPlayerCell;
        private Color32[] _mapPixels;

        private bool IsMinimapWalkable(Vector2Int cell) =>
            UsesManagedTowerLayout && _towerFloorLayout != null
                ? _towerFloorLayout.IsWalkable(cell.x, cell.y)
                : InsideMap(cell) && !_walls.Contains(cell);

        private bool IsInKohsTrapRoom(Vector2Int cell, int kohRoom) =>
            cell == _playerCell || (kohRoom >= 0 && BellRoomAt(cell) == kohRoom);

        private void UpdateMinimapTerrain()
        {
            if (_area != Area.Tower || !_player || KohIsBlind) return;
            int size = ActiveMapSize;
            bool fullFloor = _starMapRevealed || _floor is 2 or TowerFloorRules.BeldoFloor or TowerFloorRules.GuyFloor;
            if (!_mapTexture)
            {
                _mapTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Tower minimap",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                _mapPixels = new Color32[size * size];
            }
            // Star Glasses can be used after a partial map has already been uploaded.
            if (fullFloor && _mapTexture.isReadable)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        if (IsMinimapWalkable(new Vector2Int(x, y)))
                            RevealMinimapPixel(y * size + x);
                _mapTexture.SetPixels32(_mapPixels);
                _mapTexture.Apply(false, true);
                MinimapTextureUploads++;
            }
            if (_mapLastPlayerCell == _playerCell) return;
            _mapLastPlayerCell = _playerCell;

            int roomIndex = UsesManagedTowerLayout ? BellRoomAt(_playerCell) : -1;
            foreach (var cell in _trapMarkers.Keys)
                if (TrapAt(cell) is { IsRevealed: true, IsRevealedOnMinimap: false } trap &&
                    IsInKohsTrapRoom(cell, roomIndex))
                    trap.Reveal();
            if (fullFloor || !_mapProcessedCells.Add(_playerCell)) return;
            using var terrainMarker = MinimapTerrainMarker.Auto();
            MinimapTerrainSearches++;
            bool pixelsChanged = false;

            if (roomIndex >= 0 && _revealedMapRooms.Add(roomIndex))
            {
                var room = _towerFloorLayout.Dungeon.Rooms[roomIndex];
                // Reveal the whole room and its doorway edge immediately on entry.
                // Topology invalidation clears the room cache when the floor changes.
                for (int y = Mathf.Max(0, room.Y - 1); y < Mathf.Min(size, room.Y + room.Height + 1); y++)
                    for (int x = Mathf.Max(0, room.X - 1); x < Mathf.Min(size, room.X + room.Width + 1); x++)
                        if (IsMinimapWalkable(new Vector2Int(x, y)))
                            pixelsChanged |= RevealMinimapPixel(y * size + x);
            }

            // Search along the floor so nearby corridors behind walls stay hidden.
            _mapSearch.Clear();
            _mapSearchSeen.Clear();
            _mapSearchSeen.Add(_playerCell);
            _mapSearch.Enqueue((_playerCell, 0));
            while (_mapSearch.Count > 0)
            {
                var (cell, steps) = _mapSearch.Dequeue();
                if (IsMinimapWalkable(cell) && (!UsesManagedTowerLayout || BellRoomAt(cell) < 0))
                    pixelsChanged |= RevealMinimapPixel(cell.y * size + cell.x);
                if (steps == CorridorRevealSteps) continue;
                foreach (var direction in MinimapSteps)
                {
                    var next = cell + direction;
                    if (IsMinimapWalkable(next) && _mapSearchSeen.Add(next))
                        _mapSearch.Enqueue((next, steps + 1));
                }
            }

            if (pixelsChanged)
            {
                using var uploadMarker = MinimapUploadMarker.Auto();
                _mapTexture.SetPixels32(_mapPixels);
                _mapTexture.Apply(false, false);
                MinimapTextureUploads++;
            }
        }


        private void ResetMinimap()
        {
            if (_loupeGlow) Destroy(_loupeGlow);
            _loupeGlow = null;
            if (_mapTexture) Destroy(_mapTexture);
            _mapTexture = null;
            _mapPixels = null;
            InvalidateMinimapTopology();
            _mapSight.Clear();
            _revealedMapItems.Clear();
            _starMapRevealed = _seeAllItems = _seeMonsters = _seeElevator = false;
            _floorGenus = 0;
            CloseMinimap();
        }

        private void CloseMinimap()
        {
            _loupeCells.Clear();
            _loupeStart = -10f;
            _loupeChime = false;
            _mapView = MapView.Sidebar;
            _mapHeldSeconds = _mapExpansion = _mapBlackout = 0f;
        }

        private bool IsElevatorKnownOnMinimap()
        {
            if (!_elevatorPlatform) return false;
            if (_seeElevator) return true;
            int size = ActiveMapSize;
            if (_mapPixels == null || _stairCell.x < 0 || _stairCell.y < 0 ||
                _stairCell.x >= size || _stairCell.y >= size) return false;
            int index = _stairCell.y * size + _stairCell.x;
            return index < _mapPixels.Length && _mapPixels[index].a != 0;
        }

        // Screen-space (GUI, top-left origin) rectangle of the minimap panel as DrawMinimap places it.
        private Rect MinimapPanelRect(float expansion)
        {
            float shortSide = Mathf.Min(Screen.width, Screen.height);
            float sidebarSize = shortSide * 0.30f;
            Rect sidebar = PlaceSidebarMinimap(sidebarSize, shortSide * .035f);
            float smooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(expansion));
            float mapSize = Mathf.Lerp(sidebar.width, shortSide * 0.76f, smooth);
            var center = Vector2.Lerp(sidebar.center,
                new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), smooth);
            return new Rect(center.x - mapSize * 0.5f, center.y - mapSize * 0.5f, mapSize, mapSize);
        }

        private Rect _sidebarMapAvoidanceRect;
        private float _sidebarMapRequestedSize;
        private Rect _sidebarMapSafeRect;

        private Rect PlaceSidebarMinimap(float size, float margin)
        {
            var screenSafe = Screen.safeArea;
            var safe = new Rect(screenSafe.x, Screen.height - screenSafe.yMax, screenSafe.width, screenSafe.height);
            if (safe.width <= 0f || safe.height <= 0f) safe = new Rect(0f, 0f, Screen.width, Screen.height);
            size = Mathf.Min(size, Mathf.Min(safe.width, safe.height));
            float right = Mathf.Max(safe.xMin, safe.xMax - size - margin);
            float left = Mathf.Min(safe.xMax - size, safe.xMin + margin);
            float middleY = Mathf.Clamp(Screen.height * .5f - size * .5f, safe.yMin, safe.yMax - size);
            var preferred = new Rect(right, middleY, size, size);
            if (!MinimapOverlapsControls(preferred, 8f)) return preferred;
            if (Mathf.Approximately(_sidebarMapRequestedSize, size) && _sidebarMapSafeRect == safe &&
                safe.Contains(_sidebarMapAvoidanceRect.min) && safe.Contains(_sidebarMapAvoidanceRect.max - Vector2.one) &&
                !MinimapOverlapsControls(_sidebarMapAvoidanceRect, 8f)) return _sidebarMapAvoidanceRect;

            // Search from the right toward the left and retain the closest clear position
            // to mid-height. Bounds come from the actual controls after size/handedness.
            Rect best = new Rect(safe.center, Vector2.zero);
            float bestDistance = float.PositiveInfinity;
            // Extremely cramped/custom control layouts may have no free square at the
            // requested size. Fit only in that case; never cover a control as a fallback.
            for (int fit = 0; fit < 12 && float.IsPositiveInfinity(bestDistance); fit++)
            {
                float candidateSize = size * Mathf.Pow(.9f, fit);
                float candidateRight = Mathf.Max(safe.xMin, safe.xMax - candidateSize - margin);
                for (int column = 0; column <= 8; column++)
                    for (int row = 0; row <= 12; row++)
                    {
                        var candidate = new Rect(Mathf.Lerp(candidateRight, left, column / 8f),
                            Mathf.Lerp(safe.yMin, safe.yMax - candidateSize, row / 12f), candidateSize, candidateSize);
                        if (MinimapOverlapsControls(candidate, 8f)) continue;
                        float distance = (candidate.center - preferred.center).sqrMagnitude;
                        if (distance >= bestDistance) continue;
                        best = candidate;
                        bestDistance = distance;
                    }
            }
            _sidebarMapAvoidanceRect = best;
            _sidebarMapRequestedSize = size;
            _sidebarMapSafeRect = safe;
            return best;
        }

        private bool MinimapOverlapsControls(Rect map, float gap)
        {
            if (!_mobileControls) return false;
            return _mobileControls.TryVisibleControlsBounds(out float bottom, out float top,
                map.xMin - gap, map.xMax + gap, Screen.height - map.yMin + gap) &&
                bottom < Screen.height - map.yMin + gap &&
                top > Screen.height - map.yMax - gap;
        }

        // A released click/tap this frame while the minimap is visible. Taps on the mobile
        // controls, pinch gestures and frames with menus or dialogue open are ignored; a
        // used tap is marked consumed so the GUI does not act on it too.
        private bool TryMinimapPointerTap(out bool onMap)
        {
            onMap = false;
            if (_inventoryOpen || HudCoveredByMenu || _settingsOpen || _applicationUnfocused) return false;
            // GUI events run before Update: a button that closed its menu on this release (the status X) already took the click.
            if (_guiMouseUsedFrame[0] == Time.frameCount || _mobileTapConsumedFrame == Time.frameCount) return false;
            var touch = Touchscreen.current?.primaryTouch;
            Vector2 point;
            if (touch != null && touch.press.wasReleasedThisFrame) point = touch.position.ReadValue();
            else if (touch?.press.isPressed != true && Mouse.current?.leftButton.wasReleasedThisFrame == true)
                point = Mouse.current.position.ReadValue();
            else return false;
            if (_mobileControls && (_mobileControls.BlocksScreenPoint(point) ||
                (_mobileControls.Gestures && _mobileControls.Gestures.SuppressTap))) return false;
            var gui = new Vector2(point.x, Screen.height - point.y);
            onMap = MinimapPanelRect(_mapExpansion).Contains(gui);
            if (!onMap && _mapView != MapView.Full) return false;
            _mobileTapConsumedFrame = Time.frameCount;
            return true;
        }

        private void DrawMinimap()
        {
            if (_area != Area.Tower || KohIsBlind || !_mapTexture || Event.current.type != EventType.Repaint) return;

            float smoothExpansion = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_mapExpansion));
            var map = MinimapPanelRect(_mapExpansion);
            float mapSize = map.width;
            if (mapSize <= 0f) return;
            Vector2 center = map.center;
            float opacity = Mathf.Lerp(Mathf.Lerp(0.78f, 0.42f, smoothExpansion), 1f, _mapBlackout);
            Color previousColor = GUI.color;
            GUI.color = Color.white;
            if (_mapBlackout > 0f)
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, Mathf.Min(_mapBlackout, 0.5f)), 0f, 0f);

            var backdrop = new Rect(map.x - 5f, map.y - 5f, map.width + 10f, map.height + 10f);
            GUI.DrawTexture(backdrop,
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.02f, 0.10f, 0.04f, opacity * 0.58f), 0f, 0f);

            // Keep diagonal corners inside the panel and rotate world directions into screen space.
            float yaw = _gameCamera ? _gameCamera.transform.eulerAngles.y : _cameraFollowYaw;
            float radians = yaw * Mathf.Deg2Rad;
            float fittedSize = mapSize / (Mathf.Abs(Mathf.Cos(radians)) + Mathf.Abs(Mathf.Sin(radians)));
            map = new Rect(center.x - fittedSize * 0.5f, center.y - fittedSize * 0.5f, fittedSize, fittedSize);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(-yaw, center);
            // The small map shows a window around Koh with 30% larger tiles; the open map shows the whole floor.
            float cells = _mapTexture.width;
            float shown = cells / Mathf.Lerp(SidebarMapZoom, 1f, smoothExpansion);
            var koh = _player ? _player.transform.position : new Vector3(_playerCell.x, 0f, _playerCell.y);
            _mapWindow = new Rect(Mathf.Clamp(koh.x + .5f - shown * .5f, 0f, cells - shown),
                Mathf.Clamp(koh.z + .5f - shown * .5f, 0f, cells - shown), shown, shown);
            GUI.color = new Color(1f, 1f, 1f, opacity);
            GUI.DrawTextureWithTexCoords(map, _mapTexture, new Rect(_mapWindow.x / cells, _mapWindow.y / cells,
                shown / cells, shown / cells), true);
            GUI.color = Color.white;
            // Two seconds from dim to bright, then two seconds back to dim.
            // The dimmest point is 45% (owner: 15 points above the former 30%).
            float markerPulse = 0.725f - 0.275f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 0.5f);
            DrawVisibleMapItems(map, opacity * markerPulse);
            foreach (var cell in _trapMarkers.Keys)
                if (InMapWindow(cell) && TrapAt(cell) is { IsRevealedOnMinimap: true } trap)
                    DrawMinimapMarker(map, cell, new Color(0.7f, 0.25f, 1f, opacity * (trap.IsActive ? 0.65f : 1f)), MapMarkerShape.Cross);
            if (!_seeMonsters && _gameCamera)
                _activeMonsterVisibilityPlanes = Rendering.ActorVisualBudget.GetFrustumPlanes(_gameCamera, _monsterVisibilityPlanes);
            foreach (var enemy in _creatures)
                if (InMapWindow(enemy.Cell) && IsEnemyKnownOnMinimap(enemy))
                {
                    if (enemy.Boss)
                    {
                        var bossColor = Color.Lerp(new Color(1f, 0.16f, 0.14f, opacity), new Color(1f, 0.84f, 0.22f, opacity), markerPulse * 0.65f);
                        DrawMapShape(map, enemy.Cell, bossColor, MapMarkerShape.Triangle, 1.32f);
                    }
                    else
                        DrawMinimapMarker(map, enemy.Cell, new Color(1f, 0.12f, 0.1f, opacity), MapMarkerShape.Triangle);
                }
            // Elevator and Koh: full-strength colours, no outline (owner, 2026-12-22).
            var elevatorColor = new Color(1f, 0.92f, 0f, Mathf.Lerp(.8f, 1f, markerPulse));
            if (_floor == 2 || IsElevatorKnownOnMinimap())
                DrawMapSquare(map, _stairCell, elevatorColor);
            // Both fixed floor-2 elevators are known from entry, including the
            // sealed second-tower lift, independent of its active scene object.
            if (_floor == 2)
                DrawMapSquare(map, SecondTowerElevatorCell, new Color(0.88f, 0.45f, 1f, Mathf.Lerp(.8f, 1f, markerPulse)));
            // Deployed companions share the item/elevator pulse, including the blue collar
            // and temporary allies hatched on this floor. Koh stays on top when carried.
            var familiarColor = new Color(1f, 0.5f, 0.05f, opacity * markerPulse);
            if (_familiar && _familiar.activeInHierarchy && _familiarHealth > 0)
                DrawMinimapMarker(map, _familiarCell, familiarColor, MapMarkerShape.Diamond);
            foreach (var ally in _thrownEggs)
                if (ally.View && ally.View.activeInHierarchy && ally.Actor.Hp > 0)
                    DrawMinimapMarker(map, ally.Cell, familiarColor, MapMarkerShape.Diamond);
            DrawMapSquare(map, _playerCell, new Color(0.1f, 1f, 0.2f, 1f));
            DrawLoupeMarkers(map);
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }

        private enum MapMarkerShape { Square, Triangle, Diamond, Circle, Cross }

        private const float MapMarkerShade = 0.7f;

        private const float SidebarMapZoom = 1.3f;
        private Rect _mapWindow; // cells of the floor currently shown
        private Texture2D[] _mapShapeTextures;

        private Texture2D MapShapeTexture(MapMarkerShape shape)
        {
            if (shape == MapMarkerShape.Square) return Texture2D.whiteTexture;
            _mapShapeTextures ??= new Texture2D[5];
            int idx = (int)shape;
            if (_mapShapeTextures[idx]) return _mapShapeTextures[idx];
            const int S = 16;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "MinimapShape_" + shape,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float nx = (x - half) / half; // -1..1
                float ny = (y - half) / half; // -1..1 (top is +1)
                float a = 0f;
                switch (shape)
                {
                    case MapMarkerShape.Circle:
                        a = Mathf.Clamp01((0.88f - Mathf.Sqrt(nx * nx + ny * ny)) * 5.5f);
                        break;
                    case MapMarkerShape.Diamond:
                        a = Mathf.Clamp01((0.92f - (Mathf.Abs(nx) + Mathf.Abs(ny))) * 5.5f);
                        break;
                    case MapMarkerShape.Triangle:
                    {
                        float t = (ny + 0.82f) / 1.68f; // 0 at base, 1 at tip
                        float halfW = Mathf.Lerp(0.92f, 0.0f, t);
                        float dEdge = Mathf.Min(ny + 0.82f, Mathf.Min(0.86f - ny, halfW - Mathf.Abs(nx)));
                        a = Mathf.Clamp01(dEdge * 5.5f);
                        break;
                    }
                    case MapMarkerShape.Cross:
                    {
                        float d1 = Mathf.Abs(nx - ny) * 0.7071f;
                        float d2 = Mathf.Abs(nx + ny) * 0.7071f;
                        float bound = 0.86f - Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                        a = Mathf.Clamp01(Mathf.Min(0.28f - Mathf.Min(d1, d2), bound) * 6.5f);
                        break;
                    }
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, true);
            return _mapShapeTextures[idx] = tex;
        }

        // Only cull drawing. Discovery still covers the entire floor.
        private bool InMapWindow(Vector2Int cell) =>
            InMapWindow(cell.x + .5f - _mapWindow.x, cell.y + .5f - _mapWindow.y);

        private bool InMapWindow(float column, float row) =>
            column >= 0f && row >= 0f && column <= _mapWindow.width && row <= _mapWindow.height;

        private bool TryMapPoint(Rect map, Vector2Int cell, out float x, out float y, out float tileSize)
        {
            tileSize = map.width / _mapWindow.width;
            float column = cell.x + .5f - _mapWindow.x, row = cell.y + .5f - _mapWindow.y;
            x = map.x + column * tileSize;
            y = map.yMax - row * tileSize;
            return InMapWindow(column, row);
        }

        private void DrawMinimapMarker(Rect map, Vector2Int cell, Color color, MapMarkerShape shape = MapMarkerShape.Square) =>
            DrawMapShape(map, cell, new Color(color.r * MapMarkerShade, color.g * MapMarkerShade, color.b * MapMarkerShade, color.a), shape);

        private void DrawMapSquare(Rect map, Vector2Int cell, Color color) =>
            DrawMapShape(map, cell, color, MapMarkerShape.Square);

        private void DrawMapShape(Rect map, Vector2Int cell, Color color, MapMarkerShape shape, float sizeBoost = 1f)
        {
            if (!TryMapPoint(map, cell, out float x, out float y, out float tileSize)) return;
            float scale = (shape == MapMarkerShape.Square ? 1.5f : 1.85f) * sizeBoost;
            float size = Mathf.Max((shape == MapMarkerShape.Square ? 5f : 6.5f) * sizeBoost, tileSize * scale);
            GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size),
                MapShapeTexture(shape), ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
        }
    }
}
