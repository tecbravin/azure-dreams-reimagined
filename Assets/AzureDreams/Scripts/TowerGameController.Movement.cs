using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using AzureDreamsReimagined.Rendering;
using CoreActor = AzureDreams.Core.ActorRecord;
using CoreDungeon = AzureDreams.Core.DungeonGenerator;
using CoreAction = AzureDreams.Core.MonsterAI.ActionType;
using CoreTurns = AzureDreams.Core.TurnSystem;

namespace AzureDreamsReimagined
{
    // Demo movement adapter. Conflict priorities/damage are demo design, not a claim
    // of bit-exact PS1 turn scheduling. Simulation is synchronous; only views interpolate.
    public sealed partial class TowerGameController
    {
        [Header("Movement modes")]
        [SerializeField, Min(0.1f)] private float _townMoveSpeed = 4f;
        [SerializeField, Min(0.02f)] private float _turnDuration = 0.16f;
        private readonly CoreActor _playerActor = new CoreActor();
        private CoreActor _familiarActor = new CoreActor();
        private readonly List<CoreTurns.Intent> _turnIntents = new List<CoreTurns.Intent>(8);
        private CoreDungeon _turnGrid;
        private bool _turnBusy;
        private float _turnElapsed;
        private bool _quickTowerStep;
        private bool _towerRunningStep;
        // Step length as a fraction of _turnDuration. Exploration steps keep this pace on any terrain.
        private const float QuietStepFactor = 0.5f / 0.72f; // 28% slower quiet walking than at first (duration is inverse speed).
        private const float RunStepFactor = 0.35f;
        // Time the last step spent past its end; a held (chained) step starts that far in.
        private float _turnCarry;
        // Retail dash rule (check_action_available_without_nearby_actor, dungeon/system/util.c):
        // refused while a monster is within four tiles on both axes.
        private const int RunClearance = 4;
        private bool TowerClearForRunning(Vector2Int from, Vector2Int destination)
        {
            foreach (var creature in _creatures)
                if (creature.Health > 0 && (WithinRunClearance(creature.Cell, from) ||
                    WithinRunClearance(creature.Cell, destination))) return false;
            return true;
        }
        private static bool WithinRunClearance(Vector2Int a, Vector2Int b) =>
            Mathf.Abs(a.x - b.x) <= RunClearance && Mathf.Abs(a.y - b.y) <= RunClearance;
        private bool _familiarActsAfterKoh;
        private float FamiliarPresentationProgress(float elapsed, float duration) =>
            Mathf.Clamp01((elapsed - (_familiarActsAfterKoh ? duration : 0f)) / Mathf.Max(.02f, duration));
        private bool IsPartyFamiliarView(Component view) => view &&
            ((_familiar && view.transform.IsChildOf(_familiar.transform)) ||
             (_blueCollarAlly?.View && view.transform.IsChildOf(_blueCollarAlly.View.transform)));
        private const int CombatMovementRadius = 5;
        private Vector3 _playerFrom, _familiarFrom;
        private int _pendingPlayerDamage;
        private int _pendingFamiliarDamage;
        private bool _familiarDefeated;
        private int _pendingBlueCollarDamage;
        private readonly List<(CoreActor Caster, CoreActor Target, Vector2Int Cell, sbyte Status, bool Reflected, int Spell)> _pendingMonsterStatuses = new();
        private readonly TowerDamageLedger _creatureDamage = new TowerDamageLedger();
        private readonly List<(CoreActor Attacker, int TargetIndex, int Damage, byte Wand, int Message)> _creatureHits = new();
        private readonly Dictionary<CoreActor, (CoreActor Actor, byte Wand)> _finishingBlows = new();
        private readonly List<(CoreActor target, string line, bool needsActiveFamiliar, bool isAttack, CoreActor source, int element, int damage, bool shock, bool critical, bool lethal, int affinity)> _turnDamageMessages = new();
        private readonly Dictionary<CoreActor, Vector3> _creatureFroms = new();
        private PsxSpriteRenderer _playerAnimation, _familiarAnimation;
        private bool _townWasMoving;
        private bool _townWasRunningOnGround;
        private float _townWalkCycle;
        private const float TownGravity = 18f;
        private const float TownJumpHeight = 1.8f;
        // On foot, accelerate through takeoff, then coast to the same apex under stronger gravity.
        private const float TownPushOffTime = .08f, TownLaunchSpeed = 5f, TownReleaseSpeed = 9f;
        private const float TownPushOffRise = (TownLaunchSpeed + TownReleaseSpeed) * TownPushOffTime * .5f;
        private const float TownFootGravity = TownReleaseSpeed * TownReleaseSpeed / (2f * (TownJumpHeight - TownPushOffRise));
        private float _townPushOffRemaining;

        private void BeginTownJump()
        {
            _townPushOffRemaining = _ridingAuraBike ? 0f : TownPushOffTime;
            _townJumpVelocity = _ridingAuraBike ? Mathf.Sqrt(2f * TownGravity * TownJumpHeight) : TownLaunchSpeed;
            PlayRetailSound(RetailSfx.Jump);
        }

        private float AdvanceTownFootJump(float dt)
        {
            float rise = 0f;
            if (_townPushOffRemaining > 0f && _townJumpVelocity > 0f)
            {
                // Split frames crossing the end of the impulse so 30 and 60 Hz reach the same height.
                float push = Mathf.Min(dt, _townPushOffRemaining);
                _townPushOffRemaining -= push;
                float speed = Mathf.Lerp(TownReleaseSpeed, TownLaunchSpeed, _townPushOffRemaining / TownPushOffTime);
                rise = (_townJumpVelocity + speed) * .5f * push;
                _townJumpVelocity = speed;
                dt -= push;
            }
            rise += (_townJumpVelocity - .5f * TownFootGravity * dt) * dt;
            _townJumpVelocity -= TownFootGravity * dt;
            return rise;
        }
        private const float TownAirAccelerationRate = 3f;
        private const float TownActorRadius = 0.30f;
        internal const float TownActorFootOffset = 0.55f;
        private bool _kohCollapsePlaying;

        private System.Collections.IEnumerator PlayKohCollapse()
        {
            _kohCollapsePlaying = true;
            try
            {
                _message = T("Koh collapses!", "Koh desmaiou!");
                if (_kohSprite) _kohSprite.PresentSleep(true);
                yield return new WaitForSecondsRealtime(1f);

                const float duration = 4f;
                for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
                {
                    _fadeToBlack = Mathf.Clamp01(elapsed / duration);
                    yield return null;
                }

                _fadeToBlack = 1f;
                ReturnToTown(false);
            }
            finally { _kohCollapsePlaying = false; }
        }

        private const float TownGroundTolerance = 0.001f;
        private float _townJumpHeight, _townJumpVelocity;
        private float _townAirSpeedLimit;
        private Vector2 _townMomentum;
        private Vector2 _townFacing = Vector2.up;
        private ActorLocomotionView _playerLocomotion, _familiarLocomotion;
        private KohSpriteView _kohSprite;
        private readonly List<Rect> _townBuildings = new List<Rect>();
        // Low furniture (bar counter): its collider only blocks a feet height below this top, so Koh can jump over it.
        private readonly Dictionary<Rect, float> _townLowColliders = new Dictionary<Rect, float>();
        public bool IsTurnAnimating => _turnBusy;
        public int TowerTurnNumber => _towerActionTurnNumber;

        /// <summary>Continuous, normalized, collision-constrained town movement.</summary>
        public void MoveInTown(Vector2 input, float deltaTime) => MoveInTown(input, deltaTime, false);

        private void MoveInTown(Vector2 input, float deltaTime, bool running)
        {
            if (TownLiftAttemptActive) return;
            if (_area != Area.Town || !_player || deltaTime <= 0f || float.IsNaN(deltaTime)) return;
            if (_townFlow && _townFlow.State.Current != TownGameState.State.TownIdle) return;
            if (TickHomeSlide(input, deltaTime)) return;
            if (TickCasinoRampSlide(input, deltaTime)) return;
            if (TickTempleSlide(input, deltaTime)) return;
            if (MoveAuraBike(input, deltaTime)) return;
            if (input.sqrMagnitude > 0.0001f)
            {
                _townFacing = input.normalized;
                if (_kohSprite) _kohSprite.SetFacing(_townFacing);
            }
            RefreshTownNpcCells();
            // Swimming uses the same directional input but deliberately runs at
            // a slower cadence and never uses the town sprint poses.
            if (_poolKohSwimming) running = false;
            float speed = _townMoveSpeed * (running ? 1.6f : 1f) * (_poolKohSwimming ? 0.58f : 1f);
            float stepTime = Mathf.Min(deltaTime, 0.25f);
            Vector3 before = _player.transform.position;
            float startFeet = before.y - TownActorFootOffset;
            float startTerrain = TownTerrainHeight(before);
            float startGround = Mathf.Max(startTerrain, TownObstacleTop(before, TownActorRadius));
            bool grounded = _townJumpVelocity == 0f && startFeet <= startGround + TownGroundTolerance;
            if (grounded)
            {
                var targetMomentum = Vector2.ClampMagnitude(input, 1f) * speed;
                if (AssetMode.IsReimagined && !_poolKohSwimming)
                {
                    float ramp = targetMomentum.sqrMagnitude > 0.0001f
                        ? speed / 0.06f
                        : Mathf.Max(speed, _townMomentum.magnitude) / 0.05f;
                    _townMomentum = Vector2.MoveTowards(_townMomentum, targetMomentum, ramp * stepTime);
                }
                else _townMomentum = targetMomentum;
                _townAirSpeedLimit = speed;
                if (!_poolKohSwimming && _cancel != null && _cancel.WasPressedThisFrame())
                    BeginTownJump();
            }
            else if (input.sqrMagnitude > 0.0001f)
            {
                // Air input adds to takeoff velocity. Releasing the direction keeps the current drift.
                float acceleration = _townMoveSpeed * TownAirAccelerationRate;
                _townMomentum = Vector2.ClampMagnitude(
                    _townMomentum + Vector2.ClampMagnitude(input, 1f) * (acceleration * stepTime),
                    Mathf.Max(_townMoveSpeed, _townAirSpeedLimit));
            }
            bool canPush = grounded && _townJumpVelocity == 0f;
            Vector3 position = canPush ? ResolveTownPushOverlap(before, input, startFeet) : before;
            bool pushing = PushInTown(position, canPush ? input : Vector2.zero, stepTime);
            Vector2 move = (pushing ? Vector2.ClampMagnitude(_townMomentum, TownPushSpeed) : _townMomentum) * stepTime;
            bool airborne = !grounded || _townJumpVelocity != 0f;
            float feet = startFeet;
            if (airborne) feet += AdvanceTownFootJump(stepTime);
            // A descending jump can enter over the lid and land in the same frame.
            float clearance = Mathf.Max(startFeet, feet);
            // Pushing can move a resident; take the snapshot after those mutations.
            using var collisionBatch = BeginTownCollisionBatch();
            // Small substeps avoid tunnelling through NPCs/walls after a long frame.
            int count = Mathf.Max(1, Mathf.CeilToInt(move.magnitude / 0.1f));
            for (int i = 0; i < count; i++)
            {
                Vector3 next = position + new Vector3(move.x / count, 0f, 0f);
                if (TownPlayerPositionOpen(next, position, clearance)) position = next;
                next = position + new Vector3(0f, 0f, move.y / count);
                if (TownPlayerPositionOpen(next, position, clearance)) position = next;
            }
            if (BlockPoolWaterWithoutSwimsuit(before, position))
            {
                position = before;
                _townMomentum = Vector2.zero;
            }
            float ground = Mathf.Max(TownTerrainHeight(position), TownObstacleTop(position, TownActorRadius));
            bool steppedOffObstacle = !airborne && startGround > startTerrain + TownGroundTolerance &&
                ground < startGround - TownGroundTolerance;
            if (InTempleTwo && !airborne && startGround - ground > .4f) steppedOffObstacle = true;
            if (!airborne && !steppedOffObstacle) feet = ground;
            bool landedFromJump = false;
            if (feet <= ground && _townJumpVelocity <= 0f)
            {
                if (airborne && _townJumpVelocity < -1.2f) landedFromJump = true;
                feet = ground;
                _townJumpVelocity = 0f;
            }
            _townJumpHeight = Mathf.Max(0f, feet - ground);
            if (_kohSprite) _kohSprite.SetAirborne(_townJumpHeight > TownGroundTolerance);
            position.y = feet + TownActorFootOffset;
            _player.transform.position = position;
            UpdateKohPoolSwimming(position);

            _playerCell = new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
            var planarDelta = new Vector2(position.x - before.x, position.z - before.z);
            bool moving = planarDelta.sqrMagnitude > 0.000001f;
            _townWalkCycle += planarDelta.magnitude * 0.65f;
            bool runningOnGround = moving && running && !pushing && _townJumpVelocity == 0f &&
                _townJumpHeight <= TownGroundTolerance;
            bool startingRun = runningOnGround && !_townWasRunningOnGround;
            if (landedFromJump || startingRun)
            {
                bool wet = TownContactInWater(position);
                if (wet && landedFromJump && !_interior) _waterLandingFrame = Time.frameCount;
                if (landedFromJump && !wet) _kohSprite?.TriggerLandingSquash();
                if (!wet)
                {
                    SpawnFx(_fxDust, position);
                }
            }
            _townWasRunningOnGround = runningOnGround;
            if (_playerLocomotion) _playerLocomotion.Present(position - before, _townWalkCycle, moving, running && !_poolKohSwimming);
            if (_playerAnimation) _playerAnimation.PlaybackSpeed = moving && running && !_poolKohSwimming ? 2f : 1f;
            if (moving != _townWasMoving && _playerAnimation)
            {
                if (moving) _playerAnimation.Play(); else _playerAnimation.Stop();
            }
            _townWasMoving = moving;
            if (moving)
            {
                CheckTownEntranceCrossing(before, position);
            }
        }

        private float TownTerrainHeight(Vector3 position) =>
            UsingRetailTown
                ? Mathf.Max(TownBridgeTop(position), Mathf.Max(RetailTownGround(position), TownSteppingStoneTop(position)))
                : 0f;

