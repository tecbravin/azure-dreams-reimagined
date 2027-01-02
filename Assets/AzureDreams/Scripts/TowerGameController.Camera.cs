using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [Header("Camera framing")]
        // Was 8; players found the default tower framing too close/zoomed in compared to the
        // retail game's wider dungeon view. Scroll-zoom still ranges 0.55x-1.8x around this.
        [SerializeField, Min(1f)] private float _towerCameraDistance = 10f;
        [SerializeField, Min(1f)] private float _townCameraDistance = 9.5f;

        private float _cameraZoom = 1f;
        private float _cameraYawOffset;
        private GameObject _cameraFollowPlayer;
        private Vector3 _cameraFocus;
        private float _cameraFollowYaw;
        private Vector3 _cameraFocusVelocity;
        // Tower follow: critically damped, so the pulse of chained tile steps (and their one-frame gaps) is filtered out.
        private const float TowerCameraSmoothTime = 0.11f;
        private const float TowerCameraRunSmoothTime = 0.075f;
        private float _cameraYawVelocity, _cameraDistanceVelocity;
        private const float CameraTurnSmoothTime = 0.22f;
        private const float CameraZoomSmoothTime = 0.18f;
        private float _cameraFollowDistance;
        private const float InteriorCameraDistance = 7f;
        private const float RaceCameraDistance = 10f; // sees far enough ahead to steer at a gallop
        private const float CameraFollowRate = 16f;
        private const float CameraRunFollowRate = 24f; // keeps Koh framed at dash speed
        // Retail camera_default_rotation_xy is 0xFD80: a signed PSX angle of
        // -640/4096 turns, equivalent to the tower's 56.25 degree downward pitch.
        private float GameplayCameraPitch => _interior ? 55f : _area == Area.Tower ? 56.25f : 35f;

        // Scroll zoom on its own so minigames that consume input (bowling) can still zoom.
        private void ReadCameraZoom()
        {
            if (_mobileControls && _mobileControls.Gestures)
            {
                float pinch = _mobileControls.Gestures.ConsumeZoomDelta();
                if (Mathf.Abs(pinch) > .0001f)
                    ApplyPlayerZoom(_cameraZoom * Mathf.Exp(-pinch));
            }
            bool scrollingMenu = _scrollPanelFrame == Time.frameCount - 1 &&
                (GamepadZoomValue(_zoomInAction) > 0f || GamepadZoomValue(_zoomOutAction) > 0f);
            float scroll = MenuWheelUsedThisFrame || scrollingMenu ? 0f :
                (_zoomInAction?.WasPressedThisFrame() == true ? 1f : 0f) -
                (_zoomOutAction?.WasPressedThisFrame() == true ? 1f : 0f);
            if (Mathf.Abs(scroll) > 0.01f)
                ApplyPlayerZoom(_cameraZoom * Mathf.Pow(0.88f, Mathf.Sign(scroll)));
        }

        private void ReadCameraControls()
        {
            ReadCameraZoom();
            // Mirrored town view (TownMirror.cs): a yaw step turns the picture the other way on screen.
            float turn = 45f * ScreenHorizontalSign;
            if (_rotateLeftAction?.WasPressedThisFrame() == true) _cameraYawOffset -= turn;
            if (_rotateRightAction?.WasPressedThisFrame() == true) _cameraYawOffset += turn;
            if (_mobileControls && _mobileControls.Gestures)
                _cameraYawOffset += turn * _mobileControls.Gestures.ConsumeRotationSteps();
            _cameraYawOffset = Mathf.Repeat(_cameraYawOffset, 360f);
        }

        private Vector2 CameraRelativeMovement(Vector2 input)
        {
            float yaw = _cameraFollowPlayer == _player && _cameraFollowPlayer ? _cameraFollowYaw : CameraYaw();
            var world = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x * ScreenHorizontalSign, 0, input.y);
            return new Vector2(world.x, world.z);
        }

        private float CameraYaw() => (_area == Area.Town && UsingRetailTown ? 180f : 0f) + _cameraYawOffset;

        private const string BlindKohLayerName = "Blind Koh";
        private readonly List<Renderer> _blindKohRenderers = new();
        private readonly List<(GameObject View, int Layer)> _blindKohLayers = new();
        private Camera _blindCamera;
        private PostProcessingController _blindCameraEffects;
        private int _blindKohLayer, _normalCameraMask;
        private CameraClearFlags _normalClearFlags;
        private Color _normalClearColor;
        private bool KohIsBlind => _area == Area.Tower && Combat.HasStatus(_playerActor, StatusId.BLIND);

        private bool _towerBackdropActive;
        private CameraClearFlags _townClearFlags;
        private Color _townClearColor;
        private float _townFarClipPlane = 1000f;
        private int _backdropFloor;

        private void UpdateTowerCameraBackdrop()
        {
            if (_area == Area.Tower)
            {
                if (!_towerBackdropActive)
                {
                    _townClearFlags = _gameCamera.clearFlags;
                    _townClearColor = _gameCamera.backgroundColor;
                    _townFarClipPlane = _gameCamera.farClipPlane;
                    _gameCamera.farClipPlane = Mathf.Min(_townFarClipPlane, 120f);
                    _towerBackdropActive = true;
                }
                if (_backdropFloor == _floor) return;
                _backdropFloor = _floor;
                _gameCamera.clearFlags = CameraClearFlags.SolidColor;
                // The retail backdrop strips fade to black, which is also the clear colour.
                Color baseColor = UsesRetailFloorMesh ? Color.black :
                    _floor <= 3 ? new Color(0.015f, 0.09f, 0.075f) :
                    _floor <= 5 ? Color.black :
                    _floor <= 7 ? new Color(0.025f, 0.065f, 0.015f) :
                    _floor <= 9 ? new Color(0.055f, 0.035f, 0.02f) :
                    _floor <= 11 ? new Color(0.09f, 0.015f, 0.005f) :
                    TowerFloorThemeResolver.GetThemeFogColor(TowerFloorThemeResolver.GetThemeForFloor(_floor)) * 0.18f;
                baseColor.a = 1f;
                _gameCamera.backgroundColor = baseColor;
            }
            else if (_towerBackdropActive)
            {
                _gameCamera.clearFlags = _townClearFlags;
                _gameCamera.backgroundColor = _townClearColor;
                _gameCamera.farClipPlane = _townFarClipPlane;
                _towerBackdropActive = false;
                _backdropFloor = 0;
            }
        }

        private void LateUpdate()
        {
            TickTrailingMonsters(TowerAnimationDelta);
            UpdateSceneHidden();
            TickDoorFade();
            HaltKohWalkDuringDialogue();
            TickNarration();
            TickFxPool();
            TickSeedClock(Time.unscaledDeltaTime);
            UpdateTowerBackdropRotation();
            AnimateTowerElevator();
            AnimateSecondTowerElevator();
            // Update the camera first so the lift uses this frame's screen axes.
            UpdateCameraFollow();
            ApplyTownMirror(); // open town drawn mirrored to match the original (TowerGameController.TownMirror.cs)
            UpdateAtmosphere(); // area fog + colour mood (TowerGameController.Atmosphere.cs)
            UpdateKohWallFade(); // walls between the camera and Koh (TowerGameController.WallFade.cs)
            UpdateLightPools();  // scene lights as pools on the unlit scenery (TowerGameController.LightPools.cs)
            UpdateDustMotes();   // Reimagined interiors only (TowerGameController.DustMotes.cs)
            UpdateTowerAmbience(); // Reimagined tower mist and dust (TowerGameController.TowerAmbience.cs)
            UpdateStreamWading();  // Koh knee-deep in the town stream (TowerGameController.StreamWading.cs)
            UpdateWaterRipples(); // Swimming and outdoor steps after surface detection.
            UpdateTownWind();      // Reimagined town leaves and gusts (TowerGameController.TownWind.cs)
            UpdateAmbientSound();  // Reimagined wind, fire, water and birds (TowerGameController.AmbientSound.cs)
            UpdateMusicDucking();  // Soft 30% duck during important dialogue and finishing blows (TowerGameController.Music.cs)
            UpdateFootsteps();     // Subtle surface footsteps (TowerGameController.Footsteps.cs)
            // Water (AzureWater.hlsl): refraction in Reimagined, ripples and foam in both styles.
            // Phones: no refraction (it needs the opaque-colour copy every frame); ripples and foam stay.
            // Both need full-size copies of the frame, so only while water is in view (TowerGameController.WaterView.cs).
            bool waterInView = WaterInView();
            UpdateWaterReflection(waterInView); // Reimagined mirror (TowerGameController.WaterReflection.cs)
            PostProcessingController.WaterQuality = !waterInView ? 0 : AssetMode.IsReimagined && !MobileProfile.Active ? 2 : 1;
            UpdateMinimapTerrain();
            DiscoverMinimapItems();
            AnimateTrapMarkerEffects();
            UpdateTownKewne();
            PresentFamiliarEquipment();
            TickTownLiftAttempt();
            if (_kohSprite) _kohSprite.PresentLift(_heldTownPot || _carriedView || _pickupView || HoldingBowlingBall || _cherrlWalkCarrying || _betGiftEgg);
            if (_betGiftEgg) PlaceHeldView(_betGiftEgg);
            PresentBowlingBallInHand();
            UpdateCherrlWalkCarry();
            PresentGroundPickup();
            if (_area == Area.Tower && _carriedView)
                PlaceHeldView(_carriedView, _carriedFamiliar || _carriedMonster.Actor != null);
            PresentTownPot();
            PresentTownInventoryItem();
            PresentMonsterExhaustion();
            if (_kohSprite)
            {
                bool poisoned = _area == Area.Tower && Combat.HasStatus(_playerActor, StatusId.POISON);
                bool confused = _area == Area.Tower && KohIsConfused;
                bool greenFlash = poisoned || confused;
                bool paralyzed = _area == Area.Tower && KohIsParalyzed;
                _kohSprite.PresentStatusTint(paralyzed, greenFlash, UpdateLavaFeet(), poisoned, confused);
                _kohSprite.PresentParalysis(paralyzed);
                _kohSprite.PresentReversal(_area == Area.Tower && _trapReversalUntil > _completedTowerTurns);
                // Every billboard (Koh, monsters, familiars, items, flames) follows the reversed view.
                Rendering.CameraFacingSprite.ScreenRoll = _area == Area.Tower && _trapReversalUntil > _completedTowerTurns ? 180f : 0f;
                _kohSprite.PresentSleep(_wakingInBed || _kohCollapsePlaying ||
                    (_beldoScene == BeldoScene.Rescue && _beldoKohDown) || (_area == Area.Tower && KohIsAsleep));
                var visibleEquipment = _area == Area.Tower && !IsFrog(_playerActor) ? _runInventory : null;
                var weapon = KohHasRescueSword ? BeldoRescueSword : visibleEquipment?.EquippedItem(PlayerEquipped, false);
                var shield = visibleEquipment?.EquippedItem(PlayerEquipped, true);
                // Barry's Rusty Sword has no separate equipped sprite in the retail bank.
                const byte copperSwordSubtype = 2;
                byte weaponVisualSubtype = weapon is { Kind: ItemKind.Sword, Subtype: RustySwordSubtype }
                    ? copperSwordSubtype : weapon?.Subtype ?? 0;
                _kohSprite.SetEquipment(weapon?.Kind ?? 0, weaponVisualSubtype, weapon == null ? null : ItemDisplaySprite(weapon),
                    shield?.Subtype ?? 0, shield == null ? null : ItemDisplaySprite(shield), GearElement(weapon));
            }
            UpdateBlindnessView();
        }

        private GameObject _blindScannedPlayer;
        private int _blindScannedHierarchy = -1;

        private void UpdateBlindnessView()
        {
            if (!KohIsBlind || !_gameCamera || !_player)
            {
                RestoreBlindnessView();
                return;
            }

            if (_blindCamera != _gameCamera)
            {
                RestoreBlindnessView();
                _blindKohLayer = LayerMask.NameToLayer(BlindKohLayerName);
                if (_blindKohLayer < 0) return;
                _blindCamera = _gameCamera;
                _normalCameraMask = _blindCamera.cullingMask;
                _normalClearFlags = _blindCamera.clearFlags;
                _normalClearColor = _blindCamera.backgroundColor;
                _blindCamera.cullingMask = 1 << _blindKohLayer;
                _blindCamera.clearFlags = CameraClearFlags.SolidColor;
                _blindCamera.backgroundColor = Color.black;
                if (_blindCamera.TryGetComponent(out _blindCameraEffects))
                    _blindCameraEffects.PreserveBlackBackground = true;
            }

            // A temporary frog model can be added to Koh during the effect: re-scan only when
            // Koh's hierarchy changes instead of walking it on every blind frame.
            int hierarchy = _player.transform.hierarchyCount;
            if (_blindScannedPlayer == _player && _blindScannedHierarchy == hierarchy) return;
            _blindScannedPlayer = _player;
            _blindScannedHierarchy = hierarchy;
            _player.GetComponentsInChildren(true, _blindKohRenderers);
            foreach (var renderer in _blindKohRenderers)
            {
                var visual = renderer.gameObject;
                if (visual.layer == _blindKohLayer) continue;
                _blindKohLayers.Add((visual, visual.layer));
                visual.layer = _blindKohLayer;
            }
            _blindKohRenderers.Clear();
        }

        private void RestoreBlindnessView()
        {
            if (_blindCamera)
            {
                _blindCamera.cullingMask = _normalCameraMask;
                _blindCamera.clearFlags = _normalClearFlags;
                _blindCamera.backgroundColor = _normalClearColor;
            }
            _blindCamera = null;
            _blindScannedPlayer = null;
            _blindScannedHierarchy = -1;
            if (_blindCameraEffects) _blindCameraEffects.PreserveBlackBackground = false;
            _blindCameraEffects = null;
            foreach (var (visual, layer) in _blindKohLayers)
                if (visual) visual.layer = layer;
            _blindKohLayers.Clear();
        }

        private KewneSpriteView _townKewne;
        private float _townKewneBearing;

        private void UpdateTownKewne()
        {
            bool hasKewne = _area == Area.Town && _homeBathRank < 0 && !HomecomingPlaying && !DoorSwapping && !_wakingInBed && !_cherrlWalkActive &&
                !(InRestoredPool && MiaStage() == MiaPoolDate) &&
                _theaterAct is not (TheaterAct.Comedy or TheaterAct.Results) &&
                !_wakeUpVisitor && !_wakeUpVisitorArriving && !_wakeUpVisitorLeaving &&
                !InRaceCourse && _arcadePhase == ArcadePhase.Closed && _player && _kewnePrefab && _familiarDefinition &&
                ((_kewneDefinition && _familiarDefinition == _kewneDefinition) ||
                 _hatchedSpecies == (int)AzureDreams.Core.MonsterSpecies.KEWNE);
            if (!hasKewne)
            {
                if (_townKewne) RemoveGenerated(_townKewne.gameObject);
                _townKewne = null;
                return;
            }

            float behind = Mathf.Atan2(-_townFacing.x, -_townFacing.y) * Mathf.Rad2Deg;
            if (!_townKewne)
            {
                const int species = (int)AzureDreams.Core.MonsterSpecies.KEWNE;
                var view = SpawnActor(_kewnePrefab, _playerCell, "Kewne - town follower", species: species,
                    palette: FamiliarPalette(species, _familiarActor));
                _townKewne = view.GetComponent<KewneSpriteView>();
                _townKewne.SetTownFlight();
                _townKewneBearing = behind;
            }
            else
            {
                _townKewneBearing = Mathf.LerpAngle(_townKewneBearing, behind, 1f - Mathf.Exp(-9f * Time.deltaTime));
            }

            var offset = Quaternion.Euler(0f, _townKewneBearing, 0f) * Vector3.forward;
            // Follow Koh's ground height, without inheriting the town jump arc.
            _townKewne.transform.position = _player.transform.position + offset * 2f + Vector3.up * (0.30f - _townJumpHeight);
            _townKewne.Face(_townFacing);
        }

        private void UpdateCameraFollow(bool snap = false)
        {
            if (!_gameCamera || !_player) return;
            if (FrameArcadeCamera()) return;

            var target = _player.transform.position;
            target.y -= TownActorFootOffset + (_area == Area.Town ? _townJumpHeight : 0f);
            target.y -= _trapKohLift; // Go Up / Go Down trap: the camera stays on the floor
            // The camera follows the ground, not the arc of a hop between tower blocks.
            if (_area == Area.Tower && _turnBusy) target.y -= TowerHopHeight(_playerFrom, _playerCell, _player.transform.position);
            target = FrameTheaterCamera(FrameBowlingCamera(FrameVisitorEvent(target)));
            target = FrameRacetrackCamera(target);
            target = FrameBeldoScene(target);
            target = FrameChildhoodPrologue(FrameRainPrologue(target));
            target = FrameEvolution(target);
            if (HomecomingPlaying) target = _homecomingFocus;

            UpdateTowerCameraBackdrop();
            if (_quakeAscending)
                _gameCamera.transform.position = _quakeCameraStart + TowerQuakeShake();
            if (_towerEntranceCameraActive || _elevatorAscending) return;
            bool tower = _area == Area.Tower;
            float pitch = GameplayCameraPitch;
            float distance = (_interior ? InteriorCameraDistance : tower ? _towerCameraDistance : _townCameraDistance) * _cameraZoom * EvolutionZoom;
            if (HomecomingPlaying) distance = _interior ? 13f : 17f;
            float giantTree = GiantTreeFraming();
            if (giantTree > 0f)
            {
                target.y += 4.2f * giantTree;
                distance *= Mathf.Lerp(1f, 2.75f, giantTree);
                pitch = Mathf.Lerp(pitch, 29f, giantTree);
            }
            float yaw = CameraYaw();
            bool raceChase = RacetrackChaseCamera(out float raceYaw);
            if (raceChase)
            {
                yaw = raceYaw;
                distance = RaceCameraDistance * _cameraZoom;
            }

            // A new room or floor replaces Koh's view. Frame the new map immediately.
            // The race camera carries its own retail lag, so no extra smoothing on top of it.
            if (snap || raceChase || _cameraFollowPlayer != _player)
            {
                _cameraFollowPlayer = _player;
                _cameraFocus = target;
                _cameraFollowYaw = yaw;
                _cameraFollowDistance = distance;
                _cameraYawVelocity = _cameraDistanceVelocity = 0f;
                _cameraFocusVelocity = Vector3.zero;
            }
            else
            {
                if (tower && !_interior)
                {
                    _cameraFocus = Vector3.SmoothDamp(_cameraFocus, target, ref _cameraFocusVelocity,
                        _towerRunningStep ? TowerCameraRunSmoothTime : TowerCameraSmoothTime, Mathf.Infinity, Mathf.Max(Time.deltaTime, 1e-4f));
                }
                else
                {
                    float smoothTime = _townWasRunningOnGround ? 0.055f : 0.075f;
                    _cameraFocus = Vector3.SmoothDamp(_cameraFocus, target, ref _cameraFocusVelocity,
                        smoothTime, Mathf.Infinity, Mathf.Max(Time.deltaTime, 1e-4f));
                }
                // Turning and zooming use a critically damped spring: the camera eases in AND out of a
                // 45-degree step or a scroll notch, instead of jumping to full speed and braking (the old
                // exponential blend), and consecutive presses blend into one continuous motion.
                float delta = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
                _cameraFollowYaw = Mathf.SmoothDampAngle(_cameraFollowYaw, yaw, ref _cameraYawVelocity, CameraTurnSmoothTime,
                    Mathf.Infinity, delta);
                _cameraFollowDistance = Mathf.SmoothDamp(_cameraFollowDistance, distance, ref _cameraDistanceVelocity,
                    CameraZoomSmoothTime, Mathf.Infinity, delta);
            }

            var rotation = Quaternion.Euler(pitch, _cameraFollowYaw, _trapReversalUntil > _completedTowerTurns ? 180f : 0f);
            var focus = _cameraFocus + Vector3.up * 0.35f +
                Quaternion.Euler(0, _cameraFollowYaw, 0) * Vector3.forward * 0.45f;
            _gameCamera.orthographic = false;
            // The original uses a perspective projection rather than an orthographic
            // view. 45 degrees is the closest practical Unity projection match for
            // the retail framing at the existing 8-unit camera distance.
            _gameCamera.fieldOfView = tower ? 45f : 40f;
            var cameraPosition = focus - rotation * Vector3.forward * _cameraFollowDistance + TowerQuakeShake();
            _gameCamera.transform.SetPositionAndRotation(ConstrainCasinoCamera(focus, cameraPosition), rotation);
            // Nearby foreground walls now fade in the shader, keeping their
            // geometry and collision intact instead of shortening the wall mesh.
        }
    }
}
