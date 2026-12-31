using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string BeldoHomecomingSeenKey = "tower.beldo_homecoming_seen";
        private enum HomecomingScene { None, Exterior, Loading, Waiting, Arrival, Reunion, Closing, Credits, Epilogue }
        private HomecomingScene _homecomingScene;
        private Coroutine _homecomingRoutine;
        private GameObject _homecomingCast;
        private readonly List<GameObject> _homecomingHiddenResidents = new();
        private readonly List<Vector3> _homecomingPlaces = new();
        private Vector3 _homecomingFocus, _homecomingEntry, _homecomingLanding;
        private int _homecomingLine;
        private float _homecomingBlack, _homecomingStarted;
        private string _homecomingReturnMessage;
        private AudioSource _homecomingRain;
        private AudioClip _homecomingRainClip;
        private bool HomecomingPlaying => _homecomingScene != HomecomingScene.None;
        private static bool BeldoHomecomingPending => TownSaveVariables.GetBool(BeldoClearedKey) &&
            !TownSaveVariables.GetBool(BeldoHomecomingSeenKey);

        private static readonly string[] HomecomingGuests =
        {
            "wreath", "weedy", "nico", "fur", "selfi", "patty", "vivian", "mia", "cherrl",
            "ghosh", "jorda", "aunt", "grandpa",
            // Speakers 35, 36, 46, 52, 53 and 60 of the original scene.
            "temple_dai", "temple_kicca", "family_uncle", "bar_hunter_1", "bar_hunter_2", "extra_bowling_customer"
        };

        // TOWN.BIN 0x41249E–0x412B2A.
        private static readonly (string Speaker, string En, string Pt)[] HomecomingWaitingLines =
        {
            ("Hunter", "In any case, that’s great.\n{name} made it to the top level.", "De qualquer forma, isso é ótimo.\n{name} chegou ao último andar."),
            ("Hunter", "No kidding.\nIt hurts inside to accept it, but he did make it there first.", "Pois é.\nDói admitir, mas ele chegou lá primeiro."),
            ("Hunter", "Regardless, it doesn’t mean I’m no longer going treasure hunting at the tower.\nPersonally, I’m committed to continue.",
                "Mesmo assim, não vou deixar de caçar tesouros na torre.\nEu, pelo menos, vou continuar."),
            ("Dai", "Aw, man!\nIf only I were ten years younger.", "Ah, cara!\nSe eu fosse dez anos mais novo..."),
            ("Kicca", "What are you talking about!\nWho was it that went to the tower with that kid’s father, just to wet your pants at the first level and come running home!?",
                "Do que você está falando?!\nQuem foi que entrou na torre com o pai desse garoto, molhou as calças no primeiro andar e voltou correndo para casa?!"),
            ("Dai", "What did you say, you poop face!", "O que você disse, sua cara de cocô?!"),
            ("Kicca", "You picking a fight with me!?", "Está querendo brigar comigo?!"),
            ("Aunt", "{name}’s late.  It’s already been four half days since the monster ahead of him said [He’s on his way].",
                "O {name} está demorando. Já faz dois dias que o monstro que veio na frente disse que ele estava a caminho."),
            ("Weedy", "Hey look outside, a water shower!\nIt’s water, water!", "Ei, olhem lá fora, um chuveiro!\nÉ água, água!"),
            ("Grandpa", "That’s called rain.\nThat’s right, you’ve never seen rain before.", "Isso se chama chuva.\nÉ verdade, você nunca viu chuva."),
            ("Grandpa", "I remember, that was...", "Eu me lembro, foi quando..."),
            ("Wreath", "He’s fine.\nI just know that {name} is okay.", "Ele está bem.\nEu sei que o {name} está bem."),
            ("Wreath", "I believe...", "Eu acredito..."),
            ("Wreath", "{name}...?", "{name}...?")
        };

        // 0x412B4F–0x412C4F, 0x412093–0x41233A (only the girlfriends he has), 0x412C83 and 0x41244A.
        // Ghosh, Jorda and Kewne have no line in the original: theirs are the remake's.
        private (string Speaker, string En, string Pt)[] BuildHomecomingReunion()
        {
            var lines = new List<(string, string, string)>
            {
                ("Customer", "He’s come back!", "Ele voltou!"),
                ("Uncle", "He has returned!", "Ele retornou!"),
                ("Hunter", "Hey, you’ve done it!", "Ei, você conseguiu!"),
                ("Hunter", "All right, you went and did it!", "Isso aí, você foi lá e fez!"),
                ("Kicca", "Congratulations!", "Parabéns!"),
                ("Aunt", "Congratulations, {name}!", "Parabéns, {name}!"),
                ("{name}", "Thank you, everyone", "Obrigado a todos.")
            };
            var reputation = TownReputation.Read();
            void Girl(int flag, string name, string en, string pt) { if (reputation.IsFlagSet(flag)) lines.Add((name, en, pt)); }
            Girl(5232, "Fur", "{name}!\nYou did well! Congratulations!", "{name}!\nVocê mandou bem! Parabéns!");
            Girl(5242, "Patty", "{name}!\nCongratulations!\nI’m glad for you!", "{name}!\nParabéns!\nEstou tão feliz por você!");
            Girl(5234, "Selfi", "Mr. {name}, sir!\nThis is a truly joyful moment!", "Sr. {name}!\nQue momento verdadeiramente feliz!");
            Girl(5238, "Vivian", "{name}!\nCongratulations.", "{name}!\nParabéns.");
            Girl(5236, "Mia", "Mr. {name}!\nI’d just like to say congratulations!", "Sr. {name}!\nEu só queria dizer parabéns!");
            Girl(5240, "Cherrl", "{name}!\nCongratulations, from the bottom of my heart!", "{name}!\nParabéns, do fundo do meu coração!");
            Girl(5230, "Nico", "{name}!\nCongratulations!  You did it!", "{name}!\nParabéns! Você conseguiu!");
            lines.Add(("Ghosh", "Well... you did it. I'll admit it: I'm glad you're safe.", "Bem... você conseguiu. Eu admito: estou feliz que você esteja bem."));
            lines.Add(("Jorda", "May this house always shelter those who return to it.", "Que esta casa sempre acolha aqueles que voltam para ela."));
            if (!KewneDeparted) lines.Add(("Kewne", "We made it home, {name}.", "Conseguimos voltar para casa, {name}."));
            lines.Add(("Weedy", "It looks like it’s stopped raining.", "Parece que parou de chover."));
            // Cherrl when she is his girlfriend; otherwise "another townsperson".
            lines.Add((reputation.IsFlagSet(5240) ? "Cherrl" : "Aunt", "Hey, the blue sky...", "Olhem, o céu azul..."));
            return lines.ToArray();
        }

        private (string Speaker, string En, string Pt)[] _homecomingReunion;

        private static bool KewneDeparted => TownRetailScriptFlags.CreatePersistent().IsFlagSet(KewneDepartedFlag);

        private (string Speaker, string En, string Pt)[] HomecomingReunion => _homecomingReunion ??= BuildHomecomingReunion();

        // 0x415AA6, shown on black after the credits.
        private static readonly (string En, string Pt)[] HomecomingEpilogue =
        {
            ("As long as you have the will for adventure, the adventures of {name} will not end here.",
                "Enquanto você tiver vontade de se aventurar, as aventuras de {name} não vão terminar aqui."),
            ("You can continue your adventures from here on.\nPlease enjoy", "Você pode continuar suas aventuras a partir daqui.\nDivirta-se")
        };

        private void StartBeldoHomecoming(string returnMessage = null)
        {
            if (HomecomingPlaying || !BeldoHomecomingPending || _area != Area.Town) return;
            _homecomingReunion = null;
            _homecomingReturnMessage = returnMessage;
            _homecomingFocus = _player ? _player.transform.position : Vector3.zero;
            _homecomingScene = _interior ? HomecomingScene.Loading : HomecomingScene.Exterior;
            _homecomingStarted = Time.unscaledTime;
            _homecomingRoutine = StartCoroutine(PlayBeldoHomecoming());
        }

        private IEnumerator PlayBeldoHomecoming()
        {
            ReleaseAreaMusic();
            StartHomecomingRain();
            if (!_interior)
            {
                _homecomingFocus = HomeReturnPosition();
                _player.transform.position = _homecomingFocus;
                _player.SetActive(false);
                UpdateCameraFollow(snap: true);
                yield return new WaitForSecondsRealtime(2.5f);
            }
            yield return FadeHomecoming(1f);
            _homecomingScene = HomecomingScene.Loading;
            if (HouseIndex < 0) yield return LoadInterior(CurrentHomeScene(), HomeReturnPosition());
            if (!_interior || HouseIndex < 0 || !_player)
            {
                // Keep the persistent scene pending if loading fails.
                ResetBeldoHomecoming();
                yield break;
            }
            StageHomecomingCast();
            if (_homecomingRain) _homecomingRain.volume = _sfxVolume * .16f;
            PlayAreaMusic("HeroFinale.mp3");
            _homecomingLine = 0;
            _homecomingScene = HomecomingScene.Waiting;
            UpdateCameraFollow(snap: true);
            yield return FadeHomecoming(0f);
            while (_homecomingScene == HomecomingScene.Waiting) yield return null;

            _player.transform.position = _homecomingEntry;
            _player.SetActive(true);
            var direction = _homecomingLanding - _homecomingEntry;
            _townFacing = new Vector2(direction.x, direction.z).normalized;
            _kohSprite?.SetFacing(_townFacing);
            const float arrivalSeconds = 1.1f;
            for (float elapsed = 0; elapsed < arrivalSeconds; elapsed += Time.unscaledDeltaTime)
            {
                _player.transform.position = Vector3.Lerp(_homecomingEntry, _homecomingLanding, EaseCutsceneWalk(elapsed / arrivalSeconds));
                _playerLocomotion?.Present(direction, elapsed * 5f, true);
                yield return null;
            }
            _player.transform.position = _homecomingLanding;
            _playerCell = new Vector2Int(Mathf.RoundToInt(_homecomingLanding.x), Mathf.RoundToInt(_homecomingLanding.z));
            _playerLocomotion?.Present(direction, 0f, false);
            _homecomingLine = 0;
            _homecomingScene = HomecomingScene.Reunion;
            while (_homecomingScene == HomecomingScene.Reunion) yield return null;
            yield return FadeHomecoming(1f);
            ClearHomecomingCast();
            StopHomecomingRain();
            yield return PlayBeldoCredits();
            _homecomingLine = 0;
            _homecomingBlack = 1f;
            _homecomingScene = HomecomingScene.Epilogue;
            while (_homecomingScene == HomecomingScene.Epilogue) yield return null;
            TownSaveVariables.SetBool(BeldoHomecomingSeenKey, true);
            TownSaveVariables.SetInt(WreathHomecomingKey, (int)WreathHomecoming.Seen);
            PlayAreaMusic("KohHouseTheme.mp3");
            // One assignment: each one adds a line to the log.
            _message = ResolveHeroName(_homecomingReturnMessage ?? T("Welcome home, {name}.", "Bem-vindo a casa, {name}."));
            PersistTownProgress();
            yield return FadeHomecoming(0f);
            _homecomingRoutine = null;
            ResetBeldoHomecoming();
            UpdateCameraFollow(snap: true);
        }

        private IEnumerator FadeHomecoming(float target)
        {
            while (!Mathf.Approximately(_homecomingBlack, target))
            {
                _homecomingBlack = Mathf.MoveTowards(_homecomingBlack, target, Time.unscaledDeltaTime * 2f);
                yield return null;
            }
        }

        private void StageHomecomingCast()
        {
            _homecomingEntry = RetailTownActorPosition(HomeEntry(_interior) + InteriorDoorInward(_interior) * .8f, TownActorFootOffset);
            _homecomingLanding = RetailTownActorPosition(HomeEntry(_interior) + InteriorDoorInward(_interior) * 2f, TownActorFootOffset);
            _homecomingFocus = _homecomingLanding + InteriorDoorInward(_interior) * 1.1f;
            _player.transform.position = _homecomingLanding;
            _player.SetActive(false);
            foreach (var npc in _townPeople)
                if (npc && npc.gameObject.activeSelf)
                {
                    _homecomingHiddenResidents.Add(npc.gameObject);
                    npc.gameObject.SetActive(false);
                }
            _homecomingCast = new GameObject("Beldo victory - family and friends waiting for Koh");
            _homecomingCast.transform.SetParent(transform, false);
            _generated.Add(_homecomingCast);
            foreach (string id in HomecomingGuests) SpawnHomecomingGuest(id);
            if (_kewnePrefab && !KewneDeparted && TryHomecomingPlace(out var kewnePosition))
            {
                var kewne = Instantiate(_kewnePrefab, kewnePosition, Quaternion.identity, _homecomingCast.transform);
                kewne.name = "Homecoming - Kewne";
                kewne.GetComponent<KewneSpriteView>()?.Face(Vector2.down);
            }
        }

        private bool TryHomecomingPlace(out Vector3 point)
        {
            var footprint = HouseFootprints[HouseIndex];
            if (HouseIndex == 0)
                footprint = Rect.MinMaxRect(32f - footprint.xMax, footprint.yMin, 32f - footprint.xMin, footprint.yMax);
            // The level 1 house is small: once the normal spacing is used up, the rest stand closer together.
            for (int pass = 0; pass < 2; pass++)
            for (int radius = 1; radius <= (pass == 0 ? 10 : 18); radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius) continue;
                point = new Vector3(_homecomingFocus.x + x * (pass == 0 ? .9f : .45f), 0f, _homecomingFocus.z + z * (pass == 0 ? 1.1f : .55f));
                var cell = new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.z));
                if (IsInHomeBedroom(HouseIndex, cell)) continue;
                if (point.x < footprint.xMin + .65f || point.x > footprint.xMax - .65f ||
                    point.z < footprint.yMin + .65f || point.z > footprint.yMax - .65f) continue;
                // Reserve a clear route from the door to Koh's standing position.
                if (Mathf.Abs(point.x - _homecomingLanding.x) < .8f ||
                    Vector3.Distance(point, _homecomingLanding) < 1.2f ||
                    !TownPositionOpen(point, 0f, radius: .2f) || Mathf.Abs(TownTerrainHeight(point)) > .2f) continue;
                // Keep the whole body clear of furniture (table tops and legs, cabinets, bought goods).
                if (HomecomingFurnitureNear(point, HomecomingBodyRadius)) continue;
                bool occupied = false;
                foreach (var placed in _homecomingPlaces)
                    if ((placed - point).sqrMagnitude < (pass == 0 ? .64f : .3f)) { occupied = true; break; }
                if (occupied) continue;
                _homecomingPlaces.Add(point);
                return true;
            }
            point = default;
            return false;
        }

        private const float HomecomingBodyRadius = .45f;

        private bool HomecomingFurnitureNear(Vector3 point, float radius)
        {
            if (_interior && _interior.LowObstacleTop(point, radius) > .2f) return true;
            if (_interior && _interior.FurnitureTop(point, radius) > .2f) return true;
            foreach (var furnishing in _homeFurnishings)
            {
                if (furnishing == null) continue;
                if (furnishing.hasSolid && furnishing.solid.xMin - radius < point.x && point.x < furnishing.solid.xMax + radius &&
                    furnishing.solid.yMin - radius < point.z && point.z < furnishing.solid.yMax + radius) return true;
                if (furnishing.view && furnishing.goods != null && HomeSolidGoodsTypes.Contains(furnishing.goods.type) &&
                    (new Vector2(furnishing.view.transform.position.x, furnishing.view.transform.position.z) -
                     new Vector2(point.x, point.z)).sqrMagnitude < (radius + .5f) * (radius + .5f)) return true;
            }
            return false;
        }

        private void SpawnHomecomingGuest(string id)
        {
            var prefab = FindStoryResidentPrefab(id);
            if (!prefab && _interior.residentPrefabs != null)
                foreach (var resident in _interior.residentPrefabs)
                    if (resident && resident.GetComponent<NPCController>()?.npcId == id) { prefab = resident; break; }
            if (!prefab && id == "jorda") prefab = _prologuePriest;
            if (!prefab) prefab = FindStoryResidentPrefab("dar"); // the retail bank below gives each one its body
            if (!prefab || !TryHomecomingPlace(out var point))
            {
                Debug.LogWarning("Homecoming guest could not be placed: " + id);
                return;
            }
            var actor = Instantiate(prefab, point, Quaternion.identity, _homecomingCast.transform);
            actor.name = "Homecoming - " + id;
            foreach (var collider in actor.GetComponentsInChildren<Collider>()) collider.enabled = false;
            if (actor.TryGetComponent<NPCController>(out var npc)) npc.enabled = false;
            if (actor.TryGetComponent<TownDialogueProgress>(out var progress)) progress.enabled = false;
            string bankId = id == "aunt" ? "center_aunt" : id == "grandpa" ? "silver" : id;
            if (bankId == "cherrl") RetailResidentBanks.Apply(actor, bankId);
            else RetailResidentBanks.ApplyBank(actor, RetailResidentBanks.BankFor(bankId));
            var view = actor.GetComponent<ActorLocomotionView>();
            if (view)
            {
                view.Present(_homecomingLanding - point, 0f, false);
            }
        }

        private bool HandleBeldoHomecoming()
        {
            if (!HomecomingPlaying) return false;
            if (_homecomingScene == HomecomingScene.Credits)
            {
                HandleBeldoCreditsSkip();
                return true;
            }
            if (_homecomingScene == HomecomingScene.Epilogue)
            {
                if (_interact?.WasPressedThisFrame() == true || _cancel?.WasPressedThisFrame() == true) AdvanceHomecomingEpilogue();
                return true;
            }
            if ((_homecomingScene is HomecomingScene.Waiting or HomecomingScene.Reunion) && _homecomingBlack <= 0f &&
                _interact?.WasPressedThisFrame() == true) AdvanceHomecoming();
            return true;
        }

        private void AdvanceHomecomingEpilogue()
        {
            if (_homecomingScene != HomecomingScene.Epilogue) return;
            if (++_homecomingLine >= HomecomingEpilogue.Length) _homecomingScene = HomecomingScene.Closing;
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void AdvanceHomecoming()
        {
            if (_homecomingBlack > 0f) return;
            if (_homecomingScene == HomecomingScene.Waiting && ++_homecomingLine >= HomecomingWaitingLines.Length)
                _homecomingScene = HomecomingScene.Arrival;
            else if (_homecomingScene == HomecomingScene.Reunion && ++_homecomingLine >= HomecomingReunion.Length)
                _homecomingScene = HomecomingScene.Closing;
            PlayRetailSound(RetailSfx.Confirm);
        }

        private static string HomecomingSpeakerLabel(string speaker) => speaker switch
        {
            "Hunter" => T("Hunter", "Caçador"),
            "Customer" => T("Customer", "Cliente"),
            "Uncle" => T("Uncle", "Tio"),
            "Aunt" => T("Aunt", "Tia"),
            "Grandpa" => T("Grandpa", "Vovô"),
            _ => speaker
        };

        private void DrawBeldoHomecoming(float width, float height)
        {
            if (_homecomingScene == HomecomingScene.Credits)
            {
                DrawBeldoCredits(width, height);
                return;
            }
            var screen = new Rect(0, 0, width, height);
            if (_homecomingScene == HomecomingScene.Epilogue)
            {
                DrawHudFill(screen, Color.black);
                var page = HomecomingEpilogue[Mathf.Clamp(_homecomingLine, 0, HomecomingEpilogue.Length - 1)];
                string text = ResolveHeroName(T(page.En, page.Pt));
                float textHeight = CachedTextHeight(_dialogueTextStyle, text, width * .7f) + 12f;
                var area = new Rect(width * .15f, (height - textHeight) * .5f, width * .7f, textHeight);
                DrawHudText(area, text, _dialogueTextStyle);
                DrawContinuePrompt(new Rect(area.x, area.y, area.width, area.height + 40f), AdvanceHomecomingEpilogue);
                return;
            }
            DrawHudFill(screen, new Color(.035f, .055f, .12f, _homecomingScene == HomecomingScene.Exterior ? .40f : .10f));
            if (_homecomingScene == HomecomingScene.Exterior && Event.current.type == EventType.Repaint)
            {
                float age = Time.unscaledTime - _homecomingStarted;
                int drops = MobileProfile.Active ? 65 : 110;
                var rainColor = new Color(.6f, .7f, .9f, .5f);
                for (int i = 0; i < drops; i++)
                {
                    float x = Mathf.Repeat(i * 137.53f - age * 105f, width);
                    float y = Mathf.Repeat(i * 83.21f + age * 380f, height);
                    DrawHudFill(new Rect(x, y, 1f, 12f + i % 8), rainColor);
                }
            }
            if (_homecomingScene is HomecomingScene.Waiting or HomecomingScene.Reunion)
            {
                var lines = _homecomingScene == HomecomingScene.Waiting ? HomecomingWaitingLines : HomecomingReunion;
                var line = lines[Mathf.Clamp(_homecomingLine, 0, lines.Length - 1)];
                string speaker = ResolveHeroName(line.Speaker);
                string body = ResolveHeroName(GameLanguage.Dialogue(line.Speaker, line.En, line.Pt));
                var box = new Rect(width * .065f, height * .73f, width * .87f, height * .23f);
                // Koh's own lines show his Redesigned portrait (Koh_variant0; no Classic portrait exists).
                DrawDialoguePortrait(line.Speaker == "{name}" ? ComedyKohPortrait(0) : FindDialoguePortrait(speaker), box);
                DrawDialogueFrame(box);
                DrawSpeakerWindow(box, HomecomingSpeakerLabel(speaker));
                DrawDialogueText(WindowDesignSystem.Content(box, footer: true), body, body);
                DrawContinuePrompt(box, AdvanceHomecoming);
            }
            if (_homecomingBlack > 0f) DrawHudFill(screen, new Color(0, 0, 0, _homecomingBlack));
        }

        private void StartHomecomingRain()
        {
            const int samples = 44100;
            var data = new float[samples];
            var random = new System.Random(73041);
            float low = 0f;
            for (int i = 0; i < samples; i++)
            {
                float noise = (float)random.NextDouble() * 2f - 1f;
                low = Mathf.Lerp(low, noise, .18f);
                data[i] = low * .5f;
            }
            _homecomingRainClip = AudioClip.Create("Homecoming rain", samples, 1, 22050, false);
            _homecomingRainClip.SetData(data, 0);
            _homecomingRain = gameObject.AddComponent<AudioSource>();
            _homecomingRain.playOnAwake = false;
            _homecomingRain.loop = true;
            _homecomingRain.clip = _homecomingRainClip;
            _homecomingRain.volume = _sfxVolume * .3f;
            if (_gameplayAudio) _homecomingRain.outputAudioMixerGroup = _gameplayAudio.outputAudioMixerGroup;
            _homecomingRain.Play();
        }

        private void ClearHomecomingCast()
        {
            if (_homecomingCast) RemoveGenerated(_homecomingCast);
            _homecomingCast = null;
            foreach (var resident in _homecomingHiddenResidents)
                if (resident) resident.SetActive(true);
            _homecomingHiddenResidents.Clear();
            _homecomingPlaces.Clear();
            if (_player) _player.SetActive(true);
        }

        private void ResetBeldoHomecoming()
        {
            if (_homecomingRoutine != null) StopCoroutine(_homecomingRoutine);
            _homecomingRoutine = null;
            ReleaseBeldoCredits();
            ClearHomecomingCast();
            StopHomecomingRain();
            _homecomingScene = HomecomingScene.None;
            _homecomingBlack = 0f;
        }

        private void StopHomecomingRain()
        {
            if (_homecomingRain) { _homecomingRain.Stop(); Destroy(_homecomingRain); }
            if (_homecomingRainClip) Destroy(_homecomingRainClip);
            _homecomingRain = null;
            _homecomingRainClip = null;
        }
    }
}