        private bool TownPlayerPositionOpen(Vector3 destination, Vector3 origin, float feetHeight)
        {
            if (InTempleTwo && (TempleBlocks(destination, feetHeight, TownActorRadius) ||
                !TempleSurface(destination, feetHeight + .4f, out _, out _))) return false;
            // Solid below the wooden incline, but incremental steps along its
            // actual top are traversable without jumping.
            if (TryCasinoRampHeight(destination,out float casinoRamp,out _) && casinoRamp>feetHeight+.4f) return false;
            float homeGround = HomeRoofGround(destination), homeOrigin = HomeRoofGround(origin);
            if (!float.IsNegativeInfinity(homeGround) && homeGround > feetHeight + .4f) return false;
            if (!float.IsNegativeInfinity(homeOrigin) && homeOrigin > .4f && float.IsNegativeInfinity(homeGround)) return false;
            if (InFortuneHouse)
            {
                float nextGround = FortuneGround(destination), currentGround = FortuneGround(origin);
                float step = FortuneStair(destination) || FortuneStair(origin) ? 1.01f : .51f;
                if (nextGround > feetHeight + step) return false;
                // Descend the stairs normally; leaving a raised deck edge requires a jump.
                if (_townJumpHeight <= TownGroundTolerance && _townJumpVelocity == 0f &&
                    feetHeight <= currentGround + TownGroundTolerance && currentGround - nextGround > step)
                    return false;
            }
            if (UsingRetailTown && TownBridgeTop(destination) > Mathf.Max(feetHeight, TownBridgeTop(origin)) + 0.81f)
                return false;
            // Roulette's raised centre is a walkable slope, not a vertical step.
            // Never use this allowance to climb onto the wheel from the floor.
            float wheelOrigin = RouletteWalkSurface(origin), wheelNext = RouletteWalkSurface(destination);
            if (!float.IsNegativeInfinity(wheelOrigin) && !float.IsNegativeInfinity(wheelNext) &&
                feetHeight >= wheelOrigin - .01f && wheelNext <= feetHeight + .4f)
                feetHeight = Mathf.Max(feetHeight, wheelNext);
            return TownPositionOpen(destination, FountainRimStepHeight(destination, feetHeight));
        }

        private float TownObstacleTop(Vector3 position, float radius, Transform ignored = null)
        {
            float top = Mathf.Max(FountainObstacleTop(position, radius), Mathf.Max(TownItemTop(position, radius, ignored), Mathf.Max(TownPotTop(position, radius, ignored),
                Mathf.Max(TownWallTop(position, radius), TownRoundObstacleTop(position, radius)))));
            top = Mathf.Max(top, TownPlanterTop(position, radius));
            top = Mathf.Max(top, RouletteObstacleTop(position, radius));
            // Match the horizontal blocker until the feet have cleared the edge.
            if (_townBedDecks != null)
                foreach (var deck in _townBedDecks)
                    if (position.x > deck.xMin - radius && position.x < deck.xMax + radius &&
                        position.z > deck.yMin - radius && position.z < deck.yMax + radius)
                    { top = Mathf.Max(top, BedDeckHeight); break; }
            if (InFortuneHouse) return Mathf.Max(top, FortuneFurnitureTop(position, radius));
            return _interior && !InTempleTwo ? Mathf.Max(top, _interior.FurnitureTop(position, radius)) : top;
        }

        private bool TownPositionOpen(Vector3 position, float feetHeight = float.NegativeInfinity,
            Transform ignored = null, float radius = TownActorRadius) =>
            TownPositionOpenCore(position, feetHeight, ignored, radius, null);

        private bool TownPositionOpenCore(Vector3 position, float feetHeight, Transform ignored,
            float radius, Transform ignoredPartner)
        {
            if (InMonsterShop && !Rect.MinMaxRect(9f, 9f, 22f, 18f).Contains(new Vector2(position.x, position.z))) return false;
            if (_interior && !WithinKohHome(position)) return false;
            if (UsingRetailTown)
            {
                if (!RetailTownGroundOpen(position, radius)) return false;
            }
            else if (position.x < 0.75f || position.z < 0.75f || position.x > MapSize - 1.75f || position.z > MapSize - 1.75f)
                return false;
            if (TownWallCellsBlock(position, radius)) return false;
            if (_townPeople.Count == 0)
            {
                foreach (var cell in _npcCells)
                    if (Mathf.Abs(position.x - cell.x) < 0.5f + radius && Mathf.Abs(position.z - cell.y) < 0.5f + radius)
                        return false;
            }
            else
            {
                if (TownPeopleBlock(position, radius, ignored, ignoredPartner)) return false;
            }
            if (RoostBlumeBlocks(position, radius, ignored) || RoostSnowmanBlocks(position, radius, ignored) || TshirtStallBlocks(position, radius) || TowerTreeBlocks(position, radius)) return false;
            if (TownDoorsBlock(position, radius)) return false;
            if (TownBuildingsBlock(position, radius, feetHeight)) return false;
            return TownObstacleTop(position, radius, ignored) <= feetHeight + TownGroundTolerance;
        }

        /// <summary>Accept exactly one action when idle; all decisions read the pre-turn snapshot.</summary>
        public bool TryTowerAction(Vector2Int step) => CommitTowerTurn(step, null, Vector2Int.zero);

        private readonly List<(MonsterTurnSpriteView View, bool Party, CoreActor DustSource)> _monsterSpriteActions = new();
        private readonly List<(KewneSpriteView View, Vector2Int Direction, int? TargetHeight, bool Party)> _kewneActions = new();

        private void QueueMonsterSpriteAction(GameObject actor, Vector2Int direction, bool casting = false, int? targetHeight = null,
            RetailSfx? sound = null, bool silent = false)
        {
            if (!actor) return;
            if (_planningEarly)
            {   // Drawn and heard once Koh has arrived, not while he is still on his way.
                DeferAction(actor, direction, casting, targetHeight, sound, silent);
                return;
            }
            bool frog = _frogViews.TryGetValue(actor, out var frogForm) && frogForm.Sprite;
            bool copiedForm = _manoevaSprites.TryGetValue(actor, out var copied) && !frog;
            var view = frog ? frogForm.Sprite
                : copiedForm && copied.Sprite ? copied.Sprite
                : actor.GetComponentInChildren<MonsterTurnSpriteView>(); // one hierarchy search per action
            bool cycloneDash = !casting && view is { CycloneView: true };
            if (!silent) PlayRetailSound(sound ?? (casting ? RetailSfx.Spell : cycloneDash ? RetailSfx.CycloneDash : RetailSfx.MonsterAttack), at: actor.transform.position);
            var kewne = !frog && copiedForm && copied.Kewne ? copied.Kewne
                : !frog && !copiedForm ? actor.GetComponent<KewneSpriteView>() : null;
            if ((casting || targetHeight.HasValue) && kewne)
            {
                _kewneActions.Add((kewne, direction, targetHeight, IsPartyFamiliarView(kewne)));
                if (targetHeight.HasValue) kewne.PresentAttack(direction, 0f, targetHeight.Value);
                else kewne.PresentCast(direction, 0f);
                return;
            }
            if (!frog && PresentGuyAction(actor, direction, casting)) return;
            if (!view || !view.enabled) return;
            view.BeginAction(direction, casting);
            var dust = !casting && !frog && ParticlesEnabled && AssetMode.IsReimagined
                ? HeavyStrikeSource(actor) : null;
            _monsterSpriteActions.Add((view, IsPartyFamiliarView(view), dust));
        }

        private CoreActor HeavyStrikeSource(GameObject actor)
        {
            CoreActor source = null;
            if (actor == _familiar) source = _familiarActor;
            else if (actor == _blueCollarAlly?.View) source = _blueCollarAlly.Actor;
            else
            {
                foreach (var creature in _creatures)
                    if (creature.View == actor) { source = creature.Actor; break; }
                if (source == null)
                    foreach (var ally in _thrownEggs)
                        if (ally.View == actor) { source = ally.Actor; break; }
            }
            return source != null && !IsLiftable(source.Species) && !SeedAllowsHandling(source) ? source : null;
        }

        private bool DryStrikeFloor(Vector2Int cell)
        {
            if (IsDeepForestWaterTile(cell) || IsLavaTile(cell) || _rainLava.ContainsKey(cell)) return false;
            var retail = _towerFloorLayout?.Retail;
            if (retail == null) return true;
            if ((uint)cell.x >= retail.SideLength || (uint)cell.y >= retail.SideLength) return false;
            int kind = retail.Kind[retail.Index(cell.x, cell.y)];
            if (kind == 111 && retail.TextureSet == "tiles_t2") return false;
            if (kind > 0 && retail.Geometry != null && kind < retail.Geometry.Count)
                foreach (var face in RetailFacesOf(retail.Geometry, retail.TextureSet, kind, RetailAtlasCombos(retail.TextureSet)))
                    if (face.Animated) return false;
            return true;
        }

        private void PresentHeavyStrikeDust(CoreActor source)
        {
            if (!_fxDust || !ParticlesEnabled || !AssetMode.IsReimagined || _area != Area.Tower ||
                IsSubmerged(source) || !TryActorCell(source, out var cell) || !DryStrikeFloor(cell)) return;
            // FX_Dust emits 0.42–0.45 units below its origin before scaling.
            const float scale = .52f;
            SpawnPooledFx(_fxDust, new Vector3(cell.x, TowerGroundY(cell) + .5f * scale, cell.y),
                TowerAnimationSpeed * 1.3f, scale);
        }

        private void PresentKewneActions(float progress, float familiarProgress = -1f)
        {
            foreach (var (view, direction, targetHeight, party) in _kewneActions)
            {
                if (!view) continue;
                float actionProgress = familiarProgress >= 0f && party ? familiarProgress : progress;
                if (targetHeight.HasValue) view.PresentAttack(direction, actionProgress, targetHeight.Value);
                else view.PresentCast(direction, actionProgress);
            }
            if (progress >= 1f && (familiarProgress < 0f || familiarProgress >= 1f)) _kewneActions.Clear();
        }

        private bool CommitTowerTurn(Vector2Int step, CoreActor pushedActor, Vector2Int pushStep,
            bool familiarCasting = false, Vector2Int? summonCell = null, bool kohAttacks = false)
        {
            if (!CommitTowerTurnPhase(step, pushedActor, pushStep, familiarCasting, summonCell, kohAttacks)) return false;
            PlanMonstersWithKohsStep();
            return true;
        }

