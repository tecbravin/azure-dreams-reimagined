using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using AzureDreams.Core;
using CoreTurns = AzureDreams.Core.TurnSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController : MonoBehaviour
    {
        private enum Area { Town, Tower }

        [Header("Editable character prefabs and data")]
        [SerializeField] private GameObject _playerPrefab;
        [SerializeField] private GameObject _creaturePrefab;
        [SerializeField] private GameObject _npcPrefab;
        [SerializeField] private ActorDefinition _playerDefinition;
        [SerializeField] private ActorDefinition _creatureDefinition;
        [SerializeField] private ActorDefinition _npcDefinition;
        [Header("Editable environment materials")]
        [SerializeField] private Material _groundMaterial;
        [SerializeField] private Material _wallMaterial;
        [SerializeField] private Material _accentMaterial;
        [SerializeField] private Camera _gameCamera;

        // --- Optional FX prefabs (loaded from Resources/FX if not assigned) ---
        [SerializeField] private GameObject _fxAttack;
        [SerializeField] private GameObject _fxMagic;
        [SerializeField] private GameObject _fxDust;
        private readonly List<GameObject> _generated = new List<GameObject>();
        // Mutate via Add/Remove/ClearTowerWall(s): minimap sight/revelation caches depend on it.
        private readonly HashSet<Vector2Int> _walls = new HashSet<Vector2Int>();
        // Mutate via Add/RemoveNpcCell or ClearNpcCells, including scripted tower visitors.
        private readonly List<Vector2Int> _npcCells = new List<Vector2Int>();
        private readonly List<ItemPickup> _townPickups = new List<ItemPickup>();
        [SerializeField] private string _runBinding = "<Keyboard>/leftShift";
        private InputAction _runAction;
        private InputAction _move;
        private InputAction _interact;
        private bool _towerInteractPending;
        private InputAction _cancel;
        private InputAction _skipAction;
        private float _fastWaitReady;
        private GameObject _player;
        /// <summary>Per-creature runtime state — supports multiple monsters per floor.</summary>
        private struct CreatureState
        {
            public GameObject View;
            public Vector2Int Cell;
            public int Health;
            public bool CarriesWaterMedal;
            public bool GoldenPicket;
            public bool Boss; // second tower boss rules: TowerGameController.Bosses.cs
            public bool GarudaEscaped66, GarudaEscaped33;
            public AzureDreams.Core.ActorRecord Actor;
            public AzureDreamsReimagined.Rendering.PsxSpriteRenderer Animation;
            public ActorLocomotionView Locomotion;
        }
        private readonly CreatureRoster _creatures = new();
        private Vector2Int _playerCell;
        private Vector2Int _stairCell;
        private Vector2Int _gateCell;
        private Vector2Int _lootCell;
        private bool _hasLoot;
        private Area _area;
        private int _floor;
        private int _health;
        private int _gold;
        private int _runLoot;
        private int _townLevel = 1;
        private float _moveTimer;
        private const float MessageIdleSeconds = 8f;
        private const float MessageInputIdleSeconds = 6f;
        private float _messageInputActivity;
        private const int MaxVisibleMessages = 4;
        private readonly List<string> _messageStack = new List<string>();
        private int _messageScroll;
        private int _messageRevision;
        private float _messageStackActivity;
        private int _combatMessageLines;
        private string _message
        {
            get
            {
                if (_messageStack.Count == 0) return string.Empty;
                return _messageStack[Mathf.Clamp(_messageScroll, 0, _messageStack.Count - 1)];
            }
            set
            {
                if (string.IsNullOrEmpty(value))
                {
                    ClearMessageLog();
                    return;
                }
                if (IsDialogueWindowActive) return;
                _messageRevision++;
                // "Used X." followed by "Used X. / HP up!" is one message growing, not two: do not repeat the first part.
                int last = _messageStack.Count - 1;
                string shown = last >= 0 && Time.unscaledTime - _messageStackActivity < 1f ? _messageStack[last] : null;
                bool more = shown != null && value.Length > shown.Length;
                if (more && value.StartsWith(shown + "\n", System.StringComparison.Ordinal))
                {
                    _messageStack[last] = value;
                    RecordFloorMessage(value.Substring(shown.Length + 1));
                }
                else if (more && value.EndsWith("\n" + shown, System.StringComparison.Ordinal))
                {
                    _messageStack[last] = value;
                    RecordFloorMessage(value.Substring(0, value.Length - shown.Length - 1));
                }
                else
                {
                    _messageStack.Add(value);
                    RecordFloorMessage(value);
                }
                _messageStackActivity = Time.unscaledTime;
                _messageScroll = _messageStack.Count - 1;
            }
        }

        private bool IsDialogueWindowActive =>
            ((IsShowingVisitorDialogue || (_area == Area.Town && (_activeTownNpc || _storySpeaker ||
                KewneMeetingSpeaking || _townObjectDialogueOpen))) && (!string.IsNullOrEmpty(_dialogueLine) ||
                // Koh's own choice windows have no spoken line but must still be drawn.
                (_storySpeaker && _storyChoices is { Length: > 0 })));

        private bool HasVisibleMessage =>
            IsDialogueWindowActive ||
            (_messageStack.Count > 0 &&
             (_activeTownNpc || _storySpeaker || KewneMeetingSpeaking || _townObjectDialogueOpen || _rowanOfferPending ||
              !MessageLogExpired));

        private void ClearMessageLog()
        {
            _messageRevision++;
            _messageStack.Clear();
            _messageScroll = 0;
            _messageStackActivity = 0f;
        }

        // A new line gets its own reading window even if it arrives after a long idle.
        private bool MessageLogExpired =>
            Time.unscaledTime - _messageStackActivity >= MessageIdleSeconds ||
            Time.unscaledTime - Mathf.Max(_messageInputActivity, _messageStackActivity) >= MessageInputIdleSeconds;

        private void TrackMessageLogInput(Vector2 movement)
        {
            if (_messageStack.Count > 0 && PlayerInputHeld(movement, true)) _messageInputActivity = Time.unscaledTime;
        }

        private bool PlayerInputHeld(Vector2 movement, bool pointerMotion)
        {
            var mouse = Mouse.current;
            bool active = movement.sqrMagnitude > .01f || Keyboard.current?.anyKey.isPressed == true ||
                Touchscreen.current?.primaryTouch.press.isPressed == true ||
                (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed ||
                    mouse.middleButton.isPressed || (pointerMotion && mouse.delta.ReadValue().sqrMagnitude > .01f) ||
                    mouse.scroll.ReadValue().sqrMagnitude > .01f));
            if (!active && _inputMapping != null)
                for (int i = 0; i < _inputMapping.Entries.Count; i++)
                    if (_inputMapping.Entries[i].Action.IsPressed()) { active = true; break; }
            return active;
        }

        private void ExpireIdleMessageLog()
        {
            if (_messageStack.Count == 0 || _activeTownNpc || _storySpeaker || KewneMeetingSpeaking ||
                _townObjectDialogueOpen || _rowanOfferPending || !MessageLogExpired)
                return;
            ClearMessageLog();
        }
        private bool _showControls;
        private bool _testInvulnerable;
        public bool IsTestInvulnerable => _testInvulnerable;
        private string _dialogueSpeaker;
        private string _dialogueLine;
        private string _visibleDialogue;
        private float _dialogueStarted;
        private Texture2D _dialoguePortrait;

        private void ShowTownDialogue(string speaker, string line, Texture2D portraitOverride)
        {
            ClearMessageLog();
            _dialogueSpeaker = speaker;
            _dialogueLine = ResolveHeroName(GameLanguage.Dialogue(speaker, line));
            _visibleDialogue = string.Empty;
            _dialogueStarted = Time.unscaledTime;
            _dialoguePortrait = portraitOverride;
            _dialogueTextScroll = Vector2.zero;
            if (!portraitOverride) FindDialoguePortrait(speaker);
            // Ordinary resident talk shows the speaker's default portrait: use its matching pose too.
            // Story talk (StoryAsk) applies the pose of its own portrait right after this call.
            if (!_storySpeaker && _activeTownNpc) ApplyResidentDialoguePose(_activeTownNpc, DefaultTalkPortrait(speaker));
        }

        private Texture2D FindDialoguePortrait(string speaker)
        {
            // The bowling gambler keeps the name "Gambler" but is drawn as Bet (no Classic portrait exists).
            if (_activeTownNpc && _activeTownNpc.npcId == "bowling_gambler" && AssetMode.IsReimagined)
                return StreamPortrait("Dialogue/Bet_variant0_frame0");
            if (speaker == "Kewne") return KewneDialoguePortrait(KewneNeutralPortrait, _dialogueStarted);
            if (speaker == "Fon") return FonDialoguePortrait(_storyPortraitStarted);
            if (speaker == "Selfi") return StreamPortrait(SelfiPortrait(0));
            if (speaker == "Patty") return StreamPortrait(PattyPortrait(0));
            if (speaker is "Mia" or "Miya") return StreamPortrait(MiaPortrait(0));
            if (speaker == "Vivian") return StreamPortrait(VivianPortrait(0));
            if (speaker == "Fur") return StreamPortrait(FurPortrait(0));
            if (speaker == "Cherrl") return StreamPortrait(CherrlPortrait(0));
            if (speaker == "Nico") return StreamPortrait(NicoPortrait(NicoNeutral));
            if (speaker == "Wreath") return StreamPortrait(WreathPortrait);
            if (speaker == "Weedy") return StreamPortrait(WeedyPortrait);
            if (speaker == "Guy") return GuyDialoguePortrait(GuyPortrait);
            if (speaker == "Aunt" && AssetMode.IsReimagined)
            {
                float started = _prologue == Prologue.Off ? _dialogueStarted : _prologueStarted;
                int frame = (Time.unscaledTime - started) % 3.6f >= 3.45f ? 1 : 0;
                return StreamPortraitFrame("Dialogue/Aunt_variant0_frame0", frame);
            }
            string name = speaker switch
            {
                // Silver uses the original elderly/Grandpa portrait rather
                // than falling back to the empty generic-resident portrait.
                "Silver" => "Grandpa",
                "Aunt" or "Ghosh" or "Grandpa" or "Jorda" or "Kewne" => speaker,
                _ => null
            };
            return name == null ? null : StreamPortrait($"Dialogue/{name}_variant0_frame0");
        }

        private static void DrawDialoguePortrait(Texture2D portrait, Rect box, bool rightAligned = false, float scale = 1f,
            float offset = 0f)
        {
            if (!portrait || Event.current.type != EventType.Repaint) return;
            var rect = DialoguePortraitRect(portrait, box, rightAligned, scale);
            rect.x += offset * rect.width;
            GUI.DrawTexture(rect, portrait, ScaleMode.ScaleToFit);
        }

        private static Rect DialoguePortraitRect(Texture2D portrait, Rect box, bool rightAligned = false, float scale = 1f)
        {
            float height = Mathf.Max(0f, Mathf.Min(134f * 3f, box.y - 8f)) * scale;
            float width = height * portrait.width / portrait.height;
            float x = rightAligned ? box.xMax - width - 8f : box.x + 8f;
            return new Rect(x, box.y - height, width, height);
        }

        private static void DrawDialoguePortraitPatch(Texture2D portrait, Texture2D patch, Rect box, Rect normalized)
        {
            Rect target = DialoguePortraitRect(portrait, box);
            var area = new Rect(target.x + normalized.x * target.width, target.y + normalized.y * target.height,
                normalized.width * target.width, normalized.height * target.height);
            var uv = new Rect(normalized.x, 1f - normalized.yMax, normalized.width, normalized.height);
            GUI.DrawTextureWithTexCoords(area, patch, uv, alphaBlend: true);
        }
        private GUIStyle _bodyStyle;
        private GUIStyle _messageStyle;
        private System.Random _random;

        // --- Inventory & familiar (port of Azure Dreams signature mechanics) ---
        private readonly Inventory _townInventory = new Inventory();
        private Inventory _runInventory;
        private ActorDefinition _familiarDefinition;
        private int _familiarHealth;
        private GameObject _familiar;
        [SerializeField] private GameObject _kewnePrefab;
        [SerializeField] private ActorDefinition _kewneDefinition;

        [SerializeField] private GameObject _pulunpaPrefab;
        [SerializeField] private GameObject _noisePrefab;
        [SerializeField] private GameObject _trollPrefab;

        [SerializeField] private GameObject _baloonPrefab;
        [SerializeField] private GameObject _flamePrefab;
        [SerializeField] private GameObject _cyclonePrefab;

        private GameObject MonsterPrefab(AzureDreams.Core.MonsterSpecies species)
        {
            var prefab = species switch
            {
                AzureDreams.Core.MonsterSpecies.KEWNE => _kewnePrefab,
                AzureDreams.Core.MonsterSpecies.PULUNPA => _pulunpaPrefab,
                AzureDreams.Core.MonsterSpecies.NOISE => _noisePrefab,
                AzureDreams.Core.MonsterSpecies.TROLL => _trollPrefab,
                AzureDreams.Core.MonsterSpecies.BALOON => _baloonPrefab,
                AzureDreams.Core.MonsterSpecies.FLAME => _flamePrefab,
                AzureDreams.Core.MonsterSpecies.CYCLONE => _cyclonePrefab,
                _ => null
            };
            if (prefab) return prefab;
            // Unity null check, not `??`: a stale prefab reference is a destroyed-looking object that `??` would keep.
            var registered = RegisteredMonsterPrefab((int)species);
            return registered ? registered : _creaturePrefab;
        }

        private bool _familiarWaiting;
        private InputAction _familiarCommand;
        private GameObject SpawnFamiliar(bool pullFromBag = false, bool showSummoningEffect = true)
        {
            bool kewne = _kewneDefinition && _familiarDefinition == _kewneDefinition;
            if (kewne) _familiarDefinition = _kewneDefinition;
            _familiarActor.Species = _hatchedSpecies > 0 ? (byte)_hatchedSpecies :
                kewne ? (byte)AzureDreams.Core.MonsterSpecies.KEWNE : (byte)0;
            if (_familiarActor.Level == 0 && _familiarActor.Species != 0 &&
                TryGetLevelStats(_familiarActor.Species, 1, out var stats))
                ApplyFreshStats(_familiarActor, stats);
            if (_familiarActor.Species == 0 && _familiarActor.MaxMp == 0)
            {
                _familiarActor.MaxMp = _familiarActor.BaseMp = 100;
                _familiarActor.CurrentMp = 100;
            }
            var prefab = (kewne || _hatchedSpecies == (int)AzureDreams.Core.MonsterSpecies.KEWNE) && _kewnePrefab
                ? _kewnePrefab : _hatchedSpecies > 0 ? HatchedFamiliarPrefab(_hatchedSpecies) : _creaturePrefab;
            var familiar = SpawnActor(prefab,
                _familiarCell, "Familiar - " + FamiliarDisplayName, species: _familiarActor.Species,
                palette: FamiliarPalette(_familiarActor.Species, _familiarActor));
            if (showSummoningEffect && (_summoningSheet || pullFromBag))
                StartCoroutine(PresentFamiliarSummoning(familiar, pullFromBag));
            return familiar;
        }

        private bool IsFamiliarDistant()
        {
            // Retail contact: kept in a shared room, lost from six tiles away outside of it.
            if (!_familiar) return false;
            return !UpdateAwareness(_familiarActor, _familiarCell, _playerCell);
        }
        private Vector2Int _familiarCell;
        private ItemDefinition _potionItem;
        private bool _rowanOfferPending;

        private const int MapSize = 12;

        public void Configure(GameObject playerPrefab, GameObject creaturePrefab, GameObject npcPrefab,
            ActorDefinition playerDefinition, ActorDefinition creatureDefinition, ActorDefinition npcDefinition,
            Material groundMaterial, Material wallMaterial, Material accentMaterial, Camera gameCamera)
        {
            _playerPrefab = playerPrefab;
            _creaturePrefab = creaturePrefab;
            _npcPrefab = npcPrefab;
            _playerDefinition = playerDefinition;
            _creatureDefinition = creatureDefinition;
            _npcDefinition = npcDefinition;
            _groundMaterial = groundMaterial;
            _wallMaterial = wallMaterial;
            _accentMaterial = accentMaterial;
            _gameCamera = gameCamera;
        }

        private void OnEnable()
        {
            RegisterLoadingCoverage();
            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            _cancel = new InputAction("Cancel", InputActionType.Button, "<Keyboard>/q");
            _move.Enable();
            _interact.Enable();
            _cancel.Enable();
            _mapAction = new InputAction("Map", InputActionType.Button, _mapBinding);
            _mapAction.Enable();
            _liftAction = new InputAction("Lift", InputActionType.Button, _liftBinding);
            _liftAction.Enable();
            _runAction = new InputAction("Run", InputActionType.Button, _runBinding);
            _runAction.Enable();
            _inventoryAction = new InputAction("Inventory", InputActionType.Button, _inventoryBinding);
            _inventoryAction.Enable();
            _familiarCommand = new InputAction("Familiar follow or wait", InputActionType.Button, "<Keyboard>/j");
            _familiarCommand.Enable();
            _skipAction = new InputAction("Skip turn", InputActionType.Button, "<Keyboard>/t");
            _skipAction.Enable();
            InitializeSettings();
            InitializeMobileInput();
            SubscribeTownEvents();
            SubscribeAssetMode();
            RefreshGroundItemIconStyle();
        }

        private void OnDisable()
        {
            if (_skipRing) Destroy(_skipRing);
            _skipRing = null;
            SetPadCursorHidden(false);
            if (s_shadowLights == this) s_shadowLights = null;
            Rendering.PsxLowResRender.SceneHidden = false;
            if (_plazaCat) _plazaCat.EndPet();
            EndCriticalStopIfDue(double.PositiveInfinity);
            foreach (var ghost in _dodgeAfterImages) ReleaseDodgeAfterImage(ghost);
            if (_rainMesh) DestroyGenerated(_rainMesh);
            if (_rainMaterial) DestroyGenerated(_rainMaterial);
            _impactPrefabs.Clear();
            TickCombatBursts(float.PositiveInfinity);
            TickImpactDetailsAt(float.PositiveInfinity);
            CancelInteriorTransition();
            ReleaseAmbientSound();
            ReleaseDustMotesResources();
            ReleaseTowerAmbienceResources();
            ReleaseTownWind();
            TickTrails(false);
            ReleaseWallVisibilityMaterials();
            if (_arcadeInkMaterial) { Destroy(_arcadeInkMaterial); _arcadeInkMaterial = null; }
            if (_bellTint) { Destroy(_bellTint); _bellTint = null; }
            if (_enchantmentMaterial) { Destroy(_enchantmentMaterial); _enchantmentMaterial = null; }
            ClearSpecialEffectPresentations(cancel: true);
            _pendingSpeciesEffects.Clear();
            ReleaseLoadingCoverage();
            _towerReturnCover = false;
            Application.lowMemory -= ReleaseIdleMemory;
            ClearTowerActionBuffer();
            ReleaseMouseMenu();
            ResetBeldoHomecoming();
            Shader.SetGlobalVector("_KohWallFadeTarget", Vector4.zero);
            ResetArcade(restorePlayer: true);
            ResetRacetrack();
            ResetRestaurantMeal(endingVisit: true);
            EndHomeBath();
            ReleaseWaterCrystal();
            ReleaseReturnMagic();
            StopPrologueAct();
            if (_prologueRoutine != null) StopCoroutine(_prologueRoutine);
            _prologueRoutine = null;
            DestroyPrologueCast();
            ReleaseAngelPresentation();
            if (_prologue != Prologue.Off) ReleaseEarlyPrologueAssets();
            ResetLevelUpCelebration();
            StopLevelUpMusic(resumeBackground: true);
            if (_titlePage == TitlePage.Opening) EndOpening();
            RestoreBlindnessView();
            if (_kohSprite)
            {
                _kohSprite.PresentStatusTint(false, false);
                _kohSprite.PresentParalysis(false);
                _kohSprite.PresentSleep(false);
            }
            ReleaseMobileInput();
            ReleaseSettings();
            UnsubscribeTownEvents();
            UnsubscribeAssetMode();
            ReleaseReimaginedItemSprites();
            ReleaseGroundItemIcons(keepViews: true);
            StopTowerEntrance();
            ResetElevatorAscent();
            if (_entranceAudio) _entranceAudio.Stop();
            if (_turnBusy) TickTurnPresentation(float.MaxValue);
            ClearOleem();
            ClearSand();
            ClearBellPresentation();
            _move?.Dispose();
            _interact?.Dispose();
            _cancel?.Dispose();
            _skipAction?.Dispose();
            _skipAction = null;
            _familiarCommand?.Dispose();
            _familiarCommand = null;
            _familiarRedTouch?.Dispose(); _familiarBlueTouch?.Dispose();
            _familiarRedTouch = _familiarBlueTouch = null;
            _inventoryAction?.Dispose();
            _inventoryAction = null;
            _inventoryOpen = false;
            _runAction?.Dispose();
            _runAction = null;
            _liftAction?.Dispose();
            _liftAction = null;
            _mapAction?.Dispose();
            _mapAction = null;
            ResetMinimap();
        }

        private void Start()
        {
            // The HUD uses no GUILayout (HudForm/CrispText lay out on plain rects), so skip the
            // IMGUI Layout event: OnGUI no longer runs the whole HUD one extra time per frame.
            // Do not reintroduce GUILayout calls in OnGUI code while this is off.
            useGUILayout = false;
            ReleaseSerializedElevatorSheet();
            InstallGroundShadows();
            LoadTileRelief();
            ApplyFramePacing();
            StartCoroutine(WarmUpRendering());
            PrepareLevelUpMusic();
            PreloadCommonSounds();
            _message = T("Welcome to Monsbaiya. Find the gate to enter the Tower.", "Boas-vindas a Monsbaiya. Encontre o portão para entrar na torre.");
            if (!_gameCamera)
                _gameCamera = Camera.main;
            // Load optional FX prefabs from Resources/FX if not assigned.
            if (!_fxAttack) _fxAttack = AssetMode.Load<GameObject>("FX/FX_Lightning");
            if (!_fxMagic) _fxMagic = AssetMode.Load<GameObject>("FX/FX_Magic");
            if (!_fxDust) _fxDust = AssetMode.Load<GameObject>("FX/FX_Dust");
            // Fog is applied by the post-process composite from the depth texture, per area and art style
            // (TowerGameController.Atmosphere.cs): the game's shaders never used Unity fog, and leaving it
            // on would only tint the URP particle FX (the one thing that does read it).
            AzureDreamsReimagined.Rendering.PsxFogSetup.DisableFog();
            // Low-res render
            InstallCameraEffects();
            if (_gameCamera != null && _gameCamera.GetComponent<AzureDreamsReimagined.Rendering.PsxLowResRender>() == null)
                _gameCamera.gameObject.AddComponent<AzureDreamsReimagined.Rendering.PsxLowResRender>();
            ApplyInternalResolution();
            if (_returnToTitleOnSceneLoad)
            {
                _returnToTitleOnSceneLoad = false;
                ShowTitle(skipOpening: true);
            }
            else if (_showTitleOnStart && gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()) ShowTitle();
            else WithWebPack(WebDeferredResources.Shared, StartPlayableGame);
            // New Game and Continue wait for this pack: fetch it while the opening plays, not after the choice.
            if (!_waitingForWebPack && !WebDeferredResources.Ready(WebDeferredResources.Shared))
                StartCoroutine(WebDeferredResources.LoadPack(WebDeferredResources.Shared, background: true));
        }

        private void StartPlayableGame()
        {
            PrepareLevelUpMusic();
            // Restore persisted progress. SaveSystem is the canonical save;
            // TownSaveVariables also receives live town events and acts as a
            // recovery source if the main save has not yet been written.
            if (HasAutomaticProgress)
            {
                int savedGold;
                int savedTownLevel;
                string savedFamiliar;
                int savedPotions;
                if (SaveSystem.HasSave)
                {
                    SaveSystem.Load(out savedGold, out savedTownLevel, out savedFamiliar, out savedPotions);
                }
                else
                {
                    savedGold = TownSaveVariables.Gold;
                    savedTownLevel = TownSaveVariables.TownLevel;
                    savedFamiliar = TownSaveVariables.GetString("familiar");
                    savedPotions = TownSaveVariables.GetItemCount("Healing Draught");
                }
                _gold = savedGold;
                _townLevel = savedTownLevel;
                if (!string.IsNullOrEmpty(savedFamiliar) && _creatureDefinition != null &&
                    _creatureDefinition.DisplayName == savedFamiliar)
                {
                    _familiarDefinition = _creatureDefinition;
                }
                if (_kewneDefinition && savedFamiliar == _kewneDefinition.DisplayName) _familiarDefinition = _kewneDefinition;
                if (savedPotions >= 0)
                {
                    if (_potionItem == null) _potionItem = CreatePotionDefinition();
                    _townInventory.AddItem(_potionItem, savedPotions);
                }
            }
            if (!HasAutomaticProgress && !TownSaveVariables.HasValue(TownReputation.HighestFloorKey))
                TownSaveVariables.SetInt(TownReputation.HighestFloorKey, 0);
            _townInventory.RestoreDungeonItems(TownSaveVariables.GetString("town_carried_dungeon_items"));
            _townStorage.RestoreDungeonItems(TownSaveVariables.GetString("town_stored_dungeon_items"));
            int storedPotions = TownSaveVariables.GetItemCount("town_storage_potions");
            if (storedPotions > 0)
            {
                if (!_potionItem) _potionItem = CreatePotionDefinition();
                _townStorage.AddItem(_potionItem, storedPotions);
            }
            int savedEggSpecies = TownSaveVariables.GetInt(ActiveEggSpeciesKey);
            if (savedEggSpecies > 0) EquipHatchedFamiliar(savedEggSpecies, 1);
            if (_familiarDefinition)
            {
                if (!RestoreStoredFamiliarActor(TownSaveVariables.GetString("traveling_familiar_record"), _familiarActor))
                    RestoreLegacyFamiliarProgression(_familiarActor, _familiarDefinition, _hatchedSpecies,
                        TownSaveVariables.GetInt(FamiliarExperienceKey));
                _familiarHealth = _familiarActor.Hp;
            }
            LoadBagRoster();
            ReadEntryCollars();
            ApplySeedStart();
            EnterTown();
            var openedInterior = FindAnyObjectByType<TownInteriorScene>();
            if (openedInterior) AdoptInterior(openedInterior);
            if (BeldoHomecomingPending) StartBeldoHomecoming();
            else if (!openedInterior && _startInTower) WithWebPack(WebDeferredResources.Tower, EnterTower);
        }

        private bool _applicationUnfocused;
        private int _focusChangedFrame = -1;

        private void OnApplicationFocus(bool focused)
        {
            ClearTowerActionBuffer();
            _applicationUnfocused = !focused;
            if (!focused) SetPadCursorHidden(false);
            _focusChangedFrame = Time.frameCount;
            if (!focused) SaveForBackground();
            if (MobileProfile.Active) AudioListener.pause = !focused; // area music: AzureBgm pauses on tab hide
            if (!isActiveAndEnabled) return;

            _move?.Reset();
            _interact?.Reset();
            _towerInteractPending = false;
            _cancel?.Reset();
            _runAction?.Reset();
            _liftAction?.Reset();
            _mapAction?.Reset();
            _kewneSkipHeld = 0f;
            _inventoryAction?.Reset();
            _familiarCommand?.Reset();
            _familiarRedTouch?.Reset(); _familiarBlueTouch?.Reset();
            ResetSettingsInput();
            if (focused)
            {
                UpdateCameraFollow(snap: true);
                return;
            }
            if (_mapView == MapView.Preview)
            {
                _mapView = MapView.Sidebar;
                _mapHeldSeconds = 0f;
            }
            if (_area == Area.Town)
            {
                ResetPush();
                if (_playerLocomotion) _playerLocomotion.Present(Vector3.zero, 0f, false);
            }
            else
            {
                ResetTowerPushHold();
            }
        }

        internal const float TowerAnimationSpeed = 0.85f;
        private const float TrapAnimationSpeed = 0.70f;
        private static float TowerAnimationDelta => Time.deltaTime * TowerAnimationSpeed;

        private float _fadeToBlack; // screen fade-to-black timer
        private float _fadeDuration; // screen fade-to-black duration

        private void Update()
        {
            if (_criticalStopUntil != 0) EndCriticalStopIfDue(Time.unscaledTimeAsDouble);
            if (_inputRoute != InputRoute.Free) ClearTowerActionBuffer();
            TickImageStreaming();
            if (_waitingForWebPack) return;
            RefreshMobileInput();
            TickMobileGestures();
            CaptureMobileGuiTap();
            TickMappedInput(); // reads last frame's _inputRoute for the menu wheel
            TickMouseMenu();
            _inputRoute = InputRoute.Menu; // until free play or a minigame claims this frame
            StreamedTextures.SetFocus(_player ? _player.transform.position : Vector3.zero,
                ReadMove().sqrMagnitude > .01f,
                _player && _area == Area.Town && !_interior);
            ExpireIdleMessageLog();
            TickLevelUpMusic();
            UpdateOutdoorSelfiMusic();
            TickNicoWaitingPose();
            TickResidentDialoguePose();
            TickMiaStalker();
            if (_applicationUnfocused && Application.isFocused) OnApplicationFocus(true);
            if (_applicationUnfocused || _focusChangedFrame == Time.frameCount) return;
            if (_plazaCat && _plazaCat.Petting)
            {
                if (_area != Area.Town || _interior || _changingInterior || !_player || !_kohSprite)
                    _plazaCat.EndPet();
                else if (_plazaCat.TickPet(Time.deltaTime)) return;
            }
            if (HandleVideoDoubleTap()) return;
            if (_area == Area.Town)
            {
                if (_familiarDefinition) RestoreTownFamiliarVitals(_familiarActor);
                foreach (var familiar in _bagFamiliars) RestoreTownFamiliarVitals(familiar.Actor);
            }
            if (HandleWakeUpLoadingDialogue()) return;
            if (HandleTitleInput() || HandlePrologueInput() || HandleBeldoHomecoming() || HandleTowerTopMovie() || HandleDancerScene() || _changingInterior || _wakeUpVisitorArriving || _wakeUpVisitorLeaving || _kewneSkipTransition || _goUpTransition || _goDownTransition || _kohCollapsePlaying || _returnMagicPlaying) return;
            if (_player) _unsavedPlaySeconds += Time.unscaledDeltaTime;
            // Hold control through Ghosh's entrance and all pages of Vivian's rose scene.
            if (_vivianRoseScenePlaying) { HandleTownStory(); return; }
            if (HandleHomeFarewellSkip()) return;
            if (TickHomeBath(Time.unscaledDeltaTime) || _restaurantMealAnimating || _poolSceneAnimating || _cherrlWalkAnimating || _vivianWalkAnimating || _homeFarewellAnimating || _cherrlWindowAnimating || _nicoFountainAnimating) return;
            if (HandleBeldoVision() || HandleBeldoEncounter() || HandleFallenKewne()) return;
            if (_elevatorAscending)
            {
                TickElevatorAscent(TowerAnimationDelta);
                return;
            }
            if (MonsterDenPlaying)
            {
                TickMonsterDen(TowerAnimationDelta);
                UpdateMinimap();
                return;
            }
            if (_townDoorOpening || _towerArrivalPlaying || _pullingFamiliarFromBag || _pickupView || _fusionPlaying || _familiarEvolutionsPlaying > 0) return;
            if (TickLevelUpCelebration(Time.unscaledDeltaTime)) return;
            if (_debugTrapPickerOpen) { HandleDebugTrapPickerInput(); return; }
            if (_debugItemPickerOpen) { HandleDebugItemPickerInput(); return; }
            if (_debugQuestPickerOpen) { HandleDebugQuestPickerInput(); return; }
            if (_debugMonsterPickerOpen) { HandleDebugMonsterPickerInput(); return; }
            if (HandleTheaterAct() || HandleArcadeInput() || HandleGymInput() || HandleBowlingInput() || HandleRacetrackInput() || HandleCasinoInput())
            {
                _inputRoute = InputRoute.Minigame; // they read the wheel themselves (zoom) or not at all
                return;
            }
            if (HandleSettingsInput()) return;
            if (DebugKeyboard != null && DebugKeyboard.numpad7Key.wasPressedThisFrame)
            {
                _testInvulnerable = !_testInvulnerable;
                _message = _testInvulnerable ? T("Test invulnerability ON", "Invulnerabilidade de teste ativada") : T("Test invulnerability OFF", "Invulnerabilidade de teste desativada");
            }
            if (DebugKeyboard != null && DebugKeyboard.numpad8Key.wasPressedThisFrame)
            {
                int amount = Mathf.Min(10000, int.MaxValue - _gold);
                _gold += amount;
                PersistTownProgress();
                _message = T($"+{amount}G (test). Money: {_gold}G.", $"+{amount}G (teste). Dinheiro: {_gold}G.");
            }
            if (HandleGiveRecipientPicker() || HandleItemTargetPicker()) return;
            if (HandleHomeStorageInput() || HandleCheckpointInput() || HandleGroundItemPrompt() || HandleTrapRearmInput() || HandleTutorialInput() || HandleVisitorEvent()) return;
            if (HandleRestoredPoolEvents()) return;
            if (HandleNicoCheroArrival()) return;
            if (HandleUpgradeAmountInput() || HandleOctopusDumplingStallInput() || HandleTownStory() || HandleCarpenterInput() || HandleGeneralStoreInput() || HandleBarryShopInput() || HandleMonsterShopInput() || HandleWeedyBookInput() || HandleKohHomeInput() || HandleInteriorInput()) return;
            if (HandleKewneMeeting() || TryStartKewneMeeting() || TryTowerTreeTalk()) return;
            _inputRoute = InputRoute.Free; // past every menu: the wheel zooms the camera
            if (_area == Area.Tower && DebugKeyboard?.numpad1Key.wasPressedThisFrame == true &&
                !_inventoryOpen && _inventoryMenu == InventoryMenu.Closed &&
                _towerRun?.CurrentState == TowerRunManager.State.InTower && _floor < int.MaxValue)
            {
                // Debug ascent skips the elevator animation, but keeps normal floor setup.
                // In particular, floor 2 must go to 3 rather than the sealed second tower.
                _ascendToSecondTower = false;
                StopEggWarming();
                CompleteElevatorAscent();
                return;
            }
            bool runHeld = RunRequested;
            bool passTurns = _area == Area.Tower && RunButtonHeld && _liftAction != null && _liftAction.IsPressed();
            CaptureTowerActionBuffer();
            QueueInventoryPress();
            bool wasBusy = _turnBusy;
            bool wasQuickStep = _quickTowerStep;
            bool wasRunningStep = _towerRunningStep;
            bool wasNearStep = _nearWalkStep;
            TickTurnPresentation(TowerAnimationDelta * (passTurns && _mapView != MapView.Full && !ThrowInFlight && !_spellPresentationStarted && _spellCues.Count == 0 ? 4f : 1f));
            UpdateMinimap();
            if (LevelUpCelebrationBlocksTurn) return;
            if (!wasBusy && HandleEggWarming()) return;
            if (_mapView == MapView.Full && !wasBusy)
            {
                if (!TryPassStatusBlockedTurn()) MoveInTower(ReadMovementDirection());
                return;
            }
            if (wasBusy)
            {
                if (!_turnBusy && _area == Area.Tower) NoticeWalkDanger(ReadMovementDirection());
                if (!_turnBusy && ConsumeTowerActionBuffer()) return;
                // Chain held movement; only one fresh, short-lived attack/lift intention can precede it.
                if ((wasQuickStep || wasRunningStep || wasNearStep) && !_inventoryQueued && !_turnBusy && !MonsterDenPlaying && !passTurns && _area == Area.Tower && !_pickupView &&
                    !KohSkipsAction && !_groundItemPrompt.HasValue && _checkpointMenu == CheckpointMenu.Closed &&
                    !_inventoryOpen && _inventoryMenu == InventoryMenu.Closed && _faceAction?.IsPressed() != true && _interact?.IsPressed() != true &&
                    _interact?.WasReleasedThisFrame() != true)
                {
                    float carry = _turnCarry;
                    MoveInTower(ReadMovementDirection());
                    // No frame time is lost between held steps, so the pace stays even.
                    if (_turnBusy) TickTurnPresentation(carry);
                }
                return;
            }
            if (TryPassStatusBlockedTurn()) return;
            bool inventoryHandled = HandleTowerInventory();
            _inventoryQueued = false;
            if (inventoryHandled) { _inputRoute = InputRoute.Menu; return; }
            if (passTurns || (_area == Area.Tower && _skipAction?.IsPressed() == true))
            {
                _towerInteractPending = false;
                ResetTowerPushHold();
                // Holding pass-turn with no monster near the party skips the turn presentation:
                // up to 20 turns a second instead of one full turn animation each (owner, 2026-12-17).
                bool fastWait = _area == Area.Tower && _skipAction?.IsPressed() == true && !HasNearbyPartyMonster(_playerCell);
                if (fastWait && Time.unscaledTime < _fastWaitReady) return;
                TryTowerAction(Vector2Int.zero);
                if (fastWait && _turnBusy)
                {
                    _finishSequentialImmediately = true;
                    TickTurnPresentation(float.MaxValue);
                    _fastWaitReady = Time.unscaledTime + 0.05f;
                }
                return;
            }
            if (TryOpenDebugTrapPicker() || TryOpenDebugQuestPicker() || TryOpenDebugItemPicker() || TryOpenDebugMonsterPicker() || TrySpawnDebugMonsterDen()) return;
            if (_area == Area.Town && _skipAction?.WasPressedThisFrame() == true)
            {
                if (TryAuraBikeInteraction() || SummonAuraBike()) return;
                SignalUnavailableAction();
            }
            ReadCameraControls();
            if (HandleMobileFacingSwipe()) return;
            Vector2 direction = ReadMovementDirection();
            if (_area == Area.Tower && HandleTowerInteractInput(direction, runHeld)) return;
            if (_area == Area.Town && _ridingAuraBike)
            {
                if (_interact?.WasPressedThisFrame() == true) { TryAuraBikeInteraction(); return; }
                if (MoveAuraBike(direction, Time.deltaTime)) return;
            }
            if (_area == Area.Town && _attackAction?.WasPressedThisFrame() == true &&
                !_activeTownNpc && !_heldTownPot && _carriedItem == null && TryTownGroundItemCell(out _))
            {
                if (!TryCollectDroppedTownItem())
                    _message = T("There is no room in your inventory.", "Não há espaço no inventário.");
                return;
            }
            if (_area == Area.Town && _liftAction != null && _liftAction.WasPressedThisFrame())
            { if (_carriedItem != null) ReleaseTownInventoryItem(false); else if (!TryLiftTownInventoryItem() && !TryTownPotLift()) FailTownLift(); return; }
            if (_area == Area.Town && _carriedItem != null && _attackAction?.WasPressedThisFrame() == true)
            { ReleaseTownInventoryItem(true); return; }
            if (_area == Area.Town && _heldTownPot && _attackAction?.WasPressedThisFrame() == true)
            { ThrowTownPot(); return; }
            if (_area == Area.Tower && HandleFamiliarCollarTouch()) return;
            if (_area == Area.Tower && !KohIsAsleep && (_familiar || _blueCollarAlly?.View) &&
                _familiarCommand != null && _familiarCommand.WasPressedThisFrame())
            {
                ToggleFamiliarMovementOverride();
                return;
            }
            if (Application.isEditor && _area == Area.Tower && !KohIsAsleep && _returnAction?.WasPressedThisFrame() == true)
            { ReturnToTown(true); return; }
            if (_area == Area.Tower && _liftAction != null && _liftAction.WasPressedThisFrame())
            { TryTowerLift(); return; }
            if (_area == Area.Tower && _attackAction?.WasPressedThisFrame() == true)
            { TryTowerAttack(_towerFacing); return; }
            if (_area == Area.Town && _townFlow &&
                _townFlow.State.Current == TownGameState.State.TownShop &&
                _cancel != null && _cancel.WasPressedThisFrame())
            { CancelRowanPurchase(); return; }
            if (_area == Area.Town && _interact?.WasPressedThisFrame() == true) { Interact(); return; }
            if (_area == Area.Town)
            {
                MoveInTown(direction, Time.deltaTime, TownRunRequested);
                if (direction != Vector2.zero && _townJumpHeight <= TownGroundTolerance) TryExitInterior();
                return;
            }
            MoveInTower(direction);
        }

        private Vector2 ReadMovementDirection() =>
            CameraRelativeMovement(_area == Area.Tower ? DigitalStick(ReadMove()) : ReadMove());

        private bool HandleTowerInteractInput(Vector2 direction, bool pushHeld)
        {
            // Defer a tap until release so a held Interact never triggers the tile
            // interaction before the player has a chance to pick a facing direction.
            if (_interact.WasPressedThisFrame()) _towerInteractPending = true;
            bool interactHeld = _interact.IsPressed();
            if (interactHeld)
            {
                if (direction.sqrMagnitude >= 0.5f)
                {
                    _towerInteractPending = false;
                    FaceTowerDirection(direction);
                    if (Mathf.Abs(_towerFacing.x) + Mathf.Abs(_towerFacing.y) == 1)
                        TickTowerPush(_towerFacing, Time.deltaTime, stayInPlace: true);
                    else ResetTowerPushHold();
                    return true;
                }
                if (pushHeld)
                {
                    _towerInteractPending = false;
                    if (Mathf.Abs(_towerFacing.x) + Mathf.Abs(_towerFacing.y) == 1)
                        TickTowerPush(_towerFacing, Time.deltaTime, stayInPlace: true);
                    return true;
                }
            }
            if (interactHeld)
            {
                ResetTowerPushHold();
                return false;
            }
            bool interact = _towerInteractPending && _interact.WasReleasedThisFrame();
            _towerInteractPending = false;
            if (interact)
            {
                ResetTowerPushHold();
                Interact();
            }
            return interact;
        }

        private void FaceTowerDirection(Vector2 direction)
        {
            // Facing accepts all eight front-tile directions.
            Vector2 normalized = direction.normalized;
            TryTowerFace(new Vector2Int(Mathf.RoundToInt(normalized.x), Mathf.RoundToInt(normalized.y)));
        }

        private Vector2Int _towerBlockedBumpStep;
        private Coroutine _towerWallBumpCoroutine;

        private void MoveInTower(Vector2 direction)
        {
            if (direction.sqrMagnitude < 0.5f)
            {
                _heldWalkPauseUntil = 0f; // released: the next press walks at once
                ResetTowerPushHold();
                _towerBlockedBumpStep = Vector2Int.zero;
                return;
            }
            if (_faceAction?.IsPressed() == true)
            {
                ResetTowerPushHold();
                _towerBlockedBumpStep = Vector2Int.zero;
                FaceTowerDirection(direction);
                return;
            }
            if (HeldWalkPaused(direction)) return;
            Vector2 normalized = direction.normalized;
            Vector2Int step = new(Mathf.RoundToInt(normalized.x), Mathf.RoundToInt(normalized.y));
            bool alreadyFacing = _towerFacing == step;
            TryTowerFace(step);
            if (RefuseHeldStep()) return;
            if (CreatureAt(_playerCell + step) >= 0)
            {
                _towerBlockedBumpStep = Vector2Int.zero;
                TickTowerPush(step, Time.deltaTime, stayInPlace: false);
                return;
            }
            ResetTowerPushHold();
            if (TryTowerAction(step))
            {
                _towerBlockedBumpStep = Vector2Int.zero;
                return;
            }
            if (alreadyFacing && _towerBlockedBumpStep != step && !_turnBusy && !KohIsAsleep &&
                !CanTowerStep(_playerCell, step, _playerActor))
            {
                _towerBlockedBumpStep = step;
                PlayTowerWallBump(step);
            }
        }

        private void PlayTowerWallBump(Vector2Int step)
        {
            if (!_player || !isActiveAndEnabled) return;
            if (_towerWallBumpCoroutine != null) StopCoroutine(_towerWallBumpCoroutine);
            _towerWallBumpCoroutine = StartCoroutine(AnimateTowerWallBump(step));
        }

        private System.Collections.IEnumerator AnimateTowerWallBump(Vector2Int step)
        {
            var anchorCell = _playerCell;
            Vector3 origin = CellPosition(anchorCell);
            Vector3 nudge = new Vector3(step.x, 0f, step.y).normalized * .11f;
            const float duration = .11f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (!_player || _area != Area.Tower || _turnBusy || _playerCell != anchorCell) break;
                float u = Mathf.Sin((t / duration) * Mathf.PI);
                _player.transform.position = origin + nudge * u;
                yield return null;
            }
            if (_player && _area == Area.Tower && !_turnBusy && _playerCell == anchorCell)
                _player.transform.position = origin;
            _towerWallBumpCoroutine = null;
        }

        private void Interact()
        {
            if (_area == Area.Town && _townJumpHeight > 0f) return;
            if (_turnBusy || (_area == Area.Tower && KohIsAsleep)) return;
            if (_area == Area.Tower && CanUseFloorElevator && _playerCell == _stairCell && !_carriedView)
            {
                OpenFloorElevatorMenu();
                return;
            }
            if (_area == Area.Tower && TrySecondTowerElevator(fromInteract: true)) return;
            if (TryTowerEventInteraction() || TryInspectGroundItem() || TryOpenTrapRearm()) return;

            if (_area == Area.Town)
            {
                if (_townFlow && _townFlow.State.Current == TownGameState.State.TownShop)
                {
                    if (_cancel != null && _cancel.WasPressedThisFrame())
                    {
                        CancelRowanPurchase();
                        return;
                    }
                    ConfirmRowanPurchase();
                    return;
                }
                if (_activeTownNpc && TryTownConversation()) return;
                if (TryAuraBikeInteraction()) return;
                if (_townObjectDialogueOpen && TryTownObjectInteraction()) return;
                if (TryPetPlazaCat()) return;
                if (TryTownGateInteraction()) return;
                if (TryCollectDroppedTownItem() || TryCollectNearbyTownItem()) return;
                if (TryTownObjectInteraction()) return;
                if (TryBowlingInteraction() || TryCasinoInteraction() || TryMonsterShopCounter()) return;
                if (TryConstructionEntrance()) return;
                if (TryKohHomeInteraction()) return;
                if (TryTownConversation()) return;
            }
            SignalUnavailableAction();
            PlayRetailSound(RetailSfx.LiftFail, gain: 0.32f, at: _player ? _player.transform.position : (Vector3?)null);
        }

        private ItemDefinition CreatePotionDefinition()
        {
            var potion = ScriptableObject.CreateInstance<ItemDefinition>();
            potion.Configure("Medicinal Herb", ItemDefinition.ItemType.Heal, 20, 20, "Restores 20 HP.");
            potion.SetSaveId("Healing Draught");
            return potion;
        }

        private void EnterTown()
        {
            ClearTowerActionBuffer();
            if (_area == Area.Tower && _towerRun != null &&
                (_towerRun.CurrentState == TowerRunManager.State.InTower ||
                 _towerRun.CurrentState == TowerRunManager.State.Defeat ||
                 _towerRun.CurrentState == TowerRunManager.State.Victory))
            {
                ReturnToTown(_health > 0 && _towerRun.CurrentState != TowerRunManager.State.Defeat);
                return;
            }
            _area = Area.Town;
            _blueCollarFamiliar = null;
            _cameraYawOffset = 0f; // reset camera orientation when returning to town
            if (TryGetLevelStats(0, Mathf.Max(1, _playerActor.Level), out var townStats))
            {
                _playerActor.BaseHp = _playerActor.MaxHp = _playerActor.Hp = AttributeByte(townStats.hp);
                _playerActor.BaseAttack = _playerActor.CurrentAttack = _playerActor.EffectiveAttack = AttributeByte(townStats.atk);
                _playerActor.BaseDefense = _playerActor.CurrentDefense = _playerActor.EffectiveDefense = AttributeByte(townStats.def);
            }
            PrepareTownFamiliarRoster();
            if (_prologue == Prologue.Off) PlayAreaMusic("Town");
            _townInventory.IdentifyAllDungeonItems();
            _townStorage.IdentifyAllDungeonItems();
            if (_townInventory.StoreOverflow(_townStorage, Inventory.SlotCapacity, HomeStorageCapacity) > 0) PersistTownProgress();
            _familiarDefeated = false;
            AzureDreams.Core.TurnSystem.SetMode(AzureDreams.Core.TurnSystem.Mode.Free);
            _floor = 0;
            _runLoot = 0;
            _health = _playerDefinition ? _playerDefinition.MaxHealth : 20;
            _runInventory = null;
            ClearGenerated();
            BuildTownMap();
            _playerCell = UsingRetailTown ? new Vector2Int(64, 43) : new Vector2Int(5, 5);
            _townFacing = Vector2.up;
            _player = SpawnKoh(_playerCell, "Player - editable prefab");
            if (UsingRetailTown) _player.transform.position = RetailTownActorPosition(_player.transform.position, 0.55f);
            if (_returnTownAtGate)
            {
                _returnTownAtGate = false;
                SetTownReturnSpawn();
            }
            ResetTownNpcCellCache();
            ClearNpcCells();
            if (!UsingRetailTown)
            {
                var rowanCell = new Vector2Int(9, 4);
                AddNpcCell(rowanCell);
                var rowanPrefab = AssetMode.Load<GameObject>("Town/NPC_Rowan");
                var rowan = Spawn(rowanPrefab ? rowanPrefab : _npcPrefab, rowanCell, "Townsperson - Rowan");
                rowan.transform.position = new Vector3(rowan.transform.position.x, 0f, rowan.transform.position.z);
            }
            if (UsingRetailTown)
            {
                var gate = new GameObject("Tower Gate");
                gate.transform.SetParent(transform, false);
                gate.transform.position = new Vector3(_gateCell.x, 0f, _gateCell.y);
                _generated.Add(gate);
            }
            else
            {
                CreateTownAssetOrFallback("Tower_Gate", "Tower Gate", new Vector3(_gateCell.x, 0f, _gateCell.y),
                    Quaternion.identity, PrimitiveType.Cylinder, Vector3.one * 0.62f, _accentMaterial, false);
            }
            ConfigurePlayerView();
            UpdateCameraFollow(snap: true);
            InitializeTownInteractions();
            PlaceKohHomeEntrance();
            SpawnOutdoorStoryResidents();
        }

        private void EnterTower()
        {
            ClearTowerActionBuffer();
            // into_dn_door_jobs (door.c): reset sn_mam_pan_give on each tower entry.
            TownRetailScriptFlags.CreatePersistent().ClearBit(WreathFruitGivenFlag);
            TownSaveVariables.SetBool(WreathFruitAvailable, true);
            TownSaveVariables.SetBool(WeedyFruitGivenKey, false);
            TownSaveVariables.Save();
            TownEventBus.Publish(TownEventBus.EventId.PlayerLeftTown);
            bool enteringWithKewne = _kewneTutorialChoice.HasValue;
            if (enteringWithKewne) _useGeneratedTowerFloors = true;
            _area = Area.Tower;
            AzureDreams.Core.TurnSystem.SetMode(AzureDreams.Core.TurnSystem.Mode.TurnBased);
            _floor = 1;
            _runLoot = 0;
            TownSaveVariables.SetInt(SeedRules.VisitsKey, TownSaveVariables.GetInt(SeedRules.VisitsKey) + 1);
            if (!_familiarDefinition && _bagFamiliars.Count > 0) ActivateBagFamiliar(_bagFamiliars[0]);
            PrepareEntryCollars();
            if (_familiarDefinition)
            {
                _familiarHealth = FamiliarMaxHealth;
                _familiarActor.Hp = StatByte(_familiarHealth);
            }
            bool metAtGate = _kewneTutorialChoice.HasValue;
            _tutorialRun = !SeedSurvival && (_kewneTutorialChoice ??
                (_useGeneratedTowerFloors && !_familiarDefinition && NeedsKewneMeeting));
            _kewneTutorialChoice = null;
            _tutorialHintsSeen = 0;
            _starterJoinedThisRun = metAtGate;
            if (metAtGate)
            {
                var kewne = CreateSeedStarter(_kewneNameDraft) ?? new BagFamiliar { Definition = _kewneDefinition, Actor = new AzureDreams.Core.ActorRecord(), Nickname = _kewneNameDraft };
                _bagFamiliars.Add(kewne);
                ActivateBagFamiliar(kewne);
                _familiarInBag = _kewneSkipTransition;
                if (_familiarInBag && !SeedRules.HasSeed && TryGetLevelStats((int)AzureDreams.Core.MonsterSpecies.KEWNE, 1, out var stats))
                {
                    _familiarActor.Species = (byte)AzureDreams.Core.MonsterSpecies.KEWNE;
                    ApplyFreshStats(_familiarActor, stats);
                    _familiarHealth = _familiarActor.Hp;
                }
            }
            if (!_tutorialRun && !_familiarDefinition && _kewneDefinition && !TownSaveVariables.GetBool("starter_kewne_received"))
            {
                if (!JoinSeedStarter()) _familiarDefinition = _kewneDefinition;
                _starterJoinedThisRun = true;
            }
            // The first Kewne meeting (including skipped dialogue) enters with Kewne on foot.
            if (_starterJoinedThisRun) _familiarInBag = false;
            BeginManagedTowerRun();
            BuildTowerFloor();
            _firstFloorPreloadedAssets?.Clear();
            PrewarmTowerPresentation();
            if (!_enteringViaTrigger) TownEventBus.Publish(TownEventBus.EventId.PlayerEnteredTower);
            // Skipping the conversation still plays the walk through the gate.
            StartCoroutine(PlayTowerArrival());
        }

        private void ReturnToTown(bool survived)
        {
            if (!FinishManagedTowerRun(survived)) return;
            // Reset before any return event/transition, including the Beldo route
            // which bypasses LoadInterior's wake-up reset. Drop the previous
            // follow target so the default distance snaps without residual zoom.
            _cameraZoom = 1f;
            _cameraDistanceVelocity = 0f;
            _cameraFollowPlayer = null;
            TownEventBus.Publish(TownEventBus.EventId.PlayerReturnedFromTower, survived);
            bool homecoming = BeldoHomecomingPending;
            if (!homecoming) CoverTowerReturn();
            _returnTownAtGate = true;
            string returnMessage = _message;
            EnterTown();
            if (homecoming) StartBeldoHomecoming(returnMessage);
            else StartCoroutine(LoadInterior(CurrentHomeScene(), HomeReturnPosition(), survived, returnMessage));
        }


        private void BuildTowerFloorCore() // called through BuildTowerFloor (SeedGame.cs)
        {
            // Every floor transition starts a fresh log, including elevator and trap travel.
            _message = string.Empty;
            _combatMessageLines = 0;
            _messageStackActivity = 0f;
            // The second tower (floors 41+) does not count towards the main tower's record.
            if (_floor <= TowerFloorRules.BeldoFloor && _floor > TownSaveVariables.GetInt(TownReputation.HighestFloorKey))
                TownSaveVariables.SetInt(TownReputation.HighestFloorKey, _floor);
            if (InSecondTower && SecondTowerFloorNumber > TownSaveVariables.GetInt(TownReputation.HighestSecondTowerFloorKey))
                TownSaveVariables.SetInt(TownReputation.HighestSecondTowerFloorKey, SecondTowerFloorNumber);
            if (_floor <= TowerFloorRules.BeldoFloor) UnlockBarryStockForFloor(_floor);
            _floorStartTurn = _completedTowerTurns;
            BeginSecondTowerFloor();
            PlayAreaMusic(TowerMusicCue(_floor));
            if (UsesManagedTowerLayout)
            {
                BuildManagedTowerFloor();
                return;
            }
            ClearGenerated();
            BuildBase();
            ResetTownNpcCellCache();
            ClearNpcCells();
            _playerCell = new Vector2Int(1, 1);
            _player = SpawnKoh(_playerCell, "Player - editable prefab");

            _random = new System.Random(173 + _floor * 997);
            for (int x = 2; x <= 9; x++)
            {
                for (int z = 2; z <= 9; z++)
                {
                    if ((x == 1 || z == 10) || _random.NextDouble() < 0.14)
                    {
                        Vector2Int cell = new Vector2Int(x, z);
                        if (cell != new Vector2Int(10, 10))
                            CreateWall(cell);
                    }
                }
            }
            _playerCell = new Vector2Int(1, 1);
            _player.transform.position = CellPosition(_playerCell);
            _stairCell = new Vector2Int(10, 10);
            // Bring the traveling familiar into the tower as a companion.
            if (_familiarDefinition != null && !_familiarDefeated && !_familiarInBag)
            {
                _familiarCell = FindArrivalFamiliarCell(false);
                _familiar = SpawnFamiliar(showSummoningEffect: false);
                _familiarHealth = _floor == 1 ? FamiliarMaxHealth : Mathf.Min(_familiarHealth, FamiliarMaxHealth);
                _familiarActor.Hp = StatByte(_familiarHealth);
            }

            CreateTowerElevator();

            _creatures.Clear();
            RestoreBlueCollarSummon();
            RestoreSalamanderSummons();
            int creatureCount = TowerFloorRules.AllowsRandomMonsters(_floor) ? 1 + _floor / 2 : 0;
            creatureCount = _floor == 1 ? TowerEncounterTable.FirstFloorCount : System.Math.Min(creatureCount, 5);
            creatureCount = (creatureCount + 1) / 2;
            for (int c = 0; c < creatureCount; c++)
            {
                var candidates = new List<Vector2Int>();
                for (int x = 1; x < MapSize - 1; x++)
                    for (int y = 1; y < MapSize - 1; y++)
                    {
                        var cell = new Vector2Int(x, y);
                        if (_walls.Contains(cell) || cell == _playerCell || cell == _stairCell || (_familiar && cell == _familiarCell) || ThrownEggOn(cell)) continue;
                        bool occupied = false;
                        foreach (var other in _creatures) if (cell == other.Cell) { occupied = true; break; }
                        if (!occupied) candidates.Add(cell);
                    }
                if (candidates.Count == 0) break;
                Vector2Int cc = candidates[_random.Next(candidates.Count)];
                var species = TowerEncounterTable.Roll(_floor, _towerRun.Rng);
                var actor = CreateTowerEnemy(species);
                var cs = new CreatureState
                {
                    Cell = cc,
                    Actor = actor,
                    Health = actor.MaxHp,
                    View = SpawnActor(MonsterPrefab(species), cc, $"Tower creature {c + 1}: {species} - editable prefab",
                        species: (int)species, actionAtlas: EnemyTrollActionAtlas(actor)),
                };
                _creatures.Add(cs);
                MaybeSpawnInvisible(cs);
            }
            TrySpawnGoldenPicketLegacy();
            if (_floor == 2) SpawnTowerEventNpc();
            _lootCell = FindOpenCell(new Vector2Int(4, 7), _stairCell, _playerCell);
            foreach (var cs in _creatures)
                if (_lootCell == cs.Cell) _lootCell = FindOpenCell(new Vector2Int(4, 6), _stairCell, _playerCell);
            _hasLoot = true;
            _salvageMarker = CreateItemMarker(_lootCell, "Salvage", PrimitiveType.Cube);
            // Add item and trap markers on the non-generated floor.
            for (int i = 0; i < 3; i++)
            {
                Vector2Int itemCell = FindOpenCell(new Vector2Int(3 + i * 2, 5), _stairCell, _playerCell, _lootCell);
                _itemMarkers[itemCell] = CreateItemMarker(itemCell, "Tower Item", PrimitiveType.Sphere);
            }
            for (int i = 0; i < 1; i++)
            {
                Vector2Int trapCell = FindOpenCell(new Vector2Int(5 + i * 2, 8), _stairCell, _playerCell, _lootCell);
                if (_demoTraps.TryAdd(trapCell, new TowerTrapState())) CreateTrapMarker(trapCell);
            }
            ConfigurePlayerView();
            InitializeTowerEvents();
            if (_floor == 1)
                CreateInnerTowerDoor(_playerCell, Vector2Int.up, 1, addThreshold: false);
            UpdateCameraFollow(snap: true);
        }

        private void BuildBase()
        {
            ClearTowerWalls();
            ResetTownNpcCellCache();
            ClearNpcCells();
            _hasLoot = false;
            GameObject townGround = _area == Area.Town
                ? CreateTownAsset("TownGround", "Ground", new Vector3(5.5f, -0.18f, 5.5f), Quaternion.identity)
                : null;
            if (townGround)
                townGround.transform.localScale = new Vector3(MapSize, 0.36f, MapSize);
            else
            {
                var ground = CreatePrimitive(PrimitiveType.Cube, "Ground", new Vector3(5.5f, -0.18f, 5.5f),
                    new Vector3(MapSize, 0.36f, MapSize), _groundMaterial, true);
                if (_area == Area.Tower) _demoTowerGround = ground;
            }

            if (_area == Area.Town)
            {
                BuildTownPaths();
                for (int i = 0; i < MapSize; i++)
                {
                    CreateWall(new Vector2Int(0, i));
                    if (i != _gateCell.y) CreateWall(new Vector2Int(MapSize - 1, i));
                    CreateWall(new Vector2Int(i, 0));
                    CreateWall(new Vector2Int(i, MapSize - 1));
                }
            }
            else
            {
                for (int i = 0; i < MapSize; i++)
                {
                    CreateWall(new Vector2Int(0, i));
                    CreateWall(new Vector2Int(MapSize - 1, i));
                    if (_floor == 1 && i == 1) AddTowerWall(new Vector2Int(i, 0));
                    else CreateWall(new Vector2Int(i, 0));
                    CreateWall(new Vector2Int(i, MapSize - 1));
                }
            }
        }

        private void AddTownLandmarks()
        {
            // Each footprint is derived from the actual prefab dimensions and
            // placement; movement and NPC patrols use these same rectangles.
            AddTownBuilding(new Rect(0.625f, 1.025f, 2.75f, 2.05f));
            AddTownBuilding(new Rect(6.625f, 1.025f, 2.75f, 2.05f));
            CreateTownAssetOrFallback("House_Inn", "Inn", new Vector3(2f, 0f, 2f), Quaternion.identity,
                PrimitiveType.Cube, new Vector3(2.5f, 0.9f, 1.8f), _wallMaterial, true);
            CreateTownAssetOrFallback("House_Market", "Market", new Vector3(8f, 0f, 2f), Quaternion.identity,
                PrimitiveType.Cube, new Vector3(2.5f, 0.9f, 1.8f), _wallMaterial, true);
            // The two front walks are the only authored routes through the
            // house frontage (x=2 and x=8). Keep their center cells open while
            // using the existing fence prefab to give the lots a readable edge.
            AddTownFrontFencePair("Inn", 2f, 4.15f);
            AddTownFrontFencePair("Market", 8f, 4.15f);
            // The original town is a settlement around the tower, not an empty
            // plaza. Use the third house prefab to make the outskirts legible.
            AddTownBuilding(new Rect(0.625f, 7.025f, 2.75f, 2.05f));
            CreateTownAssetOrFallback("House_Residence", "Town Residence", new Vector3(2f, 0f, 8f), Quaternion.Euler(0f, 180f, 0f),
                PrimitiveType.Cube, new Vector3(2.5f, 0.9f, 1.8f), _wallMaterial, true);
        }

        private void AddTownFrontFencePair(string lotName, float entranceX, float z)
        {
            // This is a presentation pass over the current placeholder layout.
            // The decompilation has not yet yielded retail building coordinates.
            const float halfLotWidth = 1.05f;
            foreach (int side in new[] { -1, 1 })
            {
                float x = entranceX + side * halfLotWidth;
                var fence = CreateTownAsset("Fence_Section", lotName + " Front Fence " + side,
                    new Vector3(x, 0f, z), Quaternion.identity);
                if (fence) fence.isStatic = true;
            }
        }

        private void CreateWall(Vector2Int cell)
        {
            if (!AddTowerWall(cell))
                return;
            if (_area == Area.Town)
            {
                Quaternion rotation = cell.x == 0 || cell.x == MapSize - 1
                    ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                if (CreateTownAsset("Fence_Section", "Town Fence", new Vector3(cell.x, 0f, cell.y), rotation))
                    return;
            }
            CreatePrimitive(PrimitiveType.Cube, "Stone Wall", new Vector3(cell.x, 0.55f, cell.y), new Vector3(1f, 1.1f, 1f), WallVisibilityMaterial(_wallMaterial), true);
        }

        private GameObject CreateMarker(Vector2Int cell, string objectName, Material material, PrimitiveType shape, float scale,
            float height = 0.18f)
        {
            GameObject marker = CreatePrimitive(shape, objectName, new Vector3(cell.x, height + TowerGroundY(cell), cell.y), Vector3.one * scale, material, false);
            marker.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            return marker;
        }

        private GameObject SpawnKoh(Vector2Int cell, string objectName) =>
            SpawnActor(_playerPrefab, cell, objectName, koh: true);

        private MonsterPaletteVariant FamiliarPalette(int species, AzureDreams.Core.ActorRecord record = null)
        {
            int element = record == null ? 0 : record.Flags14 & 7;
            return MonsterPalettes.ForElement(element is 1 or 2 or 4 ? element : UnitProfile(species)?.nativeElement ?? 0);
        }

        private GameObject SpawnActor(GameObject prefab, Vector2Int cell, string objectName, bool koh = false,
            int species = 0, MonsterPaletteVariant palette = MonsterPaletteVariant.Enemy, bool groundedIdle = false,
            Texture2D actionAtlas = null)
        {
            var actor = Spawn(prefab, cell, objectName);
            // Koh and familiar prefabs may acquire locomotion only after Spawn.
            // Attach depth correction to the actor path itself, not just NPCs
            // or prefabs which happen to serialize ActorLocomotionView.
            // Tower units use the same upright depth plane as town residents:
            // the head must not intersect scenery which is behind the feet.
            if (!actor.TryGetComponent<AzureDreamsReimagined.Rendering.ActorSpriteDepth>(out var depth))
                depth=actor.AddComponent<AzureDreamsReimagined.Rendering.ActorSpriteDepth>();
            depth.SetInterior(_area == Area.Town ? _interior : null);
            // Primitive fallbacks need the locomotion view to move their mesh off the root.
            if (!prefab) ConfigureLocomotion(actor);
            var feet = Vector3.down * TownActorFootOffset;
            float visualScale = koh ? RetailTownResidentSpriteView.KohVisualScale : 2f;
            foreach (Transform visual in actor.transform)
            {
                visual.localPosition = feet + (visual.localPosition - feet) * visualScale;
                visual.localScale *= visualScale;
            }
            if (!koh && !actor.TryGetComponent<KewneSpriteView>(out _))
                ConfigureLocomotion(actor).EnableMonsterFacing();
            if (!koh && (IsTowerMonster(species) || species == (int)AzureDreams.Core.MonsterSpecies.DOGURA_CHAOS) && !actor.TryGetComponent<KewneSpriteView>(out _))
            {
                // Prefer the captured retail atlas, but create/configure the
                // sprite view whenever either runtime atlas exists. Community
                // fallback textures are not required for species that have a
                // RetailActions atlas.
                var retailAtlas = AssetMode.Load<Texture2D>($"Monsters/RetailActions/monster_{species:x2}");
                var communityAtlas = retailAtlas ? null : AssetMode.Load<Texture2D>($"Monsters/Community/monster_{species:x2}");
                if (retailAtlas || communityAtlas)
                {
                    var monsterView = actor.GetComponentInChildren<MonsterTurnSpriteView>();
                    if (!monsterView)
                    {
                        foreach (var oldRenderer in actor.GetComponentsInChildren<Renderer>()) oldRenderer.enabled = false;
                        var visual = new GameObject("Community Monster Sprite");
                        visual.transform.SetParent(actor.transform, false);
                        visual.transform.localScale = Vector3.one * visualScale;
                        visual.AddComponent<SpriteRenderer>();
                        monsterView = visual.AddComponent<MonsterTurnSpriteView>();
                        ConfigureLocomotion(actor).EnableMonsterFacing();
                    }
                    if (retailAtlas) monsterView.UseRetailAtlas(species, retailAtlas);
                    else monsterView.UseCommunityAtlas(species, communityAtlas);
                }
            }
            if (_area == Area.Tower)
            {
                if (actor.TryGetComponent<KewneSpriteView>(out var kewne)) kewne.PlaybackSpeed = TowerAnimationSpeed;
                var monster = actor.GetComponentInChildren<MonsterTurnSpriteView>();
                if (monster) monster.PlaybackSpeed = TowerAnimationSpeed;
                foreach (var renderer in actor.GetComponentsInChildren<Rendering.PsxSpriteRenderer>())
                    renderer.PlaybackSpeed *= TowerAnimationSpeed;
                foreach (var animator in actor.GetComponentsInChildren<Animator>())
                    animator.speed *= TowerAnimationSpeed;
            }
            // The PS1 Nyuel cels have empty rows under the hooves (Classic).
            groundedIdle |= species == (int)MonsterSpecies.NYUEL;
            if ((groundedIdle || actionAtlas) && actor.GetComponentInChildren<MonsterTurnSpriteView>() is { } sprite)
            {
                sprite.GroundedIdle = groundedIdle;
                if (actionAtlas) sprite.SetActionAtlas(actionAtlas);
            }
            if (prefab && species > 0) MonsterPalettes.Apply(actor, species, palette);
            // Beldo's final-event bank0x904800 is RGB and has no genus palette
            // entry, so MonsterPalettes.Apply returns before initializing his HD view.
            if (prefab && species == 56)
                actor.GetComponentInChildren<MonsterTurnSpriteView>(true)?.InitializeReimaginedPresentation(species);
            if (species == (int)MonsterSpecies.GHOSH && RetailResidentBanks.Apply(actor, "ghosh"))
            {
                // Turn actors are centred .55 above the floor; field residents use a foot anchor.
                actor.GetComponent<RetailTownResidentSpriteView>().FloorAnchorOffset = -TownActorFootOffset;
            }
            else if (species == (int)MonsterSpecies.GHOSH) UseGhoshFallbackSheet(actor);
            else if (species == (int)MonsterSpecies.GUY && RetailResidentBanks.Apply(actor, "guy"))
                actor.GetComponent<RetailTownResidentSpriteView>().FloorAnchorOffset = -TownActorFootOffset;
            if (_area == Area.Town && !koh)
            {
                if (actor.TryGetComponent<KewneSpriteView>(out var townKewne)) townKewne.HideUntilRedesigned();
                else if (actor.GetComponentInChildren<MonsterTurnSpriteView>() is { } townMonster) townMonster.HideUntilRedesigned();
            }
            return actor;
        }

        private GameObject Spawn(GameObject prefab, Vector2Int cell, string objectName)
        {
            GameObject instance;
            if (prefab)
                instance = Instantiate(prefab, CellPosition(cell), Quaternion.identity);
            else
                instance = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            instance.transform.position = CellPosition(cell);
            instance.transform.SetParent(transform, true);
            instance.name = objectName;
            if (instance.GetComponent<NPCController>() || instance.GetComponent<ActorLocomotionView>())
            {
                if (!instance.TryGetComponent<AzureDreamsReimagined.Rendering.ActorSpriteDepth>(out var depth))
                    depth = instance.AddComponent<AzureDreamsReimagined.Rendering.ActorSpriteDepth>();
                depth.SetInterior(_area == Area.Town ? _interior : null);
            }
            if (instance.TryGetComponent<NPCController>(out var resident) &&
                !RetailResidentBanks.Apply(instance, resident.npcId))
                OriginalTownSpriteView.Apply(instance, resident.npcId);
            // Only this controller may drive actor transforms.
            foreach (var driver in instance.GetComponentsInChildren<PlayerController>()) driver.enabled = false;
            foreach (var driver in instance.GetComponentsInChildren<MonsterAI>()) driver.enabled = false;
            foreach (var body in instance.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
            foreach (var animator in instance.GetComponentsInChildren<Animator>()) animator.applyRootMotion = false;
            _generated.Add(instance);
            return instance;
        }

        private GameObject CreatePrimitive(PrimitiveType shape, string objectName, Vector3 position, Vector3 scale, Material material, bool collider)
        {
            GameObject instance = GameObject.CreatePrimitive(shape);
            instance.transform.SetParent(transform, true);
            instance.name = objectName;
            instance.transform.position = position;
            instance.transform.localScale = scale;
            Renderer renderer = instance.GetComponent<Renderer>();
            if (renderer && material)
                renderer.sharedMaterial = material;
            if (!collider && instance.TryGetComponent<Collider>(out Collider hitbox))
            {
                if (Application.isPlaying) Destroy(hitbox);
                else DestroyImmediate(hitbox);
            }
            _generated.Add(instance);
            return instance;
        }

        private void CreateItemPickup(Vector2Int cell, string name, string persistenceId)
        {
            if (TownSaveVariables.GetBool("pickup_" + persistenceId)) return;
            var go = CreatePrimitive(PrimitiveType.Sphere, name, new Vector3(cell.x, 0.5f, cell.y),
                Vector3.one * (0.3f * WorldItemScale), _accentMaterial, false);
            var pickup = go.AddComponent<ItemPickup>();
            if (_potionItem == null) _potionItem = CreatePotionDefinition();
            pickup.item = _potionItem;
            pickup.amount = 1;
            pickup.persistenceKey = persistenceId;
            _townPickups.Add(pickup);
        }

        private bool TryCollectNearbyTownItem()
        {
            if (!_player) return false;
            ItemPickup nearest = null;
            float bestDistance = 1.25f * 1.25f;
            foreach (var pickup in _townPickups)
            {
                if (!pickup) continue;
                Vector3 delta = pickup.transform.position - _player.transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > bestDistance) continue;
                nearest = pickup;
                bestDistance = delta.sqrMagnitude;
            }
            if (!nearest || !nearest.TryCollect(_townInventory)) return false;
            _townPickups.Remove(nearest);
            string itemName = nearest.item == _potionItem ? T("Medicinal Herb", "Erva medicinal") : nearest.item.DisplayName;
            _message = T($"Collected {nearest.amount}× {itemName}.", $"Você pegou {nearest.amount}× {itemName}.");
            PersistTownProgress();
            return true;
        }

        private Vector2Int FindOpenCell(Vector2Int preferred, params Vector2Int[] blocked)
        {
            if (IsOpen(preferred, blocked))
                return preferred;
            for (int x = 1; x < MapSize - 1; x++)
                for (int z = 1; z < MapSize - 1; z++)
                {
                    Vector2Int cell = new Vector2Int(x, z);
                    if (IsOpen(cell, blocked))
                        return cell;
                }
            return new Vector2Int(8, 8);
        }

        private bool IsOpen(Vector2Int cell, Vector2Int[] blocked)
        {
            if (_walls.Contains(cell)) return false;
            for (int i = 0; i < blocked.Length; i++)
                if (cell == blocked[i]) return false;
            return true;
        }

        private bool InsideMap(Vector2Int cell) => cell.x > 0 && cell.x < ActiveMapSize - 1 && cell.y > 0 && cell.y < ActiveMapSize - 1;
        private Vector3 CellPosition(Vector2Int cell) => new Vector3(cell.x, 0.55f + TowerGroundY(cell), cell.y);

        /// <summary>Spawns a one-shot FX prefab at a world position (no-op if prefab missing).</summary>
        private void SpawnFx(GameObject prefab, Vector3 position, float? animationSpeed = null)
        {
            if (_planningEarly) { DeferFx(prefab, position, animationSpeed); return; }
            if (prefab && prefab == _fxMagic && _area == Area.Tower) PulseGlow(position + Vector3.up * .35f, MagicGlow, .5f);
            if (!prefab || !ParticlesEnabled) return;
            // Pooled (TowerGameController.FramePacing.cs): no Instantiate/Destroy per hit.
            SpawnPooledFx(prefab, position, animationSpeed);
        }

        private void ClearGenerated()
        {
            _upgradeAmount = null;
            ResetWeedyWakeUpCompanion();
            _wakeUpVisitor = null;
            _wakeUpVisitorArriving = _wakeUpVisitorLeaving = _nicoMorningPowPlaying = false;
            _wakeUpKohUp = false;
            TrimAssetMemory();
            ResetTempleSlide();
            ClearStatusViewCache();
            ReleaseGroundItemIcons();
            ResetCherrlWalk();
            ResetHomeSlide();
            _familiarEvolutionVersion++;
            _familiarEvolutionsPlaying = 0;
            _damageNumbers.Clear();
            _impactDetails.Clear();
            ClearGlows();
            _hitElements.Clear();
            ResetArcade();
            ResetRestaurantMeal(endingVisit: true);
            EndHomeBath();
            ReleaseWaterCrystal();
            ReleaseReturnMagic();
            ResetPoolPresentation();
            ResetLevelUpCelebration();
            ResetBowling();
            ResetGym();
            ResetRacetrack(preserveTransition: _raceScreen == RaceScreen.Loading);
            EndTheaterAct();
            if (_storySpeaker) CloseStoryPrompt();
            ResetBeldoEncounter();
            ResetFallenKewne();
            ResetConstructionView();
            RestoreBlindnessView();
            StopTowerEntrance();
            ResetElevatorAscent();
            ResetVisitorEvent();
            _ghoshDuelActive = false;
            ResetMonsterDen();
            _tutorialDialogue = 0;
            _tutorialKewne = null;
            _townKewne = null;
            System.Array.Clear(_partyGaugeStates, 0, _partyGaugeStates.Length);
            ResetMinimap();
            ReleaseTowerTiles(_area == Area.Tower ? TowerTileLabel(_floor) : null);
            if (_area != Area.Tower) ReleaseRetailSurfaceTextures(null);
            else ReleaseKeptTownMeshes();
            ResetCarry();
            ResetPush();
            _checkpointMenu = CheckpointMenu.Closed;
            _elevatorDeclined = false;
            ResetInventoryCommands();
            _debugItemPickerOpen = false;
            _debugTrapPickerOpen = false;
            _debugMonsterPickerOpen = false;
            _debugQuestPickerOpen = false;
            _heldTownPot = null;
            _townPots.Clear();
            _townJumpHeight = _townJumpVelocity = _townAirSpeedLimit = 0f;
            _townMomentum = Vector2.zero;
            _inventoryOpen = false;
            _inventoryEntries = null;
            _inventoryMenu = InventoryMenu.Closed;
            _redOrderDraft = null;
            _pendingFamiliarCommands.Clear();
            _familiarPrompt = null;
            _finishFamiliarAction = null;
            _pullingFamiliarFromBag = false;
            _storingFamiliarInBag = false;
            _waitingBagSummons = 0;
            _familiarWaiting = false;
            _turnsUntilReinforcement = 0;
            _townHeights = null;
            ClearTownInteractionReferences();
            _nicoFountainAnimating = false;
            _nicoFountainSceneVersion++;
            _nicoGhoshLeaving = false;
            _nicoGhoshMusic = false;
            _nicoFountainGhoshGuest = null;
            _cherrlDroppedToy = null;
            _cherrlWindowAnimating = false;
            if (_cherrlToySprite) DestroyGenerated(_cherrlToySprite);
            _cherrlToySprite = null;
            CancelTurn();
            ClearTownBuildings();
            _townLowColliders.Clear();
            _townBedDecks = null;
            _townFacadeDoors.Clear();
            _facadeInteriors.Clear();
            _townPickups.Clear();
            if (_player) _player.SetActive(false);
            for (int i = 0; i < _generated.Count; i++)
                if (_generated[i]) DestroyGenerated(_generated[i]);
            _generated.Clear();
            _lightPoolRescan = 0;
            _waterRescan = 0;
            _combatBursts.Clear();
            _activeCriticalBursts = 0;
            _idleBursts.Clear();
            _idleTrails.Clear();
            _orbTrails.Clear();
            _idleOrbs.Clear();
            _trailPool.Clear();
            _spellParticleRoot = null;
            _dodgeAfterImages.Clear();
            ClearRainFire();
            _exhaustedViews.Clear();
            _frogViews.Clear();
            foreach (var mesh in _ownedManagedFloorMeshes)
                if (mesh) DestroyGenerated(mesh);
            _ownedManagedFloorMeshes.Clear();
            _softKeys.Clear();
            foreach (var material in _wallVisibilityMaterials.Values)
                if (material) DestroyGenerated(material);
            _wallVisibilityMaterials.Clear();
            _towerCutawayMesh = null;
            _towerWallVertices = null;
            _towerCutawayFaces.Clear();
            _player = null;
            _cameraFollowPlayer = null;
            _creatures.Clear();
            _familiar = null;
            StopEggWarming();
            ClearTowerWalls();
            ResetTownNpcCellCache();
            ClearNpcCells();
            _towerItemTraps = null;
            _itemMarkers.Clear();
            _trapMarkers.Clear();
            _trapVisuals.Clear();
            _sprungGoUpTraps.Clear();
            _demoTraps.Clear();
            _trapTerrainChanges.Clear();
            _terrainTrapUntil = -1;
            _trapReversalUntil = 0;
            _trapGoUp = false;
            _trapGoDown = false;
            _trapRearmCell = null;
            _trapDisarmCell = null;
            _groundItemPrompt = null;
            _pickupView = null;
        }

        // Destroy is refused outside Play (isolated checks build whole floors with the Editor stopped).
        private static void DestroyGenerated(UnityEngine.Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private void RemoveGenerated(GameObject instance)
        {
            _generated.Remove(instance);
            if (!instance) return;
            _exhaustedViews.Remove(instance);
            if (Application.isPlaying) Destroy(instance);
            else DestroyImmediate(instance);
        }

        private void OnGUI()
        {
            var current = Event.current;
            EventType before = current.type;
            int button = current.button;
            if (before == EventType.MouseDown && button == 0) _pressedList = PickerList.None;
            try { OnGUICore(); }
            finally
            {
                if (before == EventType.MouseUp && button == 0) _pressedList = PickerList.None;
                NoteGuiMouseUse(before, button, current);
            }
        }

        private void OnGUICore()
        {
            if (_towerReturnCover)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    var color = GUI.color;
                    GUI.color = Color.black;
                    GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                    GUI.color = color;
                }
                return;
            }
            MobileControlsOverlay.CollectMenuCover = _mobileControls && (ListMenuOpen || _inputRoute == InputRoute.Menu);
            if (_mobileControls && _mobileControls.BlocksGuiEvent(Event.current)) return;
            if (_waitingForWebPack || _webPackFailed) DrawWebPackStatus();
            if (_waitingForWebPack) return;
            var previousSkin = GUI.skin;
            var previousMatrix = GUI.matrix;
            if (!_windowSkin) InitialiseWindowSkin(previousSkin);
            GUI.skin = _windowSkin;
            try
            {
                if (Event.current.type == EventType.Repaint)
                {
                    DrawDamageNumbers();
                    DrawCombatIntentBadges(Screen.width, Screen.height);
                    DrawSpeakerReaction(Screen.width, Screen.height);
                    DrawRareItemToast(Screen.width, Screen.height);
                }
                _hoverEffect = null;
                DrawGameGui(previousMatrix);
                if (_hoverEffect != null)
                {
                    float scale = Mathf.Max(.5f, Mathf.Min(Screen.width / 640f, Screen.height / 480f));
                    GUI.matrix = previousMatrix * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                    float width = Mathf.Min(640f, Screen.width / scale - 32f);
                    float y = Event.current.mousePosition.y > Screen.height / scale * .5f ? 12f : Screen.height / scale - 88f;
                    DrawEffectDialogue(new Rect((Screen.width / scale - width) * .5f, y, width, 76f));
                    GUI.matrix = previousMatrix;
                }
                if (Event.current.type == EventType.Repaint) DrawDoorFade(previousMatrix);
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.skin = previousSkin;
            }
        }

        private void DrawGameGui(Matrix4x4 previousMatrix)
        {
            // Screen fade-to-black when transitioning to a new interior
            if (_fadeToBlack > 0f && Event.current.type == EventType.Repaint)
            {
                GUI.color = new Color(0f, 0f, 0f, _fadeToBlack);
                // This overload uses its explicit tint instead of GUI.color.  Keep the
                // transition genuinely black (including Koh's collapse) rather than
                // drawing a translucent white screen.
                if (!DrawScreenDissolve(_fadeToBlack))
                    GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(0f, 0f, 0f, _fadeToBlack), 0f, 0f);
                GUI.color = Color.white;
                if (_fadeToBlack <= 0f) _fadeToBlack = 0f;
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    // Reduced from 17: OpenDyslexic's taller ascent/descent metrics
                    // were overflowing fixed-height row Rects sized for the old font
                    // (e.g. the Inventory list), causing visible top-of-glyph clipping.
                    // Phones: two sizes up (the fit-to-box loops shrink it back where space is short).
                    fontSize = MobileProfile.Active ? 18 : MinTextSize,
                    padding = new RectOffset(0, 0, 0, 0),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    richText = true,
                    normal = { textColor = Color.white }
                };
                _messageStyle = new GUIStyle(_bodyStyle) { fontSize = MobileProfile.Active ? MinTextSize + 2 : MinTextSize, wordWrap = true, fontStyle = FontStyle.Normal };
                _dialogueTextStyle = new GUIStyle(_messageStyle) { alignment = TextAnchor.UpperLeft, clipping = TextClipping.Clip };
                _logLineStyle = new GUIStyle(_messageStyle) { wordWrap = false, clipping = TextClipping.Clip };
                // Dialogue/log text stays the default white (set above). A couple of
                // message categories get their own color baked in via <color> rich-text
                // tags at the point the message is built (damage: red, see RecordTowerHit/
                // RecordTowerHazard) or their own tinted style (XP notice: blue, below) -
                // everything else is left plain white.
                _experienceNoticeStyle = new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleCenter, normal = { textColor = TowerStatusColors.Paralysis } };
            }

            float scale = Mathf.Max(0.5f, Mathf.Min(Screen.width / 640f, Screen.height / 480f));
            GUI.matrix = previousMatrix * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            DrawAcidRain(width, height);
            DrawStreamLoadingIcon(width);
            DrawStreamFailureNotice(width);
            if (_titlePage != TitlePage.Closed)
            {
                DrawTitle(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_prologue != Prologue.Off || _prologueBlack > 0f)
            {
                if (_settingsOpen) DrawSettingsPanel(width, height);
                else DrawPrologue(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (HomecomingPlaying)
            {
                DrawBeldoHomecoming(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_towerMoviePlaying)
            {
                DrawTowerTopMovie(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_kewneSkipTransition)
            {
                if (_area == Area.Town) DrawKewneSkipPrompt(width);
                DrawHudFill(new Rect(0f, 0f, width, height), new Color(0f, 0f, 0f, _kewneSkipFade));
                GUI.matrix = previousMatrix;
                return;
            }
            DrawGym(width, height);
            if (DrawTheaterAct(width, height) || DrawArcade(width, height) || DrawBowling(width, height) || DrawRacetrack(width, height) || DrawCasino(width, height))
            {
                GUI.matrix = previousMatrix;
                return;
            }
            DrawKewneSkipPrompt(width);
            if (_elevatorAscending)
            {
                float fade = Mathf.InverseLerp(0.70f, ElevatorAscentDuration, ElevatorTravelTime);
                DrawHudFill(new Rect(0f, 0f, width, height), new Color(0f, 0f, 0f, fade));
                if (_quakeAscending)
                {
                    var box = new Rect(30f, height - 94f, width - 60f, 66f);
                    DrawDialogueFrame(box);
                    DrawHudText(new Rect(box.x + 13f, box.y + 6f, box.width - 26f, box.height - 12f), _message, _messageStyle);
                }
                GUI.matrix = previousMatrix;
                return;
            }
            if (_townDoorOpening)
            {
                DrawTowerEntranceOverlay(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_debugTrapPickerOpen)
            {
                DrawDebugTrapPicker(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_debugItemPickerOpen)
            {
                DrawDebugItemPicker(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_debugMonsterPickerOpen)
            {
                DrawDebugMonsterPicker(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_debugQuestPickerOpen)
            {
                DrawDebugQuestPicker(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_settingsOpen)
            {
                DrawSettingsPanel(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_checkpointMenu == CheckpointMenu.SaveSlots && _transfer != TransferPage.Closed)
            {
                DrawTransfer(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_checkpointMenu == CheckpointMenu.SaveSlots && Event.current.isMouse)
            {
                DrawCheckpointMenu(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            if (_area == Area.Tower)
                DrawRetailTowerHud(width, height);
            else
            {
                DrawTownMoneyHud(width);
                if (!OnScreenButtonsEnabled)
                    DrawCornerSettingsButton(CornerSettingsButton(width, true), ListMenuOpen && !_storySpeaker);
            }

            if (_towerArrivalPlaying)
            {
                DrawTowerEntranceOverlay(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            DrawActionHints(width, height);
            var hudMatrix = GUI.matrix;
            GUI.matrix = previousMatrix;
            if (!_inventoryOpen) DrawMinimap();
            GUI.matrix = hudMatrix;
            DrawFusionStatusWindows(width);
            if (HasVisibleMessage) DrawMessageWindow(width, height);
            DrawVisitorArgumentSkip(width);
            if (HomeFarewellPlaying) DrawDialogueSkipPrompt(width, _homeFarewellSkipHeld / KewneSkipHoldSeconds);
            if (_showControls)
            {
                var box = new Rect(14f, 42f, Mathf.Min(450f, width - 28f), 134f);
                DrawHudPanel(box);
                DrawHudText(new Rect(box.x + 10f, box.y, box.width - 20f, box.height), ControlsHint(), _messageStyle);
            }
            if (_area == Area.Tower && Time.unscaledTime < _experienceNoticeUntil)
                DrawExperienceNotice(width, height);
            if (_homeStorageOpen)
            {
                bool previousEnabled = GUI.enabled;
                if (_giveRecipientAction != null) GUI.enabled = false;
                DrawHomeStorage(width, height);
                GUI.enabled = previousEnabled;
                DrawGiveRecipientPicker(width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            DrawTowerInventory(width, height);
            DrawInteriorMenu();
            DrawKohHomePanel(width, height);
            DrawWeedyBook(width, height);
            DrawMonsterShop();
            DrawBarryShop(width, height);
            DrawUpgradeAmount(width, height);
            DrawGeneralStore(width, height);
            DrawOctopusDumplingStall(width, height);
            DrawCarpenter();
            DrawTutorial(width, height);
            DrawCheckpointMenu(width, height);
            DrawBeldoDialogue(width, height);
            DrawTrapRearm(width, height);
            DrawGroundItemPrompt(width, height);

            DrawGiveRecipientPicker(width,height);
            DrawNameKeyboard(width, height);
            GUI.matrix = previousMatrix;
        }

        /// <summary>Keyboard for the numpad debug shortcuts: null outside the Unity editor, so they never fire in builds.</summary>
        private static Keyboard DebugKeyboard => Application.isEditor ? Keyboard.current : null;

        private const float DialogueChoiceRowHeight = 40f;
        private Vector2 _dialogueTextScroll;

        private void DrawMessageWindow(float width, float height)
        {
            // Was a flat 21 (tuned for LiberationSans at this style's 15pt size). OpenDyslexic
            // is a visibly taller face - bigger x-height, chunkier ascenders/descenders - so a
            // fixed 21 clipped the bottom of its descenders (g/y/p/j) against _logLineStyle's
            // TextClipping.Clip, and let wrapped lines sit closer together than the glyphs
            // actually need. Measure the real line height from whatever font is active instead
            // of a magic number, so this keeps working if the font changes again later. "Ag"
            // probes both an ascender and a descender in one go; floor it at the old 21 so
            // nothing shrinks below what already fit.
            float logLineHeight = Mathf.Max(21f, CachedTextHeight(_logLineStyle, "Ag", 1000f));
            const float inset = 13f;
            const float padding = 9f;
            const float choiceGap = 6f;
            float boxWidth = width * 0.87f;
            float textWidth = boxWidth - inset * 2f;
            bool speaking = ((_area == Area.Town && (_activeTownNpc || _storySpeaker || KewneMeetingSpeaking || _townObjectDialogueOpen)) ||
                IsShowingVisitorDialogue) && _dialogueLine != null;
            bool storyChoices = _storySpeaker && _storyChoices is { Length: > 0 };
            bool visitorChoices = _visitorStage is VisitorStage.Choice or VisitorStage.Challenge;
            int choiceRows = visitorChoices ? 2 : KewneMeetingSpeaking ?
                (KewneMeetingHasChoices && _kewneMeeting != KewneMeeting.Naming ? 2 : 1) : 0;
            float maxHeight = height * 0.65f;
            // Mobile: keep the window clear of the touch controls. In menus only the raised stick
            // shows above the window, so the window is capped below it; during play the log moves
            // up above the buttons and the stick.
            float windowBottom = height * 0.96f;
            // Dialogue hides the controls. Their previous frame's bounds must not
            // move the first dialogue frame above the buttons before they disappear.
            if (!speaking && MobileControlsWindowLimits(height, out float controlsBottom, out float controlsTop, out bool menuControls))
            {
                if (menuControls) { float room = windowBottom - controlsBottom - 6f; if (room >= height * .15f) maxHeight = Mathf.Min(maxHeight, room); }
                else if (controlsTop - 6f >= height * .3f) windowBottom = Mathf.Min(windowBottom, controlsTop - 6f);
            }
            // A story prompt with a single "Continue"/"Continuar" option has nothing to
            // actually choose - it is just acknowledging a line - so it gets the small
            // lifted-page-corner icon in DrawContinuePrompt instead of a full-width choice
            // button bar, matching how the original handled a plain "press to advance" cue.
            bool kewneContinue = KewneMeetingSpeaking && !KewneMeetingHasChoices;
            bool singleContinueChoice = kewneContinue || (storyChoices && _storyChoices.Length == 1 &&
                _storyChoices[0].Label == T("Continue", "Continuar"));
            float choicesHeight = singleContinueChoice
                ? 0f
                : storyChoices
                    ? Mathf.Min(MeasureStoryChoices(textWidth), Mathf.Min(VisibleStoryChoices * DialogueChoiceRowHeight, maxHeight * 0.72f))
                    : _kewneMeeting == KewneMeeting.Naming ? KewneNamingRowHeight : choiceRows * DialogueChoiceRowHeight;
            float reservedHeight = padding * 2f + WindowDesignSystem.Footer + (choicesHeight > 0f ? choiceGap + choicesHeight : 0f);

            if (speaking)
            {
                // Suppress the inline "›" advance cue for the single-Continue case too -
                // DrawContinuePrompt below draws its own icon, so showing both would be redundant.
                string fullLine = _dialogueLine;
                float fullHeight = Mathf.Max(logLineHeight, CachedTextHeight(_dialogueTextStyle, fullLine, textWidth) + 2f);
                float threeLineMax = Mathf.Max(logLineHeight, _dialogueTextStyle.lineHeight * 3f + _dialogueTextStyle.padding.vertical + 2f);
                float textHeight = Mathf.Min(fullHeight, Mathf.Min(threeLineMax, Mathf.Max(1f, maxHeight - reservedHeight)));
                float panelHeight = Mathf.Max(Mathf.Min(height * 0.23f, maxHeight), textHeight + reservedHeight);
                var panel = new Rect(width * 0.065f, windowBottom - panelHeight, boxWidth, panelHeight);
                DrawDialogueFrame(panel, dialoguePole: true);
                DrawMessagePortrait(panel);

                int count = DialogueVisibleLength(_dialogueLine, _dialogueStarted);
                if (_visibleDialogue.Length != count) _visibleDialogue = _dialogueLine.Substring(0, count);
                string line = count == _dialogueLine.Length ? fullLine : _visibleDialogue;
                var textRect = new Rect(panel.x + inset, panel.y + padding, textWidth, textHeight);
                DrawDialogueText(textRect, line, fullLine);

                if (singleContinueChoice)
                {
                    DrawContinuePrompt(panel, kewneContinue ? () => AdvanceKewneMeeting(_kewneMeetingSelection) : null,
                        WindowDesignSystem.ShowContinuation(kewneContinue || _storyChoices[0].Apply != null, count == _dialogueLine.Length));
                    return;
                }
                var choices = new Rect(textRect.x, panel.yMax - padding - WindowDesignSystem.Footer - choicesHeight, textWidth, choicesHeight);
                // GUI choices execute immediately and can close/replace the dialogue
                // (the pool changing room clears _dialogueLine). Finish reading this
                // page's state before invoking any of those callbacks.
                bool hasNext = _homeBathAwaitingButton || _townObjectDialogueOpen ||
                    (_activeTownNpc != null) ||
                    (IsShowingVisitorDialogue && _visitorLine + 1 < CurrentVisitorScript.Length);
                bool showContinuation = WindowDesignSystem.ShowContinuation(hasNext, count == fullLine.Length, storyChoices || visitorChoices);
                if (storyChoices) DrawStoryChoices(choices);
                else if (visitorChoices) DrawVisitorChoices(choices);
                else if (KewneMeetingSpeaking) DrawKewneMeetingChoices(choices, panel);
                if (showContinuation)
                    DrawWindowPageCorner(panel);
                // Choice rows consume only their own taps. A plain conversation can
                // advance anywhere, including outside the dialogue panel.
                if (!storyChoices && !visitorChoices && !KewneMeetingSpeaking &&
                    ConsumeMobileGuiTap(panel, anywhere: true))
                {
                    if (_homeBathAwaitingButton) _homeBathButton = true;
                    else if (IsShowingVisitorDialogue) AdvanceVisitorDialogue();
                    else if (_activeTownNpc) TryTownConversation();
                    else if (_townObjectDialogueOpen) TryTownObjectInteraction();
                }
                return;
            }

            // The log always sits at the top, like on mobile (owner, 2026-12-17); dialogue keeps its window.
            DrawCompactMobileLog(width, height, logLineHeight);
        }

        // Six lines on desktop, three on mobile (owner, 2026-12-18).
        private int CompactLogLines => UseCompactMobileHud ? 3 : 6;

        private bool UseCompactMobileHud => RuntimeDeviceProfile.IsMobile() ||
            (Application.isEditor && _previewMobileControls);

        // GUI coordinates, including safe-area insets. Keep the log below the top HUD and
        // above the visible controls; only logs use this layout, never dialogue/choices.
        private Rect CompactMobileLogBounds(float width, float height, float lineHeight)
        {
            var inverse = GUI.matrix.inverse;
            Rect safe = Screen.safeArea;
            Vector3 topLeft = inverse.MultiplyPoint3x4(new Vector3(safe.xMin, Screen.height - safe.yMax, 0f));
            Vector3 bottomRight = inverse.MultiplyPoint3x4(new Vector3(safe.xMax, Screen.height - safe.yMin, 0f));
            float left = Mathf.Max(8f, topLeft.x + 8f);
            // One extra line of room above the old top edge (the log was cropping its oldest line).
            float top = Mathf.Max(topLeft.y + 8f, (_area == Area.Tower ? PartyVitalsFooterY + 43f : 58f) - lineHeight);
            float bottom = Mathf.Min(height - 8f, bottomRight.y - 8f);
            float panelWidth = Mathf.Max(1f, Mathf.Min(width * .87f * .44f, bottomRight.x - left - 8f)); // 10% wider than .4
            // Only controls beneath this column constrain the log (not the buttons on the right).
            float screenLeft = GUI.matrix.MultiplyPoint3x4(new Vector3(left, 0f, 0f)).x;
            float screenRight = GUI.matrix.MultiplyPoint3x4(new Vector3(left + panelWidth, 0f, 0f)).x;
            if (_mobileControls && !_mobileControls.InMenuMode &&
                _mobileControls.TryVisibleControlsBounds(out _, out float controlsTop, screenLeft, screenRight,
                    Screen.height - GUI.matrix.MultiplyPoint3x4(new Vector3(0f, top, 0f)).y, forCompactLog: true))
                bottom = Mathf.Min(bottom, inverse.MultiplyPoint3x4(new Vector3(0f, Screen.height - controlsTop, 0f)).y - 8f);
            // Reserve the log's lines (CompactLogLines) regardless of the number of pending messages.
            float requiredHeight = lineHeight * CompactLogLines + 16f;
            top = Mathf.Max(topLeft.y + 8f, Mathf.Min(top, bottom - requiredHeight));
            return new Rect(left, top, panelWidth, requiredHeight);
        }

        private void DrawCompactMobileLog(float width, float height, float lineHeight)
        {
            const float padding = 8f;
            Rect available = CompactMobileLogBounds(width, height, lineHeight);
            int capacity = CompactLogLines;
            float textWidth = available.width - padding * 2f;
            var lines = WrapTowerLogLines(_messageStack, textWidth, _logLineStyle);
            int visible = Mathf.Min(capacity, lines.Count);
            if (visible == 0) return;
            var box = new Rect(available.x, available.y, available.width, capacity * lineHeight + padding * 2f);
            var background = WindowDesignSystem.Background;
            background.a = .10f;
            DrawHudFill(box, background); // No decorative pole or opaque dialogue frame.
            // Show the newest wrapped lines; no scroll bar consumes the narrow mobile panel.
            int first = Mathf.Max(0, lines.Count - visible);
            for (int i = 0; i < visible; i++)
                DrawHudText(new Rect(box.x + padding, box.y + padding + i * lineHeight, textWidth, lineHeight),
                    lines[first + i], _logLineStyle, dialogue: true);
        }

        /// <summary>Visible touch controls in GUI coordinates (y down): their top and bottom edges.</summary>
        private bool MobileControlsWindowLimits(float height, out float bottomGui, out float topGui, out bool menu)
        {
            bottomGui = topGui = 0f; menu = false;
            if (!_mobileControls || !_mobileControls.TryVisibleControlsBounds(out float bottom, out float top)) return false;
            menu = _mobileControls.InMenuMode;
            var inverse = GUI.matrix.inverse;
            // Screen y is up; GUI y is down. The highest screen point is the smallest GUI y.
            topGui = inverse.MultiplyPoint3x4(new Vector3(0f, Screen.height - top, 0f)).y;
            bottomGui = inverse.MultiplyPoint3x4(new Vector3(0f, Screen.height - bottom, 0f)).y;
            // Only adjust when the controls actually reach the window's area at the bottom.
            return topGui < height;
        }

        private void DrawMessagePortrait(Rect box)
        {
            var portrait = VisitorDialoguePortrait();
            var storyPortrait = StoryDialoguePortrait();
            var scopedPortrait = portrait ? portrait : storyPortrait;
            var displayedPortrait = scopedPortrait ? scopedPortrait : _dialoguePortrait ? _dialoguePortrait :
                FindDialoguePortrait(_dialogueSpeaker);
            if (_storyPortraitPath == FonPortrait || _dialogueSpeaker == "Fon")
                displayedPortrait = FonDialoguePortrait(_storyPortraitStarted);
            if (_storySpeaker && _storySpeaker.npcId == "chero" || _dialogueSpeaker == "Chero")
                displayedPortrait = CheroDialoguePortrait();
            DrawDialoguePortrait(displayedPortrait, box, offset: GhoshDialoguePortraitOffset(scopedPortrait));
            if (!portrait) DrawWeedyBookBlink(storyPortrait, box);
            if (!portrait && _storyPortraitPath == JordaPortrait)
                DrawJordaBlink(storyPortrait, box, _storyPortraitStarted);
            if (string.IsNullOrEmpty(_dialogueSpeaker)) return;
            DrawSpeakerWindow(box, _dialogueSpeaker);
        }

        private void DrawDialogueText(Rect viewport, string line, string fullLine)
        {
            NoteNarration(fullLine);
            if (CachedTextHeight(_dialogueTextStyle, fullLine, viewport.width) <= viewport.height)
            {
                DrawHudText(viewport, line, _dialogueTextStyle, dialogue: true);
                return;
            }

            // Long text: drawn line by line (DrawScrollingParagraph) instead of inside a GUI scroll
            // view, whose clip kept the text stretched and blurry. The typewriter reveal is applied
            // per line from the visible character count.
            _dialogueLineStyle ??= new GUIStyle(_dialogueTextStyle) { wordWrap = false, alignment = TextAnchor.UpperLeft };
            _dialogueTextScroll.y = DrawScrollingParagraph("dialogue", viewport, fullLine, _dialogueLineStyle,
                _dialogueTextScroll.y, line.Length);
        }

        private GUIStyle _dialogueLineStyle;

        // ------------------------------------------------------------------ scrolling paragraphs
        private sealed class WrappedParagraph
        {
            public string Source;
            public float Width;
            public GUIStyle Style;
            public readonly List<string> Lines = new();
        }

        private readonly Dictionary<string, WrappedParagraph> _wrappedParagraphs = new();
        private readonly List<string> _wrapSourceList = new(1);

        /// <summary>
        /// A wrapped paragraph that scrolls without a GUI scroll view: wrapped once per text/width
        /// into single lines (lineStyle must not wrap) and drawn as HudForm rows, so every line is
        /// crisp. Lines are wrapped to the full width and re-wrapped narrower only when a
        /// scrollbar is needed. Returns the new scroll (always on a line boundary).
        /// </summary>
        private float DrawScrollingParagraph(string key, Rect viewport, string text, GUIStyle lineStyle, float scroll,
            int visibleChars = int.MaxValue)
        {
            text ??= string.Empty;
            float lineHeight = Mathf.Max(1f, CachedTextHeight(lineStyle, "Ag", 1000f));
            if (!_wrappedParagraphs.TryGetValue(key, out var paragraph))
                _wrappedParagraphs[key] = paragraph = new WrappedParagraph();
            if (!ReferenceEquals(paragraph.Source, text) || !ReferenceEquals(paragraph.Style, lineStyle) ||
                !Mathf.Approximately(paragraph.Width, viewport.width))
            {
                if (paragraph.Source != text) scroll = 0f;
                WrapParagraph(paragraph, text, lineStyle, viewport.width);
                if (paragraph.Lines.Count * lineHeight > viewport.height + 0.5f)
                    WrapParagraph(paragraph, text, lineStyle, viewport.width - (HudScrollbarWidth + 6f));
                paragraph.Width = viewport.width;
            }
            var lines = paragraph.Lines;
            BeginHudForm(viewport, scroll, lines.Count * lineHeight);
            int remaining = visibleChars;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                int shown = Mathf.Clamp(remaining, 0, line.Length);
                remaining = remaining == int.MaxValue ? remaining : remaining - (line.Length + 1); // + the consumed space/break
                if (!HudFormRow(lineHeight, out var row, gap: 0f) || shown <= 0) continue;
                DrawHudText(row, shown == line.Length ? line : line.Substring(0, shown), lineStyle, dialogue: true);
            }
            return EndHudForm(out _, lineHeight);
        }

        private void WrapParagraph(WrappedParagraph paragraph, string text, GUIStyle style, float width)
        {
            paragraph.Lines.Clear();
            _wrapSourceList.Clear();
            _wrapSourceList.Add(text);
            BuildTowerLogLines(_wrapSourceList, width, style, paragraph.Lines);
            paragraph.Source = text;
            paragraph.Style = style;
        }

        private int DrawDialogueChoices(Rect area, int selected, string first, string second = null)
        {
            var style = InventoryFitStyle(_dialogueTextStyle, 20, true);
            float rowHeight = second == null ? DialogueChoiceRowHeight : area.height * .5f;
            var row = new Rect(area.x, area.y, area.width, rowHeight - 4f);
            if (DrawInventoryButton(row, first, selected == 0, style, fitText: false)) return 0;
            row.y += rowHeight;
            return second != null && DrawInventoryButton(row, second, selected == 1, style, fitText: false) ? 1 : -1;
        }

        private static Texture2D _pageCornerIcon;

        // Original PSX dialogue boxes cue "press to continue" with a small icon instead
        // of a full choice button when there is nothing to actually pick. Reimagined's
        // single-option "Continue"/"Continuar" story prompts had no equivalent - they drew
        // a full-width button bar - so this recreates that cue as a small animated icon
        // resembling a book page corner being lifted, tucked into the panel's bottom-right.
        private void DrawContinuePrompt(Rect panel, System.Action advance = null, bool showMarker = true)
        {
            if (showMarker) DrawWindowPageCorner(panel);
            // Clicking anywhere on the box also advances, same as the interact button
            // (handled separately in HandleTownStory for keyboard/controller) - the icon
            // is just the visual cue, not the only way to continue.
            if (CrispButton(panel, GUIContent.none, GUIStyle.none) || ConsumeMobileGuiTap(panel, anywhere: true))
            {
                if (advance != null) advance();
                else PickStoryChoice(0);
            }
        }

        private static Texture2D BuildPageCornerIcon()
        {
            const int size = 28;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var page = new Color32(236, 224, 188, 255);  // parchment face of the lifted corner
            var edge = new Color32(255, 250, 232, 255);  // bright rim where the raised paper catches light
            var fold = new Color32(182, 148, 92, 255);   // curled inner crease
            var shade = new Color32(128, 98, 56, 255);   // shadow pinched into the bottom-right corner
            var drop = new Color32(10, 12, 28, 120);     // soft shadow cast on the dialogue window
            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[size * size];
            const int leg = size - 4;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Texture2D y=0 is the bottom row: measure distance from the bottom-right corner.
                    int dx = (size - 1) - x;
                    int dy = y;
                    int d = dx + dy;
                    Color32 color = clear;
                    if (d <= leg)
                    {
                        if (d <= 4) color = shade;
                        else if (d <= 7) color = fold;
                        else if (d >= leg - 2) color = edge;
                        else color = page;
                    }
                    else if (d <= leg + 3)
                    {
                        color = drop;
                    }
                    pixels[y * size + x] = color;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static string T(string en, string ptBr) => GameLanguage.Text(en, ptBr);

        private static void DrawHudPanel(Rect rect) => DrawDialogueFrame(rect);

        private static void DrawFlatHudPanel(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;
            DrawHudBorder(rect, new Color(0.91f, 0.77f, 0.43f), 2f);
            DrawHudFill(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f),
                WindowDesignSystem.Background);
        }

        /// <summary>A rectangular outline in one draw call (was four strip fills).</summary>
        private static void DrawHudBorder(Rect rect, Color color, float width)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f) return;
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, width, 0f);
        }

        private static void DrawHudFill(Rect rect, Color color)
        {
            // Fades sit at alpha 0 most of the time: a transparent full-screen quad still costs a draw.
            // (This DrawTexture overload uses `color` instead of GUI.color, so only its alpha matters.)
            if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f ||
                color.a <= 0.002f) return;
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
        }

        [SerializeField] private Font _windowFont;
        private GUISkin _windowSkin;
        private GUIStyle _dialogueTextStyle;
        private GUIStyle _logLineStyle;
        private GUIStyle _experienceNoticeStyle;

        private void InitialiseWindowSkin(GUISkin original)
        {
            _windowFont = GameLanguage.LoadFace("Regular") ?? _windowFont;
            _windowSkin = Instantiate(original);
            _windowSkin.hideFlags = HideFlags.HideAndDontSave;
            if (_windowFont) _windowSkin.font = _windowFont;
            foreach (var style in SkinStyles(_windowSkin))
            {
                WindowDesignSystem.ApplyText(style, _windowFont);
                style.padding = new RectOffset(8, 8, 5, 5);
                style.margin = new RectOffset(0, 0, 4, 4);
            }
        }

        private sealed class TowerLogWrapCache
        {
            internal readonly List<string> Lines = new();
            internal GUIStyle Style;
            internal Font Font;
            internal FontStyle FontStyle;
            internal bool RichText;
            internal int FontSize, Revision = -1, Processed, LastUse;
            internal float Width;
            internal string Language;
        }
        // Two widths are used: the full log panel and its scrollbar inset.
        private readonly TowerLogWrapCache[] _towerLogWrapCaches = { new(), new() };
        private int _towerLogWrapCacheUse;

        private List<string> WrapTowerLogLines(List<string> messages, float maxWidth, GUIStyle style)
        {
            if (!ReferenceEquals(messages, _messageStack)) return BuildTowerLogLines(messages, maxWidth, style);
            TowerLogWrapCache cache = null;
            foreach (var entry in _towerLogWrapCaches)
                if (ReferenceEquals(entry.Style, style) && entry.Font == style.font && entry.FontSize == style.fontSize &&
                    entry.FontStyle == style.fontStyle && entry.RichText == style.richText && entry.Width == maxWidth &&
                    entry.Language == GameLanguage.CurrentCode)
                { cache = entry; break; }
            if (cache == null)
            {
                cache = _towerLogWrapCaches[0].LastUse <= _towerLogWrapCaches[1].LastUse
                    ? _towerLogWrapCaches[0] : _towerLogWrapCaches[1];
                cache.Lines.Clear(); cache.Processed = 0; cache.Revision = _messageRevision - messages.Count;
                cache.Style = style; cache.Font = style.font; cache.FontSize = style.fontSize;
                cache.FontStyle = style.fontStyle; cache.RichText = style.richText; cache.Width = maxWidth;
                cache.Language = GameLanguage.CurrentCode;
            }
            cache.LastUse = ++_towerLogWrapCacheUse;
            if (cache.Revision == _messageRevision) return cache.Lines;
            // Append only new messages. Clearing/replacing the log invalidates its
            // revision independently of the count, so old floor text cannot survive.
            if (_messageRevision - cache.Revision != messages.Count - cache.Processed)
            { cache.Lines.Clear(); cache.Processed = 0; }
            BuildTowerLogLines(messages, maxWidth, style, cache.Lines, cache.Processed);
            cache.Processed = messages.Count; cache.Revision = _messageRevision;
            return cache.Lines;
        }

        private static readonly GUIContent ScratchWrapContent = new();
        private static readonly Dictionary<int, WaitForSeconds> WaitSecondsCache = new();

        internal static WaitForSeconds WaitSeconds(float seconds)
        {
            int key = Mathf.Max(0, Mathf.RoundToInt(seconds * 1000f));
            if (!WaitSecondsCache.TryGetValue(key, out var wait))
                WaitSecondsCache[key] = wait = new WaitForSeconds(key * 0.001f);
            return wait;
        }

        private List<string> BuildTowerLogLines(List<string> messages, float maxWidth, GUIStyle style, List<string> lines = null, int firstMessage = 0)
        {
            lines ??= new List<string>();
            if (messages == null || messages.Count == 0) return lines;

            for (int messageIndex = firstMessage; messageIndex < messages.Count; messageIndex++)
            {
                string message = GameLanguage.Localize(messages[messageIndex]);
                string[] paragraphs = (message ?? string.Empty).Split('\n');
                foreach (string paragraph in paragraphs)
                {
                    string current = string.Empty;
                    string[] words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    foreach (string word in words)
                    {
                        string candidate = current.Length == 0 ? word : current + " " + word;
                        ScratchWrapContent.text = candidate;
                        bool fits = style.CalcSize(ScratchWrapContent).x <= maxWidth;
                        if (fits)
                        {
                            current = candidate;
                            continue;
                        }

                        if (current.Length > 0)
                        {
                            lines.Add(current);
                            current = string.Empty;
                        }

                        string remainder = word;
                        while (remainder.Length > 0)
                        {
                            ScratchWrapContent.text = remainder;
                            int take;
                            if (style.CalcSize(ScratchWrapContent).x <= maxWidth)
                            {
                                take = remainder.Length;
                            }
                            else
                            {
                                int lo = 1, hi = remainder.Length - 1;
                                while (lo < hi)
                                {
                                    int mid = (lo + hi + 1) >> 1;
                                    ScratchWrapContent.text = remainder.Substring(0, mid);
                                    if (style.CalcSize(ScratchWrapContent).x <= maxWidth) lo = mid;
                                    else hi = mid - 1;
                                }
                                take = lo;
                            }

                            take = GameLanguage.LineBreak(remainder, take);
                            string part = remainder.Substring(0, take);
                            remainder = remainder.Substring(take);
                            if (remainder.Length > 0) lines.Add(part);
                            else current = part;
                        }
                    }

                    if (current.Length > 0 || words.Length == 0)
                        lines.Add(current);
                }
            }

            return lines;
        }

        private void DrawHudText(Rect rect, string value, GUIStyle style, bool dialogue = false)
        {
            // Text only paints: skip Layout/input events (OnGUI runs 2-4 times a frame) and empty strings.
            // `dialogue` used to pick a 1 or 2 px shadow drop; the shadow is now one screen-pixel-snapped
            // virtual pixel for all HUD text (CrispShadowLabel, CrispText.cs).
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(value)) return;
            if (!dialogue) value = GameLanguage.Localize(value);
            if (!style.wordWrap) style = InventoryFittedStyle(rect, value, style);
            // Dialogue is translated before its typewriter animation. Never
            // translate a partially revealed prefix as a standalone menu key.
            CrispShadowLabel(rect, value, style, Color.black, localize: false);
        }

        private IEnumerator FadeToBlackCoroutine()
        {
            float elapsed = 0f;
            while (elapsed < _fadeDuration)
            {
                _fadeToBlack = Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _fadeDuration)));
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            _fadeToBlack = 0f;
            _fadeDuration = 0f;
        }
    }
}
