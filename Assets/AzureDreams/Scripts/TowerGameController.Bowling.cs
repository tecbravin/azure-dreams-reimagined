using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string BowlingInterior = "Interior_0c_alley";
        private const int BowlingPinCount = 8;
        private const float BowlingStartZ = 17.6f;
        private const float BowlingLaneEdge = 1.58f;
        private const float BowlingPhysicsStep = 1f / 60f;
        private static readonly float[] BowlingLaneCenters = { 16f, 23f };
        // Eight challenges, each with one roll and a different eight-pin arrangement.
        private static readonly string[][] BowlingPatterns =
        {
            new[] { "..X..", ".XXX.", ".XXXX" },
            new[] { "..X..", ".XXX.", "XXXX." },
            new[] { ".XX..", "..XX.", "...XX", "..XX." },
            new[] { "..XX.", "..XX.", ".XX..", ".XX.." },
            new[] { "..XX.", ".XX..", ".XX..", "..XX." },
            new[] { "..X..", ".XXX.", "..XX.", "..XX." },
            new[] { "..X..", "..XXX", "..XX.", ".XX.." },
            new[] { ".XX..", ".XXX.", "..XXX" },
        };

        private enum BowlingPhase { Closed, Menu, Rules, Pickup, Position, Aim, Spin, Rolling, Score, Results }
        private sealed class BowlingPin
        {
            public GameObject View;
            public ArcadeOriginalSpriteView SpriteView;
            public Vector2 Position, Velocity;
            public float Fall;
            public bool Down;
        }

        private sealed class BowlingLane
        {
            public GameObject Ball;
            public BowlingPin[] Pins;
        }

        private readonly BowlingLane[] _bowlingLanes = new BowlingLane[2];
        private BowlingPhase _bowlingPhase;
        private int _bowlingLane, _bowlingMenuChoice, _bowlingFrame, _bowlingScore, _bowlingKnocked;
        private Vector2 _bowlingBallPosition, _bowlingBallVelocity, _bowlingFacing;
        private Vector3 _bowlingReturnPosition;
        private float _bowlingPosition, _bowlingAim, _bowlingSpin, _bowlingPhaseStarted, _bowlingSettleRemaining, _bowlingAccumulator;
        private bool _bowlingPositioned, _bowlingBallStopped;
        private GameObject _bowlingGuide;
        private MaterialPropertyBlock _bowlingTint;

        private bool InBowlingAlley => _interior && _interior.interiorId == BowlingInterior;
        private BowlingLane ActiveBowlingLane => _bowlingLanes[_bowlingLane];
        private float BowlingCenter => BowlingLaneCenters[_bowlingLane];
        private bool HoldingBowlingBall => _bowlingPhase is BowlingPhase.Position or BowlingPhase.Aim or BowlingPhase.Spin;

        // Farthest view while a game is on; the player's own zoom comes back afterwards.
        private float _bowlingPreviousZoom = 1f;

        private void ResetBowling()
        {
            if (_bowlingPositioned) _cameraZoom = _bowlingPreviousZoom;
            _bowlingPhase = BowlingPhase.Closed;
            _bowlingPositioned = false;
            _bowlingGuide = null;
            for (int i = 0; i < _bowlingLanes.Length; i++) _bowlingLanes[i] = null;
        }

        private void SetupBowling()
        {
            if (!InBowlingAlley) return;
            foreach (var npc in _townPeople)
            {
                if (!npc) continue;
                bool attendant = npc.npcId == "fur";
                bool gambler = npc.npcId == "monster_shop_hunter";
                if (attendant || gambler)
                {
                    npc.npcId = attendant ? "bowling_attendant" : "bowling_gambler";
                    if (npc.TryGetComponent<CharacterStats>(out var stats))
                    {
                        stats.displayName = attendant ? T("Attendant", "Atendente") : T("Gambler", "Apostador");
                        stats.portraitTexture = null;
                    }
                    // The bowling gambler is Bet: her field sprite here, her HD portrait in FindDialoguePortrait.
                    if (gambler) RetailResidentBanks.ApplyBank(npc.gameObject, "bet");
                    if (attendant) npc.GetComponent<RetailTownResidentSpriteView>()?.SetBlackHair();
                }
                npc.dialogueLines = attendant ? new[]
                {
                    T("Welcome to the bowling center. Do you want to try Bowling?",
                        "Bem-vindo ao salão de boliche. Quer jogar?")
                } : gambler ? BowlingGamblerLines(
                    T("I've done this game enough to know it inside out.", "Já joguei tanto que conheço o jogo de trás para frente."),
                    T("I'm pretty good when it comes to placing bets.", "Sou muito bom quando o assunto é apostar.")) : new[]
                {
                    T($"{HeroName}, this bowling center is really fun, isn't it?", $"{HeroName}, este boliche é bem divertido, não acha?"),
                    npc.npcId == "hush"
                        ? T($"{HeroName}, I've got no idea that Bet is secretly training, get the hint?",
                            $"{HeroName}, eu não sei de nada sobre a Bet estar treinando escondida, entendeu?")
                        : T("Those two seem to really enjoy this bowling center.", "Aqueles dois parecem gostar muito deste boliche.")
                };
            }

            for (int i = 0; i < _bowlingLanes.Length; i++)
            {
                float center = BowlingLaneCenters[i];
                var lane = new BowlingLane { Pins = new BowlingPin[BowlingPinCount] };
                var launch = new Vector2(center, BowlingStartZ);
                Vector3 ballOrigin = BowlingWorld(launch, 0.25f);
                lane.Ball = new GameObject("Living bowling ball");
                lane.Ball.transform.position = ballOrigin;
                var body = BowlingPart(PrimitiveType.Sphere, "Ball body", ballOrigin, Vector3.one * 0.48f, new Color(0.23f, 0.42f, 0.3f));
                body.transform.SetParent(lane.Ball.transform, true);
                body.AddComponent<BowlingBallHdView>().Configure(body.GetComponent<Renderer>());
                for (int eye = -1; eye <= 1; eye += 2)
                {
                    var view = BowlingPart(PrimitiveType.Sphere, "Ball eye",
                        ballOrigin + new Vector3(eye * 0.08f, 0.04f, 0.20f),
                        new Vector3(0.065f, 0.085f, 0.045f), new Color(0.94f, 0.86f, 0.55f));
                    view.transform.SetParent(lane.Ball.transform, true);
                }
                lane.Ball.transform.SetParent(_interior.transform, true);

                for (int pin = 0; pin < lane.Pins.Length; pin++)
                {
                    Vector3 origin = BowlingWorld(new Vector2(center, 10.5f), 0.02f);
                    var pinRoot = new GameObject("Mushrom pin " + (pin + 1));
                    pinRoot.transform.SetParent(_interior.transform, false);
                    pinRoot.transform.position = origin;
                    pinRoot.transform.localScale = Vector3.one * 0.55f;
                    var sprite = pinRoot.AddComponent<ArcadeOriginalSpriteView>();
                    if (!sprite.Configure("Town/Minigames/BowlingPins"))
                        throw new System.InvalidOperationException("Missing original BowlingPins sprite bank.");
                    lane.Pins[pin] = new BowlingPin { View = pinRoot, SpriteView = sprite };
                }
                _bowlingLanes[i] = lane;
                PlaceBowlingPins(i, 0);
            }

            _bowlingGuide = BowlingPart(PrimitiveType.Cube, "Bowling aim line", Vector3.zero, Vector3.one,
                new Color(0.07f, 0.045f, 0.025f));
            _bowlingGuide.SetActive(false);
        }

        private GameObject BowlingPart(PrimitiveType type, string label, Vector3 point, Vector3 size, Color color)
        {
            var obj = CreatePrimitive(type, label, point, size, null, false);
            _bowlingTint ??= new MaterialPropertyBlock();
            _bowlingTint.SetColor("_BaseColor", color);
            _bowlingTint.SetColor("_Color", color);
            obj.GetComponent<Renderer>().SetPropertyBlock(_bowlingTint);
            return obj;
        }

        private Vector3 BowlingWorld(Vector2 point, float lift)
        {
            Vector3 world = new(point.x, 0f, point.y);
            world.y = TownTerrainHeight(world) + lift;
            return world;
        }

        private void PlaceBowlingPins(int laneIndex, int frame)
        {
            var lane = _bowlingLanes[laneIndex];
            var pattern = BowlingPatterns[frame];
            int index = 0;
            for (int row = 0; row < pattern.Length; row++)
                for (int x = 0; x < pattern[row].Length; x++)
                {
                    if (pattern[row][x] != 'X') continue;
                    var pin = lane.Pins[index++];
                    pin.Position = new Vector2(BowlingLaneCenters[laneIndex] + (x - 2) * 0.46f, 11.55f - row * 0.46f);
                    pin.Velocity = Vector2.zero;
                    pin.Fall = 0f;
                    pin.Down = false;
                    pin.View.transform.SetPositionAndRotation(BowlingWorld(pin.Position, 0.02f), Quaternion.identity);
                    pin.SpriteView?.Play("idle");
                }
        }

        private bool TryBowlingInteraction()
        {
            if (!InBowlingAlley || !_player) return false;
            var p = _player.transform.position;
            int lane = Mathf.Abs(p.x - BowlingLaneCenters[0]) <= Mathf.Abs(p.x - BowlingLaneCenters[1]) ? 0 : 1;
            bool atLane = Mathf.Abs(p.x - BowlingLaneCenters[lane]) < 1.25f && Mathf.Abs(p.z - BowlingStartZ) < 1.35f;
            var attendant = _townPeople.Find(person => person && person.npcId == "bowling_attendant");
            Vector3 toClerk = attendant ? attendant.transform.position - p : Vector3.positiveInfinity;
            bool atCounter = toClerk.x * toClerk.x + toClerk.z * toClerk.z < 2.4f;
            if (!atLane && !atCounter) return false;
            _bowlingLane = lane;
            _bowlingMenuChoice = 0;
            SetBowlingPhase(BowlingPhase.Menu);
            _message = string.Empty;
            PlayRetailSound(RetailSfx.Confirm);
            return true;
        }

        private void SetBowlingPhase(BowlingPhase phase)
        {
            _bowlingPhase = phase;
            _bowlingPhaseStarted = Time.unscaledTime;
        }

        private void BeginBowling()
        {
            SeeBookPage(MushromPage);
            SeeBookPage(MalilingPage);
            _bowlingReturnPosition = _player.transform.position;
            _bowlingFacing = _townFacing;
            if (!_bowlingPositioned) _bowlingPreviousZoom = _cameraZoom;
            _cameraZoom = 1.8f; // farthest view allowed by ReadCameraZoom
            _bowlingPositioned = true;
            _bowlingFrame = 0;
            _bowlingScore = 0;
            SetupBowlingFrame();
        }

        private void SetupBowlingFrame()
        {
            _bowlingPosition = 0f;
            _bowlingAim = 0f;
            _bowlingSpin = 0f;
            _bowlingKnocked = 0;
            PlaceBowlingPins(_bowlingLane, _bowlingFrame);
            SetBowlingPhase(BowlingPhase.Pickup);
            PresentBowlingPosition();
            UpdateCameraFollow(snap: true);
        }

        private void EndBowling()
        {
            if (_bowlingPositioned)
            {
                if (_bowlingGuide) _bowlingGuide.SetActive(false);
                PlaceBowlingPins(_bowlingLane, 0);
                ActiveBowlingLane.Ball.transform.SetPositionAndRotation(
                    BowlingWorld(new Vector2(BowlingCenter, BowlingStartZ), 0.25f), Quaternion.identity);
                _player.transform.position = _bowlingReturnPosition;
                _playerCell = new Vector2Int(Mathf.RoundToInt(_bowlingReturnPosition.x), Mathf.RoundToInt(_bowlingReturnPosition.z));
                _townFacing = _bowlingFacing;
                if (_kohSprite) _kohSprite.SetFacing(_townFacing);
                _cameraZoom = _bowlingPreviousZoom;
                _bowlingPositioned = false;
            }
            SetBowlingPhase(BowlingPhase.Closed);
            UpdateCameraFollow(snap: true);
        }

        private bool HandleBowlingInput()
        {
            if (_bowlingPhase == BowlingPhase.Closed) return false;
            if (!InBowlingAlley) { ResetBowling(); return false; }
            ReadCameraZoom();
            if (_bowlingPhase == BowlingPhase.Rolling)
            {
                _bowlingAccumulator += Mathf.Min(Time.unscaledDeltaTime, 0.10f);
                while (_bowlingAccumulator >= BowlingPhysicsStep && _bowlingPhase == BowlingPhase.Rolling)
                {
                    _bowlingAccumulator -= BowlingPhysicsStep;
                    TickBowlingBall(BowlingPhysicsStep);
                }
                return true;
            }
            if (_cancel?.WasPressedThisFrame() == true)
            {
                if (_bowlingPhase == BowlingPhase.Rules) SetBowlingPhase(BowlingPhase.Menu);
                else EndBowling();
                PlayRetailSound(RetailSfx.Cancel);
                return true;
            }

            if (_bowlingPhase == BowlingPhase.Menu && InputAvailable)
            {
                if (MenuDirectionPressed(2)) _bowlingMenuChoice = (_bowlingMenuChoice + 1) % 3;
                if (MenuDirectionPressed(1)) _bowlingMenuChoice = (_bowlingMenuChoice + 2) % 3;
            }
            if (_bowlingPhase == BowlingPhase.Position)
            {
                float direction = ReadMove().x;
                float screenRight = _gameCamera && _gameCamera.transform.right.x < 0f ? -1f : 1f;
                _bowlingPosition = Mathf.Clamp(_bowlingPosition + direction * screenRight * Time.unscaledDeltaTime * 1.9f, -1.32f, 1.32f);
                PresentBowlingPosition();
            }
            else if (_bowlingPhase == BowlingPhase.Aim)
            {
                _bowlingAim = Mathf.Sin((Time.unscaledTime - _bowlingPhaseStarted) * 2.2f) * 0.32f;
                PresentBowlingAim();
            }
            else if (_bowlingPhase == BowlingPhase.Spin)
                _bowlingSpin = Mathf.Sin((Time.unscaledTime - _bowlingPhaseStarted) * 2.65f);

            if (_interact?.WasPressedThisFrame() == true) AdvanceBowling();
            return true;
        }

        private void AdvanceBowling()
        {
            PlayRetailSound(RetailSfx.Confirm);
            switch (_bowlingPhase)
            {
                case BowlingPhase.Menu:
                    if (_bowlingMenuChoice == 0) BeginBowling();
                    else if (_bowlingMenuChoice == 1) SetBowlingPhase(BowlingPhase.Rules);
                    else EndBowling();
                    break;
                case BowlingPhase.Rules: SetBowlingPhase(BowlingPhase.Menu); break;
                case BowlingPhase.Pickup: SetBowlingPhase(BowlingPhase.Position); PresentBowlingPosition(); break;
                case BowlingPhase.Position: SetBowlingPhase(BowlingPhase.Aim); PresentBowlingAim(); break;
                case BowlingPhase.Aim: SetBowlingPhase(BowlingPhase.Spin); break;
                case BowlingPhase.Spin: LaunchBowlingBall(); break;
                case BowlingPhase.Score:
                    if (++_bowlingFrame < BowlingPatterns.Length) SetupBowlingFrame();
                    else ShowBowlingResults();
                    break;
                case BowlingPhase.Results: EndBowling(); break;
            }
        }

        private const string BowlingBestKey = "bowling.best";

        private static string[] BowlingGamblerLines(params string[] prefix)
        {
            int best = TownSaveVariables.GetInt(BowlingBestKey);
            var boast = BetBoast(($"My record is {BetBowlingRecord} pins, yours is {best}.",
                $"O meu recorde são {BetBowlingRecord} pinos, o seu é {best}."), best > BetBowlingRecord);
            var result = new List<string>(prefix.Length + 4);
            for (int i = 0; i < prefix.Length; i++) result.Add(prefix[i]);
            foreach (var line in boast) result.Add(T(line.English, line.Portuguese));
            return result.ToArray();
        }

        private void ShowBowlingResults()
        {
            if (_bowlingScore > TownSaveVariables.GetInt(BowlingBestKey))
            {
                TownSaveVariables.SetInt(BowlingBestKey, _bowlingScore);
                PersistTownProgress();
            }
            var gambler = _townPeople.Find(person => person && person.npcId == "bowling_gambler");
            if (gambler)
            {
                string reaction = _bowlingScore == BowlingPinCount * BowlingPatterns.Length
                    ? T("Wow, you're really something. You're not some famous gamer by chance, are you?",
                        "Uau, você joga muito. Por acaso você é algum jogador famoso?")
                    : _bowlingScore >= 32
                        ? T($"{_bowlingScore} pins! Not bad at all.", $"{_bowlingScore} pinos! Nada mal.")
                        : T("Well, good try. But you've got promise.", "Boa tentativa. Você tem potencial.");
                gambler.dialogueLines = BowlingGamblerLines(reaction);
            }
            SetBowlingPhase(BowlingPhase.Results);
        }

        private void PresentBowlingPosition()
        {
            var point = new Vector2(BowlingCenter + _bowlingPosition, BowlingStartZ);
            _player.transform.position = BowlingWorld(point + Vector2.up * 0.58f, TownActorFootOffset);
            _townFacing = Vector2.down;
            if (_kohSprite) _kohSprite.SetFacing(_townFacing);
            ActiveBowlingLane.Ball.transform.position = BowlingWorld(point, _bowlingPhase == BowlingPhase.Pickup ? 0.25f : 0.66f);
        }

        // While Koh holds the ball (position/aim/spin) it rides in his raised hand.
        private void PresentBowlingBallInHand()
        {
            if (!HoldingBowlingBall || !_kohSprite || !_player || ActiveBowlingLane?.Ball == null) return;
            Vector3 hand = _kohSprite.LiftHandPosition(_gameCamera, _townFacing);
            ActiveBowlingLane.Ball.transform.position = hand + Vector3.up * 0.24f;
        }

        private void PresentBowlingAim()
        {
            Vector3 direction = new(Mathf.Sin(_bowlingAim), 0f, -Mathf.Cos(_bowlingAim));
            var origin = BowlingWorld(new Vector2(BowlingCenter + _bowlingPosition, BowlingStartZ), 0.055f);
            _bowlingGuide.transform.SetPositionAndRotation(origin + direction * 1.55f, Quaternion.LookRotation(direction));
            _bowlingGuide.transform.localScale = new Vector3(0.043f, 0.022f, 3.1f);
            _bowlingGuide.SetActive(true);
        }

        private void LaunchBowlingBall()
        {
            _bowlingBallPosition = new Vector2(BowlingCenter + _bowlingPosition, BowlingStartZ);
            _bowlingBallVelocity = new Vector2(Mathf.Sin(_bowlingAim), -Mathf.Cos(_bowlingAim)) * 6.75f;
            _bowlingBallStopped = false;
            _bowlingAccumulator = 0f;
            _bowlingGuide.SetActive(false);
            SetBowlingPhase(BowlingPhase.Rolling);
        }

        private void TickBowlingBall(float dt)
        {
            var lane = ActiveBowlingLane;
            // The lane objects are destroyed when the alley unloads (or the lane was reset) mid-roll.
            if (lane == null || !lane.Ball || lane.Pins == null) { ResetBowling(); return; }
            if (!_bowlingBallStopped)
            {
                _bowlingBallVelocity.x += _bowlingSpin * 1.65f * dt;
                _bowlingBallPosition += _bowlingBallVelocity * dt;
                if (Mathf.Abs(_bowlingBallPosition.x - BowlingCenter) <= BowlingLaneEdge)
                    foreach (var pin in lane.Pins)
                    {
                        Vector2 offset = pin.Position - _bowlingBallPosition;
                        if (pin.Down || offset.sqrMagnitude > 0.37f * 0.37f) continue;
                        KnockBowlingPin(pin, _bowlingBallVelocity * 0.50f + offset.normalized * 1.4f);
                        _bowlingBallVelocity *= 0.91f;
                    }

                var ball = lane.Ball.transform;
                bool gutter = Mathf.Abs(_bowlingBallPosition.x - BowlingCenter) > BowlingLaneEdge;
                ball.position = BowlingWorld(_bowlingBallPosition, gutter ? 0.11f : 0.25f);
                ball.Rotate(Vector3.right, _bowlingBallVelocity.magnitude * dt * 230f, Space.World);
                if (_bowlingBallPosition.y < 8.7f || gutter)
                {
                    _bowlingBallStopped = true;
                    _bowlingSettleRemaining = 0.95f;
                }
            }

            foreach (var pin in lane.Pins)
            {
                if (!pin.Down) continue;
                pin.Fall = Mathf.Min(1f, pin.Fall + dt * 4.8f);
                pin.Position += pin.Velocity * dt;
                if (pin.Velocity.sqrMagnitude > 0.30f)
                {
                    foreach (var other in lane.Pins)
                    {
                        Vector2 offset = other.Position - pin.Position;
                        if (other.Down || offset.sqrMagnitude >= 0.42f * 0.42f) continue;
                        KnockBowlingPin(other, pin.Velocity * 0.64f + offset.normalized * 1.15f);
                        pin.Velocity *= 0.78f;
                    }
                }

                var axis = new Vector3(pin.Velocity.y, 0f, -pin.Velocity.x);
                pin.View.transform.position = BowlingWorld(pin.Position, 0.025f);
                if (axis.sqrMagnitude > 0.0001f && !pin.SpriteView)
                    pin.View.transform.rotation = Quaternion.AngleAxis(pin.Fall * 89f, axis.normalized);
                pin.Velocity *= Mathf.Exp(-2.1f * dt);
            }

            if (_bowlingBallStopped && (_bowlingSettleRemaining -= dt) <= 0f)
            {
                _bowlingScore += _bowlingKnocked;
                if (_bowlingKnocked == BowlingPinCount) PlayRetailSound(RetailSfx.Restore); // the original record/prize jingle
                SetBowlingPhase(BowlingPhase.Score);
            }
        }

        private void KnockBowlingPin(BowlingPin pin, Vector2 velocity)
        {
            if (_bowlingKnocked++ == 0) PlayRetailSound(RetailSfx.Hit);
            else PlayBowlingPinClatter(pin.View ? pin.View.transform.position : (Vector3?)null);
            pin.Down = true;
            pin.Velocity = velocity;
            pin.SpriteView?.Play("hit");
        }

        private Vector3 FrameBowlingCamera(Vector3 original)
        {
            if (_bowlingPhase is not (BowlingPhase.Rolling or BowlingPhase.Score or BowlingPhase.Results) ||
                ActiveBowlingLane?.Ball == null) return original;
            return ActiveBowlingLane.Ball.transform.position - Vector3.forward * 0.5f;
        }

        private GUIStyle _bowlingActionStyle;

        private (string, int, int, BowlingPhase, int, string) _bowlingTextState;
        private string _bowlingScoreText, _bowlingActionText;

        private void RefreshBowlingText()
        {
            string key = _bowlingPhase == BowlingPhase.Rolling ? null : InteractKey;
            var state = (GameLanguage.CurrentCode, _bowlingFrame, _bowlingScore, _bowlingPhase, _bowlingKnocked, key);
            if (_bowlingActionText != null && state == _bowlingTextState) return;
            _bowlingScoreText = T($"Frame {Mathf.Min(_bowlingFrame + 1, 8)}/8\nPins: {_bowlingScore}/64",
                $"Rodada {Mathf.Min(_bowlingFrame + 1, 8)}/8\nPinos: {_bowlingScore}/64");
            string prompt = _bowlingPhase switch
            {
                BowlingPhase.Pickup => T("Pick up the ball", "Pegar a bola"),
                BowlingPhase.Position => T("Move left or right and confirm your position", "Mova-se para os lados e confirme a posição"),
                BowlingPhase.Aim => T("Lock the aim", "Travar a direção"),
                BowlingPhase.Spin => T("Set the spin and bowl", "Definir o efeito e lançar"),
                BowlingPhase.Rolling => T("Ball in play…", "Bola em jogo…"),
                BowlingPhase.Score when _bowlingKnocked == BowlingPinCount => T("Strike! Next frame", "Strike! Próxima rodada"),
                BowlingPhase.Score => T($"{_bowlingKnocked} pins. Continue", $"{_bowlingKnocked} pinos. Continuar"),
                _ => T("Finish game", "Encerrar partida")
            };
            _bowlingActionText = _bowlingPhase == BowlingPhase.Rolling ? prompt : $"{prompt} [{key}]";
            _bowlingTextState = state;
        }

        private bool DrawBowling(float width, float height)
        {
            if (_bowlingPhase == BowlingPhase.Closed) return false;
            if (_bowlingPhase is BowlingPhase.Menu or BowlingPhase.Rules)
            {
                bool rulesPage = _bowlingPhase == BowlingPhase.Rules;
                string title = T("Bowling Center", "Salão de boliche");
                string intro = rulesPage
                    ? T("Pick up the living ball. Move left or right to choose where to bowl. Confirm when the black line points where you want the ball to go, then confirm again to set the spin. Each of the eight layouts gives you one roll.",
                        "Pegue a bola viva. Mova-se para a esquerda ou direita para escolher de onde jogar. Confirme quando a linha preta apontar para onde quer lançar. Confirme de novo para definir o efeito. Você tem um lançamento em cada uma das oito formações.")
                    : T("Welcome to the bowling center. Do you want to try Bowling?", "Bem-vindo ao salão de boliche. Quer jogar?");
                // Narrow panel with wrapped text; its height follows the text so every line is shown.
                float panelWidth = Mathf.Min(width - 32f, rulesPage ? 440f : 360f);
                float textWidth = panelWidth - WindowDesignSystem.Padding * 2f - 16f;
                float textHeight = CachedTextHeight(InventoryFitStyle(_bodyStyle, _bodyStyle.fontSize, true), title, textWidth) +
                    CachedTextHeight(InventoryFitStyle(_messageStyle, _messageStyle.fontSize, true), intro, textWidth);
                float panelHeight = Mathf.Min(height - 24f, textHeight + (rulesPage ? 44f : 3f * 44f) + 5f * HudRowGap +
                    WindowDesignSystem.Padding * 2f + WindowDesignSystem.Footer + 20f);
                var panel = new Rect((width - panelWidth) * 0.5f, (height - panelHeight) * 0.5f, panelWidth, panelHeight);
                BeginHudPanelMenu("bowling", panel);
                HudMenuLabel(title, _bodyStyle, wrap: true);
                HudMenuLabel(intro, wrap: true);
                if (_bowlingPhase == BowlingPhase.Menu)
                {
                    DrawBowlingChoice(0, T("Yes, let me try.", "Sim, quero jogar."));
                    DrawBowlingChoice(1, T("Explain the game.", "Explique as regras."));
                    DrawBowlingChoice(2, T("No, not today.", "Não, hoje não."));
                }
                else
                {
                    if (HudMenuButton(WithInteractHint("Back", "Voltar"), selected: true, height: 44f)) AdvanceBowling();
                }
                EndHudPanelMenu();
                return true;
            }

            var body = InventoryFitStyle(_bodyStyle, _bodyStyle.fontSize, true);
            var message = InventoryFitStyle(_messageStyle, _messageStyle.fontSize, true);
            RefreshBowlingText();
            string score = _bowlingScoreText;
            string action = _bowlingActionText;
            // Narrow box: long instructions break into lines instead of stretching across the lane.
            _bowlingActionStyle ??= new GUIStyle(GUI.skin.button) { padding = new RectOffset(10, 10, 6, 6) };
            _bowlingActionStyle.font = message.font;
            _bowlingActionStyle.fontSize = message.fontSize;
            _bowlingActionStyle.wordWrap = true;
            _bowlingActionStyle.alignment = TextAnchor.MiddleCenter;
            float hudWidth = Mathf.Min(width - 32f, 280f);
            float scoreHeight = CachedTextHeight(body, score, hudWidth - 24f) + 8f;
            float actionHeight = Mathf.Max(44f, CachedTextHeight(message, action, hudWidth - 24f - 24f) + 16f);
            float spinHeight = _bowlingPhase == BowlingPhase.Spin ? 28f : 0f;
            var hud = new Rect(16f, 18f, hudWidth, scoreHeight + actionHeight + spinHeight + 32f);
            DrawDialogueFrame(hud, pageCorner: false);
            var content = WindowDesignSystem.Content(hud);
            DrawHudText(new Rect(content.x, content.y, content.width, scoreHeight), score, body);
            if (_bowlingPhase == BowlingPhase.Spin && Event.current.type == EventType.Repaint)
            {
                var bar = new Rect(content.x, content.y + scoreHeight + 6f, content.width, 10f);
                DrawHudFill(bar, new Color(0.06f, 0.12f, 0.24f, 0.92f));
                DrawHudBorder(bar, new Color(0.38f, 0.78f, 1f, 0.78f), 1f);
                DrawHudFill(new Rect(bar.center.x - 1f, bar.y + 1f, 2f, bar.height - 2f), new Color(0.76f, 0.92f, 1f, 0.45f));
                var pointer = new Rect(bar.center.x + _bowlingSpin * (bar.width * 0.5f - 5f) - 3f, bar.y - 2f, 6f, 14f);
                DrawHudFill(pointer, new Color(0.56f, 0.88f, 1f, 1f));
                DrawHudBorder(pointer, new Color(0.92f, 0.98f, 1f, 0.95f), 1f);
            }
            if (_bowlingPhase == BowlingPhase.Rolling)
                DrawHudText(new Rect(content.x, content.y + scoreHeight + spinHeight + 8f, content.width, actionHeight), action, message);
            else if (DrawInventoryButton(new Rect(content.x, content.y + scoreHeight + spinHeight + 8f, content.width, actionHeight), action, true, _bowlingActionStyle))
                AdvanceBowling();
            return true;
        }

        private void DrawBowlingChoice(int index, string label)
        {
            if (!HudMenuButton(label, _bowlingMenuChoice == index, 44f)) return;
            _bowlingMenuChoice = index;
            AdvanceBowling();
        }
    }
}