        private bool CommitTowerTurnPhase(Vector2Int step, CoreActor pushedActor, Vector2Int pushStep,
            bool familiarCasting = false, Vector2Int? summonCell = null, bool kohAttacks = false, bool continuing = false)
        {
            if (_area != Area.Tower || _turnBusy || (!continuing && LevelUpCelebrationBlocksTurn) ||
                _towerArrivalPlaying || _elevatorAscending || MonsterDenPlaying ||
                !_player || step.x < -1 || step.x > 1 || step.y < -1 || step.y > 1)
                return false;
            bool executeFamiliarCommands = continuing ? _sequentialExecuteCommands : !KohSkipsAction;
            if (!continuing) BeginSequentialTowerTurn(executeFamiliarCommands, familiarCasting, summonCell);
            if (!executeFamiliarCommands)
            {
                step = Vector2Int.zero;
                pushedActor = null;
            }
            else if (step != Vector2Int.zero && pushedActor == null && KohIsConfused)
            {
                var direction = RollTowerDirection(allowDiagonals: true);
                TryTowerFace(direction);
                step = CanTowerStep(_playerCell, direction) ? direction : Vector2Int.zero;
            }
            if (step != Vector2Int.zero && IsHeldByVine(_playerActor))
            {
                if (!KohIsConfused) return false;
                step = Vector2Int.zero;
                pushedActor = null;
            }
            Vector2Int destination = _playerCell + step;
            bool wait = step == Vector2Int.zero;
            bool pushing = pushedActor != null;
            int creatureAtDest = wait ? -1 : CreatureAt(destination);
            bool submergedEnemyAtDest = creatureAtDest >= 0 && IsSubmerged(_creatures[creatureAtDest].Actor);
            if (!wait && (!CanTowerStep(_playerCell, step, _playerActor) || (!pushing && creatureAtDest >= 0 && !submergedEnemyAtDest))) return false;
            if (!wait && _carriedView && destination == _stairCell)
            {
                _message = T("Put down or throw what you are holding before using the elevator.", "Coloque no chão ou arremesse o que está segurando antes de usar o elevador.");
                return false;
            }
            Vector2Int? yieldingDestination = null;
            if (!wait && !pushing)
            {
                var submergedOrFamiliar = submergedEnemyAtDest ? _creatures[creatureAtDest].Actor :
                    _familiar && destination == _familiarCell ? _familiarActor :
                    _blueCollarAlly != null && _blueCollarAlly.View && _blueCollarAlly.Actor.Hp > 0 && destination == _blueCollarAlly.Cell && IsSubmerged(_blueCollarAlly.Actor) ? _blueCollarAlly.Actor :
                    ThrownEggBlocking(destination)?.Actor;
                if (submergedOrFamiliar != null)
                {
                    bool forceSubmergedMove = IsSubmerged(submergedOrFamiliar);
                    if (!forceSubmergedMove && (MonsterExhausted(submergedOrFamiliar) || ItemImmobilized(submergedOrFamiliar) ||
                        IsHeldByVine(submergedOrFamiliar) || IsWithdrawn(submergedOrFamiliar) ||
                        (submergedOrFamiliar == _familiarActor && _landingFamiliar))) return false;
                    pushStep = FindFamiliarYieldStep(destination, step);
                    if (pushStep == Vector2Int.zero) return false;
                    pushedActor = submergedOrFamiliar;
                    yieldingDestination = destination + pushStep;
                }
            }
            // Ordinary walking has no Koh strike/item effect to wait for: plan both collars in
            // this same movement snapshot. Combat, explicit commands and hazardous steps keep death ordering.
            if (!continuing) _partyWalkingTurn = !wait && (!pushing || yieldingDestination.HasValue) &&
                !kohAttacks && !familiarCasting && _pendingFamiliarCommands.Count == 0 &&
                !Combat.HasStatus(_familiarActor, StatusId.CONFUSION) &&
                (_blueCollarAlly == null || !Combat.HasStatus(_blueCollarAlly.Actor, StatusId.CONFUSION)) &&
                TrapAt(destination) is not { IsActive: true };
            if (!continuing) _inspectItemOnArrival = !wait && _interact?.IsPressed() == true;
            if (!continuing && wait && executeFamiliarCommands && !kohAttacks && !familiarCasting && !summonCell.HasValue)
                TriggerKohWaitPulse();
            PrepareTurnGrid();
            ClearTurnIntents();
            _jumpBlue = _jumpRed = false;
            _planningTurn = false;
            _kohMixingThisTurn = false;
            _monsterSpriteActions.Clear();
            ClearSpecialEffectPresentations(cancel: true);
            PresentKewneActions(1f);
            _pendingPlayerDamage = 0;
            _pendingFamiliarDamage = _pendingBlueCollarDamage = 0;
            _pendingMonsterStatuses.Clear();
            _pendingAttackDowns.Clear();
            _creatureDamage.Clear();
            _creatureHits.Clear();
            _huntedThisPhase.Clear();
            _finishingBlows.Clear();
            _turnDamageMessages.Clear();
            _hitElements.Clear();
            _icePushHits.Clear();
            _turnCriticals.Clear();
            _speciesActionMessages = null;
            _pendingSpeciesEffects.Clear();
            _pendingIceBoulders.Clear();
            _pendingSpineWalls.Clear();
            _pendingEnemyThefts.Clear();
            _thiefFollowUps.Clear();
            _runningNyuel = null;
            _thiefMidCells.Clear();
            Vector2Int? reservedPushCell = yieldingDestination ??
                (pushedActor == null ? (Vector2Int?)null : _playerCell + pushStep * 2);
            _pushedEggAlly = pushedActor == null ? null : ThrownEggOf(pushedActor);
            if (FamiliarActionPhase)
                PrepareThrownEggTurn(summonCell ?? reservedPushCell, destination, _pushedEggAlly);
            if (_pushedEggAlly != null)
            {
                SetActorCell(pushedActor, _pushedEggAlly.Cell);
                _pushedEggFrom = _pushedEggAlly.View.transform.position;
                AddIntent(pushedActor, pushStep, CoreTurns.PriorityPlayer);
            }
            foreach (var ally in _thrownEggs)
            {
                if (ally == _pushedEggAlly || !ally.Salamander || !ally.View) continue;
                SetActorCell(ally.Actor, ally.Cell);
                AddIntent(ally.Actor, Vector2Int.zero, CoreTurns.PriorityFamiliar);
            }
            SetActorCell(_playerActor, _playerCell);
            if (_familiar) SetActorCell(_familiarActor, _familiarCell);
            AddIntent(_playerActor, step, CoreTurns.PriorityPlayer);

            // All creatures get their turn, the ones nearest to Koh first so a line can advance together.
            _planningTurn = true;
            _creatureOrder.Clear();
            // Insertion by distance, then list order (a Sort comparison allocated on every phase).
            for (int i = 0; i < _creatures.Count; i++)
            {
                int distance = TileDistance(_creatures[i].Cell, destination), at = i;
                while (at > 0 && TileDistance(_creatures[_creatureOrder[at - 1]].Cell, destination) > distance) at--;
                _creatureOrder.Insert(at, i);
            }
            foreach (int ci in _creatureOrder)
            {
                var cs = _creatures[ci];
                SetActorCell(cs.Actor, cs.Cell);
                if (cs.Actor == pushedActor)
                {
                    AddIntent(cs.Actor, IsSacredTile(cs.Cell + pushStep) ? Vector2Int.zero : pushStep, CoreTurns.PriorityPlayer);
                    continue;
                }
                bool monsterActs = _towerActionPhase == TowerActionPhase.Monsters ||
                    (_towerActionPhase == TowerActionPhase.QuickMonsters && TakesQuickMonsterTurn(cs));
                if (monsterActs && BossRestsThisTurn(cs.Actor)) monsterActs = false;
                // Woken by a blow from Koh or a familiar this turn: it only acts from the next turn on.
                if (monsterActs && _wokenByPartyThisTurn.Contains(cs.Actor)) monsterActs = false;
                if (!monsterActs || cs.Health <= 0 || cs.Actor.Hp == 0)
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                if (_uBoatChasing && cs.Actor == _selfiEncounterMonster)
                {
                    // Selfi's rescue: the U-Boat only chases Koh (never attacks) until she steps in.
                    AddIntent(cs.Actor, PlanUBoatStep(cs.Actor, cs.Cell, destination), CoreTurns.PriorityMonster);
                    continue;
                }
                if (cs.Actor == _landingMonster || cs.Actor.Species == RockSpecies)
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                // Only the confrontation on floor 40 waits for its scene; the second tower's Beldo is a plain monster.
                bool beldo = cs.Actor.Species == (byte)BeldoBossSpecies && !cs.Boss;
                bool skipsAction = (beldo && !_beldoIntroduced) || MonsterExhausted(cs.Actor) ||
                    ItemImmobilized(cs.Actor) || SlowBlocksAction(cs.Actor) || IsWithdrawn(cs.Actor);
                bool soloOpponent = beldo || (_ghoshDuelActive && cs.Actor.Species == (byte)MonsterSpecies.GHOSH);
                // Monstros decidem com base em onde Koh vai ficar neste turno (sua acao ja
                // "aconteceu" do ponto de vista da IA), nao em onde ele estava antes de agir -
                // assim eles reagem a posicao final de Koh, igual a um turno sequencial.
                var kohActedCell = destination;
                bool peaceful = IsPeaceful(cs);
                bool aware = !peaceful && UpdateAwareness(cs.Actor, cs.Cell, kohActedCell) || soloOpponent;
                bool bossSeesParty = !cs.Boss || soloOpponent || (!peaceful && BossSeesParty(cs, kohActedCell));
                if (cs.Boss && !soloOpponent && !bossSeesParty)
                {
                    var bossMind = MindOf(cs.Actor);
                    bossMind.Aware = false;
                    bossMind.RouteExit = null;
                    aware = false;
                }
                ActorRecord chosen = null;
                Vector2Int targetCell = kohActedCell;
                bool hasTarget = bossSeesParty && !peaceful && TryChooseEnemyTarget(cs, kohActedCell, soloOpponent, out chosen, out targetCell);
                // Second tower: another monster may be the target (HuntsMonsters).
                int prey = hasTarget ? CreatureIndexOf(chosen) : -1;
                bool preySeen = prey < 0 || SeesMonsterFight(cs.Cell) || SeesMonsterFight(targetCell);
                bool targetFamiliar = hasTarget && chosen == _familiarActor;
                bool targetBlue = hasTarget && _blueCollarAlly != null && chosen == _blueCollarAlly.Actor;
                var targetEggAlly = hasTarget ? ThrownEggOf(chosen) : null;
                if (targetEggAlly != null && (!targetEggAlly.View || targetEggAlly.Turns <= 0 || targetEggAlly.Actor.Hp <= 0))
                    targetEggAlly = null;
                bool confused = Combat.HasStatus(cs.Actor, StatusId.CONFUSION);
                bool blind = Combat.HasStatus(cs.Actor, StatusId.BLIND);
                bool fleeing = _holyBellTurns > 0 && !cs.Boss;
                bool canAct = !skipsAction && !IsFrog(cs.Actor) && !fleeing && !confused && !blind;
                bool carryingStolenItem = _enemyStolenItems.ContainsKey(cs.Actor);
                // Ordem original: com pouco MP e carne na sala o monstro vai ate ela; depois a
                // cura propria (mesmo confuso); so entao as habilidades de especie e o ataque.
                if (canAct && TryGuyTurn(cs, aware, kohActedCell))
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                bool ableToChoose = !skipsAction && !IsFrog(cs.Actor) && !fleeing && !carryingStolenItem &&
                    !IsSubmerged(cs.Actor);
                if (cs.Boss && _towerActionPhase == TowerActionPhase.Monsters)
                {
                    bool ready = ableToChoose && !confused && !blind;
                    if (cs.Actor == _chargingNyuel)
                    {
                        // MP was paid at wind-up, including when it spent the last two points.
                        if (ItemImmobilized(cs.Actor) || IsFrog(cs.Actor) || confused || blind ||
                            IsSubmerged(cs.Actor) || SlowBlocksAction(cs.Actor))
                            ClearNyuelCharge();
                        AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                        continue;
                    }
                    if (ready && ((MonsterSpecies)cs.Actor.Species switch
                    {
                        MonsterSpecies.NYUEL => (hasTarget && TryPokePoke(cs, chosen, targetCell)) || (hasTarget || aware) &&
                            MarkNyuelCharge(cs, hasTarget ? targetCell : kohActedCell),
                        MonsterSpecies.MANDARA => TryHackAndSlash(cs),
                        MonsterSpecies.DOGURA_CHAOS => TryChaosTurn(cs, hasTarget ? chosen : null, targetCell),
                        MonsterSpecies.PULUNPA => bossSeesParty && (TryBossRoar(cs) || TryCollarJack(cs, kohActedCell) ||
                            hasTarget && TryTailWhip(cs, chosen, targetCell)),
                        MonsterSpecies.MANOEVA => bossSeesParty && TryManoevaSwap(cs),
                        _ => false
                    }))
                    {
                        AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                        continue;
                    }
                }
                if (ableToChoose && !blind && !confused && cs.Boss &&
                    cs.Actor.Species == (byte)MonsterSpecies.IFRIT && TryRainFire(cs, kohActedCell))
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                if (ableToChoose && cs.Boss && cs.Actor.Species == (byte)MonsterSpecies.SNOWMAN &&
                    PlanSnowman(cs, aware && !blind && !confused, kohActedCell))
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                if (ableToChoose && !confused && !soloOpponent && TryPlanMeatWalk(cs.Actor, cs.Cell,
                        EnemyStepTest(cs.Actor, cs.Cell, kohActedCell, summonCell, reservedPushCell), out var meatStep))
                {
                    AddIntent(cs.Actor, meatStep, CoreTurns.PriorityMonster);
                    continue;
                }
                if (ableToChoose && (TryMonsterSelfCure(cs) || !blind && TryMonsterSelfHeal(cs)))
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                if (canAct && !carryingStolenItem && TryViperEggAction(cs, kohActedCell, summonCell ?? reservedPushCell, out var eggStep))
                {
                    AddIntent(cs.Actor, eggStep, CoreTurns.PriorityMonster);
                    continue;
                }
                // A monster that stole an item runs from Koh with its own movement. It holds its ground
                // when there is no better place to go, and only fights if that leaves it cornered.
                bool thiefCornered = false;
                if (carryingStolenItem && !skipsAction && !fleeing && !confused && !blind && !_huntedThisPhase.Contains(cs.Actor))
                {
                    if (TryPlanThiefEscape(cs, kohActedCell, summonCell, out var escape, out var followUp))
                    {
                        AddIntent(cs.Actor, escape, CoreTurns.PriorityMonster);
                        _thiefFollowUps[cs.Actor] = followUp;
                        continue;
                    }
                    thiefCornered = true;
                    // Strike whoever is in reach; Koh first when the nearer party member is not.
                    if (!ThiefIsWithinReach(cs.Cell, targetCell) && ThiefIsWithinReach(cs.Cell, kohActedCell) &&
                        !IsSacredTile(kohActedCell))
                    {
                        targetCell = kohActedCell;
                        targetFamiliar = targetBlue = false;
                    }
                }
                if (TryQueuePicketTheft(cs, kohActedCell, canAct))
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                _speciesHasEngageTarget = hasTarget;
                // Owner rule: when hunting other monsters, Killer, Dragon and Tyrant only use basic attacks to save MP (and Killer does not trigger Atroz/psyched up).
                bool saveMpOnMonster = prey >= 0 &&
                    (MonsterSpecies)cs.Actor.Species is MonsterSpecies.KILLER or MonsterSpecies.DRAGON or MonsterSpecies.TYRANT;
                if (!carryingStolenItem && !saveMpOnMonster && (TryEnemySpeciesAction(cs, canAct, aware, kohActedCell) ||
                    (canAct && TryWildSpeciesAbility(cs, aware, hasTarget ? chosen : null, targetCell, kohActedCell))))
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                if (canAct && hasTarget && !carryingStolenItem && !saveMpOnMonster && TryHiddenSupportSpell(cs, chosen, targetCell))
                {
                    AddIntent(cs.Actor, Vector2Int.zero, CoreTurns.PriorityMonster);
                    continue;
                }
                // A blinded monster only moves.
                bool canAttack = !skipsAction && !IsFrog(cs.Actor) && !IsSubmerged(cs.Actor) &&
                    !fleeing && !blind && !IsSacredTile(targetCell);
                // Troll so ataca de longe com o Bow Gun (arma 15), alinhado (linha, coluna ou
                // diagonal), a ate 10 casas e com a linha livre - select_creature_action_and_target.c,
                // case MONSTER_TROLL (unk_48 == 0xF), sem sorteio. Martelo, espada ou maos vazias
                // atacam somente de perto.
                bool trollRangedAttack = canAttack && aware && !carryingStolenItem && !confused &&
                    HasTrollBowGun(cs.Actor) &&
                    TileDistance(cs.Cell, targetCell) is > 1 and <= 10 && IsAligned(cs.Cell, targetCell) &&
                    FamiliarHasSight(cs.Cell, targetCell, clearShot: true);
                // A thief never starts a fight: only a cornered one attacks, in any of the eight directions.
                // Confuso: golpeia uma direcao sorteada sempre que houver alguem ao lado, ate outro monstro.
                bool attack = confused
                    ? !skipsAction && !IsFrog(cs.Actor) && !IsSubmerged(cs.Actor) && !fleeing && !blind &&
                        !carryingStolenItem && HasAdjacentOther(cs.Actor, cs.Cell, kohActedCell)
                    : canAttack && (carryingStolenItem
                        ? thiefCornered && ThiefIsWithinReach(cs.Cell, targetCell)
                        : (hasTarget && CanStrike(cs.Cell, targetCell)) || trollRangedAttack);
                var (spellPower, spellStatus, spellId) = canAttack && hasTarget && !carryingStolenItem && !confused && !saveMpOnMonster
                    ? PrepareMonsterSpell(cs.Actor, cs.Cell, targetCell) : default;
                bool cast = spellPower > 0 || spellStatus != 0;
                // A thief with nowhere better to go holds its ground (it never walks towards Koh).
                var monsterStep = skipsAction || attack || cast || thiefCornered || _manoevaDisguised.ContainsKey(cs.Actor) ? Vector2Int.zero
                    : fleeing ? HolyBellStep(cs.Cell)
                    : EnemyMoveStep(cs, hasTarget, targetCell, aware, kohActedCell, summonCell, reservedPushCell, confused, blind);
                if (cs.Cell + monsterStep == summonCell) monsterStep = Vector2Int.zero;
                if (!fleeing && !thiefCornered)
                    PlanNyuelSecondStep(cs, monsterStep, hasTarget, targetCell, aware, kohActedCell, summonCell, reservedPushCell, confused, blind);
                AddIntent(cs.Actor, monsterStep, CoreTurns.PriorityMonster);
                if (attack || cast) RevertManoevaDisguise(cs.Actor);
                if (cast)
                {
                    var target = prey >= 0 ? chosen : targetBlue ? _blueCollarAlly.Actor : targetFamiliar ? _familiarActor :
                        targetEggAlly != null ? chosen : _playerActor;
                    if (prey >= 0) _huntedThisPhase.Add(chosen);
                    if (preySeen) QueueMonsterSpriteAction(cs.View, targetCell - cs.Cell, casting: true);
                    bool spinning = spellId == 0;
                    SpendMonsterMp(cs.Actor, spinning ? 256 : NativeSpellCost(spellId));
                    int castElement = CastElement(cs.Actor, spellId);
                    bool reflected = !spinning && ReflectMonsterSpell(target, castElement);
                    if (preySeen)
                        QueueSpellCue(spellId, castElement, cs.Cell, reflected ? cs.Cell : targetCell,
                            reflected ? targetCell : null);
                    if (spellStatus != 0)
                    {
                        _pendingMonsterStatuses.Add((cs.Actor, reflected ? cs.Actor : target, targetCell, spellStatus, reflected, spellId));
                        continue;
                    }
                    int damage = SpellOrImpactDamage(reflected ? cs.Actor : target, spellPower,
                        EffectiveSpellLevel(cs.Actor, cs.Actor.Level), castElement, cs.Actor);
                    if (reflected) QueueCreatureDamage(target, ci, damage, element: castElement);
                    else if (prey >= 0) QueueCreatureDamage(cs.Actor, prey, damage, element: castElement);
                    else
                    {
                        if (ActiveCombatShield(target)?.Subtype == LiveShield) ApplyLiveShield(target, cs.Actor, damage);
                        if (targetBlue) _pendingBlueCollarDamage += damage;
                        else if (targetFamiliar) _pendingFamiliarDamage += damage;
                        else if (targetEggAlly != null)
                        {
                            targetEggAlly.Actor.Hp = StatByte(targetEggAlly.Actor.Hp - damage);
                            if (targetEggAlly.Actor.Hp <= 0) targetEggAlly.Turns = 0;
                        }
                        else _pendingPlayerDamage += damage;
                        RecordTowerHit(cs.Actor, target, damage, needsActiveFamiliar: targetFamiliar && !targetBlue,
                            element: castElement);
                    }
                }
                else if (attack)
                {
                    var direction = confused ? RollTowerDirection(allowDiagonals: true) : targetCell - cs.Cell;
                    string messagesBefore = _speciesActionMessages;
                    var strike = PrepareWildStrike(cs, aware, confused, basicOnly: saveMpOnMonster);
                    if (!confused && !preySeen) _speciesActionMessages = messagesBefore;
                    if (confused || preySeen) QueueMonsterSpriteAction(cs.View, direction, sound: strike.Sound != 0 ? (RetailSfx)strike.Sound : null);
                    if (cs.Actor.Species == (byte)MonsterSpecies.KILLER && strike.Mp == PsychedMp * 256)
                        BeginKillerPresentation(cs.View, direction);
                    SpendMonsterMp(cs.Actor, strike.Mp);
                    if (confused)
                    {
                        targetCell = cs.Cell + direction;
                        if (!CanStrike(cs.Cell, targetCell) || IsSacredTile(targetCell)) continue;
                        targetBlue = _blueCollarAlly != null && _blueCollarAlly.Actor.Hp > 0 && targetCell == _blueCollarAlly.Cell;
                        targetFamiliar = _familiar && targetCell == _familiarCell;
                        if (!targetBlue && !targetFamiliar && targetCell != kohActedCell)
                        {
                            StrikeBystander(cs, targetCell);
                            continue;
                        }
                    }
                    int enemyAttack = cs.Actor.CurrentAttack > 0 ? cs.Actor.CurrentAttack : (_creatureDefinition ? _creatureDefinition.AttackDamage : 2);
                    int damage = Mathf.Max(1, enemyAttack * strike.Num / strike.Den);
                    if (prey >= 0 && !confused)
                    {
                        _huntedThisPhase.Add(chosen);
                        QueueCreatureDamage(cs.Actor, prey,
                            WithItemCombatEffects(cs.Actor, damage, chosen, cs.Cell, targetCell), contact: true);
                        continue;
                    }
                    var target = targetBlue ? _blueCollarAlly.Actor : targetFamiliar ? _familiarActor :
                        targetEggAlly != null ? targetEggAlly.Actor : _playerActor;
                    damage = WithItemCombatEffects(cs.Actor, damage, target, cs.Cell, targetCell);
                    if (targetBlue) _pendingBlueCollarDamage += damage;
                    else if (targetFamiliar) _pendingFamiliarDamage += damage;
                    else if (targetEggAlly != null)
                    {
                        targetEggAlly.Actor.Hp = StatByte(targetEggAlly.Actor.Hp - damage);
                        if (targetEggAlly.Actor.Hp <= 0) targetEggAlly.Turns = 0;
                    }
                    else _pendingPlayerDamage += damage;
                    RecordTowerHit(cs.Actor, target, damage, needsActiveFamiliar: targetFamiliar && !targetBlue);
                    if (TileDistance(cs.Cell, targetCell) == 1)
                    {
                        QueueKrakenShock(cs.Actor, target, damage);
                        QueueViperAttackDown(cs.Actor, target, damage);
                    }
                    QueueNyuelStatus(cs.Actor, target, targetCell, StatusId.POISON, damage);
                    // Weadog drena MP no mesmo golpe que causa dano normal (nao substitui o dano,
                    // diferente de Zu e Blume).
                    if (cs.Actor.Species == (byte)MonsterSpecies.WEADOG && RollSpawnRange(4) == 0)
                        _pendingMonsterStatuses.Add((cs.Actor, target, targetCell, StatusId.MP_DRAIN, false, 0));
                }
            }
            _redFamiliarFormationTarget = _blueFamiliarFormationTarget = null;
            if (_towerActionPhase == TowerActionPhase.Koh && kohAttacks && executeFamiliarCommands)
                _sequentialMixCaster = CastFamiliarMixForAttack();
            var mixCaster = _sequentialMixCaster;
            if (_familiar && pushedActor == _familiarActor)
                AddIntent(_familiarActor, pushStep, CoreTurns.PriorityPlayer);
            else if (_familiar && (!FamiliarActionPhase || _familiarHealth <= 0))
                AddIntent(_familiarActor, Vector2Int.zero, CoreTurns.PriorityFamiliar);
            else if (_familiar && familiarCasting)
            {
                AddIntent(_familiarActor, Vector2Int.zero, CoreTurns.PriorityFamiliar);
                QueueMonsterSpriteAction(_familiar, _towerFacing, casting: true);
            }
            else if (_familiar)
            {
                Vector2Int? blueOrderDestination = executeFamiliarCommands && _blueCollarAlly?.View &&
                    _pendingFamiliarCommands.TryGetValue(_blueCollarAlly.Actor, out var manual) &&
                    manual.Order == ManualOrder.Move ? _blueCollarAlly.Cell + manual.Direction : null;
                var (familiarStep, target) = mixCaster == _familiarActor ? (Vector2Int.zero, -1) :
                    PlanFamiliarTurn(_familiarActor, _familiar, _familiarCell,
                        destination, summonCell ?? reservedPushCell, blueOrderDestination, executeFamiliarCommands);
                AddIntent(_familiarActor, familiarStep, CoreTurns.PriorityFamiliar);
                if (target >= 0)
                {
                    var targetCell = _creatures[target].Cell;
                    var direction = targetCell - _familiarCell;
                    QueueMonsterSpriteAction(_familiar, direction,
                        targetHeight: TowerTileHeight(targetCell) - TowerTileHeight(_familiarCell));
                    SpendMonsterMp(_familiarActor, 256);
                    QueueCreatureDamage(_familiarActor, target, WithItemCombatEffects(_familiarActor, FamiliarWeaponDamage(),
                        _creatures[target].Actor, _familiarCell, targetCell), contact: TileDistance(_familiarCell, targetCell) == 1);
                    RevertManoevaDisguise(_familiarActor);
                }
            }

            if (_blueCollarAlly?.View)
            {
                var blue = _blueCollarAlly;
                _blueFamiliarFrom = blue.View.transform.position;
                if (!FamiliarActionPhase || blue.Actor.Hp == 0)
                {
                    SetActorCell(blue.Actor, blue.Cell);
                    if (blue != _pushedEggAlly) AddIntent(blue.Actor, Vector2Int.zero, CoreTurns.PriorityFamiliar);
                }
                else if (blue != _pushedEggAlly)
                {
                    SetActorCell(blue.Actor, blue.Cell);
                    Vector2Int? redDestination = null;
                    if (_familiar)
                    {
                        var redIntent = _turnIntentIndex.TryGetValue(_familiarActor, out int red) ? _turnIntents[red] : default;
                        redDestination = _familiarCell + new Vector2Int(redIntent.DeltaX, redIntent.DeltaY);
                    }
                    var (blueStep, target) = mixCaster == blue.Actor ? (Vector2Int.zero, -1) :
                        PlanFamiliarTurn(blue.Actor, blue.View, blue.Cell, destination,
                            summonCell ?? reservedPushCell, redDestination, executeFamiliarCommands);
                    AddIntent(blue.Actor, blueStep, CoreTurns.PriorityFamiliar);
                    if (target >= 0)
                    {
                        var targetCell = _creatures[target].Cell;
                        QueueMonsterSpriteAction(blue.View, targetCell - blue.Cell,
                            targetHeight: TowerTileHeight(targetCell) - TowerTileHeight(blue.Cell));
                        SpendMonsterMp(blue.Actor, 256);
                        QueueCreatureDamage(blue.Actor, target, WithItemCombatEffects(blue.Actor, blue.Actor.CurrentAttack,
                            _creatures[target].Actor, blue.Cell, targetCell), contact: TileDistance(blue.Cell, targetCell) == 1);
                        RevertManoevaDisguise(blue.Actor);
                    }
                }
            }

            _playerFrom = _player.transform.position;
            _familiarFrom = _familiar ? _familiar.transform.position : Vector3.zero;
            AbsorbTrail();
            _creatureFroms.Clear();
            _creatureFromCells.Clear();
            foreach (var cs in _creatures)
            {
                _creatureFroms[cs.Actor] = cs.View ? cs.View.transform.position : CellPosition(cs.Cell);
                _creatureFromCells[cs.Actor] = cs.Cell;
            }
            bool quietStep = (!executeFamiliarCommands || _pendingFamiliarCommands.Count == 0) &&
                !wait && !pushing && !_carriedView && !FloorTwoEventBlocksQuickStep(destination) &&
                !HasNearbyPartyMonster(destination);
            Vector2Int runFrom = _playerCell;
            bool runStep = RunRequested && !wait && !pushing && !_carriedView &&
                (!executeFamiliarCommands || _pendingFamiliarCommands.Count == 0) &&
                TowerClearForRunning(runFrom, destination);
            bool delayFamiliarCommand = false; // The actor groups already have separate phases.
            ResolveActorTurn();
            if (!continuing) _towerActionTurnNumber++;
            ApplyFastMovement(pushedActor, summonCell, pushing, executeFamiliarCommands);
            if (executeFamiliarCommands && FamiliarActionPhase)
            { _pendingFamiliarCommands.Clear(); _pendingFamiliarSpells.Clear(); }
            foreach (var intent in _turnIntents)
                if (intent.Actor != _playerActor && intent.Actor != pushedActor &&
                    intent.Action == CoreAction.Move && _doubleMpCost.ContainsKey(intent.Actor))
                    SpendMonsterMp(intent.Actor, 256);
            _playerCell = new Vector2Int(_playerActor.TileX, _playerActor.TileY);
            if (FinalTowerActionPhase) TickUBoatArming();
            if (!continuing && HopsBetweenTowerBlocks(_playerFrom, _playerCell)) PlayRetailSound(RetailSfx.Jump, at: CellPosition(_playerCell));
            if (!continuing) _quickTowerStep = quietStep && _playerCell == destination;
            if (_pushedEggAlly != null)
                _pushedEggAlly.Cell = new Vector2Int(pushedActor.TileX, pushedActor.TileY);
            if (_blueCollarAlly?.View)
            {
                var blue = _blueCollarAlly;
                var next = new Vector2Int(blue.Actor.TileX, blue.Actor.TileY);
                if (blue.Cell != next) RevertManoevaDisguise(blue.Actor);
                blue.Cell = next;
            }
            for (int ci = 0; ci < _creatures.Count; ci++)
            {
                var cs = _creatures[ci];
                cs.Cell = new Vector2Int(cs.Actor.TileX, cs.Actor.TileY);
                _creatures[ci] = cs;
            }
            if (_familiar)
            {
                var next = new Vector2Int(_familiarActor.TileX, _familiarActor.TileY);
                if (_familiarCell != next) RevertManoevaDisguise(_familiarActor);
                _familiarCell = next;
            }
            if (_chargingNyuel != null && !TryActorCell(_chargingNyuel, out _)) ClearNyuelCharge();
            if (_towerActionPhase == TowerActionPhase.Monsters) RunNyuelCharge();
            if (_jumpBlue) _jumpBlue = JumpSnowman(_snowBlue);
            if (_jumpRed) _jumpRed = JumpSnowman(_snowRed);
            _familiarActsAfterKoh = delayFamiliarCommand;
            _turnElapsed = 0f;
            _turnCarry = 0f;
            _turnBusy = true;
            _turnHopState = -1;
            Animate(_playerAnimation, _playerFrom != CellPosition(_playerCell));
            for (int ci = 0; ci < _creatures.Count; ci++)
                Animate(_creatures[ci].Animation, CreatureTurnOrigin(_creatures[ci]) != CellPosition(_creatures[ci].Cell));
            Animate(_familiarAnimation, _familiar && _familiarFrom != CellPosition(_familiarCell));
            if (!continuing) _towerRunningStep = runStep && _playerCell == destination && TowerClearForRunning(runFrom, destination);
            if (!continuing) _nearWalkStep = _partyWalkingTurn && !_quickTowerStep && !_towerRunningStep && !_carriedView &&
                _playerCell == destination && !SequentialPhaseHasEffects();
            if (_quickTowerStep || _towerRunningStep || (_nearWalkStep && !continuing)) PresentTurnLocomotion(0f);
            return true;
        }

