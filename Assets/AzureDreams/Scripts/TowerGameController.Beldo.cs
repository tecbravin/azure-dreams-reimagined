using System.Collections;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Beldo's story scenes: the apparition on floor 31, the confrontation on floor 40 and the finale. The lines,
    /// their order, pictures, voices, sounds and portraits follow the retail scripts (see BeldoScript.cs); this
    /// file holds the encounter rules and the presentation they run on.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string BeldoDuelMusicCue = "BeldoDuel.mp3";
        private const string BeldoClearedKey = "tower.beldo_defeated";
        private const string BeldoResources = "Tower/Retail/Beldo/";
        // Retail event flags: 0x1389 = apparition seen, 0x1391 = finale answered, 0x1392 = Kewne was rejected.
        private const int BeldoVisionFlag = 0x1389;
        private const int BeldoFinaleFlag = 0x1391;
        private const int KewneDepartedFlag = 0x1392;
        // Retail picture window: a 128 x 128 sprite at (96, 10) of the 320 x 240 screen. The picture being replaced
        // rises 8 px a frame for 17 frames and comes back down behind the new one; the last one rises 20 frames.
        private const float BeldoPictureSize = 128f, BeldoPictureTop = 10f, BeldoPictureStep = 8f;
        private const int BeldoPictureLiftFrames = 17, BeldoPictureExitFrames = 20;

        private enum BeldoScene { None, Vision, Introduction, Rescue, Reunion, Farewell }
        private BeldoScene _beldoScene;
        // Hold Cancel on a floor 40 scene: pages and pauses fast-forward to the next choice or the end.
        private bool _beldoSkipping, _beldoSkipNeedsRelease;
        private float _beldoSkipHeld;
        private bool BeldoSkippableScene => _beldoScene is BeldoScene.Introduction or BeldoScene.Rescue;
        private bool _beldoIntroduced;
        private ActorRecord _beldoBeaten; // his experience is granted after the finale
        private bool _quietGrowth; // level ups and evolutions change the data without their own show
        private int _beldoGeneration;
        private Coroutine _beldoRoutine;
        // Current message window: no speaker means no window; empty text is a window that only waits.
        private string _beldoSpeaker, _beldoEnglish, _beldoPortuguese, _beldoPortrait;
        private float _beldoPageStarted, _beldoVoiceEnds;
        private bool _beldoAwaiting, _beldoPressed, _beldoChoosing;
        private int _beldoChoice;
        private (string En, string Pt) _beldoFirstChoice, _beldoSecondChoice;
        private AudioSource _beldoVoice;
        private Texture2D _beldoPicture, _beldoLeavingPicture;
        private float _beldoLeavingStarted;
        private bool _beldoLeavingForGood;
        private bool _beldoKohDown, _beldoSwordGiven, _beldoKewneLeaves;
        private static readonly DungeonItemEntry BeldoRescueSword = new(SeraphimSword, ItemSystem.Kind.Sword, 0, 0);
        private bool KohHasRescueSword => _beldoScene == BeldoScene.Rescue && _beldoSwordGiven;
        private bool OnBeldoFloor => _area == Area.Tower && _floor == TowerFloorRules.BeldoFloor;

        private GameObject _beldoVision;
        private Vector2Int _beldoVisionCell;

        private void PlaceBeldoVision()
        {
            if (TownRetailScriptFlags.CreatePersistent().IsFlagSet(BeldoVisionFlag)) return;
            _beldoVisionCell = _stairCell;
            int nearest = int.MaxValue;
            foreach (var offset in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var cell = _stairCell + offset;
                if (!_towerFloorLayout.IsWalkable(cell.x, cell.y) || cell == _playerCell) continue;
                int distance = Distance(cell, _playerCell);
                if (distance >= nearest) continue;
                nearest = distance;
                _beldoVisionCell = cell;
            }
            // The story encounter takes precedence over procedural traps.
            _towerItemTraps.RemoveTrapAt(_beldoVisionCell);
            // The vision uses Beldo's prefab without creating a combat actor.
            _beldoVision = SpawnActor(MonsterPrefab(BeldoBossSpecies), _beldoVisionCell,
                "Beldo vision - 31F", species: (int)BeldoBossSpecies);
        }

        /// <summary>Runs whichever Beldo scene is open, or opens the floor 31 apparition.</summary>
        private bool HandleBeldoVision()
        {
            if (_beldoScene != BeldoScene.None)
            {
                HandleBeldoInput();
                return true;
            }
            if (TryStartGuyFarewell()) return true;
            if (_area != Area.Tower || _floor != 31 || !_beldoVision || _turnBusy) return false;
            if (Distance(_playerCell, _beldoVisionCell) > 2 && _playerCell != _stairCell) return false;
            _message = "";
            StartBeldoScene(BeldoScene.Vision, BeldoVisionScript(_beldoGeneration));
            return true;
        }

        private void ResetBeldoEncounter()
        {
            _beldoSkipping = _beldoSkipNeedsRelease = false;
            _beldoSkipHeld = 0f;
            _beldoKewneAbsorbed = false;
            _beldoBeaten = null;
            _beldoGeneration++;
            if (_beldoRoutine != null) StopCoroutine(_beldoRoutine);
            _beldoRoutine = null;
            _kohSprite?.PresentSeraphimStrike(Vector2.zero, 0); // StopCoroutine skips the strike's cleanup
            if (_beldoVoice) _beldoVoice.Stop();
            _beldoVision = null;
            ClearSoulStrike();
            _guyGhost = null;
            _beldoScene = BeldoScene.None;
            _beldoSpeaker = _beldoPortrait = null;
            _beldoAwaiting = _beldoPressed = _beldoChoosing = false;
            _beldoKohDown = _beldoSwordGiven = _beldoKewneLeaves = _beldoIntroduced = false;
            _beldoPicture = _beldoLeavingPicture = null;
            _beldoVoiceEnds = 0f;
            EndBeldoKewneStaging();
        }

        private bool HandleBeldoEncounter()
        {
            if (!OnBeldoFloor) return false;
            if (_turnBusy || _beldoIntroduced || TownSaveVariables.GetBool(BeldoClearedKey)) return false;
            foreach (var creature in _creatures)
            {
                if (creature.Actor.Species != (byte)BeldoBossSpecies || Distance(_playerCell, creature.Cell) > 8) continue;
                _beldoIntroduced = true;
                StartBeldoScene(BeldoScene.Introduction, BeldoIntroductionScript(_beldoGeneration));
                return true;
            }
            return false;
        }

        private bool CanKewneRescueKoh()
        {
            if (!OnBeldoFloor || !_beldoIntroduced || _health > 0 || _pendingPlayerDamage <= 0) return false;
            return _creatures.Exists(creature => creature.Actor.Species == (byte)BeldoBossSpecies);
        }

        /// <summary>
        /// Beldo never dies in the fight. Retail queues the same finale script (0x80175392) when his blow leaves Koh
        /// with 1 HP (advance_actor_transition_sequence) and when he runs out of HP (action 8 of his table at
        /// 0x80173B94, resume_multi_form_actor_control). Neither asks whether Kewne is in the party: he is the arm.
        /// </summary>
        private bool KeepBeldoForFinale(int index)
        {
            var beldo = _creatures[index];
            if (!OnBeldoFloor || beldo.Health > 0 || beldo.Actor.Species != (byte)BeldoBossSpecies) return false;
            beldo.Health = 1;
            beldo.Actor.Hp = 1;
            _creatures[index] = beldo;
            return true;
        }

        private void StartBeldoEnding(bool kohDown)
        {
            _beldoKewneAbsorbed = false; // the fight is over: Kewne answers again
            _health = Mathf.Max(1, _health);
            _playerActor.Hp = StatByte(_health);
            PlayAreaMusic("HeroFinale.mp3");
            _beldoKohDown = kohDown;
            StartBeldoScene(BeldoScene.Rescue, BeldoRescueScript(_beldoGeneration));
        }

        private void StartBeldoScene(BeldoScene scene, IEnumerator script)
        {
            _beldoScene = scene;
            _beldoSkipping = false;
            _beldoSkipHeld = 0f;
            _beldoSpeaker = _beldoPortrait = null;
            _beldoAwaiting = _beldoPressed = _beldoChoosing = false;
            _beldoPicture = _beldoLeavingPicture = null;
            // The voices load on demand; fetch them early so a cue never starts late.
            if (scene is BeldoScene.Introduction or BeldoScene.Rescue)
                for (int number = 1; number <= 6; number++)
                {
                    var voice = AssetMode.Load<AudioClip>(BeldoResources + "Voice" + number);
                    if (voice) voice.LoadAudioData();
                }
            _beldoRoutine = StartCoroutine(script);
        }

        private void HandleBeldoInput()
        {
            HandleBeldoSkip();
            if (!_beldoAwaiting) return;
            if (_beldoChoosing && (MenuDirectionPressed(1) || MenuDirectionPressed(2) ||
                    MenuDirectionPressed(3) || MenuDirectionPressed(4)))
            {
                _beldoChoice = 1 - _beldoChoice;
                PlayRetailSound(RetailSfx.Cursor);
            }
            var keys = Keyboard.current;
            bool enter = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame);
            if (enter || _interact?.WasPressedThisFrame() == true) PressBeldoButton();
        }

        private void HandleBeldoSkip()
        {
            bool held = BeldoSkippableScene && !_beldoSkipping && Application.isFocused && _cancel?.IsPressed() == true;
            if (!held)
            {
                _beldoSkipHeld = 0f;
                if (_cancel?.IsPressed() != true) _beldoSkipNeedsRelease = false;
                return;
            }
            if (_beldoSkipNeedsRelease) return;
            _beldoSkipHeld += Time.unscaledDeltaTime;
            if (_beldoSkipHeld < KewneSkipHoldSeconds) return;
            _beldoSkipHeld = 0f;
            _beldoSkipping = true;
            _beldoSkipNeedsRelease = true;
            if (_beldoVoice) _beldoVoice.Stop();
            _beldoVoiceEnds = 0f;
            _beldoLeavingPicture = null;
        }

        private void PressBeldoButton()
        {
            if (_beldoAwaiting) _beldoPressed = true;
        }

        // ------------------------------------------------------------------ script steps
        // Every step carries the generation of its scene, so a floor change or reload ends it silently.

        private void BeldoWindow(string speaker, string portrait, string english, string portuguese)
        {
            _beldoSpeaker = speaker;
            _beldoPortrait = portrait;
            _beldoEnglish = english;
            _beldoPortuguese = portuguese;
            _beldoPageStarted = Time.unscaledTime;
            _dialogueTextScroll = Vector2.zero;
        }

        private void BeldoClearText() => _beldoEnglish = _beldoPortuguese = string.Empty;

        private void BeldoCloseWindow() => _beldoSpeaker = null;

        private IEnumerator BeldoSay(int generation, string speaker, string portrait, string english, string portuguese)
        {
            if (generation != _beldoGeneration) yield break;
            BeldoWindow(speaker, portrait, english, portuguese);
            yield return BeldoButton(generation);
        }

        /// <summary>Retail latches the button and turns the page once the voice has finished.</summary>
        private IEnumerator BeldoButton(int generation)
        {
            if (generation != _beldoGeneration) yield break;
            _beldoPressed = false;
            _beldoAwaiting = true;
            // The press that closes a page never carries over to the next one.
            if (_beldoSkipping && !_beldoChoosing) { _beldoAwaiting = false; yield break; }
            // A choice always waits for the player: fast-forward stops here.
            if (_beldoChoosing) _beldoSkipping = false;
            yield return null;
            while (generation == _beldoGeneration && (!_beldoPressed || Time.unscaledTime < _beldoVoiceEnds) &&
                   !(_beldoSkipping && !_beldoChoosing))
                yield return null;
            if (generation != _beldoGeneration) yield break;
            _beldoAwaiting = false;
            PlayRetailSound(RetailSfx.Confirm);
        }

        private IEnumerator BeldoWait(int frames)
        {
            float end = Time.unscaledTime + frames / RetailFrameRate;
            while (!_beldoSkipping && Time.unscaledTime < end) yield return null;
        }

        private void PlayBeldoVoice(int number)
        {
            if (_beldoSkipping) return;
            var clip = AssetMode.Load<AudioClip>(BeldoResources + "Voice" + number);
            if (!clip) return;
            if (!_beldoVoice)
            {
                _beldoVoice = gameObject.AddComponent<AudioSource>();
                _beldoVoice.playOnAwake = false;
                _beldoVoice.spatialBlend = 0f;
            }
            _beldoVoice.Stop();
            _beldoVoice.clip = clip;
            _beldoVoice.volume = _sfxVolume;
            _beldoVoice.Play();
            _beldoVoiceEnds = Time.unscaledTime + clip.length;
        }

        private float BeldoLeavingFrames => (Time.unscaledTime - _beldoLeavingStarted) * RetailFrameRate;

        private bool BeldoPictureMoving => _beldoLeavingPicture && BeldoLeavingFrames <
            (_beldoLeavingForGood ? BeldoPictureExitFrames : BeldoPictureLiftFrames * 2);

        private IEnumerator BeldoShowPicture(int generation, int index)
        {
            while (generation == _beldoGeneration && BeldoPictureMoving && !_beldoSkipping) yield return null;
            if (generation != _beldoGeneration) yield break;
            var next = AssetMode.Load<Texture2D>($"{BeldoResources}Scene{index:00}");
            if (next) next.filterMode = AssetMode.IsReimagined ? FilterMode.Bilinear : FilterMode.Point;
            _beldoLeavingPicture = _beldoSkipping ? null : _beldoPicture;
            _beldoLeavingForGood = false;
            _beldoLeavingStarted = Time.unscaledTime;
            _beldoPicture = next;
        }

        private void BeldoRemovePicture()
        {
            _beldoLeavingPicture = _beldoSkipping ? null : _beldoPicture;
            _beldoLeavingForGood = true;
            _beldoLeavingStarted = Time.unscaledTime;
            _beldoPicture = null;
        }

        // ------------------------------------------------------------------ finale staging

        private int BeldoCreatureIndex() =>
            _creatures.FindIndex(creature => creature.Actor.Species == (byte)BeldoBossSpecies);

        private IEnumerator BeldoApproach(int generation)
        {
            int enemy = BeldoCreatureIndex();
            if (generation != _beldoGeneration || enemy < 0 || !_player) yield break;
            var start = _player.transform.position;
            var approach = CellPosition(_creatures[enemy].Cell) - start;
            approach.y = 0f;
            Vector3 direction = approach.sqrMagnitude > 0.001f ? approach.normalized : Vector3.forward;
            Vector3 end = start + direction * Mathf.Max(0f, approach.magnitude - 0.74f);
            float duration = Mathf.Max(0.34f, Vector3.Distance(start, end) / 4f);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                if (generation != _beldoGeneration) yield break;
                _player.transform.position = Vector3.Lerp(start, end, EaseCutsceneWalk(elapsed / duration));
                _kohSprite?.SetFacing(new Vector2(direction.x, direction.z));
                _playerLocomotion?.Present(direction, elapsed * 4f, end != start);
                yield return null;
            }
            _player.transform.position = end;
            _playerLocomotion?.Present(direction, 0f, false);
            _kohSprite?.PresentAttack(new Vector2(direction.x, direction.z), 1f);
        }

        private void LandBeldoRescueStrike(int enemy)
        {
            const int finishingDamage = 999;
            var boss = _creatures[enemy];
            boss.Health = 0;
            boss.Actor.Hp = 0;
            _creatures[enemy] = boss;
            PlayRetailSound(RetailSfx.Hit);
            PresentTowerHit(boss.Actor, _playerActor, 0, finishingDamage, shock: false);
        }

        private void RemoveDefeatedBeldo()
        {
            int enemy = BeldoCreatureIndex();
            if (enemy < 0) return;
            var view = _creatures[enemy].View;
            _creatures.RemoveAt(enemy);
            TriggerMusicDuck(1.4f);
            PlayRetailSound(RetailSfx.MonsterDefeat);
            RetireTowerHitView(view);
        }

        // ------------------------------------------------------------------ results

        private bool IsKewneRecord(ActorDefinition definition, ActorRecord actor) =>
            actor != null && (actor.Species == (byte)MonsterSpecies.KEWNE ||
                (actor.Species == 0 && definition && definition == _kewneDefinition));

        /// <summary>
        /// "Betrayal is never forgiven": the retail routine 0x800F6490 clears every Kewne from the monster list,
        /// so he leaves the party, the bag and the monster hut and the gate meeting is not offered again.
        /// </summary>
        private void RemoveDepartedKewne()
        {
            RestorePersistentFamiliar();
            RememberDepartedKewne();
            _bagFamiliars.RemoveAll(familiar =>
            {
                bool gone = IsKewneRecord(familiar.Definition, familiar.Actor);
                if (gone && familiar == _blueCollarFamiliar) _blueCollarFamiliar = null;
                return gone;
            });
            if (_familiarDefinition && IsKewneRecord(_familiarDefinition, _familiarActor))
            {
                PutFamiliarInBag();
                _runInventory?.ClearEquipped(FamiliarEquipped);
                _familiarDefinition = null;
                _hatchedSpecies = 0;
                _familiarActor = new ActorRecord();
                _familiarHealth = 0;
                _familiarInBag = _familiarDefeated = _familiarWaiting = false;
                TownSaveVariables.SetString(FamiliarNicknameKey, "");
            }
            var roster = ReadHutRoster();
            for (int i = 0; i < roster.Count; i++)
            {
                var definition = HutDefinition(roster[i]);
                if (!definition) continue;
                if (FamiliarSlotId(roster[i]) == "kewne" || ReadHatchedSlot(roster[i]) == (int)MonsterSpecies.KEWNE ||
                    IsKewneRecord(definition, ReadStoredFamiliarActor(roster[i], definition)))
                    roster[i] = EmptyHutSlot;
            }
            TownSaveVariables.SetString(HutRosterKey, string.Join("|", roster));
            TownSaveVariables.SetBool("starter_kewne_received", true);
        }

        // A level-up hop or an evolution would run over the finale, so the familiars get theirs on the way home.
        private string GrantBeldoExperience()
        {
            if (_beldoBeaten == null) return null;
            _message = "";
            _quietGrowth = true;
            try { DescribeDefeatAndGrantExperience(_beldoBeaten, null); }
            finally { _quietGrowth = false; }
            _beldoBeaten = null;
            return _message;
        }

        private void CompleteBeldoVictory()
        {
            if (!OnBeldoFloor || TownSaveVariables.GetBool(BeldoClearedKey)) return;
            var sword = new DungeonItemEntry(SeraphimSword, ItemSystem.Kind.Sword, 0, 0);
            var egg = MonsterEgg.Create((byte)MonsterSpecies.HIKEWNE, true);
            bool sentHome = false;
            foreach (var reward in new[] { sword, egg })
            {
                if (_runInventory.HasSpace()) _runInventory.AddDungeonItem(reward);
                else
                {
                    _townStorage.AddDungeonItem(reward);
                    sentHome = true;
                }
            }
            TownSaveVariables.SetBool(BeldoClearedKey, true);
            string growth = GrantBeldoExperience();
            if (_beldoKewneLeaves) RemoveDepartedKewne();
            ResetBeldoEncounter();
            _towerRun.Victory();
            ReturnToTown(true);
            string notice = JoinTowerMessages(sentHome
                ? T("Beldo was defeated. Rewards that did not fit are in your item storage.",
                    "Beldo foi derrotado. As recompensas que não couberam estão no depósito da casa.")
                : T("Beldo was defeated. You obtained Seraphim and the Ultimate Egg.",
                    "Beldo foi derrotado. Você recebeu a Seraphim e o Ovo Supremo."), growth);
            // Said once, when the homecoming is over; not during the scene in the rain.
            if (HomecomingPlaying)
            {
                _homecomingReturnMessage = notice;
                ClearMessageLog();
            }
            else _message = notice;
        }

        // ------------------------------------------------------------------ drawing

        private void DrawBeldoDialogue(float width, float height)
        {
            if (_beldoScene == BeldoScene.None) return;
            DrawBeldoPictures(width, height);
            if (BeldoSkippableScene && !_beldoSkipping) DrawDialogueSkipPrompt(width, _beldoSkipHeld / KewneSkipHoldSeconds);
            if (_beldoSpeaker == null) return;
            Texture2D portrait = null;
            if (_beldoPortrait != null)
                portrait = _beldoSpeaker == "Kewne"
                    ? KewneDialoguePortrait(_beldoPortrait, _beldoPageStarted)
                    : StreamPortrait(_beldoPortrait);
            else if (_beldoSpeaker == "{name}" && _beldoScene != BeldoScene.Introduction)
                portrait = ComedyKohPortrait(0); // Koh's lines at the end of the game (Redesigned only)
            string speaker = ResolveHeroName(_beldoSpeaker);
            var panel = StandardDialogueRect(width, height,
                _beldoChoosing ? 2f * DialogueChoiceRowHeight + 24f + WindowDesignSystem.Footer : 0f);
            DrawDialoguePortrait(portrait, panel);
            DrawHudPanel(panel);
            DrawSpeakerWindow(panel, speaker);
            var content = WindowDesignSystem.Content(panel, footer: true);
            if (_beldoChoosing)
            {
                int picked = DrawDialogueChoices(content, _beldoChoice,
                    T(_beldoFirstChoice.En, _beldoFirstChoice.Pt), T(_beldoSecondChoice.En, _beldoSecondChoice.Pt));
                if (picked >= 0)
                {
                    _beldoChoice = picked;
                    PressBeldoButton();
                }
                return;
            }
            string line = ResolveHeroName(GameLanguage.Dialogue(_beldoSpeaker, _beldoEnglish, _beldoPortuguese));
            DrawDialogueText(content, line, line);
            DrawContinuePrompt(panel, PressBeldoButton, _beldoAwaiting && Time.unscaledTime >= _beldoVoiceEnds);
        }

        private void DrawBeldoPictures(float width, float height)
        {
            if (Event.current.type != EventType.Repaint) return;
            float frames = BeldoLeavingFrames;
            bool moving = BeldoPictureMoving;
            // Rising pictures pass in front of the new one; on the way back down they are behind it.
            bool behind = moving && !_beldoLeavingForGood && frames >= BeldoPictureLiftFrames;
            if (behind)
                DrawBeldoPicture(_beldoLeavingPicture, width, height, BeldoPictureLiftFrames * 2 - Mathf.Floor(frames));
            DrawBeldoPicture(_beldoPicture, width, height, 0f);
            if (moving && !behind)
                DrawBeldoPicture(_beldoLeavingPicture, width, height, Mathf.Floor(frames));
        }

        private static void DrawBeldoPicture(Texture2D picture, float width, float height, float liftedFrames)
        {
            if (!picture) return;
            float scale = height / 240f;
            float size = BeldoPictureSize * scale;
            GUI.DrawTexture(new Rect((width - size) * 0.5f,
                (BeldoPictureTop - liftedFrames * BeldoPictureStep) * scale, size, size), picture);
        }
    }
}
