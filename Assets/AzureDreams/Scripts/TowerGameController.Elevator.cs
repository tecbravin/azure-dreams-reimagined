using UnityEngine;
using UnityEngine.Networking;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private Texture2D _elevatorSheet;
        private const string ElevatorImagePath = "torre/elevator.png";
        private Texture2D _streamedElevatorSheet;
        private bool _elevatorSheetRequested;
        private Sprite[] _elevatorFrames;
        private Sprite _elevatorSide;
        private readonly System.Collections.Generic.List<FamiliarCrystal> _elevatorFamiliars = new(2);
        // The platform waits while the crystals form (16 retail ticks; elapsed time runs at tower speed).
        private const float ElevatorBoardingDuration = 16f / RetailFrameRate * TowerAnimationSpeed;
        private const float ElevatorBlockDepth = 2.05f;
        private const float ElevatorBlockHalfWidth = 0.48f;
        private SpriteRenderer _elevatorBase, _elevatorGlow;
        private Transform _elevatorPlatform;
        private AudioSource _elevatorAudio;
        private Vector3 _elevatorStart, _elevatorRiderStart;
        private float _elevatorElapsed;
        private bool _elevatorAscending;
        private AudioClip _elevatorSound;
        private readonly System.Collections.Generic.List<string> _ascentArt = new();
        private int _nextAscentArt;
        private double _ascentArtDeadline;
        private bool _quakeAscending;
        private int _floorStartTurn;
        private float _towerShakeStartedAt = float.NegativeInfinity;
        private Vector3 _quakeCameraStart;
        private GameObject _demoTowerGround;
        private const int QuakeWarningTurn = 0x401;
        private const int FloorCollapseTurn = 1220;

        private bool CanQuake => _floor != TowerFloorRules.BeldoFloor && !BossLocksElevator &&
            !SecondTowerTenthFloor &&
            _towerRun?.CurrentState == TowerRunManager.State.InTower;

        private bool TryStartFloorCollapse()
        {
            if (!CanQuake || _completedTowerTurns - _floorStartTurn < FloorCollapseTurn || !_player)
                return false;

            _checkpointMenu = CheckpointMenu.Closed;
            _message = T("The floor is collapsing!", "O andar está desmoronando!");
            PlayRetailSound(RetailSfx.TerrainShift);
            if (_gameCamera) _quakeCameraStart = _gameCamera.transform.position - TowerQuakeShake();
            BeginElevatorAscent(fromQuake: true);
            return true;
        }

        private void ShowTowerQuakeWarning()
        {
            if (!CanQuake || _completedTowerTurns - _floorStartTurn != QuakeWarningTurn) return;
            _towerShakeStartedAt = Time.time;
            PlayRetailSound(RetailSfx.Rumble);
            int combatLines = _combatMessageLines;
            _message = JoinTowerMessages(
                T("The tower is shaking!", "A torre está tremendo!"), combatLines > 0 ? _message : null);
            if (combatLines > 0) _combatMessageLines = combatLines + 1;
        }

        private Vector3 TowerQuakeShake()
        {
            float scale = CameraShakeScale;
            if (scale <= 0f) return Vector3.zero;
            float elapsed = _quakeAscending ? _elevatorElapsed : (Time.time - _towerShakeStartedAt) * TowerAnimationSpeed;
            if (elapsed >= ElevatorAscentDuration) return ImpactShake();
            float amplitude = (_quakeAscending ? 0.24f : 0.12f) * (1f - elapsed / ElevatorAscentDuration) * scale;
            return _gameCamera.transform.right * (Mathf.Sin(elapsed * 83f) * amplitude) +
                _gameCamera.transform.up * (Mathf.Sin(elapsed * 111f) * amplitude * 0.55f) + ImpactShake();
        }
        private const float ElevatorAscentDuration = 1.15f;
        private static readonly Vector2Int[] ElevatorColors =
        {
            new(1, 1), new(67, 1), new(133, 1), new(199, 1), new(265, 1),
            new(67, 67), new(133, 67), new(199, 67), new(265, 67), new(67, 133)
        };

        private static readonly Vector2Int[] RedesignedElevatorColors =
        {
            new(25, 250), new(265, 250), new(506, 250), new(747, 250), new(988, 250),
            new(265, 488), new(506, 488), new(747, 488), new(988, 488), new(265, 726)
        };
        private static bool IsRedesignedElevatorSheet(Texture2D sheet) =>
            sheet && sheet.width == 1254 && sheet.height == 1254;
        private static bool IsElevatorSheet(Texture2D sheet) =>
            IsRedesignedElevatorSheet(sheet) || (sheet && sheet.width >= 329 && sheet.width <= 350 && sheet.height >= 197);
        private bool HasRetailElevatorArt => IsElevatorSheet(_streamedElevatorSheet) || IsElevatorSheet(_elevatorSheet);

        private bool EnsureElevatorSprites()
        {
            RequestStreamedElevatorSheet();
            if (_elevatorFrames != null) return true;
            if (!HasRetailElevatorArt)
                _elevatorSheet = AssetMode.Load<Texture2D>("Tower/elevatorSheet");
            if (!HasRetailElevatorArt) return false;
            BuildElevatorSprites(_streamedElevatorSheet ? _streamedElevatorSheet : _elevatorSheet);
            return true;
        }

        private Coroutine RequestStreamedElevatorSheet(bool background = false)
        {
            if (_elevatorSheetRequested || !Application.isPlaying || !isActiveAndEnabled) return null;
            _elevatorSheetRequested = true;
            return StartCoroutine(LoadStreamedElevatorSheet(background));
        }

        private System.Collections.IEnumerator LoadStreamedElevatorSheet(bool background)
        {
            using var request = UnityWebRequestTexture.GetTexture(
                StreamedMediaUrl(ElevatorImagePath, fromStreamingAssetsRoot: true), nonReadable: true);
            request.timeout = 15;
            var operation = request.SendWebRequest();
            if (background) operation.priority = -1;
            yield return operation;
            var sheet = request.result == UnityWebRequest.Result.Success ? DownloadHandlerTexture.GetContent(request) : null;
            if (!IsRedesignedElevatorSheet(sheet))
            {
                if (sheet) Destroy(sheet);
                if (background) _elevatorSheetRequested = false;
                yield break;
            }

            _streamedElevatorSheet = sheet;
            sheet.filterMode = FilterMode.Bilinear;
            sheet.wrapMode = TextureWrapMode.Clamp;
            if (_area != Area.Tower) yield break;
            BuildElevatorSprites(sheet);
            RefreshElevatorSides(_elevatorPlatform);
            RefreshElevatorSides(_secondTowerElevator);
            AnimateTowerElevator();
            AnimateSecondTowerElevator();
            // Nothing draws the 8 MB fallback any more.
            if (!_elevatorSheet) yield break;
            WebDeferredResources.Unload(_elevatorSheet);
            _elevatorSheet = null;
        }

        private void BuildElevatorSprites(Texture2D sheet)
        {
            ReleaseElevatorSprites();
            bool redesigned = IsRedesignedElevatorSheet(sheet);
            var cells = redesigned ? RedesignedElevatorColors : ElevatorColors;
            int size = redesigned ? 240 : 64;
            _elevatorFrames = new Sprite[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                _elevatorFrames[i] = Sprite.Create(sheet, new Rect(cell.x, sheet.height - cell.y - size, size, size),
                    Vector2.one * 0.5f, size, 0, SpriteMeshType.FullRect);
            }
            var side = redesigned ? new Rect(25, sheet.height - 962, 240, 474) : new Rect(1, sheet.height - 197, 64, 130);
            _elevatorSide = Sprite.Create(sheet, side, new Vector2(0.5f, 1f), size, 0, SpriteMeshType.FullRect);
        }

        private void ReleaseElevatorSprites()
        {
            if (_elevatorSide) Destroy(_elevatorSide);
            if (_elevatorFrames != null)
                foreach (var sprite in _elevatorFrames) if (sprite) Destroy(sprite);
            _elevatorFrames = null;
            _elevatorSide = null;
        }

        private void CreateTowerElevator()
        {
            if (!EnsureElevatorSprites())
            {
                _elevatorPlatform = CreateMarker(_stairCell, "Tower Stairs", _accentMaterial, PrimitiveType.Cylinder, 0.7f).transform;
                return;
            }
            var root = new GameObject("Tower Stairs");
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(_stairCell.x, TowerGroundY(_stairCell), _stairCell.y);
            _generated.Add(root);
            _elevatorPlatform = root.transform;
            AddElevatorBlockSides(root.transform);
            // Keep the glow above the orb and both layers behind actors (sorting order 0).
            _elevatorBase = CreateElevatorLayer(root.transform, "Elevator orb", 0.018f, -2);
            _elevatorGlow = CreateElevatorLayer(root.transform, "Elevator glow", 0.021f, -1);
            AnimateTowerElevator();
        }

        private void BeginElevatorAscent(bool fromQuake = false)
        {
            PrewarmBeldoFloorAssets(_floor + 1); // 30 -> 31 (vision) and 39 -> 40 (fight)
            _elevatorAscending = true;
            HideTowerTransitionControls();
            _quakeAscending = fromQuake;
            _elevatorElapsed = 0f;
            PrepareElevatorDestinationArt();
            _elevatorRiderStart = _player.transform.position;
            if (_elevatorPlatform) _elevatorStart = _elevatorPlatform.position;
            _playerLocomotion?.Present(Vector3.zero, 0f, false);
            Animate(_playerAnimation, false);
            UnloadPreviousFloorsAssets(_floor + 1);
            if (fromQuake) return;
            if (AssetMode.IsReimagined && ParticlesEnabled && _elevatorPlatform)
                SpawnFx(_fxDust, _elevatorStart);
            // Native slot order: the two familiars start on opposite sides of Koh.
            AddElevatorFamiliar(_familiar, 0, _familiarActor);
            AddElevatorFamiliar(_blueCollarAlly?.View, 1, _blueCollarAlly?.Actor);
            PresentElevatorFamiliars(0f);
            if (_elevatorFamiliars.Count > 0) PlayRetailSound(RetailSfx.ReturnMagic);
            // Kept in a field: a one-shot does not hold its clip, and the unload above would cut it.
            if (!_elevatorSound) _elevatorSound = AssetMode.Load<AudioClip>("Tower/ElevatorAscent");
            if (!_elevatorSound) return;
            if (!_elevatorAudio)
            {
                _elevatorAudio = gameObject.AddComponent<AudioSource>();
                _elevatorAudio.playOnAwake = false;
                _elevatorAudio.spatialBlend = 0f;
                _elevatorAudio.volume = _sfxVolume;
            }
            _elevatorAudio.PlayOneShot(_elevatorSound, 0.65f);
        }

        private void TickElevatorAscent(float deltaTime)
        {
            if (!_elevatorAscending) return;
            if (_nextAscentArt < _ascentArt.Count && AssetMode.IsReimagined)
                StreamedTextures.GetForOwner(_ascentArt[_nextAscentArt++], this);
            float previousProgress = Mathf.Clamp01(ElevatorTravelTime / ElevatorAscentDuration);
            _elevatorElapsed += deltaTime;
            float progress = Mathf.Clamp01(ElevatorTravelTime / ElevatorAscentDuration);
            var rise = Vector3.up * (3.4f * progress * progress);
            if (_quakeAscending)
            {
                var drop = Vector3.down * (2.5f * (progress * progress - previousProgress * previousProgress));
                if (_managedFloorMesh) _managedFloorMesh.transform.position += drop;
                if (_managedWallMesh) _managedWallMesh.transform.position += drop;
                if (_demoTowerGround) _demoTowerGround.transform.position += drop;
            }
            else if (_elevatorPlatform) _elevatorPlatform.position = _elevatorStart + rise;
            if (_player) _player.transform.position = _elevatorRiderStart + rise;
            PresentElevatorFamiliars(deltaTime / TowerAnimationSpeed * RetailFrameRate);
            if (progress < 1f) return;
            if (WaitForElevatorDestinationArt()) return;
            _elevatorAscending = false;
            bool keepFallback = false;
            if (AssetMode.IsReimagined)
                foreach (string path in _ascentArt)
                    if (!StreamedTextures.IsLoaded(path)) { keepFallback = true; break; }
            try
            {
                CompleteElevatorAscent();
                if (keepFallback) HoldInitialTowerMonsterArt();
            }
            finally { ReleaseElevatorDestinationArt(); }
        }

        private void PrepareElevatorDestinationArt()
        {
            ReleaseElevatorDestinationArt();
            if (!StreamedTextures.Async || !AssetMode.IsReimagined || _ascendToSecondTower || AtSecondTowerTop) return;
            if (InSecondTower)
            {
                // Only these groups carry forward. Leave the destination's fresh rolls to floor setup.
                if (FindBoss(SecondTowerFloorNumber + 1) is { } boss)
                    MonsterTurnSpriteView.CollectStreamedHdPresentation((int)boss.Species, _ascentArt);
                // Guy's arena has nobody else: do not download (or wait for) monsters that never appear there.
                if (_secondTowerGroupsFloor == _floor && TowerFloorRules.AllowsRandomMonsters(_floor + 1))
                {
                    MonsterTurnSpriteView.CollectStreamedHdPresentation((int)_secondTowerGroups[2], _ascentArt);
                    MonsterTurnSpriteView.CollectStreamedHdPresentation((int)_secondTowerGroups[3], _ascentArt);
                }
                return;
            }
            int destination = _floor + 1;
            if (TowerFloorRules.AllowsRandomMonsters(destination))
                foreach (var species in FirstTowerSpecies(destination))
                    MonsterTurnSpriteView.CollectStreamedHdPresentation((int)species, _ascentArt);
            if (destination == 31 || destination == TowerFloorRules.BeldoFloor)
                MonsterTurnSpriteView.CollectStreamedHdPresentation((int)BeldoBossSpecies, _ascentArt);
            if (destination == TowerFloorRules.BeldoFloor && StreamedTextures.Handles(BeldoResources + "BossHD"))
                _ascentArt.Add(BeldoResources + "BossHD");
        }

        private bool WaitForElevatorDestinationArt()
        {
            if (_ascentArt.Count == 0 || !AssetMode.IsReimagined) return false;
            double now = Time.realtimeSinceStartupAsDouble;
            if (_ascentArtDeadline == 0d) _ascentArtDeadline = now + StreamedRevealGraceSeconds;
            if (now >= _ascentArtDeadline) return false;
            return HasUnreadyArrivalArt(_ascentArt);
        }

        private static bool HasUnreadyArrivalArt(System.Collections.Generic.List<string> paths)
        {
            foreach (string path in paths)
                if (!StreamedTextures.IsLoaded(path) && !StreamedTextures.HasTerminalFailure(path)) return true;
            return false;
        }

        private void HoldInitialTowerMonsterArt()
        {
            foreach (var creature in _creatures)
                if (creature.View && creature.View.TryGetComponent<MonsterTurnSpriteView>(out var view))
                    view.KeepCurrentArtUntilStyleChanges();
            if (_beldoVision && _beldoVision.TryGetComponent<MonsterTurnSpriteView>(out var vision))
                vision.KeepCurrentArtUntilStyleChanges();
        }

        private void ReleaseElevatorDestinationArt()
        {
            for (int i = 0; i < _nextAscentArt; i++)
                StreamedTextures.ReleaseOwnerPath(_ascentArt[i], this);
            _ascentArt.Clear();
            _nextAscentArt = 0;
            _ascentArtDeadline = 0d;
        }

        private void ResetElevatorAscent()
        {
            ReleaseElevatorDestinationArt();
            if (_elevatorAscending && _player) _player.transform.position = _elevatorRiderStart;
            if (_elevatorAscending && !_quakeAscending && _elevatorPlatform) _elevatorPlatform.position = _elevatorStart;
            foreach (var crystal in _elevatorFamiliars) crystal.Release();
            _elevatorFamiliars.Clear();
            _quakeAscending = false;
            _towerShakeStartedAt = float.NegativeInfinity;
            _demoTowerGround = null;
            _elevatorAscending = false;
            if (_elevatorAudio) _elevatorAudio.Stop();
        }

        private float ElevatorTravelTime => _elevatorElapsed -
            (_elevatorFamiliars.Count > 0 ? ElevatorBoardingDuration : 0f);

        private void AddElevatorBlockSides(Transform root)
        {
            for (int i = 0; i < 4; i++)
            {
                var face = new GameObject("Elevator block face");
                face.transform.SetParent(root, false);
                var rotation = Quaternion.Euler(0f, i * 90f, 0f);
                face.transform.localRotation = rotation;
                // The terrain's step faces sit at the tile boundary (0.5).
                // Keep the moving block inside that boundary to avoid coplanar faces.
                face.transform.localPosition = rotation * (Vector3.back * ElevatorBlockHalfWidth);
                var renderer = face.AddComponent<SpriteRenderer>();
                renderer.sortingOrder = -3;
                ApplyElevatorSide(renderer);
            }
        }

        private void ApplyElevatorSide(SpriteRenderer renderer)
        {
            renderer.sprite = _elevatorSide;
            renderer.transform.localScale = new Vector3(2f * ElevatorBlockHalfWidth,
                ElevatorBlockDepth / _elevatorSide.bounds.size.y, 1f);
        }

        private void RefreshElevatorSides(Transform root)
        {
            if (!root) return;
            foreach (Transform child in root)
                if (child.name == "Elevator block face" && child.TryGetComponent<SpriteRenderer>(out var renderer))
                    ApplyElevatorSide(renderer);
        }

        private void AddElevatorFamiliar(GameObject familiar, int slot, AzureDreams.Core.ActorRecord actor)
        {
            if (!familiar || !familiar.activeInHierarchy) return;
            // Reimagined: the elevator crystal colour follows the slot, not the genus: familiar 1 red (fire), familiar 2 blue (water).
            _elevatorFamiliars.Add(new FamiliarCrystal(familiar, slot, slot == 0 ? 1 : 2));
        }

        /// <summary>The crystals orbit Koh, who rides the platform.</summary>
        private void PresentElevatorFamiliars(float ticks)
        {
            if (!_player) return;
            var kohFeet = _player.transform.position + Vector3.down * 0.55f;
            foreach (var crystal in _elevatorFamiliars) crystal.Advance(ticks, kohFeet, _gameCamera);
        }

        private SpriteRenderer CreateElevatorLayer(Transform parent, string name, float height, int sorting)
        {
            var layer = new GameObject(name);
            layer.transform.SetParent(parent, false);
            layer.transform.localPosition = Vector3.up * height;
            layer.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            layer.transform.localScale = Vector3.one * (2f * ElevatorBlockHalfWidth);
            var renderer = layer.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sorting;
            return renderer;
        }

        private void AnimateTowerElevator()
        {
            if (!_elevatorBase || !_elevatorGlow || _elevatorFrames == null || _elevatorFrames.Length == 0) return;
            if (PresentBossElevatorSeal()) return;
            float speed = _trapGoUp ? _trapAnimationSpeed : TowerAnimationSpeed;
            int last = _elevatorFrames.Length - 1;
            float cycle = last > 0 ? Mathf.PingPong(Time.time * speed * 3.5f, last) : 0f;
            int first = Mathf.Clamp(Mathf.FloorToInt(cycle), 0, last);
            _elevatorBase.sprite = _elevatorFrames[first];
            _elevatorGlow.sprite = _elevatorFrames[Mathf.Min(first + 1, last)];
            _elevatorGlow.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, cycle - first));
        }
    }
}