        private const sbyte ChaosTurns = 16;

        private (int Power, sbyte Status, int Spell) PrepareMonsterSpell(CoreActor actor, Vector2Int from, Vector2Int target)
        {
            if ((IsTroll(actor) && !InSecondTower && !SpellsAwakened(actor.Species)) || MonsterExhausted(actor) || !WildSpellGate(actor, from)) return default;
            // Hidden spells stay sealed until fusion, except in the second tower.
            int spell = WildSpell(actor);
            if (spell <= 0 || spell >= WildSpellRange.Length || WildSpellEffect[spell] >= 0x12) return default;
            int power = DirectSpellPower(spell);
            sbyte status = DirectSpellStatus(spell);
            if (power == 0 && status == 0) return default;
            int distance = TileDistance(from, target);
            if (distance < 1 || distance > WildSpellRange[spell] ||
                Mathf.Abs(TowerTileHeight(from) - TowerTileHeight(target)) >= 64) return default;
            if (TryActorAt(target, actor, out var victim) &&
                Combat.HasStatus(victim, (sbyte)WildSpellEffect[spell])) return default;
            if (WildSpellKind[spell] == 1)
            {
                if (!IsAligned(from, target)) return default;
                var delta = target - from;
                var step = new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y));
                for (int i = 0; i < distance; i++)
                {
                    if (!HasTowerPassage(from, step)) return default;
                    from += step;
                    if (from != target && BellCellOccupied(from)) return default;
                }
            }
            return (power, status, spell);
        }

        // SLUS_006.14 RAM0x8006DE24/file0x41624: DefEntry trailing effect/kind/range bytes.
        private static readonly byte[] WildSpellEffect = { 0, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 5, 5, 5, 18, 19, 20, 21, 22, 23, 31, 31, 31, 30, 30, 30, 30, 30, 30, 2, 2, 3, 4, 4, 4, 1, 1, 1, 17, 17, 17, 17, 17, 17, 31, 31, 31, 31, 31, 31 };
        private static readonly byte[] WildSpellKind = { 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 3, 3, 3, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 3, 3, 3, 3, 3 };
        private static readonly byte[] WildSpellRange = { 0, 4, 4, 4, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 8, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 3, 16, 16, 16, 16, 16, 16, 16, 16, 16 };

        private bool HasTrollBowGun(CoreActor actor) =>
            IsTroll(actor) && CombatGear(actor, false) is { } weapon && IsTrollWeapon(weapon) &&
            weapon.Subtype == TowerEncounterTable.TrollBowGun;

        private int FindFamiliarBowGunTarget(CoreActor actor, Vector2Int origin)
        {
            if (!HasTrollBowGun(actor)) return -1;
            const int range = 10;
            int closest = range + 1;
            int target = -1;
            foreach (var direction in BellSteps)
            {
                var from = origin;
                for (int distance = 1; distance < closest; distance++)
                {
                    if (!HasTowerPassage(from, direction)) break;
                    from += direction;
                    if (from == _playerCell || (_familiar && actor != _familiarActor && from == _familiarCell) ||
                        AnyThrownEggViewAt(from)) break;
                    int enemy = CreatureAt(from);
                    if (enemy < 0) continue;
                    closest = distance;
                    target = enemy;
                    break;
                }
            }
            return target;
        }

        private static int MovementSpeedTurns(CoreActor actor)
        {
            if (actor == null) return 0;
            for (int i = 0; i < 4; i++)
                if (actor.StatusId(i) == StatusId.SPEED) return actor.StatusValue(i);
            // Picket's innate 'Quick' trait (Haste - takes two actions per turn): always hasted
            // when no explicit Speed status (e.g. a Slow trap) overrides it above.
            if (actor.Species == (byte)MonsterSpecies.PICKET || HasTalent(actor, QuickTalent)) return 2;
            return 0;
        }

        private static bool SlowBlocksAction(CoreActor actor)
        {
            int turns = MovementSpeedTurns(actor);
            return turns < 0 && (turns & 1) == 0;
        }

        private void ApplyFastMovement(CoreActor pushedActor, Vector2Int? summonCell, bool pushing, bool executeFamiliarCommands)
        {
            // Extend a successful move by one tile without starting a second combat turn.
            foreach (var intent in _turnIntents)
            {
                var actor = intent.Actor;
                if (intent.Action != CoreAction.Move || actor == pushedActor ||
                    (MovementSpeedTurns(actor) <= 0 && !WalksTwoTiles(actor)) ||
                    (executeFamiliarCommands && _pendingFamiliarCommands.ContainsKey(actor)) ||
                    (pushing && actor == _playerActor) ||
                    // Hasted monsters get a full second decision (QuickMonsters phase) instead of a free tile;
                    // only an escaping thief keeps its planned two-tile run.
                    (intent.Priority == CoreTurns.PriorityMonster && !_thiefFollowUps.ContainsKey(actor)) ||
                    (_holyBellTurns > 0 && intent.Priority == CoreTurns.PriorityMonster)) continue;
                var from = new Vector2Int(actor.TileX, actor.TileY);
                var original = actor == _playerActor ? _playerCell : actor == _familiarActor ? _familiarCell :
                    actor == _blueCollarAlly?.Actor ? _blueCollarAlly.Cell :
                    CreatureCellOf(actor);
                var step = new Vector2Int(intent.DeltaX, intent.DeltaY);
                if (from != original + step || from == _stairCell || TrapAt(from) is { IsActive: true }) continue;
                // An escaping thief takes its planned second tile (it may turn), or none at all.
                bool turned = false;
                if (_thiefFollowUps.TryGetValue(actor, out var followUp))
                {
                    if (followUp == Vector2Int.zero) continue;
                    turned = followUp != step;
                    step = followUp;
                }
                if (actor == _playerActor && (_itemMarkers.ContainsKey(from) || (_hasLoot && from == _lootCell) ||
                    InTowerTutorial || (_visitorStage == VisitorStage.Waiting && _visitorTriggerCells.Contains(from)))) continue;
                var next = from + step;
                if (intent.Priority == CoreTurns.PriorityFamiliar)
                {
                    if (IsRevealedActiveTrap(next)) continue;
                    if (KeepsClearOfEnemies(actor) && StepsIntoEnemy(next)) continue;
                    var plannedPosition = actor == _familiarActor ? _redFamiliarFormationTarget : _blueFamiliarFormationTarget;
                    var koh = new Vector2Int(_playerActor.TileX, _playerActor.TileY);
                    if (plannedPosition is { } preferred &&
                        (from == preferred || (next != preferred && FamiliarPositionScore(next, koh, preferred)
                            .CompareTo(FamiliarPositionScore(from, koh, preferred)) >= 0))) continue;
                }
                if (!CanTowerStep(from, step, actor) || !CanClimbTowerHeight(original, next, actor) || next == summonCell ||
                    (actor != _playerActor && (next == _stairCell ||
                    IsSacredTile(next)))) continue;
                if (AnyIntentActorAt(next) || AnyThrownEggViewAt(next)) continue;
                SetActorCell(actor, next);
                if (turned) _thiefMidCells[actor] = from;
            }
        }

        private bool CanTowerStep(Vector2Int from, Vector2Int step, ActorRecord actor = null)
        {
            if (!HasTowerPassage(from, step) || !CanClimbTowerHeight(from, from + step, actor)) return false;
            if (step.x == 0 || step.y == 0) return true;
            var horizontal = new Vector2Int(step.x, 0);
            var vertical = new Vector2Int(0, step.y);
            // Side cells are clearance checks, not destinations. Height changes,
            // residents and empty terrain beside a diagonal do not block its landing.
            return !IsDiagonalSideWall(from + horizontal, from) && !IsDiagonalSideWall(from + vertical, from) &&
                !CrossesClosedTowerDoor(from, horizontal) && !CrossesClosedTowerDoor(from, vertical) &&
                !CrossesClosedTowerDoor(from + horizontal, vertical) && !CrossesClosedTowerDoor(from + vertical, horizontal);
        }

        private bool IsDiagonalSideWall(Vector2Int cell, Vector2Int from)
        {
            if (!InsideMap(cell)) return true;
            // The generated collision grid labels every unwalkable retail tile
            // as Wall, including void and raised obstacles. Use the actual wall
            // tile for corner clearance while keeping the landing check intact.
            if (UsesManagedTowerLayout && _towerFloorLayout?.Retail is { } retail)
                return retail.BlocksDiagonal(cell.x, cell.y, TowerTileHeight(from));
            return UsesManagedTowerLayout && _towerFloorLayout?.Dungeon != null
                ? _towerFloorLayout.Dungeon.Grid[cell.y, cell.x] == CoreDungeon.TileType.Wall
                : _walls.Contains(cell);
        }

        private int ActorClimbLimit(ActorRecord actor) =>
            actor != null && HasSharedTalent(actor, LowFlightTalent)
                ? TowerFloorManager.TerrainBlockHeight * LowFlightSteps
                : TowerFloorManager.TerrainBlockHeight;

        private bool CanClimbTowerHeight(Vector2Int from, Vector2Int destination, ActorRecord actor = null) =>
            TowerTileHeight(destination) - TowerTileHeight(from) <= ActorClimbLimit(actor);

        private bool HasTowerPassage(Vector2Int from, Vector2Int step)
        {
            Vector2Int destination = from + step;
            return InsideMap(destination) && !_walls.Contains(destination) && !_npcCells.Contains(destination) &&
                !CrossesClosedTowerDoor(from, step);
        }

        private Vector2Int FindFamiliarYieldStep(Vector2Int from, Vector2Int approach)
        {
            bool IsOpen(Vector2Int step)
            {
                var cell = from + step;
                return CanTowerStep(from, step) && cell != _stairCell && CreatureAt(cell) < 0 &&
                    (!_familiar || cell != _familiarCell) &&
                    ThrownEggBlocking(cell) == null &&
                    !IsRevealedActiveTrap(cell);
            }

            var side = new Vector2Int(-approach.y, approach.x);
            if (IsOpen(side)) return side;
            if (IsOpen(-side)) return -side;
            return IsOpen(approach) ? approach : Vector2Int.zero;
        }

        private void PrepareTurnGrid()
        {
            if (UsesManagedTowerLayout && _towerFloorLayout != null && _towerFloorLayout.IsGenerated)
            {
                _turnGrid = _towerFloorLayout.Dungeon;
                return;
            }
            if (_turnGrid == null) _turnGrid = new CoreDungeon(seed: 0, floorNumber: 1);
            for (int y = 0; y < MapSize; y++)
                for (int x = 0; x < MapSize; x++)
                {
                    var cell = new Vector2Int(x, y);
                    _turnGrid.Grid[y, x] = InsideMap(cell) && !_walls.Contains(cell) && !_npcCells.Contains(cell)
                        ? CoreDungeon.TileType.Floor : CoreDungeon.TileType.Wall;
                }
        }
        private void AddIntent(CoreActor actor, Vector2Int step, int priority)
        {
            if ((priority == CoreTurns.PriorityMonster && _huntedThisPhase.Contains(actor)) || IsHeldByVine(actor)) step = Vector2Int.zero;
            if (actor != null && _turnIntentIndex.TryAdd(actor, _turnIntents.Count)) MoveClaim(actor, step);
            _turnIntents.Add(new CoreTurns.Intent { Actor = actor, Action = step == Vector2Int.zero ? CoreAction.Wait : CoreAction.Move,
                DeltaX = step.x, DeltaY = step.y, Priority = priority });
        }
        private static void SetActorCell(CoreActor actor, Vector2Int cell)
        {
            actor.TileX = (sbyte)cell.x; actor.TileY = (sbyte)cell.y;
        }
        private static int Distance(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        private Vector2Int RollTowerDirection(bool allowDiagonals)
        {
            int count = allowDiagonals ? 8 : 4;
            int direction = _towerRun?.Rng != null ? RollSpawnRange(count) : Random.Range(0, count);
            var (x, y) = DirStep.Step(allowDiagonals ? direction : direction * 2);
            return new Vector2Int(x, y);
        }

        private Vector2Int RandomTowerStep(Vector2Int from, bool avoidSacredTiles = false)
        {
            var step = RollTowerDirection(allowDiagonals: true);
            return CanTowerStep(from, step) && (!avoidSacredTiles || !IsSacredTile(from + step)) ? step : Vector2Int.zero;
        }

        /// <summary>All views share this one clock; no actor runs its own turn coroutine.</summary>
        private bool ShouldDelayFamiliarTurn(bool executeCommands, CoreActor pushedActor, bool familiarCasting) =>
            executeCommands && !familiarCasting && !_kohMixingThisTurn &&
            ((_familiar && pushedActor != _familiarActor && _pendingFamiliarCommands.ContainsKey(_familiarActor)) ||
             (_blueCollarAlly?.View && _blueCollarAlly.Actor != pushedActor &&
              _pendingFamiliarCommands.ContainsKey(_blueCollarAlly.Actor)));

        private bool HopsBetweenTowerBlocks(Vector3 from, Vector2Int cell) =>
            EnteredTowerCell(from, cell) && Mathf.Abs(CellPosition(cell).y - from.y) > 0.01f;

        // A hit can spawn a Manoeva after the movement snapshot was captured.
        // New actors remain on their spawn tile; existing actors retain their own origin
        // even if another creature is removed or the list is reordered.
        private Vector3 CreatureTurnOrigin(CreatureState creature) =>
            _creatureFroms.TryGetValue(creature.Actor, out var origin)
                ? origin : CellPosition(creature.Cell);

        private static float SmoothMonsterStepProgress(float progress)
        {
            float t = Mathf.Clamp01(progress);
            // Blend rather than full SmoothStep: soften tile starts/stops without
            // making a short monster phase look like a pause followed by a rush.
            return Mathf.Lerp(t, t * t * (3f - 2f * t), .35f);
        }

        private Vector3 TowerStepPosition(Vector3 from, Vector2Int cell, float progress)
        {
            var position = Vector3.Lerp(from, CellPosition(cell), progress);
            if (HopsBetweenTowerBlocks(from, cell))
                position.y += HopArc * (4f * progress * (1f - progress));
            return position;
        }

        private const float HopArc = 0.28f;

        /// <summary>Height of the hop arc in a position produced by <see cref="TowerStepPosition"/>.</summary>
        private float TowerHopHeight(Vector3 from, Vector2Int cell, Vector3 position)
        {
            if (!HopsBetweenTowerBlocks(from, cell)) return 0f;
            var to = CellPosition(cell);
            var path = new Vector2(to.x - from.x, to.z - from.z);
            float progress = Mathf.Clamp01(Vector2.Dot(new Vector2(position.x - from.x, position.z - from.z), path) /
                Mathf.Max(0.0001f, path.sqrMagnitude));
            return Mathf.Clamp(position.y - Mathf.Lerp(from.y, to.y, progress), 0f, HopArc);
        }

        // Positions and destinations are fixed for the whole presentation of a phase, so the
        // hop test runs once instead of for every actor on every frame.
        private int _turnHopState = -1;
        private bool TurnHasHop()
        {
            if (_turnHopState < 0) _turnHopState = AnyHopThisTurn() ? 1 : 0;
            return _turnHopState == 1;
        }

        private bool AnyHopThisTurn()
        {
            bool hopsBetweenBlocks = HopsBetweenTowerBlocks(_playerFrom, _playerCell);
            for (int ci = 0; ci < _creatures.Count; ci++)
                if (_creatures[ci].View && CreatureEntered(_creatures[ci])) // not a view still catching up
                    hopsBetweenBlocks |= HopsBetweenTowerBlocks(CreatureTurnOrigin(_creatures[ci]), _creatures[ci].Cell);
            if (_familiar) hopsBetweenBlocks |= HopsBetweenTowerBlocks(_familiarFrom, _familiarCell);
            if (_blueCollarAlly?.View)
                hopsBetweenBlocks |= HopsBetweenTowerBlocks(_blueFamiliarFrom, _blueCollarAlly.Cell);
            if (_pushedEggAlly?.View && _pushedEggAlly != _blueCollarAlly)
                hopsBetweenBlocks |= HopsBetweenTowerBlocks(_pushedEggFrom, _pushedEggAlly.Cell);
            return hopsBetweenBlocks;
        }

        public void TickTurnPresentation(float deltaTime)
        {
            if (!_turnBusy || _area != Area.Tower || deltaTime < 0f || float.IsNaN(deltaTime)) return;
            if (deltaTime == float.MaxValue) _finishSequentialImmediately = true;
            if (_sapphireMotion != null)
            {
                TickSapphireMotion(deltaTime);
                return;
            }
            if (_oleemTarget != null)
            {
                if (AdvanceOleem(deltaTime)) FinishItemPresentation(deltaTime);
                return;
            }
            if (_sandEquipment != null)
            {
                if (AdvanceSand(deltaTime)) FinishItemPresentation(deltaTime);
                return;
            }
            if (_bellCrystals.Count > 0)
            {
                if (AdvanceBellCrystals(deltaTime)) FinishItemPresentation(deltaTime);
                return;
            }
            if (_spellPresentationStarted)
            {
                if (TickSpellPresentation(deltaTime)) ResolveTowerTurnEffects();
                return;
            }
            _turnElapsed += deltaTime;
            bool walkedTogether = false;
            if (_walkingTogether && !AdvanceWalkTogether(ref deltaTime, out walkedTogether)) return;
            bool trail = _trailMonsters;
            _trailMonsters = false; // this tick may go on into the next phase
            // Monsters that act after Koh's step near them keep the full turn length.
            bool nearStep = _nearWalkStep && (_towerActionPhase == TowerActionPhase.Koh || walkedTogether);
            bool explorationStep = _towerRunningStep || _quickTowerStep || nearStep;
            float duration = _towerRunningStep ? _turnDuration * RunStepFactor :
                _quickTowerStep ? _turnDuration * QuietStepFactor : nearStep ? _turnDuration * NearStepFactor : _turnDuration;
            // Only full-length turns are stretched for a block hop; stretching exploration steps made
            // the pace change with the terrain (and with hops by monsters far off screen).
            if (!explorationStep && TurnHasHop()) duration = Mathf.Max(duration, 0.22f);
            // Three sequential groups previously each consumed a full turn animation.
            // Koh keeps his pace; follow-up groups use half the presentation time.
            if (_towerActionPhase != TowerActionPhase.Koh && !walkedTogether) duration *= 0.5f;
            if (_jumpBlue || _jumpRed) duration = Mathf.Max(duration, .36f);
            if (_pendingEnemyThefts.Count > 0) duration = Mathf.Max(duration, TheftDashSeconds);
            if (_failedLiftTurn && _towerActionPhase == TowerActionPhase.Koh) duration = Mathf.Max(duration, .28f);
            duration = Mathf.Max(duration, _specialPresentationDuration);
            float t = Mathf.Clamp01(_turnElapsed / Mathf.Max(0.02f, duration));
            if (_failedLiftTurn && _kohSprite) _kohSprite.PresentLiftAttempt(t);
            float familiarT = FamiliarPresentationProgress(_turnElapsed, duration);
            if (_player)
            {
                _player.transform.position = TowerStepPosition(_playerFrom, _playerCell, t);
            }
            for (int ci = 0; ci < _creatures.Count && !trail; ci++)
                if (_creatures[ci].View) _creatures[ci].View.transform.position = CreaturePresentationPosition(_creatures[ci], t);
            if (_familiar) _familiar.transform.position = TowerStepPosition(_familiarFrom, _familiarCell, _familiarActsAfterKoh && FamiliarActsAtPlayerPriority() ? t : familiarT);
            if (_blueCollarAlly?.View)
                _blueCollarAlly.View.transform.position = TowerStepPosition(_blueFamiliarFrom, _blueCollarAlly.Cell, _blueCollarAlly == _pushedEggAlly ? t : familiarT);
            if (_pushedEggAlly?.View && _pushedEggAlly != _blueCollarAlly)
                _pushedEggAlly.View.transform.position = TowerStepPosition(_pushedEggFrom, _pushedEggAlly.Cell, t);
            PresentTurnLocomotion(t, familiarT, monsters: !trail);
            for (int vi = 0; vi < _monsterSpriteActions.Count; vi++)
            {
                var (view, party, dustSource) = _monsterSpriteActions[vi];
                if (!view) continue;
                float progress = party ? familiarT : t;
                if (view.CastingHdDragon)
                    foreach (var cue in _spellCues)
                        if (cue.BreathCaster == view) { progress *= .5f; break; }
                view.PresentAction(progress);
                if (dustSource != null && progress >= 1f)
                {
                    // A delayed familiar may keep the phase alive after the attack has finished.
                    _monsterSpriteActions[vi] = (view, party, null);
                    if (view.StrikeVisible) PresentHeavyStrikeDust(dustSource);
                }
            }
            PresentKewneActions(t, familiarT);
            PresentSpecialEffects(t);
            if (_kohAttacking && _kohSprite) _kohSprite.PresentAttack(_towerFacing, t);
            if (_towerPushing && _kohSprite)
                _kohSprite.PresentPush(_towerPushDirection, t < 1f ? HeldPushPose : 0f);
            if (t >= 1f)
            {
                _towerPushing = false;
            }
            if (_plantToCut is Vector2Int plant && t >= 0.5f) ResolvePlantCut(plant);
            if (t >= 1f) _kohAttacking = false;
            float releaseProgress = ThrowInFlight
                ? Mathf.Clamp01(_turnElapsed / ThrowFlightDuration(_releaseFrom, _releaseTo))
                : t;
            PresentCarry(releaseProgress);
            if (t < 1f || familiarT < 1f || releaseProgress < 1f) return;
            if (trail) BeginTrail(); else EndTrail();
            if (_failedLiftTurn) ClearLiftAttempt();
            float stepLength = _familiarActsAfterKoh ? duration * 2f : duration;
            _turnCarry = explorationStep ? Mathf.Clamp(_turnElapsed - stepLength, 0f,
                Mathf.Min(deltaTime, _turnDuration * RunStepFactor * 0.5f)) : 0f;
            _messageBeforeSpellResolution = _message;
            if (FinalTowerActionPhase)
            {
                TickStatusResistances(); // before the statuses: one ending now still gives its ten full turns
                if (_doubleMpCost.ContainsKey(_playerActor)) SpendMonsterMp(_playerActor, 256);
                TickItemStatuses(_playerActor);
                if (_familiar) TickItemStatuses(_familiarActor);
                else if (_carriedFamiliar) TickItemStatuses(_familiarActor, carried: true);
                for (int i = 0; i < _creatures.Count; i++) TickItemStatuses(_creatures[i].Actor);
                if (_carriedMonster.Actor != null) TickItemStatuses(_carriedMonster.Actor, carried: true);
                if (!_familiar) TickMovementSpeed(_familiarActor);
                if (_carriedMonster.Actor != null) TickMovementSpeed(_carriedMonster.Actor);
                foreach (var reserve in _bagFamiliars) TickMovementSpeed(reserve.Actor);
                foreach (var ally in _thrownEggs) TickItemStatuses(ally.Actor);
                if (_reflectionTurns > 0) _reflectionTurns--;
                TickMonsterMirrors();
                if (_holyBellTurns > 0) _holyBellTurns--;
                TickIceBlocks();
                TickSacredTiles();
            }
            ResolveItemCommand();
            Animate(_playerAnimation, false); Animate(_familiarAnimation, false);
            foreach (var cs in _creatures) Animate(cs.Animation, false);
            if (_oleemTarget == null && _sandEquipment == null && _bellCrystals.Count == 0) FinishItemPresentation(deltaTime);
        }

        private void FinishItemPresentation(float deltaTime)
        {
            if (FinalTowerActionPhase) QueueRainFireCues();
            if (_spellCues.Count > 0)
            {
                _spellPresentationStarted = true;
                PlayRetailSound(RetailSfx.Spell);
                if (!TickSpellPresentation(deltaTime == float.MaxValue ? deltaTime : 0f)) return;
            }
            ResolveTowerTurnEffects();
        }

        private void ResolveTowerTurnEffects()
        {
            _turnBusy = false;
            string messageBeforeResolution = _messageBeforeSpellResolution;
            _messageBeforeSpellResolution = null;
            // Apply this phase's effects before planning the next actor group.
            if (_pendingUseItem && _runInventory != null && _runInventory.RemoveItem(_pendingUseItem))
            {
                int hp = _health, maxHp = _playerActor.MaxHp;
                if (_pendingUseItem == _potionItem)
                {
                    PlayRetailSound(RetailSfx.Eat);
                    ApplyMedicinalHerb(_playerActor);
                }
                else AdjustItemHealth(_playerActor, _pendingUseItem.Value);
                ShowItemRecovery(_playerActor, _health - hp, 0);
                if (_playerActor.MaxHp > maxHp)
                {
                    PlayRetailSound(RetailSfx.AttributeIncrease);
                    AppendItemAttributeGain(HeroName, T("maximum HP", "vida máxima"), _playerActor.MaxHp - maxHp);
                }
            }
            _pendingUseItem = null;
            ResolveEnemyThefts();
            ResolveIceBoulders();
            ResolveSpineWalls();
            if (FinalTowerActionPhase) ResolveRainFire();
            ResolveSetDamageRedirect();
            int kohBefore = _health, redBefore = _familiarHealth, blueBefore = _blueCollarAlly?.Actor.Hp ?? 0;
            if (!_testInvulnerable && _pendingPlayerDamage > 0)
            {
                _health -= _pendingPlayerDamage;
                _kohStruck = true;
                CloseMinimap();
            }
            if (_familiar && _pendingFamiliarDamage > 0)
            {
                if (_area == Area.Tower)
                    _familiarHealth -= _pendingFamiliarDamage;
                else
                    _familiarHealth = FamiliarMaxHealth;
            }
            _pendingFamiliarDamage = 0;
            if (_blueCollarAlly != null)
                _blueCollarAlly.Actor.Hp = StatByte(_blueCollarAlly.Actor.Hp - _pendingBlueCollarDamage);
            _pendingBlueCollarDamage = 0;
            if (_familiar) _familiarActor.Hp = StatByte(_familiarHealth);
            // Apply every committed hit before removing dead entries, so indices
            // still refer to the same pre-turn creature snapshot.
            for (int i = 0; i < _creatures.Count; i++)
            {
                var cs = _creatures[i];
                int remaining = cs.Health;
                if (remaining > 0 && _creatureDamage.ForTarget(i) >= remaining)
                {
                    foreach (var hit in _creatureHits)
                    {
                        if (hit.TargetIndex != i) continue;
                        remaining -= hit.Damage;
                        if (remaining > 0) continue;
                        _finishingBlows[cs.Actor] = (hit.Attacker, hit.Wand);
                        // One attacker can hit twice. Only the blow that crossed zero gets the kill.
                        var recorded = _turnDamageMessages[hit.Message];
                        recorded.lethal = true;
                        _turnDamageMessages[hit.Message] = recorded;
                        break;
                    }
                }
                cs.Health -= _creatureDamage.ForTarget(i);
                cs.Actor.Hp = StatByte(cs.Health);
                _creatures[i] = cs;
            }
            foreach (var hit in _creatureHits)
                if (hit.Wand != 0) ResolveWandHit(hit.Wand, _creatures[hit.TargetIndex].Actor);
            bool lostGhoshDuel = _ghoshDuelActive && _health <= 0;
            bool kewneRescue = CanKewneRescueKoh();
            if (kewneRescue || lostGhoshDuel) _health = 1;
            _playerActor.Hp = StatByte(_health);
            _towerRun?.SetHealth(_health);
            ResolveMonsterWakeUps();
            foreach (var (caster, target, cell, status, reflected, spell) in _pendingMonsterStatuses)
                if (spell > 0) ApplyDirectSpellStatus(caster, target, cell, spell, caster.Level, spread: !reflected);
                else if (target.Hp > 0 && !IsSubmerged(target))
                {
                    if (IsNyuelBoss(caster)) ApplyNyuelStatus(target, status);
                    else Status(target, status, 8);
                }
            _pendingMonsterStatuses.Clear();
            ResolveViperAttackDowns();
            if (_health > 0 && EnteredTowerCell(_playerFrom, _playerCell))
                TriggerTrapFor(_playerCell, _playerActor);
            if (_familiar && _familiarHealth > 0 && EnteredTowerCell(_familiarFrom, _familiarCell))
                TriggerTrapFor(_familiarCell, _familiarActor);
            ApplyLavaHazardToPlayer();
            ApplySapphireIceSlideToPlayer();
            if (_sapphireMotion != null)
            {
                _turnBusy = true;
                _sapphireResume = (kohBefore, redBefore, blueBefore, lostGhoshDuel, kewneRescue, messageBeforeResolution);
                TickSapphireMotion(_turnCarry);
                _turnCarry = 0f;
                return;
            }
            FinishTowerTurnEffects(kohBefore, redBefore, blueBefore, lostGhoshDuel, kewneRescue, messageBeforeResolution);
        }

        private void FinishTowerTurnEffects(int kohBefore, int redBefore, int blueBefore,
            bool lostGhoshDuel, bool kewneRescue, string messageBeforeResolution)
        {
            if (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0 && EnteredTowerCell(_blueFamiliarFrom, _blueCollarAlly.Cell))
                TriggerTrapFor(_blueCollarAlly.Cell, _blueCollarAlly.Actor);
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (creature.Health <= 0 || !CreatureEntered(creature)) continue;
                TriggerTrapFor(creature.Cell, creature.Actor, enemy: true);
                creature.Actor.Hp = StatByte(_creatures[i].Health);
            }
            if (_pushedEggAlly != null && _pushedEggAlly != _blueCollarAlly && EnteredTowerCell(_pushedEggFrom, _pushedEggAlly.Cell))
            {
                TriggerTrapFor(_pushedEggAlly.Cell, _pushedEggAlly.Actor);
                if (_pushedEggAlly.Actor.Hp == 0) _pushedEggAlly.Turns = 0;
            }
            _pushedEggAlly = null;
            _pendingPlayerDamage = 0;
            _creatureDamage.Clear();
            if (FinalTowerActionPhase) ResolvePoisonDamage();
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                ResolveGarudaBossRetreats(ref creature);
                _creatures[i] = creature;
            }
            UpdateGuyKneelPose();
            string damage = TakeTowerDamageMessages(kohBefore, redBefore, blueBefore);
            string defeats = null;
            bool defeatedBeldo = false;
            for (int ci = _creatures.Count - 1; ci >= 0; ci--)
            {
                var creature = _creatures[ci];
                if (KeepBeldoForFinale(ci))
                {
                    defeatedBeldo = true;
                    _beldoBeaten = creature.Actor;
                    continue;
                }
                bool duelOpponent = _ghoshDuelActive && creature.Actor.Species == (byte)MonsterSpecies.GHOSH;
                if (creature.Health > 0 && !(duelOpponent && lostGhoshDuel)) continue;
                if (duelOpponent)
                    FinishGhoshDuel(creature, !lostGhoshDuel);
                else if (!_revertedActors.Remove(creature.Actor))
                {
                    _finishingBlows.TryGetValue(creature.Actor, out var finisher);
                    bool unseen = !SeesMonsterFight(creature.Cell) && IsUnseenMonsterFight(finisher.Actor, creature.Actor);
                    // update_actor_defeat_removal: 0x806 for Ifrit/Manoeva, 0x805 otherwise;
                    // Baloon's own defeat callback plays its pop (0x807).
                    if (!unseen) PlayRetailSound(MonsterDefeatPresenter.IsBaloon(creature.Actor.Species) ? RetailSfx.BaloonPop :
                        MonsterDefeatPresenter.UsesAlternateCue(creature.Actor.Species) ? RetailSfx.MonsterDefeatAlt :
                        RetailSfx.MonsterDefeat, at: CellPosition(creature.Cell));
                    if (creature.CarriesWaterMedal) DropWaterMedal(creature.Cell);
                    if (creature.GoldenPicket && creature.Actor.Species == (byte)MonsterSpecies.PICKET)
                    {
                        string goldenDrop = DropGoldenPicketReward(creature);
                        if (!unseen) defeats = JoinTowerMessages(defeats, goldenDrop);
                    }
                    DropEnemyStolenItem(creature.Actor, creature.Cell);
                    // Viper carregando um ovo (TryViperGrabEgg): cai de volta no chao ao ser derrotada.
                    DropViperCarriedEgg(creature.Actor, creature.Cell);
                    string defeat = DescribeDefeatAndGrantExperience(creature.Actor, finisher.Actor);
                    if (!unseen) defeats = JoinTowerMessages(defeats, defeat);
                    if (creature.Boss && RecordBossDefeat() is { } unsealed)
                        defeats = JoinTowerMessages(defeats, unsealed);
                    if (finisher.Wand == MoneyWand)
                        defeats = JoinTowerMessages(defeats, DropMoneyWandCoins(creature));
                }
                if (creature.Actor == _chargingNyuel) ClearNyuelCharge();
                _bossCopies.Remove(creature.Actor);
                if (creature.Actor == _oleemRemoved) RemoveGenerated(creature.View);
                else if (!KeepGuyForFarewell(creature)) RetireTowerHitView(creature.View);
                _creatures.RemoveAt(ci);
            }
            _oleemRemoved = null;
            if (_familiar && _familiarHealth <= 0)
            {
                RetireTowerHitView(_familiar);
                _familiar = null;
                _familiarDefeated = true;
                _message = T("Your familiar cannot fight and returns to the bag.", "Seu familiar não pode lutar e volta para a bolsa.");
            }
            ResolveSelfiRescue();
            ResolveSpeciesObstacles();
            if (FinalTowerActionPhase) TickVineHolds();
            damage = JoinTowerMessages(damage, _speciesActionMessages);
            if (FinalTowerActionPhase)
            {
                TickTowerVitals();
                RestoreExpiredTrapTerrain();
                ExpireTrapReversal();
            }
            if (kewneRescue || defeatedBeldo)
            {
                StartBeldoEnding(kewneRescue);
                CoreTurns.BeginTurn();
                return;
            }
            if (_health <= 0 || _returnWithCrystal)
            {
                if (_health <= 0)
                {
                    StartCoroutine(PlayKohCollapse());
                    PublishTowerTurnReport(damage, defeats, messageBeforeResolution);
                }
                else
                {
                    _returnWithCrystal = false;
                    PublishTowerTurnReport(damage, defeats, messageBeforeResolution);
                    // The return magic animation ends with the trip to town.
                    StartReturnMagic();
                }
                return;
            }
            if (FinalTowerActionPhase)
            {
                var familiarAction = _finishFamiliarAction;
                _finishFamiliarAction = null;
                familiarAction?.Invoke();
                CompleteEggWarming();
            }
            CompleteThrownEggTurn();
            // Let this whole turn (including deferred familiar/item completion) finish
            // before a charged second-tower crystal takes Koh home.
            if (FinalTowerActionPhase)
            {
                TickWindCrystalCharge();
                if (_returnWithCrystal)
                {
                    _returnWithCrystal = false;
                    PublishTowerTurnReport(damage, defeats, messageBeforeResolution);
                    StartReturnMagic();
                    return;
                }
            }
            if (!FinalTowerActionPhase)
            {
                PublishTowerTurnReport(damage, defeats, messageBeforeResolution);
                AdvanceSequentialTowerTurn();
                return;
            }
            if (_fusionPlaying)
            {
                TickTowerReinforcements();
                PublishTowerTurnReport(damage, defeats, messageBeforeResolution);
                ShowTowerQuakeWarning();
                CoreTurns.BeginTurn();
                return;
            }
            if (_trapGoUp)
            {
                StartCoroutine(PlayGoUpTransition());
                CoreTurns.BeginTurn();
                return;
            }
            if (_trapGoDown)
            {
                StartCoroutine(PlayGoDownTransition());
                CoreTurns.BeginTurn();
                return;
            }
            if (TryStartFloorCollapse())
            {
                CoreTurns.BeginTurn();
                return;
            }
            int completedFloor = _floor;
            CompleteTowerCell();
            if (_area == Area.Tower)
            {
                if (_floor == completedFloor)
                {
                    TickTowerReinforcements();
                    PublishTowerTurnReport(damage, defeats, messageBeforeResolution);
                    ShowTowerQuakeWarning();
                    TryStartMonsterDen();
                }
                CoreTurns.BeginTurn();
            }
        }

        private void QueuePlayerWeaponHit(int targetIndex, Vector2Int targetCell)
        {
            var weapon = CombatGear(_playerActor, false);
            byte wand = weapon?.Kind == ItemSystem.Kind.Wand ? weapon.Subtype : (byte)0;
            var target = _creatures[targetIndex].Actor;
            int damage = WithItemCombatEffects(_playerActor, PlayerWeaponDamage(), target, _playerCell, targetCell);
            QueueCreatureDamage(_playerActor, targetIndex, damage, wand, contact: TileDistance(_playerCell, targetCell) == 1);
        }

        private void QueueCreatureDamage(CoreActor attacker, int targetIndex, int damage, byte wand = 0, int? element = null,
            bool contact = false, bool shock = false)
        {
            var target = _creatures[targetIndex].Actor;
            damage = ChaosBarrier(CapBossDamage(damage, target), target);
            _creatureDamage.Add(targetIndex, damage);
            if (damage > 0) _creatureHits.Add((attacker, targetIndex, damage, wand, _turnDamageMessages.Count));
            RecordTowerHit(attacker, target, damage, element: element, shock: shock);
            if (!contact) return;
            QueueKrakenShock(attacker, target, damage);
            QueueViperAttackDown(attacker, target, damage);
        }

        // Retail prepare_quarter_damage_return shifts the negative HP delta by two bits.
        private void QueueKrakenShock(CoreActor attacker, CoreActor defender, int damage)
        {
            // Earth Shield (retail shield subtype 10) grounds Kraken's
            // electrical contact retaliation; it does not negate Burning Skin.
            if (defender.Species == (byte)MonsterSpecies.KRAKEN && ActiveCombatShield(attacker)?.Subtype == 10)
            {
                if (damage > 0) GuardFeedback(attacker, true);
                return;
            }
            bool burningSkin = defender == _playerActor && KohHasSet(EquipmentSet.BurningSkin);
            if (damage <= 0 || (defender.Species != (byte)MonsterSpecies.KRAKEN && !burningSkin) || BlocksDamage(attacker) ||
                (attacker == _playerActor && !IsFrog(attacker) && CombatGear(attacker, false)?.Kind == ItemSystem.Kind.Wand))
                return;

            int returned = 1 + (damage - 1) / 4;
            int enemy = CreatureIndexOf(attacker);
            if (enemy >= 0)
            {
                QueueCreatureDamage(defender, enemy, returned, shock: true);
                return;
            }

            if (attacker == _playerActor) _pendingPlayerDamage += returned;
            else if (attacker == _familiarActor) _pendingFamiliarDamage += returned;
            else if (attacker == _blueCollarAlly?.Actor) _pendingBlueCollarDamage += returned;
            else if (ThrownEggOf(attacker) is { } ally) ally.Actor.Hp = StatByte(ally.Actor.Hp - returned);
            else return;
            RecordTowerHit(defender, attacker, returned, shock: true);
        }

        private string TowerCombatName(CoreActor actor)
        {
            if (actor == _playerActor) return HeroName;
            if (actor.Species == (byte)BeldoBossSpecies) return IsBoss(actor) ? T("Beldo's Ghost", "Fantasma de Beldo") : "Beldo";
            if (IsVine(actor)) return T("Vine", "Vinha");
            if (IsGuy(actor)) return "Guy";
            if (actor.Species == RockSpecies) return T("Rock", "Pedra");
            if (actor == _familiarActor && _familiarDefinition) return FamiliarDisplayName;
            if (_blueCollarFamiliar?.Actor == actor) return _blueCollarFamiliar.Name;
            string species = actor.Species == (byte)AzureDreams.Core.MonsterSpecies.DOGURA_CHAOS ? "Dogura Chaos" : FindEggSpecies(actor.Species)?.name ?? ((AzureDreams.Core.MonsterSpecies)actor.Species).ToString();
            return IsBoss(actor) ? T($"Boss {species}", $"Chefe {species}") : species;
        }

        // Red damage number for the tower message log/dialogue box (white by default,
        // see TowerGameController.cs's lazy GUIStyle init). Styles there have richText
        // enabled, so this renders instead of showing the raw tag.
        private static string DamageLogSpan(int damage) => $"<color=#FF5454>{damage}</color>";

        private void RecordTowerHit(CoreActor attacker, CoreActor target, int damage, bool needsActiveFamiliar = false,
            int? element = null, bool shock = false)
        {
            _hitElements.Remove((attacker, target), out var feedback);
            if (damage <= 0) return;
            if (target == _playerActor) Haptics.Pulse(damage * 4 >= Mathf.Max(1, target.MaxHp) ? 60 : 30);
            string source = TowerCombatName(attacker);
            string name = TowerCombatName(target);
            string amount = DamageLogSpan(damage);
            bool critical = !shock && _turnCriticals.Remove((attacker, target));
            // Original NTSC-U combat text (DUNGEON.BIN 0xFAC8C table; D_800E0D92 0xFB632, D_800E0DD0 0xFB670 " received ",
            // D_800E0DDD 0xFB67D " suffered " on critical, D_800E0DEA 0xFB68A " damage."; decomp change.c).
            string line = shock
                ? T($"{name} took {amount} damage from {source}'s shock.", $"{name} sofreu {amount} de dano do choque de {source}.")
                : critical
                    ? T($"{source}'s attack: {name} suffered {amount} damage.", $"Ataque de {source}: {name} sofreu {amount} de dano.")
                    : T($"{source}'s attack: {name} received {amount} damage.", $"Ataque de {source}: {name} recebeu {amount} de dano.");
            _turnDamageMessages.Add((target, line, needsActiveFamiliar, !shock, attacker,
                feedback.elements != 0 ? feedback.elements : element ?? (GearElement(CombatGear(attacker, false)) is var weaponElement && weaponElement != 0
                    ? weaponElement : UnitElement(attacker)), damage, shock, critical, false, shock ? 0 : feedback.affinity));
        }

        private void RecordTowerHazard(CoreActor target, int damage, string sourceEn, string sourcePt)
        {
            if (damage <= 0) return;
            string name = TowerCombatName(target);
            _turnDamageMessages.Add((target, T($"{name} took {DamageLogSpan(damage)} damage from {sourceEn}.",
                $"{name} sofreu {DamageLogSpan(damage)} de dano por {sourcePt}."), false, false, null, 0, damage, false, false, false, 0));
        }

        private void ResolveMonsterWakeUps()
        {
            if (_towerRun?.Rng is not { } rng) return;
            // Resolve after the committed actions, before any new sleep from a trap.
            foreach (var hit in _turnDamageMessages)
                if (hit.isAttack && (hit.target != _playerActor || !_testInvulnerable) && (!hit.needsActiveFamiliar || _familiar) &&
                    TryWakeMonsterFromAttack(hit.target, rng) && hit.source != null && CreatureIndexOf(hit.source) < 0)
                    _wokenByPartyThisTurn.Add(hit.target); // owner rule: no action until the next turn
        }

        private string TakeTowerDamageMessages(int kohHp, int redHp, int blueHp)
        {
            string report = TakeTowerEvasionMessages();
            int message = -1;
            foreach (var hit in _turnDamageMessages)
            {
                message++;
                if (hit.target == _playerActor && _testInvulnerable) continue;
                if (hit.needsActiveFamiliar && !_familiar) continue;
                if (IsUnseenMonsterFight(hit.source, hit.target)) continue;
                bool critical = hit.critical;
                bool lethal;
                if (hit.target == _playerActor) lethal = CrossedZero(ref kohHp, hit.damage);
                else if (hit.target == _familiarActor) lethal = CrossedZero(ref redHp, hit.damage);
                else if (hit.target == _blueCollarAlly?.Actor) lethal = CrossedZero(ref blueHp, hit.damage);
                else lethal = hit.lethal || (critical && hit.target.Hp == 0 && ThrownEggOf(hit.target) != null);
                if (critical) report = JoinTowerMessages(report, PresentTowerCritical(hit.target, hit.source));
                // A unit that dies is presented at once: its view is retired right after this.
                if (hit.target.Hp > 0 && _icePushHits.TryGetValue(message, out float pushSeconds))
                    StartCoroutine(PresentHitAfterPush(hit.target, hit.source, hit.element, hit.damage, pushSeconds, hit.affinity));
                else
                {
                    if (hit.isAttack) PlayRetailSound(RetailSfx.Hit, at: TowerActorPosition(hit.target));
                    PresentTowerHit(hit.target, hit.source, hit.element, hit.damage, hit.shock, critical, hit.affinity);
                }
                string line = hit.line;
                if (critical && lethal && hit.target.Hp == 0)
                {
                    if (AssetMode.IsReimagined && _criticalFlashesEnabled && !IsSubmerged(hit.target) &&
                        TowerActorPosition(hit.target) is Vector3 defeatedAt)
                        AddDetail(defeatedAt + Vector3.up * .35f, Detail.Finisher,
                            new Color(1f,.58f,.08f), .5f);
                    string attacker = TowerCombatName(hit.source), victim = TowerCombatName(hit.target);
                    line = T($"{attacker} whacked {victim}.", $"{attacker} acabou com {victim}.");
                }
                report = JoinTowerMessages(report, line);
            }
            _turnDamageMessages.Clear();
            _hitElements.Clear();
            _icePushHits.Clear();
            _turnCriticals.Clear();
            return report;
        }

        private static bool CrossedZero(ref int hp, int amount)
        {
            bool lethal = hp > 0 && amount >= hp;
            hp -= amount;
            return lethal;
        }

        private GameObject TowerActorView(CoreActor actor)
        {
            if (actor == _playerActor) return _player;
            if (actor == _familiarActor) return _familiar;
            if (actor == _blueCollarAlly?.Actor) return _blueCollarAlly.View;
            int enemy = CreatureIndexOf(actor);
            return enemy >= 0 ? _creatures[enemy].View : ThrownEggOf(actor)?.View;
        }

        // Where the actor's sounds come from; null (centred) when it has no view.
        private Vector3? TowerActorPosition(CoreActor actor)
        {
            var view = TowerActorView(actor);
            return view ? view.transform.position : null;
        }

        private void PresentTowerHit(CoreActor target, CoreActor source, int element, int damage, bool shock, bool critical = false, int affinity = 0)
        {
            var view = TowerActorView(target);
            if (!view || IsSubmerged(target)) return;

            ShowDamageNumber(view, damage, critical, affinity);
            var away = source == null ? Vector3.zero :
                new Vector3(target.TileX - source.TileX, 0f, target.TileY - source.TileY);
            HitJuice(view, damage, target.MaxHp, !critical || _criticalFlashesEnabled, away);
            if (critical) CriticalJuice(view, away);
            if (!view.TryGetComponent<ActorLocomotionView>(out var locomotion))
                locomotion = ConfigureLocomotion(view);
            locomotion.PresentHit(away, shock, critical);
            if (critical && target == _playerActor) ShakeCamera(.21f, .3f, allowClassic: true);
            var center = view.transform.position + Vector3.up * 0.3f;
            if (shock)
            {
                PlayRetailSound(RetailSfx.KrakenShock, at: center);
                SpawnFx(AssetMode.Load<GameObject>("FX/FX_Lightning"), center);
            }
            else
            {
                PresentImpactBurst(center, element);
                if (source != null) ImpactDetails(target, center, element, affinity);
            }
        }

        private void RetireTowerHitView(GameObject view)
        {
            if (view && view.TryGetComponent<SpineVineView>(out var vine))
            {
                float duration = vine.BeginBreak();
                DisableColliders(view);
                StartCoroutine(RemoveAfterVineBreak(view, duration));
                return;
            }
            var monster = view ? view.GetComponentInChildren<MonsterTurnSpriteView>() : null;
            float defeatDuration = monster ? MonsterDefeatPresenter.Begin(monster, monster.DefeatSpecies, monster.Facing) : 0f;
            if (defeatDuration > 0f)
            {
                DisableColliders(view);
                StartCoroutine(RemoveAfterDefeat(view, defeatDuration));
                return;
            }
            if (!view || !view.TryGetComponent<ActorLocomotionView>(out var locomotion) || locomotion.HitProgress >= 1f)
            {
                RemoveGenerated(view);
                return;
            }
            DisableColliders(view);
            StartCoroutine(RemoveAfterFlinch(view));
        }

        private System.Collections.IEnumerator RemoveAfterFlinch(GameObject view)
        {
            yield return FlinchRemovalWait;
            if (view) RemoveGenerated(view);
        }

        private System.Collections.IEnumerator RemoveAfterVineBreak(GameObject view, float duration)
        {
            yield return WaitSeconds(duration);
            if (view) RemoveGenerated(view);
        }

        private System.Collections.IEnumerator RemoveAfterDefeat(GameObject view, float duration)
        {
            yield return WaitSeconds(duration);
            if (view) RemoveGenerated(view);
        }

        private void PublishTowerTurnReport(string damage, string defeats, string previousMessage)
        {
            string report = JoinTowerMessages(damage, defeats);
            if (report == null) return;
            _message = JoinTowerMessages(report, _message != previousMessage ? _message : null);
            if (damage != null)
            {
                _combatMessageLines = 1;
                foreach (char character in _message)
                    if (character == '\n') _combatMessageLines++;
            }
        }

        private static string JoinTowerMessages(string first, string second) =>
            string.IsNullOrEmpty(first) ? second : string.IsNullOrEmpty(second) ? first : first + "\n" + second;

        // Floor 2 used to forbid quiet (fast, chained) steps entirely, which made every step pay the full
        // turn length plus a gap. Only the visitor event itself needs plain steps: while it waits for the
        // player to reach a trigger cell, or while it plays out.
        private bool FloorTwoEventBlocksQuickStep(Vector2Int destination)
        {
            if (_floor != 2) return false;
            if (_visitorStage == VisitorStage.Finished) return false;
            if (_visitorStage != VisitorStage.Waiting) return true;
            foreach (var cell in _visitorTriggerCells)
                if (TileDistance(cell, destination) <= 1) return true;
            return false;
        }

        private void CompleteTowerCell()
        {
            if (_autoPicking && _hasLoot && _playerCell == _lootCell)
            {
                _towerRun.AddLoot(10 + _floor * 2);
                _runLoot = _towerRun.RunLoot;
                _hasLoot = false;
                if (_salvageMarker) RemoveGenerated(_salvageMarker);
                _salvageMarker = null;
                if (_runInventory != null && _runInventory.HasSpace() && _random.NextDouble() < 0.5)
                {
                    if (_potionItem == null) _potionItem = CreatePotionDefinition();
                    if (_runInventory == null) _runInventory = new Inventory();
                    _runInventory.AddItem(_potionItem, 1);
                }
                _message = T("You found tower salvage. Return safely to town to keep it.", "Você achou tesouros da torre. Volte em segurança para guardá-los.");
            }
            if (_autoPicking && _demoItemsConvertedToGold && _towerItemTraps == null && _itemMarkers.ContainsKey(_playerCell))
            {
                CreditCoinPickup(ItemSystem.ConvertToGold(null));
                ConsumeFloorMarker(_itemMarkers, _playerCell);
            }
            CheckGroundItemOnArrival();
            if (InTowerTutorial) CheckTutorialSpot();
            if (_playerCell == _stairCell && CanUseFloorElevator && !_elevatorDeclined && !_carriedView && !ItemImmobilized(_playerActor))
                OpenFloorElevatorMenu();
            else if (_playerCell == _stairCell && !CanUseFloorElevator && InSecondTower && AtSecondTowerTop)
                ShowNoMoreFloors();
            else if (OnSecondTowerElevator && !ItemImmobilized(_playerActor))
                TrySecondTowerElevator(fromInteract: false);
            if (_playerCell != _stairCell && _playerCell != SecondTowerElevatorCell) _elevatorDeclined = false;
            if (_playerCell != SecondTowerElevatorCell) _ascendToSecondTower = false;
        }
        private static void Animate(PsxSpriteRenderer renderer, bool moving)
        {
            if (!renderer) return;
            if (moving) renderer.Play(); else renderer.Stop();
        }
        private void CancelTurn()
        {
            _sapphireMotion = null;
            _sapphireResume = default;
            ClearOleem();
            ClearSand();
            ClearBellPresentation();
            ClearSpecialEffectPresentations(cancel: true);
            _pendingSpeciesEffects.Clear();
            ClearTowerActionBuffer();
            ClearLiftAttempt();
            _towerActionPhase = TowerActionPhase.Koh;
            _quickMonsterPhasePending = false;
            _sequentialMixCaster = null;
            _finishSequentialImmediately = false;
            _partyWalkingTurn = false;
            if (_playerLocomotion) _playerLocomotion.Present(Vector3.zero, 0f, false);
            foreach (var cs in _creatures) if (cs.Locomotion) cs.Locomotion.Present(Vector3.zero, 0f, false);
            if (_familiarLocomotion) _familiarLocomotion.Present(Vector3.zero, 0f, false);
            _kohAttacking = false;
            _plantToCut = null;
            _turnBusy = false; _turnElapsed = 0f;
            _quickTowerStep = false;
            _towerRunningStep = false;
            ClearWalkTogether();
            _turnCarry = 0f;
            _familiarActsAfterKoh = false;
            ClearSpellPresentation();
            _messageBeforeSpellResolution = null;
            _pendingUseItem = null;
            _pendingMonsterStatuses.Clear();
            _pendingAttackDowns.Clear();
            _pendingPoison.Clear();
            _pendingDrain.Clear();
            _towerFacing = Vector2Int.up;
            _pendingPlayerDamage = _pendingFamiliarDamage = 0;
            _creatureDamage.Clear();
            _creatureHits.Clear();
            _finishingBlows.Clear();
            _turnDamageMessages.Clear();
            _hitElements.Clear();
            _turnCriticals.Clear();
            ClearTurnIntents();
            _jumpBlue = _jumpRed = false;
            _kohMixingThisTurn = false; _townWasMoving = false;
            _monsterSpriteActions.Clear();
            PresentKewneActions(1f);
            _townWasRunningOnGround = false;
            _playerAnimation = _familiarAnimation = null;
            _playerLocomotion = _familiarLocomotion = null;
            _kohSprite = null;
            _townWalkCycle = 0f;
        }
        private void ConfigurePlayerView()
        {
            _playerLocomotion = ConfigureLocomotion(_player);
            _kohSprite = _player ? _player.GetComponent<KohSpriteView>() : null;
            if (_kohSprite)
            {
                bool inTown = _area == Area.Town;
                // Interiors use a closer camera for tighter room framing, which makes every
                // sprite read larger on screen via perspective - this used to be compensated
                // away here by shrinking Koh's own scale (InteriorCameraDistance/_townCameraDistance,
                // about 0.74x), but no other town resident (TownCharacterSpriteView and friends)
                // applies that compensation, so Koh ended up looking noticeably smaller than
                // every NPC standing next to him indoors. The retail game never corrected for
                // camera-distance perspective changes either (same finding as the tower pitch
                // stretch fix above), so Koh now stays at his authored size everywhere, same as
                // every other character.
                _kohSprite.ConfigurePresentation(_gameCamera, inTown, 1f, GameplayCameraPitch);
                _kohSprite.SetFacing(_area == Area.Tower ? (Vector2)_towerFacing : _townFacing);
            }
            for (int ci = 0; ci < _creatures.Count; ci++)
            {
                var cs = _creatures[ci];
                cs.Locomotion = ConfigureLocomotion(cs.View);
                if (cs.View) cs.Animation = cs.View.GetComponentInChildren<PsxSpriteRenderer>();
                _creatures[ci] = cs;
            }
            _familiarLocomotion = ConfigureLocomotion(_familiar);
            if (_player) _playerAnimation = _player.GetComponentInChildren<PsxSpriteRenderer>();
            if (_familiar) _familiarAnimation = _familiar.GetComponentInChildren<PsxSpriteRenderer>();
            Animate(_playerAnimation, false); Animate(_familiarAnimation, false);
            foreach (var cs in _creatures) Animate(cs.Animation, false);
        }

        private static ActorLocomotionView ConfigureLocomotion(GameObject actor)
        {
            if (!actor) return null;
            if (!actor.TryGetComponent<ActorLocomotionView>(out var view))
                view = actor.AddComponent<ActorLocomotionView>();
            view.Present(Vector3.zero, 0f, false);
            return view;
        }

        private GameObject _blueViewCached;
        private ActorLocomotionView _blueLocomotionCached;
        private KewneSpriteView _blueKewneCached;

        private void PresentTurnLocomotion(float progress, float familiarProgress = -1f, bool monsters = true)
        {
            if (familiarProgress < 0f) familiarProgress = progress;
            Vector3 playerDelta = CellPosition(_playerCell) - _playerFrom;
            Vector3 familiarDelta = CellPosition(_familiarCell) - _familiarFrom;
            bool playerMoving = progress < 1f && playerDelta.sqrMagnitude > 0.000001f;
            if (_playerLocomotion) _playerLocomotion.Present(playerDelta, progress, playerMoving, _towerRunningStep);
            if (_player && _frogViews.TryGetValue(_player, out var form) && form.Sprite)
                form.Sprite.PresentMovement(playerDelta, progress, playerMoving, _towerRunningStep);
            for (int ci = 0; ci < _creatures.Count && monsters; ci++)
            {
                Vector3 creatureDelta = CreaturePresentationDelta(_creatures[ci], progress);
                if (_creatures[ci].Locomotion) _creatures[ci].Locomotion.Present(creatureDelta, progress, progress < 1f && creatureDelta.sqrMagnitude > 0.000001f);
            }
            float redProgress = FamiliarActsAtPlayerPriority() ? progress : familiarProgress;
            if (_familiarLocomotion) _familiarLocomotion.PresentPartyStep(familiarDelta, redProgress, redProgress > 0f && redProgress < 1f && familiarDelta.sqrMagnitude > 0.000001f);
            if (_blueCollarAlly?.View)
            {
                Vector3 delta = CellPosition(_blueCollarAlly.Cell) - _blueFamiliarFrom;
                var step = Vector2Int.RoundToInt(new Vector2(delta.x, delta.z));
                float blueProgress = _blueCollarAlly == _pushedEggAlly ? progress : familiarProgress;
                bool moving = blueProgress > 0f && blueProgress < 1f && step != Vector2Int.zero;
                var view = _blueCollarAlly.View;
                if (_blueViewCached != view || !_blueLocomotionCached)
                {
                    // Looked up once per blue view instead of on every presentation frame.
                    _blueViewCached = view;
                    _blueLocomotionCached = view.GetComponent<ActorLocomotionView>();
                    _blueKewneCached = view.GetComponent<KewneSpriteView>();
                }
                if (_blueLocomotionCached) _blueLocomotionCached.PresentPartyStep(delta, blueProgress, moving);
                if (moving && _blueKewneCached) _blueKewneCached.Face(step);
            }
        }
    }
}
