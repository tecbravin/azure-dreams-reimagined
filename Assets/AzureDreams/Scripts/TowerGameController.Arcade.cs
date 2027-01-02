using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string ArcadeMoleRoom = "Interior_09_arcade_1";
        private const string ArcadeBattingRoom = "Interior_2a_arcade_2";
        private enum ArcadePhase { Closed, Countdown, Playing, Results }
        private ArcadePhase _arcadePhase;
        private readonly List<GameObject> _arcadeViews = new();
        private readonly ArcadeMole[] _arcadeMoles = new ArcadeMole[4];
        private readonly ArcadeInk[] _arcadeInk = new ArcadeInk[30];
        private readonly ArcadeCreatureView[] _arcadeTakopoos = new ArcadeCreatureView[3];
        private readonly int[] _arcadeReturns = new int[3];
        private static readonly Vector2[] ArcadeHoles = { new(10.5f, 9.5f), new(9.5f, 12.5f), new(15.5f, 12.5f), new(14.5f, 9.5f) };
        private Vector3 _arcadeReturnPosition;
        private Vector2 _arcadeReturnFacing;
        private float _arcadeClock, _arcadeSpawnTimer, _arcadeSwing = 1f, _arcadeLane;
        private int _arcadeSpawned, _arcadeScore, _arcadeMisses, _arcadeMenuChoice, _arcadePattern;
        private bool _arcadeNewRecord;
        private bool _arcadeSwingHit;
        private bool _arcadeCancelReleasePending;
        private Material _arcadeInkMaterial;
        private bool InArcade => _interior && _interior.interiorId is ArcadeMoleRoom or ArcadeBattingRoom;
        private bool ArcadeBatting => _interior && _interior.interiorId == ArcadeBattingRoom;
        private string ArcadeScoreKey => ArcadeBatting ? "arcade.batting" : "arcade.moles";
        private const float ArcadeBatX = 26f;
        private const float ArcadeTakoX = 16.5f;
        // User request: more time between one ink ball and the next. Multiplies the original timing table
        // (TakopooTiming.json, extracted from the overlay) both inside a volley and between volleys.
        private const float ArcadeBallSpacing = 1.6f;
        [Serializable] private sealed class TakoShot { public int velocity,acceleration,delay; }
        [Serializable] private sealed class TakoRound { public int delay; public TakoShot[] shots; }
        [Serializable] private sealed class TakoTiming { public TakoRound[] rounds; }
        private TakoTiming _takoTiming;

        private sealed class ArcadeMole
        {
            public ArcadeCreatureView View;
            public float Age, Lifetime;
            public bool Hit, Active;
        }

        private sealed class ArcadeInk
        {
            public GameObject View;
            public float X, Z, Speed, Delay, Acceleration, Age;
            public int Source;
            public bool Active, Returning, Launched;
        }

        private void SetupArcade()
        {
            if (!InArcade) return;
            _message = string.Empty;
            if (!FindStoryActor("arcade_attendant"))
                SpawnStoryResident("dar", "arcade_attendant", T("Attendant", "Atendente"), default);
            if (StoryRoom is "Interior_2a_arcade_2" or "Interior_09_arcade_1")
            {
                var attendant = FindStoryActor("arcade_attendant");
                if (attendant)
                {
                    // Requested placements behind the red/yellow counters, facing the customer.
                    // Screen-down in interiors is world +Z.
                    var authoredCell = StoryRoom == "Interior_09_arcade_1"
                        ? new Vector2Int(11, 14) : new Vector2Int(14, 10);
                    var cell = _interior.MapLayoutCell(authoredCell);
                    attendant.transform.position = RetailTownActorPosition(CellPosition(cell), 0f) + Vector3.forward * .35f;
                    attendant.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                    attendant.GetComponent<ActorLocomotionView>()?.Present(Vector3.forward, 0f, false);
                }
            }
            ApplyNativeMinigameResident("arcade_boy", "ArcadeBoy");
            ApplyNativeMinigameResident("arcade_girl", "ArcadeGirl");
            var visitor = FindStoryActor("arcade_visitor");
            if (visitor)
            {
                var art = visitor.GetComponent<ArcadeVisitorArtView>();
                if (!art) art = visitor.gameObject.AddComponent<ArcadeVisitorArtView>();
                art.Configure();
            }
            foreach (var npc in _townPeople)
                if (npc && npc.npcId.StartsWith("arcade_", StringComparison.Ordinal))
                {
                    npc.dialogueLines = Array.Empty<string>();
                    if (npc.TryGetComponent<CharacterStats>(out var stats))
                        stats.displayName = npc.npcId switch
                        {
                            "arcade_attendant" => T("Attendant", "Atendente"),
                            "arcade_visitor" => T("Visitor", "Visitante"),
                            "arcade_boy" => T("Boy", "Menino"),
                            "arcade_girl" => T("Girl", "Menina"),
                            _ => "Bet"
                        };
                }
        }

        private void BeginArcadeGame()
        {
            if (!InArcade || _changingInterior || _arcadePhase != ArcadePhase.Closed || !_player || _heldTownPot || _carriedItem != null) return;
            SeeBookPage(ArcadeBatting ? TakopooPage : SoilclawPage);
            _arcadeReturnPosition = _player.transform.position;
            _arcadeReturnFacing = _townFacing;
            _arcadeClock = _arcadeSpawnTimer = 0;
            _arcadeSwing = 1f;
            _arcadeSpawned = _arcadeScore = _arcadeMisses = _arcadeMenuChoice = 0;
            _arcadePattern = UnityEngine.Random.Range(0, ArcadeBatting ? 2 : 4);
            _arcadeNewRecord = false;
            _arcadeSwingHit = false;
            Array.Clear(_arcadeReturns, 0, _arcadeReturns.Length);
            _townJumpHeight = _townJumpVelocity = 0f;
            _townMomentum = Vector2.zero;
            if (ArcadeBatting)
            {
                if(_takoTiming==null && AssetMode.Load<TextAsset>("Town/Arcade/TakopooTiming") is { } timing)
                    _takoTiming=JsonUtility.FromJson<TakoTiming>(timing.text);
                _arcadeLane = 16.5f;
                _player.transform.position = new Vector3(ArcadeBatX + .6f, TownActorFootOffset, _arcadeLane);
                _townFacing = Vector2.left;
                for (int i = 0; i < 3; i++)
                {
                    var actor = new GameObject("Arcade Takopoo " + (i + 1));
                    actor.transform.SetParent(transform, false);
                    actor.transform.position = new Vector3(ArcadeTakoX, -.20f, 15.3f + i * 1.2f);
                    actor.transform.rotation = Quaternion.LookRotation(Vector3.right);
                    _arcadeViews.Add(actor);
                    _arcadeTakopoos[i] = actor.AddComponent<ArcadeCreatureView>();
                    _arcadeTakopoos[i].Configure(true);
                }
                // Prepare the complete match once; volleys reuse their objects and material.
                _arcadeInkMaterial = new Material(AssetMode.Load<Shader>("Town/Arcade/Creature"))
                    { color = new Color(.04f,.02f,.06f) };
                for (int i = 0; i < _arcadeInk.Length; i++)
                {
                    var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    ball.name = "Arcade ink ball";
                    ball.transform.SetParent(transform,false);
                    ball.transform.localScale = Vector3.one * .27f;
                    if (AssetMode.IsReimagined) ball.GetComponent<MeshFilter>().sharedMesh = InkDrop();
                    ball.GetComponent<Renderer>().sharedMaterial = _arcadeInkMaterial;
                    var collider = ball.GetComponent<Collider>();collider.enabled=false;
                    if(Application.isPlaying)Destroy(collider);else DestroyImmediate(collider);
                    ball.SetActive(false);
                    _arcadeViews.Add(ball);
                    _arcadeInk[i] = new ArcadeInk { View = ball };
                }
            }
            else
            {
                _player.transform.position = new Vector3(12.5f, 1f + TownActorFootOffset, 12.5f);
                for (int i = 0; i < _arcadeMoles.Length; i++)
                {
                    var actor = new GameObject("Arcade Soilclaw " + (i + 1));
                    actor.transform.SetParent(transform, false);
                    _arcadeViews.Add(actor);
                    var view = actor.AddComponent<ArcadeCreatureView>();
                    view.Configure(false);
                    view.SetSoilclawSlot(i);
                    actor.SetActive(false);
                    _arcadeMoles[i] = new ArcadeMole { View = view };
                }
            }
            _playerLocomotion?.Present(Vector3.zero, 0, false);
            _kohSprite?.SetFacing(_townFacing);
            _arcadePhase = ArcadePhase.Countdown;
            UpdateCameraFollow(true);
        }

        private bool HandleArcadeInput()
        {
            if (_arcadePhase == ArcadePhase.Closed) return TryArcadePassage();
            // Keep the match paused and own the route while its stop prompt is open.
            // Releasing the opening press prevents it from cancelling its own prompt.
            if (_storyChoices != null)
            {
                if (_arcadeCancelReleasePending)
                {
                    if (_cancel?.IsPressed() != true && _interact?.IsPressed() != true)
                        _arcadeCancelReleasePending = false;
                    return true;
                }
                HandleTownStory();
                return true;
            }
            _arcadeCancelReleasePending = false;
            if (_cancel?.WasPressedThisFrame() == true)
            {
                if (_arcadePhase == ArcadePhase.Results) EndArcadeGame();
                else
                {
                    _arcadeCancelReleasePending = StoryAsk(FindStoryActor("arcade_attendant"), "Stop playing?", "Parar de jogar?",
                        (T("Keep playing", "Continuar jogando"), () => { }),
                        (T("Stop", "Parar"), EndArcadeGame));
                }
                return true;
            }
            if (_arcadePhase == ArcadePhase.Results)
            {
                if (MenuDirectionPressed(1) || MenuDirectionPressed(2))
                {
                    _arcadeMenuChoice ^= 1;
                    PlayRetailSound(RetailSfx.Cursor);
                }
                if (_interact?.WasPressedThisFrame() == true) SelectArcadeResult();
                return true;
            }
            TickArcadeGame(Mathf.Min(.05f, Time.unscaledDeltaTime));
            return true;
        }

        private void TickArcadeGame(float dt)
        {
            if (!InArcade || !_player || _arcadePhase is ArcadePhase.Closed or ArcadePhase.Results) return;
            _arcadeClock += dt;
            if (_arcadePhase == ArcadePhase.Countdown)
            {
                if (_arcadeClock >= 3f)
                {
                    _arcadePhase = ArcadePhase.Playing;
                    _arcadeClock = 0;
                    PlayRetailSound(RetailSfx.Confirm);
                }
                return;
            }
            _arcadeSwing += dt;
            if (_interact?.WasPressedThisFrame() == true && _arcadeSwing >= .36f)
            {
                _arcadeSwing = 0;
                _arcadeSwingHit = false;
                PlayRetailSound(RetailSfx.WeaponSwing);
            }
            if (ArcadeBatting) TickArcadeBatting(dt);
            else TickArcadeMoles(dt);
            _kohSprite?.PresentAttack(_townFacing, Mathf.Clamp01(_arcadeSwing / .36f));
        }

        private void TickArcadeMoles(float dt)
        {
            MoveArcadeMolePlayer(dt);
            var position = _player.transform.position;
            _arcadeSpawnTimer -= dt;
            // Original advance_object_spawning_displays_high: 30 spawns, a
            // four-entry rotating pattern, and max(16, 42 - presented / 6) ticks.
            if (_arcadeSpawned < 30 && _arcadeSpawnTimer <= 0)
            {
                int hole = (_arcadePattern + _arcadeSpawned) & 3;
                var mole = _arcadeMoles[hole];
                if (!mole.Active)
                {
                    mole.Active = true;
                    mole.Hit = false;
                    mole.Age = 0;
                    mole.Lifetime = (2 * (14 + UnityEngine.Random.Range(0, 16)) + 20) / 30f;
                    mole.View.gameObject.SetActive(true);
                    mole.View.PlayEmerge();
                    _arcadeSpawned++;
                    _arcadeSpawnTimer = Mathf.Max(16, 42 - _arcadeSpawned / 6) / 30f;
                }
            }
            bool any = false;
            for (int i = 0; i < _arcadeMoles.Length; i++)
            {
                var mole = _arcadeMoles[i];
                if (!mole.Active) continue;
                mole.Age += dt;
                if (mole.Age >= mole.Lifetime)
                {
                    if (!mole.Hit) _arcadeMisses++;
                    mole.Active = false;
                    mole.View.gameObject.SetActive(false);
                    continue;
                }
                any = true;
                Vector2 hole = ArcadeHoles[i];
                float emerge = Mathf.Min(Mathf.Clamp01(mole.Age / .18f), Mathf.Clamp01((mole.Lifetime - mole.Age) / .18f));
                var point = new Vector3(hole.x, 0, hole.y);
                point.y = 2f - .95f * (1 - emerge);
                mole.View.transform.position = point;
                // Face the fixed centre of the four holes, independently of Koh.
                Vector3 face = new Vector3(12.5f, point.y, 11f) - point;
                face.y = 0;
                if (face.sqrMagnitude > .01f) mole.View.transform.rotation = Quaternion.LookRotation(face);
                Vector2 delta = hole - new Vector2(position.x, position.z);
                if (!mole.Hit && !_arcadeSwingHit && mole.Age > .18f && _arcadeSwing is >= .07f and <= .24f &&
                    delta.sqrMagnitude <= 2.8f && (delta.sqrMagnitude < .3f || Vector2.Dot(delta.normalized, _townFacing) > .3f))
                {
                    mole.Hit = true;
                    mole.View.PlayHit();
                    _arcadeSwingHit = true;
                    _arcadeScore++;
                    mole.Lifetime = mole.Age + .2f;
                    PlayRetailSound(RetailSfx.Hit);
                }
            }
            if (_arcadeSpawned == 30 && !any) CompleteArcadeGame();
        }

        private static float ArcadeBoardFloor(Vector3 point) =>
            point.x < 10f || point.x > 15f || (point.z < 10f && (point.x < 11f || point.x > 14f)) ? 2f : 1f;

        private void MoveArcadeMolePlayer(float dt)
        {
            // The captured navigation mask deliberately excludes the game board.
            // During the activity, use its captured one/two-unit platforms.
            var input = Vector2.ClampMagnitude(ReadMove(), 1);
            Vector3 direction = new(-input.x, 0, -input.y);
            bool run = _runAction?.IsPressed() == true;
            float speed = _townMoveSpeed * (run ? 1.6f : 1f);
            var position = _player.transform.position;
            float feet = position.y - TownActorFootOffset;
            float ground = ArcadeBoardFloor(position);
            if (feet <= ground + .01f && _liftAction?.WasPressedThisFrame() == true) _townJumpVelocity = Mathf.Sqrt(2 * TownGravity * 1.8f);
            feet += _townJumpVelocity * dt - .5f * TownGravity * dt * dt;
            _townJumpVelocity -= TownGravity * dt;
            var target = position + direction * speed * dt;
            target.x = Mathf.Clamp(target.x, 9.4f, 15.6f);
            target.z = Mathf.Clamp(target.z, 9.4f, 13.0f);
            if (ArcadeBoardFloor(target) > feet + .08f) target = position;
            ground = ArcadeBoardFloor(target);
            if (feet <= ground && _townJumpVelocity <= 0) { feet = ground; _townJumpVelocity = 0; }
            target.y = feet + TownActorFootOffset;
            _player.transform.position = target;
            _townJumpHeight = Mathf.Max(0, feet - ground);
            _kohSprite?.SetAirborne(_townJumpHeight > .01f);
            if (direction.sqrMagnitude > .001f) _townFacing = new Vector2(direction.x, direction.z);
            _playerLocomotion?.Present(direction, _arcadeClock * (run ? 2.5f : 1.7f) % 1, direction.sqrMagnitude > .001f, run);
        }

        private void TickArcadeBatting(float dt)
        {
            Vector2 input = ReadMove();
            _arcadeLane = Mathf.Clamp(_arcadeLane - input.y * dt * 3.3f, 14.8f, 18.2f);
            _player.transform.position = new Vector3(ArcadeBatX + .6f, TownActorFootOffset, _arcadeLane);
            _townFacing = Vector2.left;
            _playerLocomotion?.Present(new Vector3(0, 0, -input.y), _arcadeClock * 1.8f % 1, Mathf.Abs(input.y) > .1f);
            _arcadeSpawnTimer -= dt;
            if (_arcadeSpawned < 30 && _arcadeSpawnTimer <= 0)
            {
                // Original 0x80026F80 table: two schedules, ten rounds, three shots.
                int volley = _arcadeSpawned / 3;
                TakoRound round=_takoTiming?.rounds is { Length:20 } ? _takoTiming.rounds[_arcadePattern*10+volley] : null;
                // Map the native 272-pixel launch-to-miss distance onto this captured lane.
                float laneScale=(ArcadeBatX+.5f-(ArcadeTakoX+.5f))/(272f/64f);
                for (int i = 0; i < 3; i++)
                {
                    var ink = _arcadeInk[_arcadeSpawned++];
                    ink.X = ArcadeTakoX + .5f; ink.Z = 15.3f + i * 1.2f;
                    ink.Source = i; ink.Speed = 4.6f + volley * .12f; ink.Delay = i * .25f * ArcadeBallSpacing;
                    ink.Acceleration=0;ink.Age=0;
                    if(round?.shots is { Length:3 })
                    {
                        var shot=round.shots[i];ink.Delay=shot.delay/60f*ArcadeBallSpacing;
                        ink.Speed=-shot.velocity*(60f/(65536f*64f))*laneScale;
                        ink.Acceleration=-shot.acceleration*(3600f/(65536f*64f))*laneScale;
                    }
                    ink.Active = true; ink.Returning = false; ink.Launched = false;
                }
                _arcadeSpawnTimer=(round!=null && volley<9 ? _takoTiming.rounds[_arcadePattern*10+volley+1].delay/60f : 2.7f)*ArcadeBallSpacing;
            }
            bool any = false;
            foreach (var ink in _arcadeInk)
            {
                if (ink == null || !ink.Active) continue;
                any = true;
                ink.Delay -= dt;
                ink.View.SetActive(ink.Delay <= 0);
                if (ink.Delay > 0) continue;
                if (!ink.Launched) {ink.Launched=true;_arcadeTakopoos[ink.Source].PlayHit();}
                ink.Age+=dt;
                if(!ink.Returning)ink.Speed+=ink.Acceleration*dt;
                ink.X += (ink.Returning ? -8f : ink.Speed) * dt;
                ink.View.transform.SetPositionAndRotation(new Vector3(ink.X, .85f, ink.Z),
                    Quaternion.LookRotation(ink.Returning ? Vector3.left : Vector3.right)); // the drop trails behind
                if (ink.Returning)
                {
                    if (ink.X > ArcadeTakoX) continue;
                    ink.Active = false;
                    ink.View.SetActive(false);
                    int hits = ++_arcadeReturns[ink.Source];
                    _arcadeTakopoos[ink.Source].SetInk(hits);
                    if (hits == 10) _arcadeScore += 10;
                    PlayArcadeSound(0x50C, RetailSfx.Hit);
                }
                else if (Mathf.Abs(ink.X - ArcadeBatX) <= .38f && Mathf.Abs(ink.Z - _arcadeLane) <= .55f &&
                    _arcadeSwing is >= .10f and <= .33f)
                {
                    bool perfect = _arcadeSwing <= .20f;
                    _arcadeScore += perfect ? 2 : 1;
                    PlayArcadeSound(perfect ? 0x513 : 0x510, perfect ? RetailSfx.Confirm : RetailSfx.Hit);
                    if (perfect) ink.Returning = true;
                    else { ink.Active = false; ink.View.SetActive(false); }
                }
                else if (ink.X > ArcadeBatX + .5f || ink.Age>8f)
                {
                    _arcadeMisses++;
                    ink.Active = false;
                    ink.View.SetActive(false);
                    PlayRetailSound((RetailSfx)0x506);
                }
            }
            if (_arcadeSpawned == 30 && !any) CompleteArcadeGame();
        }

        private void CompleteArcadeGame()
        {
            if (_arcadePhase != ArcadePhase.Playing) return;
            string key = ArcadeScoreKey;
            int best = TownSaveVariables.GetInt(key + ".best");
            _arcadeNewRecord = _arcadeScore > best;
            TownSaveVariables.SetInt(key + ".last", _arcadeScore);
            TownSaveVariables.SetBool(key + ".played", true);
            TownSaveVariables.SetBool(key + ".new_record", _arcadeNewRecord);
            if (_arcadeNewRecord) TownSaveVariables.SetInt(key + ".best", _arcadeScore);
            PersistTownProgress();
            _arcadePhase = ArcadePhase.Results;
            _arcadeMenuChoice = 0;
            _playerLocomotion?.Present(Vector3.zero, 0, false);
            _kohSprite?.PresentAttack(_townFacing, 1);
            PlayRetailSound(_arcadeNewRecord ? RetailSfx.Confirm : RetailSfx.Cancel);
        }

        private void PlayArcadeSound(int selector, RetailSfx fallback)
        {
            var sound = (RetailSfx)selector;
            if (!_retailSounds.TryGetValue(sound, out var clip))
                _retailSounds[sound] = clip = AssetMode.Load<AudioClip>($"Sfx/Retail/{selector:X3}");
            PlayRetailSound(clip ? sound : fallback);
        }

        private void SelectArcadeResult()
        {
            bool replay = _arcadeMenuChoice == 0;
            EndArcadeGame();
            if (replay) BeginArcadeGame();
        }

        private void EndArcadeGame() => ResetArcade(true);

        private void ResetArcade(bool restorePlayer = false)
        {
            if (_arcadePhase != ArcadePhase.Closed && restorePlayer && _player)
            {
                _player.transform.position = _arcadeReturnPosition;
                _playerCell = new Vector2Int(Mathf.RoundToInt(_arcadeReturnPosition.x), Mathf.RoundToInt(_arcadeReturnPosition.z));
                _townFacing = _arcadeReturnFacing;
            }
            _kohSprite?.PresentAttack(_townFacing, 1);
            _kohSprite?.SetAirborne(false);
            _townJumpHeight = _townJumpVelocity = 0;
            _townMomentum = Vector2.zero;
            foreach (var view in _arcadeViews)
            {
                if (!view) continue;
                _generated.Remove(view);
                if (Application.isPlaying) Destroy(view); else DestroyImmediate(view);
            }
            _arcadeViews.Clear();
            if (_arcadeInkMaterial)
            { if (Application.isPlaying) Destroy(_arcadeInkMaterial); else DestroyImmediate(_arcadeInkMaterial); }
            _arcadeInkMaterial = null;
            Array.Clear(_arcadeMoles, 0, _arcadeMoles.Length);
            Array.Clear(_arcadeInk, 0, _arcadeInk.Length);
            Array.Clear(_arcadeTakopoos, 0, _arcadeTakopoos.Length);
            _arcadePhase = ArcadePhase.Closed;
            _arcadeCancelReleasePending = false;
            if (restorePlayer)
            {
                _kohSprite?.SetFacing(_townFacing);
                _playerLocomotion?.Present(Vector3.zero, 0, false);
                UpdateCameraFollow(true);
            }
        }

        private bool FrameArcadeCamera()
        {
            if (_arcadePhase == ArcadePhase.Closed || !_gameCamera) return false;
            var target = ArcadeBatting ? new Vector3(21.5f, 0, 16.5f) : new Vector3(12.5f, 0, 10.8f);
            _gameCamera.transform.position = target + (ArcadeBatting ? new Vector3(0, 10, 11) : new Vector3(0, 11, 7));
            _gameCamera.transform.LookAt(target);
            _gameCamera.orthographic = false;
            _gameCamera.fieldOfView = 44f;
            return true;
        }

        private (string, bool, int, int, int) _arcadeScoreState;
        private string _arcadeTitle, _arcadeScoreText;

        private void RefreshArcadeScore(int best)
        {
            var state = (GameLanguage.CurrentCode, ArcadeBatting, _arcadeScore, best, _arcadeSpawned);
            if (_arcadeScoreText != null && state == _arcadeScoreState) return;
            _arcadeTitle = ArcadeBatting ? T("Takopoo batting center", "Rebatidas dos Takopoos") : T("Hit the Mole", "Acerte a Toupeira");
            _arcadeScoreText = T($"Score {_arcadeScore}  ·  Best {best}  ·  {_arcadeSpawned}/30",
                $"Pontos {_arcadeScore}  ·  Recorde {best}  ·  {_arcadeSpawned}/30");
            _arcadeScoreState = state;
        }

        private (bool Batting, bool Gamepad, bool Mobile, string Lang) _arcadeControlsKey;
        private string _arcadeControlsText;
        private (int Seconds, string Lang) _arcadeCountdownKey;
        private string _arcadeCountdownText;
        private (int Score, int Misses, string Lang) _arcadeResultKey;
        private string _arcadeResultText;
        private GUIStyle _arcadeCountdownStyle;

        private bool DrawArcade(float width, float height)
        {
            if (_arcadePhase == ArcadePhase.Closed || _storyChoices != null) return false;
            int best = TownSaveVariables.GetInt(ArcadeBatting ? "arcade.batting.best" : "arcade.moles.best");
            RefreshArcadeScore(best);
            string title = _arcadeTitle;
            var body = InventoryFitStyle(_bodyStyle, _bodyStyle.fontSize, true);
            var message = InventoryFitStyle(_messageStyle, _messageStyle.fontSize, true);
            string score = _arcadeScoreText;
            bool showArcadeControls = !_mobileControls || _usingGamepad;
            string controls = null;
            if (showArcadeControls)
            {
                var controlsKey = (ArcadeBatting, _usingGamepad, _mobileControls != null, GameLanguage.CurrentCode);
                if (_arcadeControlsText == null || _arcadeControlsKey != controlsKey)
                {
                    _arcadeControlsKey = controlsKey;
                    _arcadeControlsText = ArcadeBatting
                        ? T($"[{BindingLabel(_attackAction, "F")}] Swing · [{BindingLabel(_liftAction, "X")}] Jump",
                            $"[{BindingLabel(_attackAction, "F")}] Rebater · [{BindingLabel(_liftAction, "X")}] Pular")
                        : T($"[{BindingLabel(_liftAction, "X")}] Jump · [{BindingLabel(_interact, "E")}] Hit",
                            $"[{BindingLabel(_liftAction, "X")}] Pular · [{BindingLabel(_interact, "E")}] Bater");
                }
                controls = _arcadeControlsText;
            }
            float hudWidth = Mathf.Min(480f, width - 24f);
            float titleHeight = Mathf.Max(36f, CachedTextHeight(body, title, hudWidth - 24f) + 8f);
            float scoreHeight = Mathf.Max(36f, CachedTextHeight(message, score, hudWidth - 24f) + 8f);
            float controlsHeight = string.IsNullOrEmpty(controls) ? 0f : Mathf.Max(26f, CachedTextHeight(message, controls, hudWidth - 24f) + 6f);
            float hudHeight = titleHeight + scoreHeight + (controlsHeight > 0f ? controlsHeight + 6f : 0f) + 32f;
            var hud = new Rect(12, height - hudHeight - 12f, hudWidth, hudHeight);
            DrawDialogueFrame(hud, pageCorner: false);
            var content = WindowDesignSystem.Content(hud);
            DrawHudText(new Rect(content.x, content.y, content.width, titleHeight), title, body);
            DrawHudText(new Rect(content.x, content.y + titleHeight + 8f, content.width, scoreHeight), score, message);
            if (controlsHeight > 0f)
                DrawHudText(new Rect(content.x, content.y + titleHeight + 8f + scoreHeight + 4f, content.width, controlsHeight), controls, message);
            if (_arcadePhase == ArcadePhase.Countdown)
            {
                int seconds = Mathf.Max(1, Mathf.CeilToInt(3 - _arcadeClock));
                var cdKey = (seconds, GameLanguage.CurrentCode);
                if (_arcadeCountdownText == null || _arcadeCountdownKey != cdKey)
                {
                    _arcadeCountdownKey = cdKey;
                    _arcadeCountdownText = T("Ready, set, ", "Preparar, ") + seconds;
                }
                _arcadeCountdownStyle ??= new GUIStyle(_bodyStyle)
                    { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.68f, 0.90f, 1f, 1f) } };
                float countdownWidth = Mathf.Min(width - 32f, 340f);
                float countdownHeight = Mathf.Max(88f, CachedTextHeight(_arcadeCountdownStyle, _arcadeCountdownText, countdownWidth - 24f) + 40f);
                var countdown = new Rect((width - countdownWidth) / 2, height * .30f, countdownWidth, countdownHeight);
                DrawDialogueFrame(countdown, pageCorner: false);
                DrawHudText(WindowDesignSystem.Content(countdown), _arcadeCountdownText, _arcadeCountdownStyle);
            }
            if (_arcadePhase == ArcadePhase.Results)
            {
                string heading = _arcadeNewRecord ? T("New record!", "Novo recorde!") : T("Results", "Resultado");
                var resKey = (_arcadeScore, _arcadeMisses, GameLanguage.CurrentCode);
                if (_arcadeResultText == null || _arcadeResultKey != resKey)
                {
                    _arcadeResultKey = resKey;
                    _arcadeResultText = T($"Score: {_arcadeScore}\nMissed: {_arcadeMisses}", $"Pontos: {_arcadeScore}\nErros: {_arcadeMisses}");
                }
                string result = _arcadeResultText;
                float boxWidth = Mathf.Min(width - 32f, 480f);
                float boxHeight = Mathf.Min(height - 24f, Mathf.Max(300f,
                    CachedTextHeight(body, heading, boxWidth - 24f) + CachedTextHeight(message, result, boxWidth - 24f) + 196f));
                var box = new Rect((width - boxWidth) / 2, (height - boxHeight) / 2, boxWidth, boxHeight);
                BeginHudPanelMenu("arcade-results", box);
                if (_arcadeNewRecord)
                {
                    var prevCol = GUI.color;
                    GUI.color = prevCol * new Color(1f, 0.90f, 0.42f, 1f);
                    HudMenuLabel(heading, body, wrap: true);
                    GUI.color = prevCol;
                }
                else HudMenuLabel(heading, body, wrap: true);
                HudMenuLabel(result, message, wrap: true);
                if (HudMenuButton(T("Play again", "Jogar novamente"), _arcadeMenuChoice == 0, 44f)) { _arcadeMenuChoice = 0; SelectArcadeResult(); }
                if (HudMenuButton(T("Return", "Voltar"), _arcadeMenuChoice == 1, 44f)) { PlayRetailSound(RetailSfx.Cancel); EndArcadeGame(); }
                EndHudPanelMenu();
            }
            return true;
        }
    }

}
