using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The retail bath cut-away of Koh's house: rooms 63/57/56 (TOWN.BIN modules 45/46/47 at 0x6FD800, 0x705000 and
    /// 0x71A000), their scripts, dialogue, positions and 30 Hz timings. Level 1 alternates between the plain bath and
    /// the visit of Kiku and Narder (module 45, 0x8001601C / 0x8001605E); levels 2 and 3 are the plain bath.
    /// Not decoded (remake choices): text speed, Koh's floor height in rooms 2 and 3 (0, from the collision rule),
    /// and the steam and water sounds, which are not reproduced. The visible rising steam is a remake addition.
    /// </summary>
    public sealed partial class TowerGameController
    {
        // Threshold mats recovered from the house meshes, before House 1's X mirroring.
        private static readonly Vector3[] HomeBathDoors = {
            new(21.5f,0f,13.5f), new(16.5f,0f,9.5f), new(19.5f,0f,9.5f)
        };
        // Room entry positions of the retail rooms (64 units per cell, z down).
        private static readonly Vector3[] HomeBathKoh = {
            new(0x220, 0x2d3, -16), new(0x140, 0x140, 0), new(0x1c0, 0x160, 0)
        };
        private static readonly Vector3 HomeBathStage = new(96f, 0f, 48f);
        private const string HomeBathVisitKey = "home.bath.l1.next";
        private const float HomeBathFrame = 1f / 30f, HomeBathFade = .25f, HomeBathTextSpeed = 42f;
        private const int BathFrontPose = 0, BathTurnedPose = 2; // koh-bath rows: groups 240 and 241

        private int _homeBathRank = -1, _homeBathPhase, _homeBathFrames, _homeBathBeginFrame;
        private float _homeBathTime, _homeBathClock;
        private HomeBathRoom _homeBathRoom;
        private HomeBathRoom.Actor _homeBathKoh;
        private readonly List<HomeBathRoom.Actor> _homeBathActors = new();
        private readonly Stack<IEnumerator> _homeBathScript = new();
        private bool _homeBathAwaitingButton, _homeBathButton, _homeBathDialogue;

        // Touching the bath mat starts the bath (like the hut passages); stays true until Koh walks off the mat,
        // so finishing the bath on the mat does not restart it.
        private bool _homeBathMatContact;
        private const float HomeBathTouchRadius = 0.75f;

        private Vector3 BathDoorPosition(int rank) => HomeLayoutPoint(rank, HomeBathDoors[rank]);

        private void BeginHomeBath(int rank)
        {
            if (!_player || rank < 0 || rank > 2 || _homeBathRank >= 0) return;
            _homeBathRank = rank;
            _homeBathPhase = 0;
            _homeBathTime = _homeBathClock = 0f;
            _homeBathFrames = 0;
            _homeBathBeginFrame = Time.frameCount;
            _townMomentum = Vector2.zero;
            _townJumpHeight = _townJumpVelocity = 0f;
            _message = string.Empty;
            if (AssetMode.IsReimagined && _sfxVolume > 0f)
            {
                if (!_townSplashClip) _townSplashClip = AssetMode.Load<AudioClip>("Sfx/Town/WaterStep");
                if (_townSplashClip) PlayPlacedClip(_townSplashClip, 0.35f, null, 0.74f);
            }
            ClearMessageLog();
            if (_playerLocomotion) _playerLocomotion.Present(Vector3.zero, 0f, false);
            if (_kohSprite) _kohSprite.SetAirborne(false);
        }

        private bool TickHomeBath(float deltaTime)
        {
            if (_homeBathRank < 0) return false;
            if (!_player || HouseIndex != _homeBathRank) { EndHomeBath(); return false; }
            _homeBathTime += deltaTime;
            if (_homeBathPhase == 0)
            {
                _fadeToBlack = Mathf.Clamp01(_homeBathTime / HomeBathFade);
                if (_homeBathTime < HomeBathFade) return true;
                if (!BuildHomeBathScene(_homeBathRank)) { EndHomeBath(); return true; }
                _homeBathPhase = 1; _homeBathTime = 0f;
            }
            if (_homeBathPhase == 1)
            {
                _fadeToBlack = 1f - Mathf.Clamp01(_homeBathTime / HomeBathFade);
                ReadHomeBathButton();
                _homeBathClock += Mathf.Min(deltaTime, .2f);
                bool running = true;
                while (running && _homeBathClock >= HomeBathFrame)
                {
                    _homeBathClock -= HomeBathFrame;
                    _homeBathFrames++;
                    foreach (var actor in _homeBathActors) actor.Step();
                    if (_homeBathTime >= HomeBathFade) running = StepHomeBathScript();
                }
                PresentHomeBath();
                if (running) return true;
                _homeBathPhase = 2; _homeBathTime = 0f;
                return true;
            }
            if (_homeBathPhase == 2)
            {
                _fadeToBlack = Mathf.Clamp01(_homeBathTime / HomeBathFade);
                PresentHomeBath();
                if (_homeBathTime < HomeBathFade) return true;
                LeaveHomeBathScene();
                _homeBathPhase = 3; _homeBathTime = 0f;
            }
            if (_homeBathPhase == 3)
            {
                _fadeToBlack = 1f - Mathf.Clamp01(_homeBathTime / HomeBathFade);
                if (_homeBathTime < HomeBathFade) return true;
                EndHomeBath();
                _health = _playerDefinition ? _playerDefinition.MaxHealth : 20;
                if (_player.TryGetComponent<CharacterStats>(out var stats)) stats.currentHealth = _health;
            }
            return true;
        }

        private bool BuildHomeBathScene(int rank)
        {
            _homeBathRoom = HomeBathRoom.Create(rank, HomeBathStage, HomeBathKoh[rank], transform);
            var image = AssetMode.LoadLocal<TextAsset>("Town/Retail/koh-bath");
            var atlas = _homeBathRoom != null && image ? _homeBathRoom.LoadPng(image.bytes) : null;
            if (!atlas)
            {
                Debug.LogError("Retail bath scene data is missing (Tools/build_home_bath_rooms.py).", this);
                return false;
            }
            _generated.Add(_homeBathRoom.Root);
            // The cut-away draws its own actor, bypassing KohSpriteView's HD pose selection.
            var hdBath = AssetMode.IsReimagined ? AssetMode.Load<Texture2D>("Tower/KohActionsHD/bath") : null;
            bool useHdBath = hdBath && hdBath.width == 576 && hdBath.height == 864;
            _homeBathKoh = _homeBathRoom.AddActor(HomeBathKoh[rank], useHdBath ? hdBath : atlas);
            _homeBathKoh.PixelScale = useHdBath ? 3f : 1f;
            _homeBathKoh.Pivot = new Vector2(.5f, 27f / 96f);
            // Raise Koh so his head sits cleanly above the water surface (water y: rank 1 = 1.00, rank 2 = 1.75;
            // sprite head top ~ anchor.y + 1.015) without moving the water, camera or retail ordering anchor.
            if (rank == 1) _homeBathKoh.VerticalOffset = .42f;
            else if (rank == 2) _homeBathKoh.VerticalOffset = 1.17f;
            SetHomeBathPose(BathFrontPose);
            _homeBathActors.Clear();
            _homeBathActors.Add(_homeBathKoh);
            AddHomeBathSteam(rank);

            bool visit = false;
            if (rank == 0)
            {
                // The first bath is quiet, the next one has visitors, and so on.
                visit = TownSaveVariables.GetInt(HomeBathVisitKey) != 0;
                TownSaveVariables.SetInt(HomeBathVisitKey, visit ? 0 : 1);
            }
            _homeBathScript.Clear();
            _homeBathScript.Push(visit ? HomeBathVisitScript() : HomeBathQuietScript(rank));
            return true;
        }

        /// <summary>Warm vapour over the water around Koh; the bigger tubs of the upgraded houses spread it wider.</summary>
        private void AddHomeBathSteam(int rank)
        {
            float reach = 1.3f + 0.35f * rank;
            var water = _homeBathRoom.WorldPoint(HomeBathKoh[rank]) + Vector3.up * 0.15f;
            SteamPlume.Create("Bath steam", _homeBathRoom.Root.transform, water, new SteamPlume.Settings
            {
                Puffs = 28 + 6 * rank, Spread = new Vector3(reach, 0.15f, reach * 0.65f), Rise = 1.8f, Life = 5f,
                StartSize = 0.7f, EndSize = 1.9f, Opacity = 0.26f, Sway = 0.25f
            }, overTop: true, sortingOrder: HomeBathRoom.OverlaySortingOrder);
        }

        private void SetHomeBathPose(int row)
        {
            int cell = Mathf.RoundToInt(96f * _homeBathKoh.PixelScale);
            _homeBathKoh.Frame = new RectInt(0, row * cell, cell, cell);
        }

        private void PresentHomeBath()
        {
            if (_homeBathRoom == null) return;
            _towerEntranceCameraActive = true;
            _homeBathRoom.Present(_gameCamera, _homeBathFrames);
        }

        private IEnumerator HomeBathQuietScript(int rank)
        {
            yield return BathWait(11);
            yield return BathSay(rank == 0
                ? T("Ooh, a bath is so relaxing.", "Ah, um banho é tão relaxante.")
                : T("This bath is so relaxing.", "Este banho é tão relaxante."));
            yield return BathButton();
            yield return BathWait(31);
        }

        private IEnumerator HomeBathVisitScript()
        {
            yield return BathWait(11);
            yield return BathSay(T("Ooh, a bath is so relaxing.", "Ah, um banho é tão relaxante."));
            yield return BathButton();
            yield return BathWait(21);
            var kiku = AddBathVisitor("kiku", new Vector3(0x88, 0x130, 0));
            var narder = AddBathVisitor("narder", new Vector3(0x88, 0x158, 0));
            yield return null;
            yield return null;
            kiku.WalkTo(0x380, kiku.Position.y, 0);
            narder.WalkTo(0x3a0, narder.Position.y, 4);
            yield return null;
            while (kiku.Moving || narder.Moving) yield return null;
            yield return BathWait(11);
            kiku.FaceTowards(_homeBathKoh.Position);
            ClearHomeBathDialogue();
            yield return BathSay(T("Oh, right there, see?", "Ah, bem ali, está vendo?"));
            yield return BathWait(21);
            narder.FaceTowards(_homeBathKoh.Position);
            yield return null;
            yield return BathSay(T("He's taking a bath.", "Ele está tomando banho."));
            yield return BathWait(11);
            SetHomeBathPose(BathTurnedPose);
            yield return BathWait(31);
            kiku.WalkTo(0x3c0, kiku.Position.y, -10);
            yield return null;
            narder.WalkTo(0x3e0, narder.Position.y, -14);
            yield return BathSay(T("Giggle.", "Hi, hi."));
            yield return BathWait(11);
            yield return null;
            while (kiku.Moving || narder.Moving) yield return null;
            kiku.WalkTo(0x5e0, kiku.Position.y, 16);
            yield return null;
            narder.WalkTo(0x5e0, narder.Position.y, 24);
            yield return BathSay(T("Eeeek. Giggle.", "Iiiih! Hi, hi."));
            yield return null;
            while (kiku.Moving) yield return null;
            kiku.Visible = false;
            while (narder.Moving) yield return null;
            narder.Visible = false;
            yield return null;
            yield return null;
            SetHomeBathPose(BathFrontPose);
            yield return BathWait(11);
            ClearHomeBathDialogue();
            yield return BathSay(T("[... but this feels good like\n this.]", "[... mas assim está tão\n gostoso.]"));
            yield return BathButton();
            yield return BathWait(31);
        }

        private HomeBathRoom.Actor AddBathVisitor(string bank, Vector3 position)
        {
            var atlas = AssetMode.Load<Texture2D>(RetailResidentBanks.Folder + bank);
            var data = AssetMode.Load<TextAsset>(RetailResidentBanks.Folder + bank);
            if (atlas && (!RetailTownResidentSpriteView.HasHdResidentArt(bank) || !AssetMode.IsReimagined))
                atlas.filterMode = FilterMode.Point;
            var actor = _homeBathRoom.AddActor(position);
            if (!actor.UseBank(atlas, data, RetailResidentBanks.Folder + bank)) actor.Visible = false;
            _homeBathActors.Add(actor);
            return actor;
        }

        private bool StepHomeBathScript()
        {
            while (_homeBathScript.Count > 0)
            {
                var step = _homeBathScript.Peek();
                if (!step.MoveNext()) { _homeBathScript.Pop(); continue; }
                if (step.Current is IEnumerator nested) { _homeBathScript.Push(nested); continue; }
                return true;
            }
            return false;
        }

        private static IEnumerator BathWait(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        private float EffectiveHomeBathTextSpeed => _textSpeed == 1 ? HomeBathTextSpeed * 2f : HomeBathTextSpeed;

        private bool HomeBathTextTyping => _homeBathDialogue && _dialogueLine != null && !InstantDialogueText &&
            (Time.unscaledTime - _dialogueStarted) * EffectiveHomeBathTextSpeed < _dialogueLine.Length;

        /// <summary>Adds a line to the open window (it keeps earlier lines until the script clears it).</summary>
        private IEnumerator BathSay(string text)
        {
            string shown = _homeBathDialogue && !string.IsNullOrEmpty(_dialogueLine) ? _dialogueLine + "\n" : string.Empty;
            _homeBathDialogue = true;
            _townObjectDialogueOpen = true;
            _dialogueSpeaker = null;
            _dialoguePortrait = null;
            _dialogueLine = shown + ResolveHeroName(text);
            _visibleDialogue = string.Empty;
            _dialogueStarted = Time.unscaledTime - shown.Length / EffectiveHomeBathTextSpeed;
            _dialogueTextScroll = Vector2.zero;
            while (HomeBathTextTyping) yield return null;
        }

        private IEnumerator BathButton()
        {
            _homeBathButton = false;
            _homeBathAwaitingButton = true;
            while (!_homeBathButton) yield return null;
            _homeBathAwaitingButton = false;
        }

        private void ReadHomeBathButton()
        {
            if (Time.frameCount == _homeBathBeginFrame) return;
            bool pressed = _interact?.WasPressedThisFrame() == true ||
                Mouse.current?.leftButton.wasPressedThisFrame == true ||
                Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true;
            if (!pressed) return;
            if (HomeBathTextTyping)
                _dialogueStarted = Time.unscaledTime - _dialogueLine.Length / EffectiveHomeBathTextSpeed - 1f;
            else if (_homeBathAwaitingButton) _homeBathButton = true;
        }

        private void ClearHomeBathDialogue()
        {
            if (!_homeBathDialogue) return;
            _homeBathDialogue = false;
            _townObjectDialogueOpen = false;
            _dialogueLine = null;
            _visibleDialogue = string.Empty;
        }

        private void LeaveHomeBathScene()
        {
            ClearHomeBathDialogue();
            _homeBathAwaitingButton = false;
            _homeBathScript.Clear();
            _homeBathActors.Clear();
            _homeBathKoh = null;
            if (_homeBathRoom != null)
            {
                if (_homeBathRoom.Root) _generated.Remove(_homeBathRoom.Root);
                _homeBathRoom.Dispose();
                _homeBathRoom = null;
            }
            ResetEntranceCamera();
            if (_player) UpdateCameraFollow(snap: true);
        }

        private void EndHomeBath()
        {
            if (_homeBathRank < 0) return;
            _homeBathRank = -1;
            _fadeToBlack = 0f;
            LeaveHomeBathScene();
        }
    }
}
