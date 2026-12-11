using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string BeldoHomecomingSeenKey = "tower.beldo_homecoming_seen";
        private enum HomecomingScene { None, Exterior, Loading, Waiting, Arrival, Reunion, Closing, Credits }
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
            "ghosh", "jorda", "aunt", "grandpa"
        };

        // Adapted reunion dialogue; it does not advance or require any romance quest.
        private static readonly (string Speaker, string En, string Pt)[] HomecomingWaitingLines =
        {
            ("Wreath", "The rain still hasn't stopped... {name}, please come home safely.",
                "A chuva ainda não parou... {name}, por favor, volte em segurança."),
            ("Weedy", "Everyone came to wait for my brother. He'll be back, won't he?",
                "Todo mundo veio esperar pelo meu irmão. Ele vai voltar, não vai?"),
            ("Nico", "Of course he will. He promised he'd come back.",
                "Claro que vai. Ele prometeu que voltaria."),
            ("Ghosh", "Listen... someone is at the door.", "Escutem... tem alguém na porta.")
        };

        private static readonly (string Speaker, string En, string Pt)[] HomecomingReunionLines =
        {
            ("Weedy", "{name}! You're home!", "{name}! Você voltou!"),
            ("Wreath", "Welcome home, {name}. We've all been waiting for you.",
                "Bem-vindo a casa, {name}. Estávamos todos esperando por você."),
            ("{name}", "I'm home. Beldo is defeated... it's finally over.",
                "Eu voltei. Beldo foi derrotado... finalmente acabou."),
            ("Nico", "You made us worry! Don't ever disappear like that again.",
                "Você deixou todo mundo preocupado! Nunca mais suma desse jeito."),
            ("Fur", "Come inside. You're soaked! We can hear the whole story once you're warm.",
                "Entre logo. Você está encharcado! Depois de se aquecer, você conta tudo."),
            ("Selfi", "I knew you'd make it. Still... I'm glad you're here.",
                "Eu sabia que você conseguiria. Mesmo assim... que bom que você está aqui."),
            ("Patty", "There's food for everyone. You must be starving!",
                "Tem comida para todo mundo. Você deve estar morrendo de fome!"),
            ("Vivian", "Monsbaiya's hero deserves a proper welcome!",
                "O herói de Monsbaiya merece uma recepção de verdade!"),
            ("Mia", "There will be time for the Tower's secrets later. Today, just rest.",
                "Os segredos da Torre podem esperar. Hoje, apenas descanse."),
            ("Cherrl", "Thank you for coming back to us, {name}.",
                "Obrigada por voltar para nós, {name}."),
            ("Ghosh", "Well... you did it. I'll admit it: I'm glad you're safe.",
                "Bem... você conseguiu. Eu admito: estou feliz que você esteja bem."),
            ("Jorda", "May this house always shelter those who return to it.",
                "Que esta casa sempre acolha aqueles que voltam para ela."),
            ("Aunt", "Let's get you out of those wet clothes before you catch a cold.",
                "Vamos tirar essa roupa molhada antes que você pegue um resfriado."),
            ("Grandpa", "Rain in the desert... and everyone together again. What a day.",
                "Chuva no deserto... e todos reunidos outra vez. Que dia!"),
            ("Kewne", "We made it home, {name}.", "Conseguimos voltar para casa, {name}."),
            ("Wreath", "You don't have to say anything else tonight. You're home.",
                "Não precisa dizer mais nada esta noite. Você está em casa.")
        };

        // Rejecting Kewne in Beldo's finale removes him from the reunion too.
        private (string Speaker, string En, string Pt)[] _homecomingReunion;

        private static bool KewneDeparted => TownRetailScriptFlags.CreatePersistent().IsFlagSet(KewneDepartedFlag);

        private (string Speaker, string En, string Pt)[] HomecomingReunion => _homecomingReunion ??= KewneDeparted
            ? System.Array.FindAll(HomecomingReunionLines, line => line.Speaker != "Kewne")
            : HomecomingReunionLines;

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
                // CompleteBeldoVictory supplies the reward notice after starting the return.
                if (!string.IsNullOrEmpty(_message)) _homecomingReturnMessage = _message;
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
                _player.transform.position = Vector3.Lerp(_homecomingEntry, _homecomingLanding, elapsed / arrivalSeconds);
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
            TownSaveVariables.SetBool(BeldoHomecomingSeenKey, true);
            TownSaveVariables.SetInt(WreathHomecomingKey, (int)WreathHomecoming.Seen);
            PlayAreaMusic("KohHouseTheme.mp3");
            _message = _homecomingReturnMessage ?? T("Welcome home, {name}.", "Bem-vindo a casa, {name}.");
            _message = ResolveHeroName(_message);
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
            for (int radius = 1; radius <= 10; radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius) continue;
                point = new Vector3(_homecomingFocus.x + x * .9f, 0f, _homecomingFocus.z + z * 1.1f);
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
                    if ((placed - point).sqrMagnitude < .64f) { occupied = true; break; }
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
            if (!prefab && id is "aunt" or "grandpa") prefab = FindStoryResidentPrefab("dar");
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
            if ((_homecomingScene is HomecomingScene.Waiting or HomecomingScene.Reunion) && _homecomingBlack <= 0f &&
                _interact?.WasPressedThisFrame() == true) AdvanceHomecoming();
            return true;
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

        private void DrawBeldoHomecoming(float width, float height)
        {
            if (_homecomingScene == HomecomingScene.Credits)
            {
                DrawBeldoCredits(width, height);
                return;
            }
            var screen = new Rect(0, 0, width, height);
            DrawHudFill(screen, new Color(.035f, .055f, .12f, _homecomingScene == HomecomingScene.Exterior ? .40f : .10f));
            if (_homecomingScene == HomecomingScene.Exterior)
                for (int i = 0; i < 110; i++)
                {
                    float age = Time.unscaledTime - _homecomingStarted;
                    float x = Mathf.Repeat(i * 137.53f - age * 105f, width);
                    float y = Mathf.Repeat(i * 83.21f + age * 380f, height);
                    DrawHudFill(new Rect(x, y, 1f, 12f + i % 8), new Color(.6f, .7f, .9f, .5f));
                }
            if (_homecomingScene is HomecomingScene.Waiting or HomecomingScene.Reunion)
            {
                var lines = _homecomingScene == HomecomingScene.Waiting ? HomecomingWaitingLines : HomecomingReunion;
                var line = lines[Mathf.Clamp(_homecomingLine, 0, lines.Length - 1)];
                string speaker = ResolveHeroName(line.Speaker);
                string body = ResolveHeroName(T(line.En, line.Pt));
                var box = new Rect(width * .065f, height * .73f, width * .87f, height * .23f);
                // Koh's own lines show his Redesigned portrait (Koh_variant0; no Classic portrait exists).
                DrawDialoguePortrait(line.Speaker == "{name}" ? ComedyKohPortrait(0) : FindDialoguePortrait(speaker), box);
                DrawDialogueFrame(box);
                DrawSpeakerWindow(box, speaker);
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
