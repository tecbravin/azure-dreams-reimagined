using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Vivian's walk after she stops dancing (route stage 7). Original: the theater script ends on
    /// "Sure, I've got nothing else to do. Let's go." (TOWN.BIN 0x4BB7xx) and the walk is a separate outdoor
    /// scene, TOWN.BIN 0x6B88D0–0x6B8C61: a choice window of Koh's own ([Let's go to the Restaurant.] /
    /// [Let me introduce U to my Mom!], both lead to the same line), "I'd rather take a walk outside...",
    /// "Wow... I had forgotten how blue the sky is.", then Ghosh arrives. Every Vivian line uses face 3
    /// (`1C 0C 03`). The walk route itself (positions, steps) is not decoded: Koh and Vivian leave the theater
    /// door and walk a few cells along the street, with pauses between the lines.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int VivianWalkFace = 3;
        private bool _vivianWalkAnimating;

        // Resident sprites already place their soles at root y=0. The player's
        // TownActorFootOffset belongs to Koh's visual and must not lift Vivian.
        private Vector3 VivianWalkGroundPosition(Vector3 position, bool player = false)
        {
            position.y = TownTerrainHeight(position) + (player ? TownActorFootOffset : 0f);
            return position;
        }

        private IEnumerator PlayVivianWalkScene(NPCController theaterVivian)
        {
            if (!theaterVivian || StoryRoom != TheaterRoom || StoryStage("vivian") != 7 || _vivianWalkAnimating) yield break;
            _vivianWalkAnimating = true;
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime) { _fadeToBlack = t / 0.5f; yield return null; }
            _fadeToBlack = 1f;
            yield return LeaveInterior();
            if (_interior || !_player)
            {
                _fadeToBlack = 0f;
                _vivianWalkAnimating = false;
                yield break;
            }

            // Out of the theater door, side by side, facing away from the building.
            Vector2 facing = _outsideFacing == Vector2.zero ? Vector2.down : _outsideFacing;
            var forward = new Vector3(facing.x, 0f, facing.y).normalized; // town facing: up = +z
            if (forward == Vector3.zero) forward = Vector3.forward;
            var side = Vector3.Cross(Vector3.up, forward).normalized;
            var start = _player.transform.position;
            var vivianStart = start + side * 0.9f;
            SpawnStoryResident("vivian", "vivian_walk", "Vivian",
                new Vector2Int(Mathf.RoundToInt(vivianStart.x), Mathf.RoundToInt(vivianStart.z)), vivianStart);
            var vivian = FindStoryActor("vivian_walk");
            if (vivian) vivian.transform.position = VivianWalkGroundPosition(vivianStart);
            UpdateCameraFollow(snap: true);
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime) { _fadeToBlack = 1f - t / 0.5f; yield return null; }
            _fadeToBlack = 0f;
            if (!vivian)
            {
                _vivianWalkAnimating = false;
                AdvanceTownStory("vivian", 8);
                yield break;
            }

            yield return VivianWalkTogether(vivian, forward * 2f, 1.6f);
            _vivianWalkAnimating = false;
            StoryAsk(vivian, "", "", null,
                (T("[Let's go to the Restaurant.]", "[Vamos ao restaurante.]"), () => VivianWalkFreshAir(vivian, forward)),
                (T("[Let me introduce U to my Mom!]", "[Quero te apresentar à minha mãe!]"), () => VivianWalkFreshAir(vivian, forward)));
        }

        private void VivianWalkFreshAir(NPCController vivian, Vector3 forward) =>
            VivianTalk(vivian, VivianWalkFace, "I'd rather take a walk outside\nand take in all that fresh air.\nPhew...",
                "Prefiro dar uma volta lá fora\ne respirar um pouco de ar fresco.\nUfa...",
                () => StartCoroutine(VivianWalkUnderTheSky(vivian, forward)));

        private IEnumerator VivianWalkUnderTheSky(NPCController vivian, Vector3 forward)
        {
            _vivianWalkAnimating = true;
            yield return VivianWalkTogether(vivian, forward * 2.5f, 2f);
            // A short pause, Vivian looking up before the line about the sky.
            if (vivian && vivian.TryGetComponent<ActorLocomotionView>(out var view)) view.Present(-forward, 0f, false);
            yield return new WaitForSecondsRealtime(0.8f);
            _vivianWalkAnimating = false;
            if (!vivian) yield break;
            VivianTalk(vivian, VivianWalkFace, "Wow...\nI had forgotten how blue the\nsky is.",
                "Nossa...\nEu tinha esquecido como o\ncéu é azul.", () => StartCoroutine(VivianWalkGhoshArrives(vivian, forward)));
        }

        private IEnumerator VivianWalkGhoshArrives(NPCController vivian, Vector3 forward)
        {
            _vivianWalkAnimating = true;
            var side = Vector3.Cross(Vector3.up, forward).normalized;
            var stop = vivian.transform.position + side * 1.1f;
            var from = stop + side * 3f + forward * 1f;
            SpawnStoryResident("ghosh", "vivian_walk_ghosh", "Ghosh",
                new Vector2Int(Mathf.RoundToInt(from.x), Mathf.RoundToInt(from.z)), from);
            var ghosh = FindStoryActor("vivian_walk_ghosh");
            if (ghosh)
            {
                ghosh.transform.position = VivianWalkGroundPosition(from);
                yield return PlayStoryWalk(ghosh, VivianWalkGroundPosition(stop), 1.4f);
            }
            _vivianWalkAnimating = false;
            if (!vivian || !ghosh)
            {
                AdvanceTownStory("vivian", 8);
                yield break;
            }
            // TOWN.BIN 0x6B88D0–0x6B8C61 (speaker 06 = Ghosh).
            GhoshSequence(ghosh, () =>
                    VivianTalk(vivian, VivianWalkFace, "Are you talking about {name}?\nHe's an important friend of\nmine.",
                        "Está falando do {name}?\nEle é um amigo muito importante\npara mim.", () =>
                            GhoshSequence(ghosh, () => VivianBarOrTheaterChoice(vivian, ghosh),
                                ("It mustn't be.\nYou are being deceived.", "Não pode ser.\nEle está enganando você."),
                                ("Here, come to the bar with me.\nPlease let me see your\nwonderful dancing.",
                                    "Venha comigo ao bar.\nPor favor, quero ver você\ndançar de novo."))),
                ("Hello, Miss Vivian.\nI bless this day, for being\nable to meet you.", "Olá, senhorita Vivian.\nQue dia abençoado, encontrar\nvocê assim."),
                ("By the way...\nWhat is your relationship with\nthat scum beside you?", "A propósito...\nQuem é esse canalha ao seu\nlado?"));
        }

        // Koh and Vivian walk the same offset together (cutscene: input is held by _vivianWalkAnimating).
        private IEnumerator VivianWalkTogether(NPCController vivian, Vector3 offset, float duration)
        {
            if (!_player) yield break;
            var kohFrom = _player.transform.position;
            var kohTo = VivianWalkGroundPosition(kohFrom + offset, player: true);
            Vector3 vivianTo = vivian ? vivian.transform.position + offset : Vector3.zero;
            if (vivian) StartCoroutine(PlayStoryWalk(vivian, VivianWalkGroundPosition(vivianTo), duration));
            for (float t = 0f; t < duration && _player; t += Time.unscaledDeltaTime)
            {
                _player.transform.position = Vector3.Lerp(kohFrom, kohTo, EaseCutsceneWalk(t / duration));
                _playerLocomotion?.Present(offset, t * 4f, true);
                UpdateCameraFollow(snap: false);
                yield return null;
            }
            if (!_player) yield break;
            _player.transform.position = kohTo;
            _playerCell = new Vector2Int(Mathf.RoundToInt(kohTo.x), Mathf.RoundToInt(kohTo.z));
            _playerLocomotion?.Present(offset, 0f, false);
        }

        // "Dance again at the Theater!" branch: after "I... I must... return..." she walks back to the theater door
        // and the route still advances, so the walk never repeats.
        private IEnumerator VivianWalkReturnToTheater(NPCController vivian)
        {
            // The route moves on either way (user request): next step is stage 8, Vivian's return at the bar.
            AdvanceTownStory("vivian", 8);
            if (!vivian || _interior) yield break;
            var theater = _builtTownLots.Find(project => project.Id == "theater");
            if (theater != null)
            {
                _vivianWalkAnimating = true;
                var door = new Vector3(theater.Entrance.x, 0f, theater.Entrance.y);
                yield return PlayStoryWalk(vivian, VivianWalkGroundPosition(door), 2.2f);
                _vivianWalkAnimating = false;
            }
            if (vivian) vivian.gameObject.SetActive(false);
            var ghosh = FindStoryActor("vivian_walk_ghosh");
            if (ghosh) ghosh.gameObject.SetActive(false);
        }
    }
}
