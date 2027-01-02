using System.Collections;
using UnityEngine.InputSystem;
using AzureDreams.Core;
using UnityEngine;
using CoreDungeon = AzureDreams.Core.DungeonGenerator;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private static readonly Vector2Int TutorialEntrance = new(31, 57);
        private static readonly Vector2Int TutorialElevator = new(31, 17);
        private bool _tutorialRun;
        private bool _starterJoinedThisRun;
        private int _tutorialHintsSeen;
        private int _tutorialDialogue;
        private GameObject _tutorialKewne;
        private bool InTowerTutorial => _tutorialRun && _floor == 1;

        private enum KewneMeeting { None, Arriving, Introduction, Question, Reply, Naming }
        private int _kewneIntroPage;
        private int _tutorialHintPage;

        private KewneMeeting _kewneMeeting;
        private EventTrigger _townTowerGate;
        private GameObject _kewneMeetingView;
        private bool? _kewneTutorialChoice;
        private int _kewneMeetingSelection;
        private const float KewneSkipHoldSeconds = 2f;
        private float _kewneSkipHeld, _kewneSkipFade;
        private bool _kewneSkipTransition;
        private Texture2D _kewneSkipIcon;
        private GUIStyle _dialogueSkipStyle;
        private bool KewneMeetingSpeaking => _kewneMeeting is KewneMeeting.Introduction or KewneMeeting.Question or KewneMeeting.Reply or KewneMeeting.Naming;
        private bool NeedsKewneMeeting => _kewneDefinition && _kewnePrefab &&
            !TownSaveVariables.GetBool("starter_kewne_received");

        private bool TryStartKewneMeeting()
        {
            if (_area != Area.Town || _interior || !_player || !_townTowerGate || !NeedsKewneMeeting ||
                _kewneMeeting != KewneMeeting.None || _townDoorOpening || _kewneTutorialChoice.HasValue ||
                _activeTownNpc || _inventoryOpen || _inventoryMenu != InventoryMenu.Closed || _heldTownPot || _carriedItem != null ||
                _townJumpHeight > TownGroundTolerance ||
                (_townFlow && _townFlow.State.Current != TownGameState.State.TownIdle)) return false;
            var gate = _townTowerGate.transform;
            var offset = _player.transform.position - gate.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > 2.6f * 2.6f || Vector3.Dot(offset, gate.forward) > 0.1f) return false;
            if (!CanEnterWithLoadout()) return false;
            StartCoroutine(PresentKewneMeeting(gate));
            return true;
        }

        private IEnumerator PresentKewneMeeting(Transform gate)
        {
            _kewneMeeting = KewneMeeting.Arriving;
            _message = string.Empty;
            ResetPush();
            MoveInTown(Vector2.zero, 0f);
            var koh = _player;
            var side = Vector3.Dot(koh.transform.position - gate.position, gate.right) > 0f ? -gate.right : gate.right;
            var end = koh.transform.position + side * 0.95f + gate.forward * 0.5f;
            var start = end + side * 1.35f + Vector3.up * 0.9f;
            int species = StarterSpecies;
            var view = SpawnActor(StarterPrefab, _playerCell, "Kewne - Tower gate", species: species, palette: StarterPalette);
            _kewneMeetingView = view;
            var direction = -side;
            for (float elapsed = 0f; elapsed < 0.6f && koh && view && _kewneMeeting == KewneMeeting.Arriving;
                elapsed += Time.unscaledDeltaTime)
            {
                float progress = elapsed / 0.6f;
                float eased = Mathf.SmoothStep(0f, 1f, progress);
                var position = Vector3.Lerp(start, end, eased) + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 0.3f);
                PresentGateKewne(view, position, direction, elapsed, true);
                yield return null;
            }
            if (!koh || !view || _kewneMeeting != KewneMeeting.Arriving) yield break;
            PresentGateKewne(view, end, koh.transform.position - end, 0f, false);
            _townFacing = new Vector2(side.x, side.z);
            if (_kohSprite) _kohSprite.SetFacing(_townFacing);
            _kewneMeetingSelection = 0;
            _kewneIntroPage = 0;
            _kewneSkipHeld = 0f;
            BeginKewneGateDialogue();
        }

        private void PresentGateKewne(GameObject view, Vector3 position, Vector3 direction, float time, bool moving)
        {
            view.transform.position = position;
            if (view.TryGetComponent<KewneSpriteView>(out var sprite)) sprite.Face(new Vector2(direction.x, direction.z));
            if (view.TryGetComponent<ActorLocomotionView>(out var locomotion)) locomotion.Present(direction, time * 2f, moving);
        }

        private void SetKewneMeetingLine(string line)
        {
            ShowTownDialogue(StarterName, StarterIsKewne ? line : line.Replace("Kewne", StarterName), null);
            _message = _dialogueLine;
        }

        private bool HandleKewneMeeting()
        {
            if (_kewneSkipTransition) return true;
            if (_kewneMeeting == KewneMeeting.None) return false;
            if (_kewneMeeting == KewneMeeting.Naming)
            {
                if (HandleNameKeyboard()) return true;
                if (Keyboard.current?.enterKey.wasPressedThisFrame == true || (_usingGamepad || _mobileControls) && ConfirmPressed) ConfirmKewneName();
                return true;
            }
            // Skipping a conversation follows the universal cancel binding.  The
            // map control must remain available for the tower HUD instead of
            // doubling as a hidden dialogue command.
            if (KewneMeetingSpeaking && _cancel?.IsPressed() == true)
            {
                _kewneSkipHeld += Time.unscaledDeltaTime;
                if (_kewneSkipHeld >= KewneSkipHoldSeconds)
                    StartCoroutine(SkipKewneMeeting());
                return true;
            }
            _kewneSkipHeld = 0f;
            if (_kewneMeeting == KewneMeeting.Question && InputAvailable)
            {
                int previous = _kewneMeetingSelection;
                if (MenuDirectionPressed(3) || MenuDirectionPressed(1)) _kewneMeetingSelection = 0;
                if (MenuDirectionPressed(4) || MenuDirectionPressed(2)) _kewneMeetingSelection = 1;
                if (_kewneMeetingSelection != previous) PlayRetailSound(RetailSfx.Cursor);
            }
            if (KewneMeetingSpeaking && _interact?.WasPressedThisFrame() == true) AdvanceKewneMeeting(_kewneMeetingSelection);
            return true;
        }

        private IEnumerator SkipKewneMeeting()
        {
            _kewneSkipTransition = true;
            _kewneMeeting = KewneMeeting.None;
            _message = string.Empty;
            const float duration = 0.32f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                _kewneSkipFade = elapsed / duration;
                yield return null;
            }

            _kewneSkipFade = 1f;
            yield return WebDeferredResources.LoadPack(WebDeferredResources.Tower);
            if (!WebDeferredResources.Ready(WebDeferredResources.Tower))
            {
                _kewneSkipFade = _kewneSkipHeld = 0f;
                _kewneSkipTransition = false;
                _kewneMeeting = KewneMeeting.Introduction;
                _message = T("Tower resources could not load. Try again.", "Os recursos da torre não carregaram. Tente novamente.");
                yield break;
            }
            _kewneTutorialChoice = false;
            EnterTower();
            yield return null;

            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                _kewneSkipFade = 1f - elapsed / duration;
                yield return null;
            }
            _kewneSkipFade = _kewneSkipHeld = 0f;
            _kewneSkipTransition = false;
        }

        private void DrawKewneSkipPrompt(float width)
        {
            if (_kewneMeeting == KewneMeeting.Naming) return;
            if (!KewneMeetingSpeaking && !_kewneSkipTransition) return;
            DrawDialogueSkipPrompt(width, _kewneSkipHeld / KewneSkipHoldSeconds);
        }

        private void DrawDialogueSkipPrompt(float width, float progress)
        {
            progress = Mathf.Clamp01(progress);
            if (!_kewneSkipIcon) _kewneSkipIcon = StreamMediaTexture(EntranceResources + "KewneDialogueSkip", FilterMode.Bilinear, TextureWrapMode.Clamp);

            string binding = BindingLabel(_cancel) ?? "Q";
            string label = _mobileControls && !_usingGamepad ? T("Skip", "Pular") : T($"Skip [{binding}]", $"Pular [{binding}]");
            _dialogueSkipStyle ??= new GUIStyle(_messageStyle) { fontSize = MinTextSize, wordWrap = false };
            float labelWidth = CachedTextSize(_dialogueSkipStyle, label).x;
            float rightEdge = width - 50f * (width / Screen.width);
            var labelRect = new Rect(rightEdge - labelWidth - 1f, 31f, labelWidth, 24f);

            float opacity = Mathf.Lerp(0.80f, 1f, progress);
            const float iconSize = 48f;
            var center = new Vector2(labelRect.x - 34f, 43f);
            var iconRect = new Rect(center.x - iconSize * 0.5f, center.y - iconSize * 0.5f, iconSize, iconSize);
            if (Event.current.type == EventType.Repaint)
            {
                var pill = new Rect(iconRect.x - 8f, iconRect.y - 4f, labelRect.xMax - iconRect.x + 18f, iconSize + 8f);
                DrawHudFill(pill, new Color(0.04f, 0.06f, 0.14f, 0.72f * opacity));
                DrawHudBorder(pill, new Color(HudGold.r, HudGold.g, HudGold.b, 0.65f * opacity), 1f);
            }
            var previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, previousColor.a * opacity);
            if (_kewneSkipIcon)
                GUI.DrawTexture(iconRect, _kewneSkipIcon, ScaleMode.ScaleToFit);
            DrawHudText(labelRect, label, _dialogueSkipStyle);
            GUI.color = previousColor;

            if (Event.current.type != EventType.Repaint) return;
            UpdateSkipRing(progress);
            GUI.color = new Color(1f, .76f, .26f, previousColor.a * opacity);
            GUI.DrawTexture(new Rect(center.x - 28f, center.y - 28f, 56f, 56f), _skipRing);
            GUI.color = previousColor;
        }

        private Texture2D _skipRing;
        private float _skipRingProgress;
        private (int pixel, float angle, float coverage)[] _skipBand;

        private void UpdateSkipRing(float progress)
        {
            const int size = 168;
            const float radius = 78f, halfWidth = 4.2f;
            if (!_skipRing)
            {
                _skipRing = new Texture2D(size, size, TextureFormat.Alpha8, false)
                {
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                _skipRingProgress = -1f;
                var data = _skipRing.GetRawTextureData<byte>();
                for (int i = 0; i < data.Length; i++) data[i] = 0;
                if (_skipBand == null)
                {
                    var band = new System.Collections.Generic.List<(int, float, float)>(5400);
                    for (int i = 0; i < data.Length; i++)
                    {
                        float x = i % size + .5f - size / 2f;
                        float y = i / size + .5f - size / 2f;
                        float distance = Mathf.Abs(Mathf.Sqrt(x*x + y*y) - radius);
                        float coverage = Mathf.Clamp01(.5f + (halfWidth - distance) / 2.4f);
                        if (coverage == 0f) continue;
                        float angle = Mathf.Atan2(x, y);
                        band.Add((i, angle < 0f ? angle + 2f * Mathf.PI : angle, coverage));
                    }
                    _skipBand = band.ToArray();
                }
            }
            if (_skipRingProgress == progress) return;
            var pixels = _skipRing.GetRawTextureData<byte>();
            float end = progress * 2f * Mathf.PI;
            foreach (var (pixel, angle, coverage) in _skipBand)
            {
                // Signed arc distance, including the wrap at twelve o'clock.
                float d = angle <= end ? Mathf.Min(angle, end - angle)
                    : -Mathf.Min(angle - end, 2f * Mathf.PI - angle);
                float fill = progress <= 0f || progress >= 1f ? progress : Mathf.Clamp01(.5f + d * radius / 3f);
                pixels[pixel] = (byte)Mathf.RoundToInt(255f * coverage * (.22f + .78f * fill));
            }
            _skipRing.Apply(false, false);
            _skipRingProgress = progress;
        }

        private void AdvanceKewneMeeting(int selection)
        {
            if (_kewneSkipHeld > 0f || _kewneSkipTransition) return;
            if (_kewneMeeting == KewneMeeting.Introduction)
            {
                if (++_kewneIntroPage < _kewneGateLines.Length)
                {
                    var line = _kewneGateLines[_kewneIntroPage];
                    SetKewneMeetingLine(T(line.En, line.Pt));
                }
                else _kewneGateNext?.Invoke();
                return;
            }
            if (_kewneMeeting == KewneMeeting.Question)
                AnswerKewneGateQuestion(Mathf.Clamp(selection,0,1));
            else if (_kewneMeeting == KewneMeeting.Reply && _townTowerGate &&
                _townTowerGate.TryGetComponent<TownGateDoor>(out var door))
            {
                _kewneMeeting = KewneMeeting.None;
                StartCoroutine(PlayTownTowerEntrance(_townTowerGate, door));
            }
        }

        private const float KewneNamingRowHeight = 40f;
        private GUIStyle _kewneNameInputStyle;

        private void DrawKewneMeetingChoices(Rect choices, Rect panel)
        {
            if (_kewneMeeting == KewneMeeting.Naming)
            {
                float buttonWidth = Mathf.Min(130f, choices.width * .35f);
                var confirm = new Rect(choices.xMax - buttonWidth, choices.y, buttonWidth, KewneNamingRowHeight - 2f);
                var input = new Rect(choices.x, choices.y, Mathf.Max(1f, choices.width - buttonWidth - 10f), KewneNamingRowHeight - 2f);
                _kewneNameInputStyle ??= new GUIStyle(GUI.skin.textField)
                {
                    fontSize = MinTextSize,
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(7, 7, 3, 3),
                    fixedHeight = 0f
                };
                _kewneNameDraft=NameField(input,_kewneNameDraft,24,_kewneNameInputStyle,StarterIsKewne ? T("Kewne's name","Nome do Kewne") : StarterName);
                if (DrawInventoryButton(confirm, T("Confirm", "Confirmar"), selected: true)) ConfirmKewneName();
                return;
            }
            if (_kewneMeeting != KewneMeeting.Question) return;
            var answers=KewneGateAnswers();
            int reply = DrawDialogueChoices(choices, _kewneMeetingSelection, answers.First, answers.Second);
            if (reply >= 0) AdvanceKewneMeeting(reply);
        }

        private void PlaceTutorialContents()
        {
            // Native item records at DUNGEON.BIN 0x7C8910; flags here are Unity's inventory flags.
            void Place(int x, int y, byte kind, byte id, sbyte param)
            {
                var item = kind is ItemSystem.Kind.Sword or ItemSystem.Kind.Shield
                    ? TowerItemTrapManager.CreateTowerEquipment(kind, id, roll: 184)
                    : ItemSystem.CreateFloorItem(id, kind, param);
                _towerItemTraps.TryPlaceItem(new Vector2Int(x, y), item);
            }
            if (SeedStarterItem(0) is { } weapon)
            {
                _towerItemTraps.TryPlaceItem(new Vector2Int(6, 40), weapon);
                _towerItemTraps.TryPlaceItem(new Vector2Int(31, 3), SeedStarterItem(1));
                _towerItemTraps.TryPlaceItem(new Vector2Int(12, 44), SeedStarterItem(2));
            }
            else
            {
                Place(6, 40, ItemSystem.Kind.Sword, 2, 0);
                Place(31, 3, ItemSystem.Kind.Shield, 1, 0);
                Place(12, 44, ItemSystem.Kind.Ball, 1, 5);
            }
            _towerItemTraps.TryPlaceItem(new Vector2Int(56, 4),
                SeedStarterItem(3) ?? MonsterEgg.Encode((byte)MonsterSpecies.PULUNPA, color: 5, identified: false, heat: 80));
            Place(27, 4, ItemSystem.Kind.Herb, 1, 20);
            _towerFloorLayout.Dungeon.Grid[21, 31] = CoreDungeon.TileType.Trap;
            _towerFloorLayout.Dungeon.SetFlag(31, 21, CoreDungeon.TileFlag.HasTrap);
            var trap = _towerItemTraps.TrapAt(new Vector2Int(31, 21));
            trap.Effect = TowerTrapEffect.Sleep;
            trap.Spring();
        }

        private void BeginTutorialIntro()
        {
            var cell = FindManagedActorCell(_playerCell + Vector2Int.up, _playerCell, _stairCell);
            int species = StarterSpecies;
            _tutorialKewne = SpawnActor(StarterPrefab, cell, "Kewne - tutorial", species: species, palette: StarterPalette);
            _tutorialDialogue = 1;
            _message = string.Empty;
        }

        private void CheckTutorialSpot()
        {
            void Hint(int flag, int page, Vector2Int cell, int range)
            {
                if (_tutorialDialogue != 0 || (_tutorialHintsSeen & flag) != 0 || Distance(_playerCell, cell) > range) return;
                _tutorialHintsSeen |= flag;
                _tutorialDialogue = page;
                _tutorialHintPage = 0;
            }
            Hint(1, 2, new Vector2Int(6, 40), 3);
            Hint(2, 3, new Vector2Int(50, 44), 4);
            Hint(4, 4, new Vector2Int(56, 4), 3);
            Hint(8, 5, new Vector2Int(31, 21), 2);
            Hint(16, 6, new Vector2Int(27, 4), 3);
            Hint(32, 7, new Vector2Int(12, 44), 2);
        }

        private bool HandleTutorialInput()
        {
            if (_tutorialDialogue == 0) return false;
            if (_interact != null && _interact.WasPressedThisFrame()) FinishTutorialDialogue();
            return true;
        }

        private void FinishTutorialDialogue()
        {
            if (_tutorialDialogue == 1)
            {
                _familiarCell = FindManagedActorCell(_playerCell + Vector2Int.up, _playerCell, _stairCell);
                if (_tutorialKewne) RemoveGenerated(_tutorialKewne);
                _tutorialKewne = null;
                if (!JoinSeedStarter()) _familiarDefinition = _kewneDefinition;
                _familiar = SpawnFamiliar();
                _familiarHealth = FamiliarMaxHealth;
                _familiarActor.Hp = StatByte(_familiarHealth);
                _familiarLocomotion = ConfigureLocomotion(_familiar);
                _starterJoinedThisRun = true;
            }
            else if (++_tutorialHintPage < TutorialHintPageCount(_tutorialDialogue)) return;
            _tutorialDialogue = 0;
        }

        private const int KewneImportantTopic = 9;
        private float _tutorialDialogueStarted;

        private static int TutorialHintPageCount(int topic) => topic == 6 ? 4 : topic == 7 ? 2 : 1;

        private string TutorialLine()
        {
            string inventory = BindingLabel(_inventoryAction) ?? T("Inventory", "Inventário");
            string attack = BindingLabel(_attackAction) ?? T("Attack", "Atacar");
            string run = BindingLabel(_runAction) ?? T("Run", "Correr");
            string lift = BindingLabel(_liftAction) ?? T("Lift", "Levantar");
            return _tutorialDialogue switch
            {
                1 => T("I’m Kewne. I’ll come with you and show you how to explore the Tower.", "Eu sou o Kewne. Vou com você e mostro como explorar a torre."),
                2 => T($"Pick up that sword. Open the inventory with [{inventory}] and equip it before you fight.", $"Pegue aquela espada. Abra o inventário com [{inventory}] e equipe a espada antes de lutar."),
                // DUNGEON.BIN 0x7D45B6, with the Unity attack binding.
                3 => T($"Face enemy monsters and attack with [{attack}]!", $"Vire-se para os monstros inimigos e ataque com [{attack}]!"),
                4 => T("That’s a monster egg. You can warm it here or hatch it at home.", "É um ovo de monstro. Você pode aquecê-lo aqui ou chocá-lo em casa."),
                // DUNGEON.BIN 0x7D3BE8–0x7D4555, adapted to the Unity controls.
                6 => _tutorialHintPage switch
                {
                    0 => T("You and your familiars recover HP as turns pass. A familiar spends MP even when it walks. At zero MP, it can't move.",
                        "Você e seus familiares recuperam PV com o passar dos turnos. Um familiar gasta PM até quando anda. Com zero PM, ele não consegue se mover."),
                    1 => T("Select food in Items, then choose Give to familiar. How much MP it restores depends on the food and the monster.",
                        "Selecione um alimento em Itens e escolha Dar para o familiar. A recuperação de PM depende do alimento e do monstro."),
                    2 => T($"Hold Run [{run}] and Lift [{lift}] together to pass turns and recover HP. Watch your familiar's MP while you wait.",
                        $"Segure Correr [{run}] e Levantar [{lift}] juntos para passar turnos e recuperar PV. Fique de olho nos PM do familiar enquanto espera."),
                    _ => T("Use Change AI to choose how a familiar helps you. You can also tell it exactly what to do.",
                        "Use Mudar IA para escolher como um familiar ajuda você. Também dá para dar ordens específicas.")
                },
                7 => _tutorialHintPage == 0
                    ? T("Familiars normally follow their strategy. Use Command to choose their action and direction for the next turn.",
                        "Os familiares normalmente seguem a estratégia definida. Use Comandar para escolher a ação e a direção deles no próximo turno.")
                    : T("Your familiar follows the order after you take your own action.",
                        "Seu familiar executa a ordem depois que você fizer a sua ação."),
                KewneImportantTopic => T("Hey, I smell something important here! Stay alert!",
                    "Ei, sinto cheiro de algo importante aqui! Fique atento!"),
                > TowerTreeTopic => TowerTreeLine(_tutorialDialogue - TowerTreeTopic),
                _ => T("Watch your step. There are hidden traps near the elevator.", "Cuidado onde pisa. Há armadilhas escondidas perto do elevador.")
            };
        }

        private void DrawTutorial(float width, float height)
        {
            if (_tutorialDialogue == 0 || _checkpointMenu != CheckpointMenu.Closed) return;
            string line = TutorialLine();
            // The seed's starting monster gives the lesson; the later topics belong to a real Kewne.
            string speaker = _tutorialDialogue < KewneImportantTopic ? StarterName : "Kewne";
            if (speaker != "Kewne") line = line.Replace("Kewne", speaker);
            var panel = StandardDialogueRect(width, height);
            DrawDialogueFrame(panel);
            DrawDialoguePortrait(_tutorialDialogue is KewneImportantTopic or TowerTreeTopic + 4
                ? KewneDialoguePortrait(KewnePortraitPrefix + "6_frame0", _tutorialDialogueStarted)
                : FindDialoguePortrait(speaker), panel);
            // Speaker name sits in its own window above the text (shared with every other dialogue),
            // so the text gets the whole panel; the page-corner icon replaces the "Continue" button.
            DrawSpeakerWindow(panel, speaker);
            const float inset = 13f, padding = 9f;
            var textRect = new Rect(panel.x + inset, panel.y + padding, panel.width - inset * 2f,
                panel.height - padding * 2f - WindowDesignSystem.Footer);
            DrawDialogueText(textRect, line, line);
            DrawContinuePrompt(panel, FinishTutorialDialogue);
        }
    }
}
