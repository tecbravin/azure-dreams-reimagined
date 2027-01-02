using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private bool _startInTower;
        private const string BlacksmithInterior = "Interior_15_blacksmith";
        private TownInteriorScene _interior;
        private bool AtBlacksmithCounter => _interior && _interior.interiorId == BlacksmithInterior && _player &&
            Rect.MinMaxRect(13f, 12.25f, 18f, 13.5f).Contains(new Vector2(_player.transform.position.x, _player.transform.position.z));
        private bool _changingInterior, _interiorMenu;
        private bool _interiorTransitionTowerReturn;
        private uint _interiorTransitionGeneration;
        private InteriorLoadLease _interiorLoadLease;
        private Vector3 _outsidePosition;
        private Vector2 _outsideFacing;
        private bool _spawnAboveInteriorExitMarker;
        [Serializable] private sealed class InteriorEntry { public string id, label, labelPtBr; }
        [Serializable] private sealed class InteriorCatalog { public InteriorEntry[] entries; }
        private InteriorCatalog _interiorCatalog;

        private sealed class InteriorLoadLease
        {
            private readonly string _path;
            private readonly HashSet<SceneHandle> _preexistingSceneHandles = new();
            private AsyncOperation _operation;
            private Scene _loadedScene;
            private bool _cancelled, _adopted, _cleanupStarted;

            public InteriorLoadLease(string path)
            {
                _path = path;
                for (int index = 0; index < SceneManager.sceneCount; index++)
                    _preexistingSceneHandles.Add(SceneManager.GetSceneAt(index).handle);
            }

            public void Attach(AsyncOperation operation)
            {
                _operation = operation;
                if (_operation == null) return;
                // Capture only this lease so completion remains safe after controller destruction.
                _operation.completed += _ => OnLoadCompleted();
                if (_operation.isDone) OnLoadCompleted();
            }

            public Scene LoadedScene
            {
                get
                {
                    // Completion callbacks may be delivered after an awaiting
                    // iterator resumes. Resolve this lease's exact new handle now.
                    OnLoadCompleted();
                    return _loadedScene;
                }
            }
            public bool IsAdopted => _adopted;
            public void MarkAdopted() => _adopted = true;
            public void BindLoadedScene(Scene scene)
            {
                if (scene.IsValid() && !_preexistingSceneHandles.Contains(scene.handle)) _loadedScene = scene;
            }

            public void Cancel()
            {
                _cancelled = true;
                if (_operation != null && !_operation.isDone) _operation.allowSceneActivation = true;
                else OnLoadCompleted();
                CleanupOrphan();
            }

            public void DisposeLoadedScene()
            {
                _cancelled = true;
                _cleanupStarted = true; // Caller already requested UnloadSceneAsync for this exact scene.
            }

            private void OnLoadCompleted()
            {
                if (_operation == null || !_operation.isDone) return;
                if (!_loadedScene.IsValid())
                {
                    // Additive scenes are appended as they finish loading; scan newest first so
                    // concurrent loads of the same path cannot make an old lease claim a newer room.
                    for (int index = SceneManager.sceneCount - 1; index >= 0; index--)
                    {
                        var candidate = SceneManager.GetSceneAt(index);
                        if (candidate.path == _path && !_preexistingSceneHandles.Contains(candidate.handle))
                        {
                            _loadedScene = candidate;
                            break;
                        }
                    }
                }
                CleanupOrphan();
            }

            private void CleanupOrphan()
            {
                if (!_cancelled || _adopted || _cleanupStarted || !_loadedScene.IsValid() || !_loadedScene.isLoaded)
                    return;
                _cleanupStarted = true;
                SceneManager.UnloadSceneAsync(_loadedScene);
            }
        }

        private uint BeginInteriorTransition(bool towerReturn = false)
        {
            if (_interiorLoadLease != null)
            {
                _interiorLoadLease.Cancel();
                _interiorLoadLease = null;
            }
            unchecked { _interiorTransitionGeneration++; }
            if (_interiorTransitionGeneration == 0) _interiorTransitionGeneration = 1;
            _changingInterior = true;
            _interiorTransitionTowerReturn = towerReturn;
            return _interiorTransitionGeneration;
        }

        private void FinishInteriorTransition(uint generation, bool towerReturn)
        {
            // A stale coroutine must never unlock controls or reveal a newer transition.
            if (generation != _interiorTransitionGeneration) return;
            if (towerReturn && !_towerReturnRevealing && (_towerReturnCover || _fadeToBlack > 0f) && isActiveAndEnabled)
                StartCoroutine(FadeInAfterTowerReturn(0.5f));
            RevealAfterDoor();
            _changingInterior = false;
            _interiorTransitionTowerReturn = false;
        }

        private bool IsCurrentInteriorTransition(uint generation) =>
            generation == _interiorTransitionGeneration && _changingInterior;

        // Called by TowerGameController.OnDisable. StopCoroutine is not guaranteed to
        // drive an iterator through its finally block, so the owner also invalidates it.
        private void CancelInteriorTransition()
        {
            bool interruptedTowerReturn = _changingInterior && _interiorTransitionTowerReturn;
            bool revealTowerReturn = interruptedTowerReturn || _towerReturnCover || _towerReturnRevealing;
            unchecked { _interiorTransitionGeneration++; }
            if (_interiorTransitionGeneration == 0) _interiorTransitionGeneration = 1;
            var pendingLease = _interiorLoadLease;
            _interiorLoadLease = null;
            pendingLease?.Cancel();
            _changingInterior = false;
            _interiorTransitionTowerReturn = false;
            if (revealTowerReturn)
            {
                _towerReturnCover = false;
                _towerReturnRevealing = false;
                _fadeToBlack = 0f;
            }
            RevealAfterDoor();
        }
        private bool HandleInteriorInput()
        {
            if (_changingInterior) return true;
            if (DebugKeyboard != null && DebugKeyboard.numpad5Key.wasPressedThisFrame && !_activeTownNpc && !_heldTownPot)
                _interiorMenu = !_interiorMenu;
            return _interiorMenu;
        }
        private InteriorCatalog GetInteriorCatalog()
        {
            if (_interiorCatalog == null)
            {
                var data = AssetMode.Load<TextAsset>("Town/Interiors/catalog");
                if (data) _interiorCatalog = JsonUtility.FromJson<InteriorCatalog>(data.text);
            }
            return _interiorCatalog;
        }

        private void DrawInteriorMenu()
        {
            if (!_interiorMenu) return;
            GetInteriorCatalog();
            BeginHudPanelMenu("interiors", new Rect(100, 60, 440, 350));
            HudMenuLabel(T("Interior preview travel (debug, Numpad 5) - exterior door locations pending", "Visitar interiores (debug, Numpad 5)"), wrap: true);
            string selectedPath = null;
            for (int index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(index);
                string id = System.IO.Path.GetFileNameWithoutExtension(path);
                var entries = _interiorCatalog?.entries;
                var entry = entries == null ? null : Array.Find(entries, candidate => candidate.id == id);
                string label = entry == null ? id : T(entry.label, entry.labelPtBr);
                if (HudMenuButton(label, height: 28f)) { selectedPath = path; break; }
            }
            EndHudPanelMenu();
            if (selectedPath == null) return;
            _interiorMenu = false;
            if (_area == Area.Town && selectedPath.StartsWith("Assets/AzureDreams/Scenes/Interiors/", StringComparison.Ordinal))
                StartCoroutine(LoadInterior(System.IO.Path.GetFileNameWithoutExtension(selectedPath)));
            else
                SceneManager.LoadSceneAsync(selectedPath, LoadSceneMode.Single);
        }
        private IEnumerator LoadInterior(string id, Vector3? facadeExit = null,
            bool? returnedFromTower = null, string returnMessage = null,
            bool spawnAboveExitMarker = false)
        {
            uint startupGeneration = _interiorTransitionGeneration;
            bool towerReturn = returnedFromTower.HasValue;
            if (towerReturn)
            {
                // Coming back from the Tower (collapse or return magic) the screen stays black until Koh
                // lies in his bed (PlayWakeUp). Nothing carried may block the trip home: otherwise Koh
                // was left in the freshly built town outside the gate.
                CoverTowerReturn();
                _heldTownPot = null;
                _carriedItem = null;
                // A transition still finishing gets a moment; a stale flag must not leave Koh outside.
                for (float waited = 0f; _changingInterior && waited < 3f; waited += Time.unscaledDeltaTime)
                {
                    yield return null;
                    if (startupGeneration != _interiorTransitionGeneration || !isActiveAndEnabled) yield break;
                }
                if (startupGeneration != _interiorTransitionGeneration || !isActiveAndEnabled) yield break;
            }
            else if (_changingInterior || _heldTownPot || _carriedItem != null || (_interior && _interior.interiorId == id)) yield break;
            if (id == PoolClosedRoom && PoolRestored) id = PoolOpenRoom;
            string path = "Assets/AzureDreams/Scenes/Interiors/" + id + ".unity";
            if (!Application.CanStreamedLevelBeLoaded(path))
            {
                _message = T("Interior scene is not in the build: " + id, $"O interior {id} nao esta disponivel nesta versao.");
                if (towerReturn) StartCoroutine(FadeInAfterTowerReturn(0.5f));
                yield break;
            }
            // Decided before the screen state is reset below: a scene that is already black keeps its timing.
            bool doorFade = !returnedFromTower.HasValue && id != RaceCourse && UsesDoorFade();
            if (doorFade) PlayInteriorDoorSound(entering: true);
            uint transitionGeneration = BeginInteriorTransition(towerReturn);
            AsyncOperation load = null;
            InteriorLoadLease loadLease = null;
            try
            {
                // Every entrance from the town places Koh inside the doorway, beyond
                // the blue return marker. Interior-to-interior travel and the wake-up
                // sequence keep their authored arrival positions.
                bool enteringFromTownDoor = _area == Area.Town && !_interior &&
                    _prologue == Prologue.Off && !returnedFromTower.HasValue;
                _spawnAboveInteriorExitMarker = spawnAboveExitMarker || enteringFromTownDoor;
                if (!towerReturn) _fadeToBlack = 0f;
                if (!_interior)
                {
                    _outsidePosition = facadeExit ?? _player.transform.position;
                    _outsideFacing = facadeExit.HasValue ? Vector2.up : _townFacing;
                }
                var previous = _interior ? _interior.gameObject.scene : default;
                // Start loading immediately, while the screen darkens. The old fixed two-second fade delayed
                // every doorway transition before Unity even began loading the room.
                if (doorFade) BeginDoorFadeOut();
                loadLease = new InteriorLoadLease(path);
                _interiorLoadLease = loadLease;
                load = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                loadLease.Attach(load);
                if (load == null) yield break;
                PrioritizeInteriorTextures(id);
                if (doorFade)
                {
                    load.allowSceneActivation = false;
                    while (DoorStillDarkening)
                    {
                        yield return null;
                        if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                    }
                    if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                    load.allowSceneActivation = true;
                }
                yield return load;
                if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                var loaded = loadLease.LoadedScene;
                if (!loaded.IsValid()) loaded = SceneManager.GetSceneByPath(path);
                loadLease.BindLoadedScene(loaded);
                TownInteriorScene room = null;
                foreach (var root in loaded.GetRootGameObjects())
                    if (root.TryGetComponent(out TownInteriorScene candidate)) { room = candidate; break; }
                if (room)
                {
                    if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                    // Restore default framing before the home is adopted and the wake-up scene starts.
                    if (returnedFromTower.HasValue) _cameraZoom = 1f;
                    AdoptInterior(room);
                    loadLease.MarkAdopted();
                    // ClearGenerated advances the cache generation during adoption.
                    PrioritizeInteriorTextures(id);
                }
                else
                {
                    if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                    _message = T("Interior metadata missing.", "Dados do interior ausentes.");
                    yield return SceneManager.UnloadSceneAsync(loaded);
                    loadLease.DisposeLoadedScene();
                    if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                }
                if (room && previous.IsValid() && previous != loaded)
                {
                    yield return SceneManager.UnloadSceneAsync(previous);
                    if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                }
                if (room && (doorFade || towerReturn) && AssetUnloadDue(towerReturn))
                {
                    yield return UnloadUnusedAssets();
                    if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                }
                if (room && (doorFade || towerReturn) && StreamedTextures.Async && AssetMode.IsReimagined)
                {
                    double deadline = Time.realtimeSinceStartupAsDouble + StreamedRevealGraceSeconds;
                    if (ResidentArtPending()) deadline += ResidentRevealGraceSeconds;
                    while (room && room == _interior && AssetMode.IsReimagined &&
                           Time.realtimeSinceStartupAsDouble < deadline &&
                           (room.HasPendingInteriorSurfaces || ResidentArtPending()))
                    {
                        yield return null;
                        if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                    }
                    if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                    if (room && room == _interior && AssetMode.IsReimagined) room.FinishInteriorSurfaceTransition();
                }
                if (room && returnedFromTower.HasValue && HouseIndex >= 0 && IsCurrentInteriorTransition(transitionGeneration))
                    yield return PlayWakeUp(returnedFromTower.Value, returnMessage);
            }
            finally
            {
                if (load != null && !load.isDone) load.allowSceneActivation = true;
                if (loadLease != null && !loadLease.LoadedScene.IsValid())
                {
                    var loadedScene = SceneManager.GetSceneByPath(path);
                    loadLease.BindLoadedScene(loadedScene);
                }
                if (!IsCurrentInteriorTransition(transitionGeneration) || loadLease != null && !loadLease.IsAdopted)
                    loadLease?.Cancel();
                if (ReferenceEquals(_interiorLoadLease, loadLease)) _interiorLoadLease = null;
                FinishInteriorTransition(transitionGeneration, towerReturn);
            }
        }
        private static byte[] ReadInteriorHeights(TownInteriorScene room)
        {
            if (room)
            {
                try
                {
                    var asset = room.heights;
                    if (asset) return asset.bytes;
                }
                catch (MissingReferenceException)
                {
                    // Fall through to the Resources copy below when the scene's
                    // serialized TextAsset reference has been unloaded/staled.
                }

                var resource = AssetMode.Load<TextAsset>("Town/Interiors/" + room.interiorId + "/heights");
                if (resource) return resource.bytes;

                Debug.LogError("Missing interior height map for " + room.interiorId + ". Using a flat fallback to keep the interior playable.");
            }

            // Interior layouts use the town's 128x128 little-endian height grid.
            return new byte[RetailTownSize * RetailTownSize * 2];
        }
        private static void PrioritizeInteriorTextures(string id)
        {
            if (AssetMode.IsReimagined)
            {
                string activity = id switch
                {
                    RestaurantRoom => "Town/Restaurant/",
                    BowlingInterior => "Town/Minigames/Bowling",
                    GymRoom => "Town/Minigames/Gym",
                    ArcadeMoleRoom => "Town/Minigames/Soilclaw",
                    ArcadeBattingRoom => "Town/Minigames/Takopoo",
                    CasinoRoom => "Town/Minigames/Slot",
                    CasinoRouletteRoom => "Town/Minigames/Roulette",
                    _ => null
                };
                StreamedTextures.PrioritizeRoom("Town/InteriorObjects/" + TownInteriorScene.ArtRoom(id) + "/", activity);
            }
        }

        private void AdoptInterior(TownInteriorScene room)
        {
            // Copy the binary height map before ClearGenerated destroys transient
            // scene objects. Some imported interiors keep this TextAsset reference
            // on the additive scene component, and accessing it after cleanup can
            // leave Unity holding a stale native object reference.
            byte[] interiorHeights = ReadInteriorHeights(room);
            bool returningFromHut = InHomeHut;
            ClearGenerated();
            _interior = room;
            MarkSceneryMapsStale();
            if (_prologue == Prologue.Off)
                PlayAreaMusic(room.interiorId switch
                {
                    FortuneHouseInterior => FortuneTellerMusicCue,
                    NicoHouse => "NicoTheme.mp3",
                    GeneralStoreInterior => "FurTheme.mp3",
                    RhodesHouse => "GhoshTheme.mp3",
                    CherrlHouse => "CherrlTheme.mp3",
                    BarRoom => "VivianTheme.mp3",
                    RestaurantRoom => "PattyTheme.mp3",
                    LibraryRoom => "MiaTheme.mp3",
                    BlacksmithInterior => "ArmShop.mp3",
                    MonsterShopScene => "MonsterShop.mp3",
                    CasinoRoom or CasinoSlotsRoom => "Casino.mp3",
                    RaceLobby or RaceCourse => RaceCourseMusicCue,
                    ArcadeMoleRoom or ArcadeBattingRoom => "Playroom.mp3",
                    TheaterRoom => TheaterMusicCue,
                    PoolClosedRoom or PoolOpenRoom => "SwimmingPool.mp3",
                    BowlingInterior => "Playroom.mp3",
                    "Interior_11_temple" or "Interior_12_temple_2" => "Temple1.mp3",
                    _ when HouseIndex >= 0 || InHomeHut => "KohHouseTheme.mp3",
                    _ => "Town"
                });
            _townHeights = interiorHeights;
            AddTownBuildings(room.CollisionFootprints());
            AddRestaurantEntranceWallCollision(room);
            AddInteriorColliders(room);
            Vector3 entry = InMonsterShop ? CellPosition(MonsterShopExit) : HomeEntry(room);
            int house = HouseIndex;
            // The hut's exit marker is the door square itself. Arriving on that
            // square makes the first movement retrigger the exit, so every
            // direction of travel through this link uses its interior-side cell.
            bool enteringHomeHut = InHomeHut && !returningFromHut;
            Vector3 inside = entry + InteriorDoorInward(room) * 2f;
            Vector3 arrival = returningFromHut && house >= 0 ? HomeHutArrival(house) :
                enteringHomeHut ? entry + Vector3.forward * 2f :
                _spawnAboveInteriorExitMarker ? inside :
                room.useArrivalPosition ? room.arrivalPosition : inside;
            if (TakeCasinoArrival() is { } casinoArrival) arrival = casinoArrival;
            // Never start on (or inside the trigger radius of) the exit mat.
            Vector3 fromExit = arrival - entry; fromExit.y = 0f;
            if (!(returningFromHut && house >= 0) && fromExit.sqrMagnitude < 2.25f) arrival = inside;
            _playerCell = new Vector2Int(Mathf.RoundToInt(arrival.x), Mathf.RoundToInt(arrival.z));
            _player = SpawnKoh(_playerCell, "Koh");
            _player.transform.position = RetailTownActorPosition(arrival, TownActorFootOffset);
            _townFacing = Vector2.up;
            ConfigurePlayerView(); ConfigureTriggerPlayer();
            _townFlow.State.ForceSet(TownGameState.State.TownIdle);
            _message = string.Empty;
            SpawnInteriorResidents(room);
            SpawnInteriorStoryResidents(room.interiorId);
            SpawnAmbientInteriorResidents(room.interiorId);
            SetupRestaurantPatronMeals();
            PlaceBarTablePots(room.interiorId);
            SetupDrHalClutter(room.interiorId);
            SetupRestoredPoolInterior();
            CacheHomeFloorPlan();
            SetupKohHomeInterior();
            SpawnHomeGirlfriends(); // after the furniture, which they keep clear of
            SetupMonsterShop();
            SetupCasino();
            SetupTempleCollision();
            SetupRacetrack();
            SetupInteriorDisplayMonsters();
            SetupBowling();
            SetupArcade();
            SetupGym();
            SetupNativeInteriorProps();
            SetupFortuneHouse();
            SpawnForgottenInteriorResidents(room.interiorId);
            if (room.interiorId == BlacksmithInterior)
            {
                PlaceBlacksmithVase("Pot_Brown", new Vector3(13.25f, 0f, 9.5f));
                PlaceBlacksmithVase("Pot_Blue", new Vector3(12.15f, 0f, 9.5f));
            }
        }

        private void PlaceBlacksmithVase(string resource, Vector3 position)
        {
            var vase = CreateTownAsset(resource, "Blacksmith vase", RetailTownActorPosition(position, 0f), Quaternion.identity);
            if (vase && vase.TryGetComponent<TownPotView>(out var view)) _townPots.Add(view);
        }
        private void SpawnInteriorResidents(TownInteriorScene room)
        {
            var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            if (room.residentPrefabs != null)
            for (int i = 0; i < room.residentPrefabs.Length; i++)
            {
                var prefab = room.residentPrefabs[i];
                if (!prefab || !prefab.TryGetComponent<NPCController>(out var resident) ||
                    !ShouldSpawnStoryResident(resident, room.interiorId)) continue;
                string npcId = resident.npcId ?? string.Empty;
                occurrences.TryGetValue(npcId, out int occurrence);
                occurrences[npcId] = occurrence + 1;
                string placedId = room.interiorId == BarRoom ? npcId switch
                {
                    "monster_shop_hunter" => occurrence == 0 ? "bar_hunter_1" : "bar_hunter_2",
                    "restaurant_hunter" => "bar_hunter_3",
                    _ => npcId
                } : npcId;
                var cell = room.residentCells != null && i < room.residentCells.Length
                    ? room.residentCells[i] : new Vector2Int(-1, -1);
                // The catalog makes captured scene positions resilient to a
                // missing serialized cell (notably Nico's house) and keeps
                // repeated NPC prefabs in their distinct authored locations.
                if (TownResidentPlacementCatalog.TryGetInteriorCell(room.interiorId, placedId, placedId == npcId ? occurrence : 0, out var catalogCell))
                    cell = catalogCell;
                if (cell.x >= 0) cell = room.MapLayoutCell(cell);
                bool seated = IsSeatedInteriorResident(room.interiorId, placedId);
                var position = RetailTownActorPosition(CellPosition(cell), 0f);
                if (room.residentOffsets != null && i < room.residentOffsets.Length)
                    position += room.residentOffsets[i];
                // Okami and Barten stand a little closer to the bar counter (screen down = +Z).
                bool barCounterNpc = room.interiorId == BarRoom && placedId is "okami" or "bar_barten";
                if (barCounterNpc)
                    position += Vector3.forward * .8f;
                // Coppe stands just behind the kitchen counter, whose back edge is Z 13.
                if (room.interiorId == RestaurantRoom && placedId == "coppe")
                    position += Vector3.forward * .65f;
                // Tonka stands closer to the carpenter counter (x12-17, z11-12).
                bool tonkaAtCounter = (room.interiorId == "Interior_13_carpenter" && placedId == "tonka") ||
                    (room.interiorId == "Interior_15_blacksmith" && placedId == "barry") ||
                    (room.interiorId == "Interior_14_monster_shop" && placedId == "master") ||
                    (room.interiorId == "Interior_16_general_store" && placedId == "fur");
                if (tonkaAtCounter) position += Vector3.forward * .4f;
                // Vivian stands 4 tiles further down the screen in the theater (by request). Interiors use
                // the town camera turned 180 degrees, so "down" on screen is +Z.
                if (room.interiorId == TheaterRoom && placedId == "vivian" && cell.x >= 0)
                {
                    cell += new Vector2Int(0, 4);
                    position = RetailTownActorPosition(position + Vector3.forward * 4f, 0f);
                }
                bool templeJorda = placedId == "jorda" && room.interiorId is "Interior_11_temple" or "Interior_12_temple_2";
                if (templeJorda)
                {
                    // The captured altars occupy Z 10-11 / 11-12. Stand in the
                    // half-tile aisle behind them, rather than in the nave.
                    position = CellPosition(cell) + Vector3.forward * .85f;
                    // Yoda's cels extend six pixels below the bank's origin.
                    position = RetailTownActorPosition(position,6f/RetailTownResidentSpriteView.TownPixelsPerUnit);
                }
                bool useAuthoredCell = cell.x >= 0 && cell != _playerCell &&
                    (seated || templeJorda || barCounterNpc || tonkaAtCounter || TownPositionOpen(position, feetHeight: position.y));
                if (!useAuthoredCell)
                {
                    cell = room.interiorId == HomeScenes[2] && placedId == "wreath"
                        ? FindHouseThreeWreathCell() : FindInteriorResidentCell();
                    if (cell.x < 0) continue;
                    position = RetailTownActorPosition(CellPosition(cell), 0f);
                }
                // Keep the race service in its authored spot after Silver moves home.
                if (room.interiorId == RaceLobby && placedId == "race_silver")
                {
                    prefab = FindStoryResidentPrefab("dar");
                    if (!prefab) continue;
                    placedId = "race_host";
                }
                var instance = Spawn(prefab, cell, prefab.name);
                instance.transform.position = position;
                var npc = instance.GetComponent<NPCController>();
                npc.npcId = placedId;
                RetailResidentBanks.Apply(instance, placedId);
                if (seated)
                {
                    instance.transform.position=new Vector3(cell.x+.5f,0f,cell.y+.625f);
                    instance.transform.rotation=Quaternion.LookRotation(Vector3.forward);
                    if(instance.TryGetComponent<RetailTownResidentSpriteView>(out var seatedView))seatedView.SetSeated(true);
                    var depth=instance.GetComponent<AzureDreamsReimagined.Rendering.ActorSpriteDepth>();
                    if(!depth)depth=instance.AddComponent<AzureDreamsReimagined.Rendering.ActorSpriteDepth>();
                    depth.SetSeated(true,new Vector3(0f,0f,.22f));
                }
                if (seated && npc.TryGetComponent<TownHumanoidView>(out var humanoid))
                    humanoid.SetSeated(0.5f);
                if (placedId is "bar_hunter_1" or "bar_hunter_2" or "bar_hunter_3")
                    npc.GetComponent<CharacterStats>().displayName = T("Hunter", "Caçador");
                if (npc.npcId == "hush") MatchHushVisualToKoh(npc);
                npc.ConfigureConversation(_townFlow.State);
                if (!instance.TryGetComponent<TownDialogueProgress>(out var progress))
                    progress = instance.AddComponent<TownDialogueProgress>();
                if (npc.npcId != "wreath") progress.Prepare(npc);
                _townPeople.Add(npc);
                AddNpcCell(cell);
            }

            // Wreath and Weedy are permanent residents of Koh's home. Keep them
            // present even if an interior scene's resident list is incomplete or
            // one of its authored cells becomes blocked by a house upgrade.
            if (HouseIndex >= 0)
            {
                EnsureKohHomeResident(room, "wreath");
                EnsureKohHomeResident(room, "weedy");
            }
        }

        private void MatchHushVisualToKoh(NPCController hushNpc)
        {
            if (!hushNpc || !_player) return;
            // The retail bank already has Hush's native size and palette.
            if (hushNpc.TryGetComponent<RetailTownResidentSpriteView>(out _)) return;

            // Do not select an arbitrary descendant renderer here.  Koh's hand
            // equipment is also made of SpriteRenderers, so that selection can
            // make Hush inherit a weapon's tiny bounds and effectively vanish.
            var kohRoot = _player.transform.Find("Koh Sprite");
            var hushRoot = hushNpc.transform.Find("Character Sprite");
            var koh = kohRoot ? kohRoot.GetComponent<SpriteRenderer>() : null;
            var hush = hushRoot ? hushRoot.GetComponentInChildren<SpriteRenderer>() : null;
            if (koh && hush && koh.bounds.size.y > 0f && hush.bounds.size.y > 0f)
            {
                float scale = koh.bounds.size.y / hush.bounds.size.y;
                if (scale is > 0.1f and < 8f)
                    hushNpc.transform.localScale *= scale;
            }

            // His body is generated by TownCharacterSpriteView at instantiation.
            // Make the generated renderers explicit after fitting so scene state
            // cannot leave the story NPC present but visually disabled.
            foreach (var renderer in hushNpc.GetComponentsInChildren<SpriteRenderer>(true))
                renderer.enabled = true;
        }

        private void EnsureKohHomeResident(TownInteriorScene room, string npcId)
        {
            if (_townPeople.Exists(person => person && person.npcId == npcId)) return;

            GameObject prefab = null;
            if (room.residentPrefabs != null)
                foreach (var candidate in room.residentPrefabs)
                    if (candidate && candidate.TryGetComponent<NPCController>(out var resident) && resident.npcId == npcId)
                    {
                        prefab = candidate;
                        break;
                    }
            if (!prefab) prefab = FindStoryResidentPrefab(npcId);
            if (!prefab) return;

            bool houseThreeWreath = room.interiorId == HomeScenes[2] && npcId == "wreath";
            Vector2Int cell = houseThreeWreath ? FindHouseThreeWreathCell() : new(-1, -1);
            if (!houseThreeWreath && room.residentPrefabs != null && room.residentCells != null)
                for (int i = 0; i < room.residentPrefabs.Length && i < room.residentCells.Length; i++)
                    if (room.residentPrefabs[i] == prefab && room.residentCells[i].x >= 0 &&
                        room.MapLayoutCell(room.residentCells[i]) != _playerCell &&
                        TownPositionOpen(CellPosition(room.MapLayoutCell(room.residentCells[i]))))
                    {
                        cell = room.MapLayoutCell(room.residentCells[i]);
                        break;
                    }
            if (cell.x < 0 && !houseThreeWreath) cell = FindInteriorResidentCell();
            if (cell.x < 0) return;

            var instance = Spawn(prefab, cell, prefab.name);
            instance.transform.position = RetailTownActorPosition(CellPosition(cell), 0f);
            var npc = instance.GetComponent<NPCController>();
            npc.ConfigureConversation(_townFlow.State);
            if (!instance.TryGetComponent<TownDialogueProgress>(out var progress))
                progress = instance.AddComponent<TownDialogueProgress>();
            if (npcId != "wreath") progress.Prepare(npc);
            _townPeople.Add(npc);
            AddNpcCell(cell);
        }

        private Vector2Int FindHouseThreeWreathCell()
        {
            if (TownResidentPlacementCatalog.TryGetInteriorCell(HomeScenes[2], "wreath", 0, out var preferred) &&
                StoryResidentCellOpen(preferred)) return preferred;

            // Restrict fallback to the main room, clear of the bedroom doorway at X22/Z16.
            for (int z = 11; z <= 15; z++)
                for (int x = 25; x <= 30; x++)
                {
                    var candidate = new Vector2Int(x, z);
                    if (StoryResidentCellOpen(candidate)) return candidate;
                }
            return new(-1, -1);
        }

        private Vector2Int FindInteriorResidentCell()
        {
            for (int radius = 2; radius < 12; radius++)
                for (int z = -radius; z <= radius; z++)
                    for (int x = -radius; x <= radius; x++)
                    {
                        var c = _playerCell + new Vector2Int(x, z);
                        if (Mathf.Abs(x) + Mathf.Abs(z) < 2 || _npcCells.Contains(c)) continue;
                        var pos = CellPosition(c);
                        if (TownPositionOpen(pos) && TownPositionOpen(pos + Vector3.right * 0.6f) &&
                            TownPositionOpen(pos + Vector3.forward * 0.6f)) return c;
                    }
            return new Vector2Int(-1, -1);
        }
        private bool TryExitInterior()
        {
            if (!_interior || !_player || _heldTownPot) return false;

            // Home-hut passages activate by touch. Check this before the house
            // exit because Level 1 keeps both markers close to the same wall.
            int house = HouseIndex;
            if (house >= 0 && NearHomePoint(HomeHutMarker(house), 0.58f))
            {
                StartCoroutine(LoadInterior(HutScenes[CurrentHutRank]));
                return true;
            }

            if (house >= 0 && _homeBathRank < 0)
            {
                bool onMat = NearHomePoint(BathDoorPosition(house), HomeBathTouchRadius);
                if (!onMat) _homeBathMatContact = false;
                else if (!_homeBathMatContact)
                {
                    _homeBathMatContact = true;
                    BeginHomeBath(house);
                    return true;
                }
            }

            if (TryArcadePassage() || TryCasinoPassage()) return true;
            if (ArcadeBatting) return false;
            if (InRaceCourse) return false; // see the return-marker note in AdoptInterior
            if (_interior.interiorId == CasinoRouletteRoom) return false;
            Vector3 delta = _player.transform.position - (InMonsterShop ? CellPosition(MonsterShopExit) : HomeEntry(_interior)); delta.y = 0f;
            float exitRadius = house == 0 ? 0.58f : 1.2f;
            if (delta.sqrMagnitude > exitRadius * exitRadius) { _poolExitContact = false; return false; }
            // Wotta at the pool exit (original lines, TowerGameController.VivianPoolDate.cs).
            if (PoolExitDialogue()) return true;
            if (BlockPoolExitInSwimwear()) return true;

            // The Monster Hut is an extension of Koh's home, not a town building.
            // Walking through its return marker must therefore load the currently
            // built house level instead of using the generic town-exit path.
            if (InHomeHut)
            {
                StartCoroutine(LoadInterior(CurrentHomeScene()));
                return true;
            }
            if (TryStartHomeFarewell()) return true;
            StartCoroutine(LeaveInterior()); return true;
        }
        private IEnumerator LeaveInterior()
        {
            if (_changingInterior || !_interior || _carriedItem != null) yield break;
            if (BlockPoolExitInSwimwear()) yield break;
            bool doorFade = UsesDoorFade();
            uint transitionGeneration = BeginInteriorTransition();
            try
            {
                if (doorFade)
                {
                    PlayInteriorDoorSound(entering: false);
                    BeginDoorFadeOut();
                    while (DoorStillDarkening) yield return null;
                    if (!IsCurrentInteriorTransition(transitionGeneration)) yield break;
                    if (!_interior) yield break;
                }
                var scene = _interior.gameObject.scene;
                _interior = null;
                _homePanel = 0;
                EnterTown();
                if (_outsidePosition != Vector3.zero)
                {
                    _player.transform.position = _outsidePosition;
                    _playerCell = new Vector2Int(Mathf.RoundToInt(_outsidePosition.x), Mathf.RoundToInt(_outsidePosition.z));
                    _townFacing = _outsideFacing;
                    if (_kohSprite) _kohSprite.SetFacing(_townFacing);
                    UpdateCameraFollow(snap: true);
                }
                yield return SceneManager.UnloadSceneAsync(scene);
                if (doorFade && IsCurrentInteriorTransition(transitionGeneration) && AssetUnloadDue(afterTower: false))
                    yield return UnloadUnusedAssets();
                double deadline = Time.realtimeSinceStartupAsDouble + StreamedRevealGraceSeconds;
                while (doorFade && IsCurrentInteriorTransition(transitionGeneration) &&
                       Time.realtimeSinceStartupAsDouble < deadline && ResidentArtPending())
                    yield return null;
            }
            finally
            {
                FinishInteriorTransition(transitionGeneration, towerReturn: false);
            }
        }
    }
}
