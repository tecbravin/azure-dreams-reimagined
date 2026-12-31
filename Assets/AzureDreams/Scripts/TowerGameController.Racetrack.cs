using UnityEngine;
using UnityEngine.InputSystem;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string RaceLobby = "Interior_0a_racetrack_entrance";
        private const string RaceTotalWon = "racetrack.total_won"; // every payout added up
        private const string RaceCourse = "Interior_37_racetrack_course";
        private const string RaceCourseMusicCue = "MonsterRaceCourse.mp3";
        private const string RaceTicketWinner = "racetrack.ticket_winner";
        private const string RaceTicketPair = "racetrack.ticket_pair";
        private const string RaceTicketCount = "racetrack.ticket_count";
        private const string RaceTicketOdds = "racetrack.ticket_odds";
        private const int RaceTicketPrice = 100;
        private const int RaceTicketLimit = 10;
        private enum RaceScreen { Closed, Tickets, Loading, Countdown, Racing, Results }
        private const string RaceLastPlace = "racetrack.last_place";
        private const string RaceBestLap = "racetrack.best_lap_ticks";
        private const string RaceRecord = "racetrack.new_record";

        private static readonly string[] RaceNames = { "Running Boss", "Okuchi Chuck", "Nenkojo Relina", "Holy Night" };
        private static readonly (int A, int B)[] RacePairs = { (0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3) };
        private sealed class NyuelRacer
        {
            public GameObject Mount;
            public MonsterTurnSpriteView Sprite;
        }

        private readonly NyuelRacer[] _nyuelRacers = new NyuelRacer[4];
        private readonly int[] _raceOdds = new int[4];
        private RaceScreen _raceScreen;
        private int _raceHorse, _raceTickets = 1, _racePrize;
        // The retail rules run at 30 ticks per second; frames in between are interpolated.
        private NyuelRaceSimulation _race;
        private float _raceTickClock, _raceHintUntil, _raceResultsReadyAt;
        private bool _raceForwardPressed, _raceBackPressed, _raceJumpPressed;
        private float _raceHoofClock;
        private bool _raceSpectating;

        private bool InRaceLobby => _interior && _interior.interiorId == RaceLobby;
        private bool InRaceCourse => _interior && _interior.interiorId == RaceCourse;
        private int BoughtRaceTickets => TownSaveVariables.GetInt(RaceTicketCount);

        private void SetupRacetrack()
        {
            if (!InRaceLobby) return;
            _raceScreen = RaceScreen.Closed;
            _raceHorse = 0;
            _raceTickets = 1;
            _message = string.Empty;
            for (int i = 0; i < _raceOdds.Length; i++) _raceOdds[i] = Random.Range(3, 10);

            foreach (var npc in _townPeople)
            {
                if (!npc) continue;
                bool host = npc.npcId == "race_host";
                bool clerk = npc.npcId == "race_clerk";
                if (npc.TryGetComponent<CharacterStats>(out var stats))
                {
                    stats.displayName = host ? T("Race attendant", "Atendente da pista") : clerk ? T("Ticket Clerk", "Bilheteria") : npc.npcId == "race_bet" ? "Bet" : T("Gambler", "Apostador");
                    stats.portraitTexture = null;
                }
                npc.dialogueLines = System.Array.Empty<string>();
            }
            SpawnRacetrackNyuel();
        }

        private void SpawnRacetrackNyuel()
        {
            int species = (int)MonsterSpecies.NYUEL;
            var prefab = HatchedFamiliarPrefab(species);
            if (!prefab) return;
            for (int i = 0; i < RaceNames.Length; i++)
            {
                var cell = new Vector2Int(12, 2 + i * 3);
                var horse = SpawnActor(prefab, cell, RaceNames[i], species: species, groundedIdle: true);
                ConfigureRacetrackNyuel(horse);
                horse.transform.position = RetailTownActorPosition(new Vector3(cell.x + 0.5f, 0f, cell.y + 0.5f), TownActorFootOffset);
                var npc = horse.GetComponent<NPCController>() ?? horse.AddComponent<NPCController>();
                npc.npcId = "race_nyuel_" + i;
                npc.GetComponent<CharacterStats>().displayName = RaceNames[i];
                npc.ConfigureConversation(_townFlow.State);
                _townPeople.Add(npc);
                AddNpcCell(cell);
            }
        }

        // The retail mounted cels (jockey included), recoloured like the retail riders.
        private static void ConfigureMountedRacetrackNyuel(GameObject horse, MonsterPaletteVariant variant)
        {
            int species = (int)MonsterSpecies.NYUEL;
            var atlas = AssetMode.Load<Texture2D>("Monsters/RetailActions/monster_0e");
            var sprite = horse.GetComponentInChildren<MonsterTurnSpriteView>();
            if (sprite)
            {
                sprite.RacingJockey = true;
                if (atlas) sprite.UseRetailAtlas(species, atlas);
                sprite.SetPalette(species, variant);
            }
            foreach (var collider in horse.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }

        private static void ConfigureRacetrackNyuel(GameObject horse)
        {
            // The community Nyuel export repeats a mounted front pose in every
            // direction. Use the original directional body cels, without the
            // embedded rider: the stable horses and Koh's own mount are bare.
            var atlas = AssetMode.Load<Texture2D>("Town/Racetrack/NyuelIndexed");
            var sprite = horse.GetComponentInChildren<MonsterTurnSpriteView>();
            if (sprite && atlas) sprite.UseRetailAtlas((int)MonsterSpecies.NYUEL, atlas);
            foreach (var collider in horse.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }

        private float _raceSkipHeld;
        private bool HandleRacetrackInput()
        {
            if (_raceScreen == RaceScreen.Closed) return false;
            if (_raceScreen == RaceScreen.Loading) return true;
            if (_raceScreen is RaceScreen.Countdown or RaceScreen.Racing)
            {
                _raceSkipHeld = _liftAction?.IsPressed() == true ? _raceSkipHeld + Time.unscaledDeltaTime : 0f;
                if (_raceSkipHeld >= 3f && _race != null)
                {
                    _raceSkipHeld = 0f;
                    for (int i = 0; i < 31000 && !_race.Finished; i++) _race.Tick(default);
                    _raceScreen = RaceScreen.Racing;
                    FinishNyuelRace();
                    return true;
                }
                TickNyuelRace(Mathf.Min(0.1f, Time.unscaledDeltaTime));
                return true;
            }
            _raceSkipHeld = 0f;
            if (_raceScreen == RaceScreen.Results && Time.unscaledTime < _raceResultsReadyAt) return true;
            if (_cancel?.WasPressedThisFrame() == true)
            {
                if (_raceScreen == RaceScreen.Results) ReturnFromRace();
                else _raceScreen = RaceScreen.Closed;
                return true;
            }

            var keys = Keyboard.current;
            if (InputAvailable)
            {
                int row = (MenuDirectionPressed(2) ? 1 : 0) - (MenuDirectionPressed(1) ? 1 : 0);
                if (_raceScreen == RaceScreen.Tickets && BoughtRaceTickets == 0)
                {
                    _raceHorse = (_raceHorse + row + RaceNames.Length) % RaceNames.Length;
                    int quantity = (MenuDirectionPressed(4) ? 1 : 0) - (MenuDirectionPressed(3) ? 1 : 0);
                    _raceTickets = Mathf.Clamp(_raceTickets + quantity, 1, RaceTicketLimit);
                }
            }
            if (_interact?.WasPressedThisFrame() == true) ConfirmRaceMenu();
            return true;
        }

        private void ConfirmRaceMenu()
        {
            switch (_raceScreen)
            {
                case RaceScreen.Tickets:
                    if (!InRaceLobby || _changingInterior) return;
                    if (BoughtRaceTickets != 0) { _raceScreen = RaceScreen.Closed; return; }
                    if ((uint)_raceHorse >= RaceNames.Length || _raceTickets < 1 || _raceTickets > RaceTicketLimit) return;
                    int price = _raceTickets * RaceTicketPrice;
                    if (_gold < price) return;
                    _gold -= price;
                    TownSaveVariables.SetInt(RaceTicketWinner, _raceHorse);
                    TownSaveVariables.SetInt(RaceTicketPair, -1);
                    TownSaveVariables.SetInt(RaceTicketCount, _raceTickets);
                    TownSaveVariables.SetInt(RaceTicketOdds, _raceOdds[_raceHorse]);
                    PersistTownProgress();
                    PlayRetailSound(RetailSfx.Confirm);
                    _raceScreen = RaceScreen.Closed;
                    var clerk = FindStoryActor("race_clerk");
                    if (clerk) StoryTalk(clerk, "Good luck with the race itself too.", "Boa sorte na corrida também.");
                    break;
                case RaceScreen.Results: ReturnFromRace(); break;
            }
        }

        private void BeginNyuelRace(bool spectating)
        {
            if (!InRaceLobby || _raceScreen != RaceScreen.Closed || _changingInterior) return;
            SeeMonster((int)AzureDreams.Core.MonsterSpecies.NYUEL);
            _raceSpectating = spectating;
            _raceScreen = RaceScreen.Loading;
            StartCoroutine(EnterNyuelRace());
        }

        private System.Collections.IEnumerator EnterNyuelRace()
        {
            var jockeyPrefab = _interior && _interior.residentPrefabs != null
                ? System.Array.Find(_interior.residentPrefabs, prefab => prefab &&
                    prefab.TryGetComponent<NPCController>(out var resident) && resident.npcId == "race_bet")
                : null;
            yield return LoadInterior(RaceCourse);
            if (!InRaceCourse) { _raceScreen = RaceScreen.Closed; yield break; }

            _racePrize = 0;
            _raceTickClock = 0f;
            _raceForwardPressed = _raceBackPressed = _raceJumpPressed = false;
            _race = null;

            int species = (int)MonsterSpecies.NYUEL;
            var nyuel = HatchedFamiliarPrefab(species);
            if (!nyuel)
            {
                _raceScreen = RaceScreen.Closed;
                _message = T("The Nyuel racing model is unavailable.", "O modelo de corrida do Nyuel está indisponível.");
                yield break;
            }
            var race = new NyuelRaceSimulation(!_raceSpectating,
                TownSaveVariables.GetInt(RaceBestLap, NyuelRaceSimulation.DefaultBestLapTicks),
                new System.Random(Random.Range(0, int.MaxValue)));
            for (int i = 0; i < _nyuelRacers.Length; i++)
            {
                Vector3 start = race.Position(i, 1f);
                var cell = new Vector2Int(Mathf.FloorToInt(start.x), Mathf.FloorToInt(start.z));
                var mount = SpawnActor(nyuel, cell, RaceNames[i], species: species, groundedIdle: true);
                // Koh sits on a bare Nyuel; the other riders are part of the retail Nyuel sprite,
                // each with its own colour row (retail CLUT offsets 4, 8 and 12).
                if (i == 0 && !_raceSpectating) ConfigureRacetrackNyuel(mount);
                else ConfigureMountedRacetrackNyuel(mount, (MonsterPaletteVariant)(i * 4));
                _nyuelRacers[i] = new NyuelRacer
                {
                    Mount = mount,
                    Sprite = mount.GetComponentInChildren<MonsterTurnSpriteView>()
                };
            }
            _race = race;

            _player.SetActive(!_raceSpectating);
            if (!_raceSpectating) _kohSprite?.PresentDining(true);
            PlaceNyuelRacers(1f);
            UpdateCameraFollow(snap: true);
            _raceScreen = RaceScreen.Countdown;
        }

        private void PlaceNyuelRacers(float blend)
        {
            if (_race == null) return;
            bool running = _raceScreen != RaceScreen.Results;
            for (int i = 0; i < _nyuelRacers.Length; i++)
            {
                var racer = _nyuelRacers[i];
                if (racer == null || !racer.Mount) continue;
                var horse = _race.Horses[i];
                Vector3 position = _race.Position(i, blend);
                // The sim height is relative to the road; add the town height map under the horse so the
                // mounts follow the real ground (they floated, and their heads crossed the bridges).
                float ground = RetailTownHeight(position);
                position.y += (ground > -100f ? ground : 0f) + TownActorFootOffset;
                Vector2 direction = _race.Direction(i, blend);
                var forward = new Vector3(direction.x, 0f, direction.y);
                racer.Mount.transform.position = position;
                racer.Mount.transform.rotation = Quaternion.LookRotation(forward);
                if (racer.Sprite)
                {
                    // The gate run-in moves the horses while their speed is still zero.
                    bool moving = running && (horse.Moving || horse.X != horse.PreviousX || horse.Y != horse.PreviousY);
                    float stride = horse.Moving ? horse.Stride : Time.unscaledTime * 2f;
                    racer.Sprite.FaceDirection(direction);
                    racer.Sprite.PresentMovement(forward, stride % 1f, moving);
                }
                if (!horse.Piloted) continue;
                _player.transform.position = position + Vector3.up * 0.75f;
                if (_kohSprite) _kohSprite.SetFacing(direction);
            }
        }

        // Retail buttons: circle forward, cross back, triangle jump, left/right to steer.
        private void TickNyuelRace(float dt)
        {
            if (_race == null) return;
            _raceForwardPressed |= _interact?.WasPressedThisFrame() == true;
            _raceBackPressed |= _cancel?.WasPressedThisFrame() == true;
            _raceJumpPressed |= _inventoryAction?.WasPressedThisFrame() == true;
            const float step = 1f / NyuelRaceSimulation.TicksPerSecond;
            _raceTickClock += dt;
            while (_raceTickClock >= step && !_race.Finished)
            {
                _raceTickClock -= step;
                float rawSteer = ReadMove().x;
                float absSteer = Mathf.Abs(rawSteer);
                // Small 0.15 deadzone + gentle response curve for fine line adjustments on stick/touch,
                // while keyboard (+/-1) reaches full turn rate cleanly.
                float shapedSteer = absSteer <= 0.15f ? 0f
                    : Mathf.Sign(rawSteer) * Mathf.Pow(Mathf.Clamp01((absSteer - 0.15f) / 0.85f), 1.35f);
                int prevZ = _race.Horses[0].Z;
                _race.Tick(new NyuelRaceSimulation.Pad
                {
                    Forward = _interact?.IsPressed() == true,
                    Back = _cancel?.IsPressed() == true,
                    Left = rawSteer < -0.15f,
                    Right = rawSteer > 0.15f,
                    Steer = shapedSteer,
                    UseImprovedSteering = true,
                    ForwardPressed = _raceForwardPressed,
                    BackPressed = _raceBackPressed,
                    JumpPressed = _raceJumpPressed
                });
                if (!_raceSpectating && _raceScreen == RaceScreen.Racing)
                {
                    int curZ = _race.Horses[0].Z;
                    if (prevZ == 0 && curZ < 0) PlayRetailSound(RetailSfx.Jump, 0.52f);
                    else if (prevZ < 0 && curZ == 0)
                    {
                        if (_footstepsEnabled && AssetMode.IsReimagined) PlayFootstep(FootstepSurface.Stone, 1.3f);
                        if (AssetMode.IsReimagined && ParticlesEnabled && _player)
                            SpawnFx(_fxDust, _player.transform.position - Vector3.up * 0.65f);
                    }
                }
                _raceForwardPressed = _raceBackPressed = _raceJumpPressed = false;
            }
            if (!_raceSpectating && _raceScreen == RaceScreen.Racing && _footstepsEnabled && AssetMode.IsReimagined && _race.Horses[0].Z == 0)
            {
                float speed = Mathf.Sqrt((float)_race.Horses[0].VelocityX * _race.Horses[0].VelocityX +
                    (float)_race.Horses[0].VelocityY * _race.Horses[0].VelocityY) / 65536f;
                if (speed > 2.5f)
                {
                    _raceHoofClock += dt * Mathf.Clamp(speed / 12f, 0.6f, 2.2f);
                    if (_raceHoofClock >= 0.28f)
                    {
                        _raceHoofClock %= 0.28f;
                        PlayFootstep(FootstepSurface.Stone, 0.80f);
                    }
                }
            }
            if (_raceScreen == RaceScreen.Countdown && _race.Phase == NyuelRaceSimulation.Stage.Racing)
            {
                _raceScreen = RaceScreen.Racing;
                _raceHintUntil = Time.unscaledTime + 6f;
                PlayAreaMusic("MonsterRacing.mp3");
                PlayRetailSound(RetailSfx.Confirm);
            }
            PlaceNyuelRacers(_race.Finished ? 1f : Mathf.Clamp01(_raceTickClock / step));
            if (_race.Finished) FinishNyuelRace();
        }

        private void FinishNyuelRace()
        {
            if (_raceScreen != RaceScreen.Racing || _race == null) return;
            if (!_raceSpectating)
            {
                TownSaveVariables.SetInt(RaceLastPlace, _race.Horses[0].Place);
                TownSaveVariables.SetBool(RaceRecord, _race.NewRecord);
                if (_race.NewRecord) TownSaveVariables.SetInt(RaceBestLap, _race.BestLapTicks);
            }
            int tickets = BoughtRaceTickets;
            _racePrize = 0;
            if (tickets > 0 && RaceTicketWon())
            {
                long prize = (long)tickets * RaceTicketPrice * Mathf.Max(0, TownSaveVariables.GetInt(RaceTicketOdds));
                _racePrize = (int)System.Math.Clamp(prize, 0L, (long)int.MaxValue - _gold);
                _gold += _racePrize;
                AddTotalWon(RaceTotalWon, _racePrize);
            }
            // Consume both winning and losing tickets before persisting the result.
            // Results cannot be settled twice or carried into another race.
            TownSaveVariables.SetInt(RaceTicketCount, 0);
            TownSaveVariables.SetInt(RaceTicketWinner, -1);
            TownSaveVariables.SetInt(RaceTicketPair, -1);
            TownSaveVariables.SetInt(RaceTicketOdds, 0);
            PersistTownProgress();
            _raceScreen = RaceScreen.Results;
            // Riders are still tapping the buttons at the line: do not let that close the results.
            _raceResultsReadyAt = Time.unscaledTime + 1.2f;
            PlaceNyuelRacers(1f);
            PlayAreaMusic(RaceCourseMusicCue);
        }

        private bool RaceTicketWon()
        {
            int winner = TownSaveVariables.GetInt(RaceTicketWinner, -1);
            var places = _race.Places;
            if (winner >= 0) return winner < RaceNames.Length && places[0] == winner;
            // Honor already purchased tickets from saves using the former pair bet.
            int index = TownSaveVariables.GetInt(RaceTicketPair, -1);
            if ((uint)index >= RacePairs.Length) return false;
            var pair = RacePairs[index];
            return (places[0] == pair.A && places[1] == pair.B) ||
                   (places[0] == pair.B && places[1] == pair.A);
        }

        private bool RacetrackShowsCourse => InRaceCourse && _race != null &&
            _raceScreen is RaceScreen.Countdown or RaceScreen.Racing or RaceScreen.Results;

        private Vector3 FrameRacetrackCamera(Vector3 fallback)
        {
            if (!RacetrackShowsCourse) return fallback;
            int focus = 0;
            if (_raceSpectating && _race.FinishedCount > 0)
                focus = _race.Places[0];
            else if (_raceSpectating)
                for (int i = 1; i < _nyuelRacers.Length; i++)
                    if (_race.Standing(i) < _race.Standing(focus)) focus = i;
            return _nyuelRacers[focus]?.Mount
                ? _nyuelRacers[focus].Mount.transform.position : fallback;
        }

        /// <summary>While Koh rides, the camera follows behind the horse with the retail lag.</summary>
        private bool RacetrackChaseCamera(out float yaw)
        {
            bool chase = RacetrackShowsCourse && !_raceSpectating;
            yaw = chase ? _race.CameraYaw(_race.Finished ? 1f
                : Mathf.Clamp01(_raceTickClock * NyuelRaceSimulation.TicksPerSecond)) : 0f;
            return chase;
        }

        private void ResetRacetrack(bool preserveTransition = false)
        {
            _kohSprite?.PresentDining(false);
            System.Array.Clear(_nyuelRacers, 0, _nyuelRacers.Length);
            _race = null;
            if (preserveTransition) return;
            _raceScreen = RaceScreen.Closed;
            _raceSpectating = false;
        }

        private void ReturnFromRace()
        {
            _raceScreen = RaceScreen.Loading;
            StartCoroutine(ReturnToRaceLobby());
        }

        private System.Collections.IEnumerator ReturnToRaceLobby()
        {
            yield return LoadInterior(RaceLobby);
            _raceScreen = RaceScreen.Closed;
        }

        private static string RaceTime(int ticks) =>
            $"{ticks / NyuelRaceSimulation.TicksPerSecond}.{ticks % NyuelRaceSimulation.TicksPerSecond * 100 / NyuelRaceSimulation.TicksPerSecond:00}";

        private bool DrawRacetrack(float width, float height)
        {
            if (_raceScreen == RaceScreen.Closed) return false;
            if (_raceScreen == RaceScreen.Loading) return true;
            if (_raceScreen is RaceScreen.Countdown or RaceScreen.Racing)
            {
                DrawRaceHud(width, height);
                return true;
            }
            if (_raceScreen == RaceScreen.Tickets) DrawRaceTickets(width, height);
            else DrawRaceResults(width, height);
            return true;
        }

        private (string, int, int, int, int, string) _raceBoardState;
        private string _raceHeading, _raceDetail, _raceLeader, _raceSkipText;
        private (string, string, string, string, string, string) _raceControlsState;
        private string _raceControlsText;
        private readonly (string language, int ticks, string text)[] _raceLapRows =
            new (string, int, string)[NyuelRaceSimulation.LapCount];

        private void RefreshRaceBoard(int lap, int focus, int standing, int bestTicks)
        {
            string lift = BindingLabel(_liftAction);
            var state = (GameLanguage.CurrentCode, lap, focus, standing, bestTicks, lift);
            if (_raceHeading != null && state == _raceBoardState) return;
            if (focus >= 0)
            {
                _raceHeading = T("Watching the race", "Assistindo à corrida");
                _raceDetail = T($"Lap {lap}/{NyuelRaceSimulation.LapCount}", $"Volta {lap}/{NyuelRaceSimulation.LapCount}");
                _raceLeader = T($"Leader: #{focus + 1} {RaceNames[focus]}", $"Líder: #{focus + 1} {RaceNames[focus]}");
            }
            else
            {
                _raceHeading = T($"Lap {lap}/{NyuelRaceSimulation.LapCount} · Place {standing}/4",
                    $"Volta {lap}/{NyuelRaceSimulation.LapCount} · Posição {standing}/4");
                string best = RaceTime(bestTicks);
                _raceDetail = T($"Best lap   {best}", $"Recorde   {best}");
            }
            _raceSkipText = T($"Hold [{lift}] 3s to skip", $"Segure [{lift}] 3s para pular");
            _raceBoardState = state;
        }

        private string RaceLapText(int index, int ticks)
        {
            ref var row = ref _raceLapRows[index];
            string language = GameLanguage.CurrentCode;
            if (row.text == null || row.language != language || row.ticks != ticks)
            {
                string time = ticks > 0 ? RaceTime(ticks) : "--.--";
                row = (language, ticks, T($"Lap {index + 1}   {time}", $"Volta {index + 1}   {time}"));
            }
            return row.text;
        }

        private string RaceControlsText()
        {
            string left = BindingLabel(_move, direction: 3) ?? "A";
            string right = BindingLabel(_move, direction: 4) ?? "D";
            string jump = BindingLabel(_inventoryAction) ?? "I";
            string forward = InteractKey, back = CancelKey;
            var state = (GameLanguage.CurrentCode, left, right, jump, forward, back);
            if (_raceControlsText != null && state == _raceControlsState) return _raceControlsText;
            _raceControlsState = state;
            return _raceControlsText = T($"[{forward}] forward (tap to trot faster) · [{back}] back · [{jump}] jump · [{left}/{right}] steer",
                $"[{forward}] avançar (toque repetido: mais rápido) · [{back}] ré · [{jump}] pular · [{left}/{right}] virar");
        }

        private void DrawRaceHud(float width, float height)
        {
            if (_race == null) return;
            const float row = 44f, padding = WindowDesignSystem.Padding;
            int focus = _raceSpectating ? 0 : -1;
            if (_raceSpectating)
                for (int i = 1; i < _nyuelRacers.Length; i++)
                    if (_race.Standing(i) < _race.Standing(focus)) focus = i;
            var horse = _race.Horses[Mathf.Max(0, focus)];
            int lap = Mathf.Min(horse.Laps + 1, NyuelRaceSimulation.LapCount);
            int rows = (_raceSpectating ? 3 : 2 + NyuelRaceSimulation.LapCount) + 1;
            var panel = new Rect(18f, 18f, Mathf.Min(width - 36f, 360f), padding * 2f + rows * row);
            DrawDialogueFrame(panel, pageCorner: false);
            var line = WindowDesignSystem.Content(panel);
            line.height = row;
            void Row(string text, GUIStyle style)
            {
                DrawHudText(line, text, style);
                line.y += row;
            }
            RefreshRaceBoard(lap, focus, _raceSpectating ? 0 : _race.Standing(0), _race.BestLapTicks);
            Row(_raceHeading, _bodyStyle);
            Row(_raceDetail, _messageStyle);
            if (_raceSpectating)
                Row(_raceLeader, _messageStyle);
            else
                for (int i = 0; i < NyuelRaceSimulation.LapCount; i++)
                    Row(RaceLapText(i, horse.LapTimes[i]), _messageStyle);
            Row(_raceSkipText, _messageStyle);
            if (_raceSkipHeld > 0f && Event.current.type == EventType.Repaint)
            {
                float frac = Mathf.Clamp01(_raceSkipHeld / 3f);
                int pct = Mathf.RoundToInt(frac * 100f);
                var skipKey = (pct, GameLanguage.CurrentCode);
                if (_raceSkipPctText == null || _raceSkipPctKey != skipKey)
                {
                    _raceSkipPctKey = skipKey;
                    _raceSkipPctText = T("Skip ", "Pular ") + pct + "%";
                }
                var skipBox = new Rect(panel.xMax + 8f, panel.y + 4f, 112f, 28f);
                DrawHudFill(skipBox, new Color(0.03f, 0.06f, 0.16f, 0.88f));
                DrawHudBorder(skipBox, new Color(0.38f, 0.78f, 1f, 0.80f), 1f);
                var bar = new Rect(skipBox.x + 6f, skipBox.yMax - 9f, skipBox.width - 12f, 4f);
                DrawHudFill(bar, new Color(0.08f, 0.14f, 0.28f, 0.9f));
                DrawHudFill(new Rect(bar.x, bar.y, bar.width * frac, bar.height), new Color(0.52f, 0.86f, 1f, 1f));
                DrawHudText(new Rect(skipBox.x + 4f, skipBox.y + 1f, skipBox.width - 8f, 18f),
                    _raceSkipPctText, InventoryFitStyle(_messageStyle, 12, false), dialogue: true);
            }
            if (_raceScreen == RaceScreen.Countdown)
            {
                int seconds = Mathf.Max(1, Mathf.CeilToInt(_race.CountdownTicks / (float)NyuelRaceSimulation.TicksPerSecond));
                var cdKey = (seconds, GameLanguage.CurrentCode);
                if (_raceCountdownText == null || _raceCountdownKey != cdKey)
                {
                    _raceCountdownKey = cdKey;
                    _raceCountdownText = T($"Ready… {seconds}", $"Preparar… {seconds}");
                }
                _raceCountdownStyle ??= new GUIStyle(_bodyStyle)
                    { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.68f, 0.90f, 1f, 1f) } };
                float countdownWidth = Mathf.Min(width - 32f, 320f);
                float countdownHeight = Mathf.Max(76f, CachedTextHeight(_raceCountdownStyle, _raceCountdownText, countdownWidth - padding * 2f) + padding * 2f + 16f);
                var count = new Rect((width - countdownWidth) * 0.5f, height * 0.18f, countdownWidth, countdownHeight);
                DrawDialogueFrame(count, pageCorner: false);
                DrawHudText(WindowDesignSystem.Content(count), _raceCountdownText, _raceCountdownStyle);
            }
            if (_raceSpectating || (_raceScreen == RaceScreen.Racing && Time.unscaledTime >= _raceHintUntil)) return;
            string hint = RaceControlsText();
            float boxWidth = Mathf.Min(width - 24f, 520f);
            float textHeight = CachedTextHeight(_messageStyle, hint, boxWidth - padding * 2f);
            var box = new Rect((width - boxWidth) * 0.5f, height - textHeight - padding * 2f - 18f,
                boxWidth, textHeight + padding * 2f);
            DrawDialogueFrame(box, pageCorner: false);
            DrawHudText(WindowDesignSystem.Content(box), hint, _messageStyle, dialogue: true);
        }

        private void DrawRaceResults(float width, float height)
        {
            if (_race == null) return;
            float w = Mathf.Min(width - 24f, 460f);
            float boxHeight = Mathf.Min(height - 80f, 360f);
            var panel = new Rect((width - w) * 0.5f, (height - boxHeight) * 0.5f + 20f, w, boxHeight);
            BeginHudPanelMenu("race-results", panel);
            HudMenuLabel(T("Race results", "Resultado da corrida"), _bodyStyle);
            for (int place = 0; place < _race.FinishedCount; place++)
            {
                int rider = _race.Places[place];
                string you = rider == 0 && !_raceSpectating ? $" ({HeroName})" : string.Empty;
                HudMenuLabel($"{place + 1}.  #{rider + 1}  {RaceNames[rider]}{you}");
            }
            if (!_raceSpectating)
            {
                var koh = _race.Horses[0];
                if (koh.Laps >= NyuelRaceSimulation.LapCount)
                    HudMenuLabel(T($"Your time: {RaceTime(koh.TotalTicks)}", $"Seu tempo: {RaceTime(koh.TotalTicks)}"));
                if (_race.NewRecord)
                {
                    var prevCol = GUI.color;
                    GUI.color = prevCol * new Color(1f, 0.90f, 0.42f, 1f);
                    HudMenuLabel(T($"New lap record: {RaceTime(_race.BestLapTicks)}",
                        $"Novo recorde de volta: {RaceTime(_race.BestLapTicks)}"));
                    GUI.color = prevCol;
                }
            }
            {
                var prevCol = GUI.color;
                if (_racePrize > 0) GUI.color = prevCol * new Color(1f, 0.90f, 0.42f, 1f);
                HudMenuLabel(_racePrize > 0 ? T($"Winning ticket: +{_racePrize} G", $"Bilhete vencedor: +{_racePrize} G") :
                    T("No prize.", "Sem prêmio."));
                GUI.color = prevCol;
            }
            if (HudMenuButton(WithInteractHint("Return to the lobby", "Voltar à bilheteria"), selected: true) &&
                Time.unscaledTime >= _raceResultsReadyAt) ReturnFromRace();
            EndHudPanelMenu();
            DrawSpeakerWindow(panel, T("Race attendant", "Atendente da pista"));
        }

        private (int Pct, string Lang) _raceSkipPctKey;
        private string _raceSkipPctText;
        private (int Seconds, string Lang) _raceCountdownKey;
        private string _raceCountdownText;
        private GUIStyle _raceCountdownStyle;

        private void DrawRaceTickets(float width, float height)
        {
            float w = Mathf.Min(width - 24f, 480f);
            float boxHeight = Mathf.Min(height - 80f, 360f);
            var panel = new Rect((width - w) * 0.5f, height * 0.96f - boxHeight, w, boxHeight);
            BeginHudPanelMenu("race-tickets", panel);
            if (BoughtRaceTickets > 0)
            {
                int winner = TownSaveVariables.GetInt(RaceTicketWinner, -1);
                string selection;
                if ((uint)winner < RaceNames.Length) selection = $"#{winner + 1} {RaceNames[winner]}";
                else
                {
                    var bought = RacePairs[Mathf.Clamp(TownSaveVariables.GetInt(RaceTicketPair), 0, RacePairs.Length - 1)];
                    selection = $"{bought.A + 1}–{bought.B + 1}";
                }
                HudMenuLabel(T($"{BoughtRaceTickets} ticket(s) on {selection}. Payout: ×{TownSaveVariables.GetInt(RaceTicketOdds)}.",
                    $"{BoughtRaceTickets} bilhete(s) em {selection}. Prêmio: ×{TownSaveVariables.GetInt(RaceTicketOdds)}."), wrap: true);
                if (HudMenuButton(WithInteractHint("Back", "Voltar"), selected: true)) ConfirmRaceMenu();
            }
            else
            {
                HudMenuLabel(T($"{HeroName}, you're jockey number one. A ticket costs 100 G. Choose the winner.",
                    $"{HeroName}, você é o jóquei número um. Cada bilhete custa 100 G. Escolha o vencedor."), wrap: true);
                for (int i = 0; i < RaceNames.Length; i++)
                {
                    if (HudMenuButton($"#{i + 1} {RaceNames[i]}    ×{_raceOdds[i]}", _raceHorse == i, 28f))
                    {
                        _raceHorse = i;
                        PlayRetailSound(RetailSfx.Cursor);
                    }
                }
                if (HudFormRow(28f, out var count))
                {
                    bool prevEn = GUI.enabled;
                    GUI.enabled = prevEn && _raceTickets > 1;
                    if (HudFormButton(new Rect(count.x, count.y, 40f, count.height), "−", confirmSound: false))
                    {
                        _raceTickets = Mathf.Max(1, _raceTickets - 1);
                        PlayRetailSound(RetailSfx.Cursor);
                    }
                    GUI.enabled = prevEn;
                    DrawInventoryText(new Rect(count.x + 48f, count.y, count.width - 96f, count.height),
                        T($"Tickets: {_raceTickets} · {_raceTickets * RaceTicketPrice} G",
                            $"Bilhetes: {_raceTickets} · {_raceTickets * RaceTicketPrice} G"), _messageStyle);
                    GUI.enabled = prevEn && _raceTickets < RaceTicketLimit;
                    if (HudFormButton(new Rect(count.xMax - 40f, count.y, 40f, count.height), "+", confirmSound: false))
                    {
                        _raceTickets = Mathf.Min(RaceTicketLimit, _raceTickets + 1);
                        PlayRetailSound(RetailSfx.Cursor);
                    }
                    GUI.enabled = prevEn;
                }
                if (_gold >= _raceTickets * RaceTicketPrice)
                {
                    if (HudMenuButton(WithInteractHint("Buy tickets", "Comprar bilhetes"), selected: true)) ConfirmRaceMenu();
                }
                else HudMenuLabel(T("Not enough gold.", "Ouro insuficiente."));
                if (HudMenuButton(WithCancelHint("Leave", "Sair")))
                {
                    PlayRetailSound(RetailSfx.Cancel);
                    _raceScreen = RaceScreen.Closed;
                }
            }
            EndHudPanelMenu();
            if (BoughtRaceTickets == 0)
                DrawHudText(new Rect(panel.x + WindowDesignSystem.Padding,
                        panel.yMax - WindowDesignSystem.Padding - WindowDesignSystem.Footer,
                        panel.width - WindowDesignSystem.Padding * 2f - WindowDesignSystem.PageSize,
                        WindowDesignSystem.Footer),
                    T("Up/down: horse · left/right: tickets", "Cima/baixo: cavalo · esquerda/direita: bilhetes"),
                    _messageStyle);
            DrawWindowPageCorner(panel);
            DrawSpeakerWindow(panel, T("Ticket Clerk", "Bilheteria"));
        }
    }
}
