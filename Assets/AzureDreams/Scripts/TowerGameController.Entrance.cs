using System.Collections;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string EntranceResources = "Tower/Entrance/";
        private static readonly byte[] EntranceIconKinds =
        {
            ItemSystem.Kind.Crystal, ItemSystem.Kind.Ball, ItemSystem.Kind.Bell,
            ItemSystem.Kind.Seed, ItemSystem.Kind.Loupe, ItemSystem.Kind.Glasses
        };

        private bool _townDoorOpening, _towerArrivalPlaying, _towerEntranceCameraActive;
        private float _entranceFade, _entranceTitleAlpha;
        private Vector2Int _towerEntranceEdge, _towerEntranceInward;
        private int _towerEntranceWidth;
        private TownGateDoor _innerTowerDoor;
        private Material _entranceDoorMaterial, _entranceStoneMaterial, _entrancePortalMaterial;
        private Texture2D _entranceTitle;
        private Sprite _entranceGlow;
        private AudioSource _entranceAudio;
        private AudioClip _entranceDoorSound;

        private Material EntranceMaterial(ref Material cached, string resource, Material fallback)
        {
            if (cached) return cached;
            if (resource == "Portal" && AssetMode.IsReimagined)
            {
                var portalTemplate = AssetMode.Load<Material>(EntranceResources + "PortalSoft");
                var portalTexture = AssetMode.Load<Texture2D>(EntranceResources + "Portal");
                if (portalTemplate && portalTexture)
                {
                    cached = new Material(portalTemplate) { mainTexture = portalTexture };
                    return cached;
                }
            }
            if (resource == "Door")
            {
                // Keep the tower's iron gate tied directly to its original
                // texture/material pair. The generic facade material can be
                // replaced or loaded without a texture in some town setups.
                var doorMaterial = AssetMode.Load<Material>(EntranceResources + "TowerEntranceDoor");
                if (doorMaterial)
                {
                    cached = new Material(doorMaterial);
                    var doorTexture = AssetMode.Load<Texture2D>(EntranceResources + "Door");
                    if (doorTexture) cached.mainTexture = doorTexture;
                    return cached;
                }
            }

            var texture = AssetMode.Load<Texture2D>(EntranceResources + resource);
            var template = AssetMode.Load<Material>(FacadeDoorResources + "FacadeDoor");
            if (!texture || !template) return fallback;
            cached = new Material(template) { mainTexture = texture };
            return cached;
        }

        private void ConfigureTownEntranceDoor(GameObject gate)
        {
            if (!gate.TryGetComponent<TownGateDoor>(out var door)) door = gate.AddComponent<TownGateDoor>();
            gate.transform.rotation = Quaternion.Euler(0f, UsingRetailTown ? 180f : 90f, 0f);
            door.ConfigureDoubleDoor(UsingRetailTown ? 4f : 1.06f, UsingRetailTown ? 3f : 1.45f,
                EntranceMaterial(ref _entranceDoorMaterial, "Door", _wallMaterial));
            LoadEntranceDoorSound();
        }

        private IEnumerator PlayTownTowerEntrance(EventTrigger trigger, TownGateDoor door)
        {
            _townDoorOpening = true;
            _message = string.Empty;
            yield return WebDeferredResources.LoadPack(WebDeferredResources.Tower);
            if (!WebDeferredResources.Ready(WebDeferredResources.Tower))
            {
                _townDoorOpening = false;
                _message = T("Tower resources could not load. Try again.", "Os recursos da torre não carregaram. Tente novamente.");
                yield break;
            }
            ResetPush();
            var actor = _player;
            var start = actor.transform.position;
            var companion = _kewneMeetingView;
            var companionStart = companion ? companion.transform.position : Vector3.zero;
            var gate = trigger.transform;
            var forward = gate.forward;
            var center = gate.position + Vector3.up * (UsingRetailTown ? 1.5f : 0.8f);
            float outsideDistance = Mathf.Clamp(Vector3.Dot(gate.position - start, forward), 0.1f, 0.52f);
            var threshold = gate.position - forward * outsideDistance + Vector3.up * TownActorFootOffset;
            var finish = gate.position + forward * 0.88f + Vector3.up * TownActorFootOffset;
            var icons = CreateEntranceIcons(gate);
            var portalPosition = new Vector3(0f, UsingRetailTown ? 1.5f : 0.72f, 1.04f);
            var portalSize = new Vector3(UsingRetailTown ? 3.95f : 1.06f, UsingRetailTown ? 2.96f : 1.44f, 0.03f);
            var portalMaterial = EntranceMaterial(ref _entrancePortalMaterial, "Portal", _wallMaterial);
            var portal = AssetMode.IsReimagined
                ? CreateSoftEntrancePortal(gate, portalPosition, portalSize, portalMaterial)
                : TownGateDoor.AddPanel(gate, "Tower entrance light", portalPosition, portalSize, portalMaterial);
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            int gateTime = Shader.PropertyToID("_GateTime");
            bool animatePortal = AssetMode.IsReimagined && portalMaterial && portalMaterial.HasProperty(gateTime);
            const float duration = 2.25f;
            bool playedDoor = false;
            Animate(_playerAnimation, true);
            for (float time = 0f; time < duration && _townDoorOpening && actor && trigger; time += Time.unscaledDeltaTime)
            {
                float opening = Mathf.Clamp01((time - 0.53f) / 0.68f);
                if (!playedDoor && time >= 0.53f)
                {
                    PlayEntranceDoorSound();
                    playedDoor = true;
                }
                door.SetOpen(opening);
                float approach = Mathf.InverseLerp(0.06f, 0.58f, time);
                float crossing = Mathf.InverseLerp(0.96f, 1.94f, time);
                float approachEase = Mathf.SmoothStep(0f, 1f, approach);
                float crossingEase = Mathf.SmoothStep(0f, 1f, crossing);
                var position = time < 0.96f ? Vector3.Lerp(start, threshold, approachEase) :
                    Vector3.Lerp(threshold, finish, crossingEase);
                bool walking = (approach > 0f && approach < 1f && (start - threshold).sqrMagnitude > 0.001f) ||
                    (crossing > 0f && crossing < 1f);
                PresentEntranceWalk(actor, position, forward, time, walking);
                if (companion)
                {
                    var companionOffset = gate.right * 0.72f - forward * 0.22f;
                    var companionPosition = time < 0.96f
                        ? Vector3.Lerp(companionStart, threshold + companionOffset, approachEase)
                        : Vector3.Lerp(threshold, finish, crossingEase) + companionOffset;
                    PresentGateKewne(companion, companionPosition, forward, time, walking);
                }
                SetEntranceCamera(Vector3.Lerp(start - Vector3.up * TownActorFootOffset, center, 0.65f),
                    yaw, 18f, UsingRetailTown ? 8.9f : 5.6f);
                if (animatePortal) portalMaterial.SetFloat(gateTime, time);
                AnimateEntranceIcons(icons, center, gate.right, forward, time);
                _entranceFade = Mathf.InverseLerp(1.93f, duration, time);
                yield return null;
            }

            if (_townDoorOpening && actor && trigger)
            {
                PresentEntranceWalk(actor, finish, forward, duration, false);
                Animate(_playerAnimation, false);
                // The gate animation is finished. Display its fully opaque cover
                // before preparing the exact embedded destination assets.
                _entranceFade = 1f;
                yield return null;
                try
                {
                    yield return PrepareTowerDestinationAssets();
                    if (isActiveAndEnabled && _townDoorOpening && actor && trigger)
                    {
                        _townDoorOpening = false;
                        ResetEntranceCamera();
                        if (trigger.TryActivate(actor) && _area == Area.Tower) yield break;
                    }
                }
                finally { ClearDestinationPreload(); }
            }

            if (actor && actor == _player) actor.transform.position = start;
            if (companion)
            {
                RemoveGenerated(companion);
                _kewneMeetingView = null;
                _kewneTutorialChoice = null;
            }
            if (door) door.SetOpen(0f);
            foreach (var icon in icons) if (icon) RemoveGenerated(icon.gameObject);
            if (portal) Destroy(portal);
            _townDoorOpening = false;
            ResetEntranceCamera();
            UpdateCameraFollow(snap: true);
        }

        private void PrepareManagedTowerEntrance()
        {
            if (InTowerTutorial)
            {
                // The retail tutorial's three entrance tiles end at row 62.
                _towerEntranceEdge = new Vector2Int(TutorialEntrance.x, 62);
                _towerEntranceInward = Vector2Int.down;
                _towerEntranceWidth = 3;
                return;
            }

            bool foundWall = _towerFloorLayout.TryMoveEntranceToWall(out _towerEntranceInward);
            _towerEntranceEdge = _towerFloorLayout.StairsDownCell;
            _towerEntranceWidth = foundWall ? 1 : 0;
            if (!foundWall) _towerEntranceInward = Vector2Int.up;
        }

        private bool IsTowerEntranceBoundary(Vector2Int cell, Vector2Int outward)
        {
            if (_floor != 1 || _towerEntranceWidth == 0 || outward != -_towerEntranceInward) return false;
            return IsTowerDoorEdge(cell, _towerEntranceWidth);
        }

        private bool IsTowerDoorEdge(Vector2Int cell, int width)
        {
            var outward = -_towerEntranceInward;
            var delta = cell - _towerEntranceEdge;
            return delta.x * outward.x + delta.y * outward.y == 0 &&
                Mathf.Abs(delta.x * outward.y - delta.y * outward.x) <= width / 2;
        }

        private bool CrossesClosedTowerDoor(Vector2Int from, Vector2Int step)
        {
            // Two independent safety nets: the reference should be cleared once the
            // arrival walk-in finishes with the door open, but if some path ever leaves
            // it dangling, checking the door's own open amount here means an actually-open
            // door never blocks movement regardless - it only takes one of the two to fail
            // safe instead of needing both to be right.
            if (!_innerTowerDoor || !_innerTowerDoor.gameObject.activeInHierarchy ||
                _innerTowerDoor.OpenAmount >= 0.98f) return false;
            int width = Mathf.Max(1, _towerEntranceWidth);
            return (step == -_towerEntranceInward && IsTowerDoorEdge(from, width)) ||
                (step == _towerEntranceInward && IsTowerDoorEdge(from + step, width));
        }

        private void CreateInnerTowerDoor(Vector2Int edge, Vector2Int inward, int width, bool addThreshold)
        {
            _towerEntranceEdge = edge;
            _towerEntranceInward = inward;
            var forward = new Vector3(inward.x, 0f, inward.y);
            var gate = new GameObject("Tower inner double doors");
            gate.transform.SetParent(transform, false);
            gate.transform.SetPositionAndRotation(new Vector3(edge.x, 0f, edge.y) - forward * 0.5f,
                Quaternion.LookRotation(forward));
            _generated.Add(gate);
            _innerTowerDoor = gate.AddComponent<TownGateDoor>();
            // The first-floor iron gate covers the three-tile entrance facade.
            // The walkable threshold can still be a narrower generated corridor.
            float span = _floor == 1 ? 3f : Mathf.Max(1, width);
            float height = width == 3 ? 2.4f : 1.85f;
            _innerTowerDoor.ConfigureDoubleDoor(span, height,
                EntranceMaterial(ref _entranceDoorMaterial, "Door", _wallMaterial));
            var stone = EntranceMaterial(ref _entranceStoneMaterial, "Stone", _wallMaterial);
            foreach (float side in new[] { -1f, 1f })
                TownGateDoor.AddPanel(gate.transform, "Stone jamb",
                    new Vector3(side * (span * 0.5f + 0.085f), height * 0.5f, 0f),
                    new Vector3(0.17f, height, 0.4f), stone);
            if (!addThreshold || width == 0) return;

            // One tile cut from the 1F-2F sheet (8 MB of video memory for this strip alone).
            var thresholdTile = AssetMode.Load<Material>("Tower/Entrance/Threshold");
            var v = new List<Vector3>();
            var indices = new List<int>();
            var uv = new List<Vector2>();
            var origin = gate.transform.position - Vector3.up * 0.002f;
            for (int i = 0; i < width; i++)
            {
                var left = origin + gate.transform.right * (i - width * 0.5f);
                var right = left + gate.transform.right;
                AppendFloorQuad(v, indices, uv, left - forward * 1.2f, left, right, right - forward * 1.2f);
                if (!thresholdTile) continue;
                const float inset = 0.5f / 24f; // half a texel of the original 24x24 tile
                uv[^4] = new Vector2(inset, inset);
                uv[^3] = new Vector2(inset, 1f - inset);
                uv[^2] = new Vector2(1f - inset, 1f - inset);
                uv[^1] = new Vector2(1f - inset, inset);
            }
            CreateManagedMesh("Tower entrance threshold", v, indices, uv,
                thresholdTile ? thresholdTile : _groundMaterial, false);
        }

        private IEnumerator PlayTowerArrival()
        {
            _message = string.Empty;
            _towerArrivalPlaying = true;
            HideTowerTransitionControls();
            _entranceFade = 1f;
            double destinationDeadline = TakeTowerDestinationDeadline();
            // The screen is black: let go of what only the town used (bike, cat, doors, residents' fallback sheets).
            // It used to stay in memory for the whole climb.
            if (CanUnloadAssets())
            {
                double unloadStarted = Time.realtimeSinceStartupAsDouble;
                yield return null; // the town's objects are destroyed at the end of the frame
                yield return UnloadUnusedAssets();
                destinationDeadline += Time.realtimeSinceStartupAsDouble - unloadStarted; // not taken from the art's wait
                if (!_towerArrivalPlaying) yield break;
            }
            if (StreamedTextures.Async && AssetMode.IsReimagined)
            {
                double deadline = destinationDeadline;
                var art = new System.Collections.Generic.List<string>();
                foreach (var creature in _creatures)
                    if (creature.Actor != null)
                        MonsterTurnSpriteView.CollectStreamedHdPresentation(creature.Actor.Species, art);
                if (_familiar) MonsterTurnSpriteView.CollectStreamedHdPresentation(_familiarActor.Species, art);
                if (_blueCollarAlly?.View)
                    MonsterTurnSpriteView.CollectStreamedHdPresentation(_blueCollarAlly.Actor.Species, art);
                if (InTowerTutorial)
                {
                    const string firstPortrait = "Media/Reimagined/Portraits/Dialogue/Kewne_variant6_frame0";
                    if (StreamedTextures.Handles(firstPortrait))
                    {
                        LeasedPortrait(firstPortrait);
                        art.Add(firstPortrait);
                    }
                }
                while (_towerArrivalPlaying && AssetMode.IsReimagined &&
                       Time.realtimeSinceStartupAsDouble < deadline && HasUnreadyArrivalArt(art))
                    yield return null;
                if (!_towerArrivalPlaying) yield break;
                if (AssetMode.IsReimagined && HasUnreadyArrivalArt(art))
                    HoldInitialTowerMonsterArt();
            }
            LoadEntranceDoorSound();
            var actor = _player;
            var door = _innerTowerDoor;
            if (actor && door)
            {
                var forward = door.transform.forward;
                var start = door.transform.position - forward * 0.92f + Vector3.up * TownActorFootOffset;
                door.SetOpen(1f);
                var path = TowerArrivalWalkPath();
                var endCell = path[path.Count - 1];
                _playerCell = endCell;
                if (_playerActor != null) SetActorCell(_playerActor, endCell);
                _towerFacing = path.Count > 1 ? endCell - path[path.Count - 2] : _towerEntranceInward;
                var blue = _blueCollarAlly;
                if (_familiar)
                {
                    _familiarCell = FindArrivalFamiliarCell(false);
                    SetActorCell(_familiarActor, _familiarCell);
                }
                if (blue?.View)
                {
                    blue.Cell = FindArrivalFamiliarCell(true, _familiar ? _familiarCell : null);
                    SetActorCell(blue.Actor, blue.Cell);
                }
                float approachDistance = Vector3.Distance(start, CellPosition(path[0]));
                float walkDistance = approachDistance + path.Count - 1;
                float walkSeconds = Mathf.Max(1.12f, walkDistance / 3.7f);
                const float closeSeconds = 1.4f; // Slower closure requested for the first-floor arrival.
                float yaw = CameraYaw();
                float approachYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                float orbit = Mathf.DeltaAngle(approachYaw, yaw) - 360f;
                float closeStart = 0.38f + walkSeconds * 1.26f / walkDistance;
                float duration = Mathf.Max(2.8f, closeStart + closeSeconds + .12f, .38f + walkSeconds);
                bool closing = false;
                Animate(_playerAnimation, true);
                for (float time = 0f; time < duration && _towerArrivalPlaying && actor && door; time += Time.unscaledDeltaTime * TowerAnimationSpeed)
                {
                    float walk = Mathf.Clamp01((time - 0.38f) / walkSeconds);
                    float walkEase = Mathf.Lerp(walk, 1f - (1f - walk) * (1f - walk), 0.25f);
                    var position = TowerArrivalWalkPosition(path, start, approachDistance, walkEase * walkDistance, out var walkForward);
                    PresentEntranceWalk(actor, position, walkForward, time, walk > 0f && walk < 1f);
                    // Stay alongside Koh through turns, then spread into the chosen formation.
                    float spread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1f, walk));
                    var behind = position - walkForward * .22f;
                    var side = Vector3.Cross(Vector3.up, walkForward) * .72f;
                    if (_familiar)
                        PresentGateKewne(_familiar, Vector3.Lerp(behind - side, CellPosition(_familiarCell), spread),
                            walkForward, time, walk > 0f && walk < 1f);
                    if (blue?.View)
                        PresentGateKewne(blue.View, Vector3.Lerp(behind + side, CellPosition(blue.Cell), spread),
                            walkForward, time, walk > 0f && walk < 1f);
                    if (!closing && time >= closeStart)
                    {
                        closing = true;
                        PlayEntranceDoorSound();
                    }
                    if (closing)
                        door.SetOpen(1f - Mathf.InverseLerp(closeStart, closeStart + closeSeconds, time));
                    float sweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 2.55f, time));
                    var focus = Vector3.Lerp(door.transform.position + forward * 0.65f,
                        position + Vector3.up * (0.35f - TownActorFootOffset) +
                            Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.45f, sweep);
                    SetEntranceCamera(focus, yaw - orbit * (1f - sweep),
                        Mathf.Lerp(17f, 46.25f, sweep), Mathf.Lerp(11f, _towerCameraDistance * _cameraZoom, sweep));
                    _entranceFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.40f, time));
                    _entranceTitleAlpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.45f, time)) *
                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.65f, 2.4f, time)));
                    yield return null;
                }
                // Whatever ended the walk-in loop above - it finished normally, the
                // sequence was cancelled (_towerArrivalPlaying flipped false elsewhere,
                // e.g. StopTowerEntrance), or actor/door were destroyed mid-animation -
                // the door must still finish closing and drop out of _innerTowerDoor here.
                // CrossesClosedTowerDoor keys off that reference alone with no real
                // open/closed state, so an early "yield break" that skipped straight past
                // this cleanup used to leave the door dangling half-open and permanently
                // blocking that tile pair (both for Koh and monsters) for the rest of the
                // floor. Guard each step individually instead of bailing out of all of them.
                if (door)
                {
                    door.SetOpen(0f);
                    if (_useGeneratedTowerFloors && _towerEntranceWidth == 0) RemoveGenerated(door.gameObject);
                }
                if (actor)
                {
                    var finalStep = path.Count > 1 ? path[path.Count - 1] - path[path.Count - 2] : _towerEntranceInward;
                    PresentEntranceWalk(actor, CellPosition(_playerCell), new Vector3(finalStep.x, 0f, finalStep.y), duration, false);
                    Animate(_playerAnimation, false);
                }
                if (_familiar) PresentGateKewne(_familiar, CellPosition(_familiarCell), forward, duration, false);
                if (blue?.View) PresentGateKewne(blue.View, CellPosition(blue.Cell), forward, duration, false);
                // Let the arch go back to being scenery, like every other archway in the
                // tower, regardless of how this sequence ended.
                if (door == _innerTowerDoor) _innerTowerDoor = null;
            }

            ResetEntranceCamera();
            UpdateCameraFollow(snap: true);
            if (!_towerArrivalPlaying || _player != actor) yield break;

            _towerArrivalPlaying = false;
            if (InTowerTutorial && !_starterJoinedThisRun) BeginTutorialIntro();
        }

        private void PresentEntranceWalk(GameObject actor, Vector3 position, Vector3 forward, float time, bool walking)
        {
            actor.transform.position = position;
            var direction = new Vector2(forward.x, forward.z);
            if (_area == Area.Town) _townFacing = direction;
            else _towerFacing = new Vector2Int(Mathf.RoundToInt(direction.x), Mathf.RoundToInt(direction.y));
            if (_kohSprite) _kohSprite.SetFacing(direction);
            if (_playerLocomotion) _playerLocomotion.Present(forward, time * 2f, walking);
        }

        private void SetEntranceCamera(Vector3 focus, float yaw, float pitch, float distance)
        {
            _towerEntranceCameraActive = true;
            if (!_gameCamera) return;
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            _gameCamera.orthographic = false;
            _gameCamera.fieldOfView = 40f;
            _gameCamera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        }

        private static GameObject CreateSoftEntrancePortal(Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var portal = GameObject.CreatePrimitive(PrimitiveType.Quad);
            portal.name = "Tower entrance light";
            portal.transform.SetParent(parent, false);
            portal.transform.localPosition = position;
            portal.transform.localScale = new Vector3(size.x, size.y, 1f);
            if (material) portal.GetComponent<Renderer>().sharedMaterial = material;
            var collider = portal.GetComponent<Collider>();
            if (collider) Destroy(collider);
            return portal;
        }

        private Sprite EntranceGlowSprite()
        {
            if (!_entranceGlow)
            {
                var texture = AssetMode.Load<Texture2D>(EntranceResources + "IconGlow");
                if (texture) _entranceGlow = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    Vector2.one * 0.5f, 64f * texture.width / 256f);
            }
            return _entranceGlow;
        }

        private Transform[] CreateEntranceIcons(Transform parent)
        {
            EntranceGlowSprite();
            bool hd = AssetMode.IsReimagined;
            var icons = new Transform[EntranceIconKinds.Length + (hd ? 1 : 0)];
            for (int i = 0; i < icons.Length; i++)
            {
                var icon = new GameObject("Tower seal icon");
                icon.transform.SetParent(parent, false);
                _generated.Add(icon);
                var glow = icon.AddComponent<SpriteRenderer>();
                glow.sprite = _entranceGlow;
                if (i == EntranceIconKinds.Length)
                {
                    icon.name = "Tower crystal flare";
                    icons[i] = icon.transform;
                    continue;
                }
                if (!hd) glow.color = Color.HSVToRGB(i / (float)icons.Length, 0.37f, 1f);
                var glyph = new GameObject("Seal glyph");
                glyph.transform.SetParent(icon.transform, false);
                glyph.transform.localPosition = Vector3.back * 0.015f;
                glyph.transform.localScale = Vector3.one * 0.42f;
                var sprite = glyph.AddComponent<SpriteRenderer>();
                sprite.sprite = ItemDisplaySprite(EntranceIconKinds[i], 1);
                sprite.sortingOrder = 1;
                icons[i] = icon.transform;
            }
            return icons;
        }

        private void AnimateEntranceIcons(Transform[] icons, Vector3 center, Vector3 right, Vector3 forward, float time)
        {
            int count = EntranceIconKinds.Length;
            if (icons.Length > count)
            {
                // The two halves of the HD crystal meet 53.5% up the door.
                float size = UsingRetailTown ? 1f : 0.34f;
                var origin = center + Vector3.up * (UsingRetailTown ? 0.105f : -0.024f) - forward * 0.19f;
                var facing = _gameCamera ? _gameCamera.transform.rotation : Quaternion.LookRotation(forward);
                float appear = Mathf.SmoothStep(0f, 1f, time / 0.13f);
                for (int i = 0; i < count; i++)
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.51f + i * 0.019f, time));
                    float angle = i * (Mathf.PI * 2f / count) - time * 3.6f;
                    var offset = right * Mathf.Cos(angle) + Vector3.up * (0.68f * Mathf.Sin(angle));
                    icons[i].SetPositionAndRotation(origin + offset * (1.58f * size * (1f - t)), facing);
                    icons[i].localScale = Vector3.one * (0.32f * size * appear * (1f - t * t));
                }
                // Pulse at the door sound and clear the path before Koh crosses.
                float pulse = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.53f, time)) *
                    Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.53f, 0.89f, time));
                icons[count].SetPositionAndRotation(origin, facing);
                icons[count].localScale = Vector3.one * (0.72f * size * pulse);
                return;
            }
            float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 1.24f, time));
            for (int i = 0; i < icons.Length; i++)
            {
                var icon = icons[i];
                float angle = i * (Mathf.PI * 2f / icons.Length) - time * 3.5f;
                float orbit = Mathf.Lerp(2.9f, 0.16f, gather);
                icon.position = center - forward * 0.48f +
                    (right * Mathf.Cos(angle) + Vector3.up * (Mathf.Sin(angle) * 0.72f)) * orbit;
                if (_gameCamera) icon.rotation = _gameCamera.transform.rotation;
                icon.localScale = Vector3.one * (Mathf.Lerp(0.55f, 1.6f, gather) *
                    (1f - Mathf.InverseLerp(1.28f, 1.63f, time)));
            }
        }

        private void PlayEntranceDoorSound()
        {
            LoadEntranceDoorSound();
            if (!_entranceDoorSound) return;
            if (!_entranceAudio)
            {
                _entranceAudio = gameObject.AddComponent<AudioSource>();
                _entranceAudio.playOnAwake = false;
                _entranceAudio.volume = _sfxVolume;
            }
            _entranceAudio.PlayOneShot(_entranceDoorSound);
        }

        private void LoadEntranceDoorSound()
        {
            if (!_entranceDoorSound) _entranceDoorSound = AssetMode.Load<AudioClip>(EntranceResources + "TowerDoor");
        }

        private void DrawTowerEntranceOverlay(float width, float height)
        {
            var previous = GUI.color;
            if (_entranceTitleAlpha > 0f)
            {
                if (!_entranceTitle) _entranceTitle = AssetMode.Load<Texture2D>(EntranceResources + "FloorTitle");
                if (_entranceTitle)
                {
                    GUI.color = new Color(1f, 1f, 1f, _entranceTitleAlpha);
                    GUI.DrawTexture(new Rect(width * 0.5f - 132f, height * 0.38f, 264f, 108f), _entranceTitle);
                }
            }
            GUI.color = Color.white;
            if (_entranceFade > 0f)
                DrawHudFill(new Rect(0, 0, width, height), new Color(0f, 0f, 0f, _entranceFade));
            GUI.color = previous;
        }

        private void ResetEntranceCamera()
        {
            _towerEntranceCameraActive = false;
            _entranceFade = _entranceTitleAlpha = 0f;
        }

        private void StopTowerEntrance()
        {
            if (_towerArrivalPlaying && _player)
            {
                _player.transform.position = CellPosition(_playerCell);
                if (_innerTowerDoor) _innerTowerDoor.SetOpen(0f);
                Animate(_playerAnimation, false);
            }
            _townDoorOpening = _towerArrivalPlaying = false;
            _townTowerGate = null;
            _kewneMeetingView = null;
            _kewneMeeting = KewneMeeting.None;
            _kewneTutorialChoice = null;
            _innerTowerDoor = null;
            _towerEntranceWidth = 0;
            ResetEntranceCamera();
        }

        // 11 MB door sheet (plus stone and portal), held by these cached materials until the game closed.
        // EntranceMaterial loads them again for the next visit.
        private void ReleaseTowerEntranceArt()
        {
            ReleaseEntranceMaterial(ref _entranceDoorMaterial);
            ReleaseEntranceMaterial(ref _entranceStoneMaterial);
            ReleaseEntranceMaterial(ref _entrancePortalMaterial);
        }

        private static void ReleaseEntranceMaterial(ref Material material)
        {
            if (!material) return;
            var texture = material.mainTexture as Texture2D;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
            material = null;
            if (texture) WebDeferredResources.Unload(texture);
        }

        private void DisposeTowerEntranceArt()
        {
            if (_entranceDoorMaterial) Destroy(_entranceDoorMaterial);
            if (_entranceStoneMaterial) Destroy(_entranceStoneMaterial);
            if (_entrancePortalMaterial) Destroy(_entrancePortalMaterial);
            if (_entranceGlow) Destroy(_entranceGlow);
        }
    }
}
