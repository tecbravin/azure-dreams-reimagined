using System;
using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private bool _nicoFountainAnimating;
        private bool _nicoGhoshMusic;
        private bool _nicoGhoshLeaving;
        private int _nicoFountainSceneVersion;
        private Vector3 _nicoGhoshDeparture;
        private const string NicoCheroArrivedKey = StoryPrefix + "nico.chero_arrived";

        // F_sero_end (5213) is set by NicoCheroApology. Stage fallback supports saves
        // written before the native completion flag was mirrored by this port.
        private static bool HasCompletedCheroEvent(int nicoStage, bool eventEnded) =>
            eventEnded || nicoStage >= NicoConfessionWake;

        private bool CheroEventCompleted => HasCompletedCheroEvent(StoryStage("nico"),
            TownRetailScriptFlags.CreatePersistent().IsFlagSet(NicoCheroEndedFlag));

        private const string NicoStageKey = StoryPrefix + "nico.stage"; // checked every frame in town

        private bool HandleNicoCheroArrival()
        {
            if (_area != Area.Town || _interior || !_player || _storySpeaker || _inventoryOpen || _settingsOpen ||
                TownSaveVariables.GetInt(NicoStageKey) != NicoCheroIntroduction || !StoryNewDay("nico")) return false;
            var chero = FindStoryActor("chero");
            var entrance = chero ? chero.transform.position : CellPosition(TownResidentPlacementCatalog.GetTownCells("chero")[0]);
            if (HorizontalDistanceSquared(_player.transform.position, entrance) > 25f) return false;
            // The proximity trigger must not require a visible actor waiting in town.
            if (!chero) { SpawnNicoChero(); chero = FindStoryActor("chero"); }
            if (!chero) return false;
            // Resume an interrupted arrival instead of leaving stage10 without an actor or replaying its walk.
            if (TownSaveVariables.GetBool(NicoCheroArrivedKey)) return NicoStory(chero);
            TownSaveVariables.SetBool(NicoCheroArrivedKey, true);
            TownSaveVariables.Save();
            StartCoroutine(PlayNicoCheroArrival(chero));
            return true;
        }

        private IEnumerator PlayNicoCheroArrival(NPCController chero)
        {
            _nicoFountainAnimating = true;
            try
            {
                var stop = chero.transform.position;
                chero.transform.position = stop + Vector3.left * 3f;
                yield return PlayStoryWalk(chero, stop, 1.2f);
            }
            finally { _nicoFountainAnimating = false; }
            if (chero && _area == Area.Town && !_interior) NicoStory(chero);
        }

        // TOWN.BIN 0x2CFB11 / 0x2D2662: fade command, 31 frames at 30 Hz, then the next cue.
        private const float NicoGhoshMusicFade = 31f / 30f;
        private const float NicoGhoshWalkSpeed = 3f; // retail walk: 32/3 frames per tile at 30 Hz
        private const float NicoFollowDistance = 1.2f;

        // Donation and celebration start Ghosh's theme before he walks in; in the Chero
        // confrontation (TOWN.BIN 0x2D3005) it starts after he arrives, before his first line.
        private void BeginNicoGhoshArrival(NPCController ghosh, Action dialogue, bool themeOnEntrance = true)
        {
            if (!ghosh || _nicoFountainAnimating || _nicoGhoshLeaving) return;
            _nicoFountainGhoshGuest = ghosh;
            StartCoroutine(PlayNicoGhoshArrival(ghosh, dialogue, themeOnEntrance));
        }

        private IEnumerator PlayNicoGhoshArrival(NPCController ghosh, Action dialogue, bool themeOnEntrance)
        {
            int scene = _nicoFountainSceneVersion;
            _nicoFountainAnimating = true;
            try
            {
                Vector3 stop = ghosh.transform.position;
                // He talks to Nico from below her (screen-down = +Z), not from the side where the fountain is.
                var nicoHost = FindStoryActor("nico_fountain");
                if (!nicoHost) nicoHost = FindStoryActor("nico");
                if (nicoHost)
                {
                    Vector3 nicoPosition = nicoHost.transform.position;
                    stop = new Vector3(nicoPosition.x, stop.y, nicoPosition.z + 1.3f);
                }
                // Never stop on top of Koh (retail moves Koh one tile aside instead).
                if (_player)
                {
                    Vector3 gap = _player.transform.position - stop;
                    gap.y = 0f;
                    if (gap.sqrMagnitude < 1f) stop.z += gap.z >= 0f ? -1.1f : 1.1f;
                }
                // Enter from below the square (bottom of the screen), rather than materializing beside Nico.
                _nicoGhoshDeparture = stop + Vector3.forward * 8f; // from/to the bottom of the screen (+Z is down in town)
                ghosh.transform.position = _nicoGhoshDeparture;
                RefreshTownNpcCells();
                if (themeOnEntrance)
                {
                    _nicoGhoshMusic = true;
                    ghosh.gameObject.SetActive(false);
                    yield return FadeOutAreaMusic(NicoGhoshMusicFade);
                    if (scene != _nicoFountainSceneVersion || !ghosh) yield break;
                    PlayGhoshFountainTheme();
                    ghosh.gameObject.SetActive(true);
                }
                yield return WalkNicoGhoshAroundFountain(ghosh, stop, arriving: true);
                if (scene != _nicoFountainSceneVersion || !ghosh) yield break;
                RefreshTownNpcCells();
                FaceNicoAndGhosh(ghosh);
            }
            finally
            {
                if (scene == _nicoFountainSceneVersion) _nicoFountainAnimating = false;
                else SetAreaMusicVolume();
            }
            if (scene != _nicoFountainSceneVersion || !ghosh || _area != Area.Town || _interior) yield break;
            _nicoGhoshMusic = true;
            PlayGhoshFountainTheme();
            dialogue?.Invoke();
        }

        private void PlayGhoshFountainTheme()
        {
            if (_playingMusicCue != "GhoshTheme.mp3") PlayAreaMusic("GhoshTheme.mp3");
            else SetAreaMusicVolume();
        }

        private void FaceNicoAndGhosh(NPCController ghosh)
        {
            var nico = FindStoryActor("nico_fountain");
            if (!nico) nico = FindStoryActor("nico");
            if (!nico) return;
            Vector3 toNico = nico.transform.position - ghosh.transform.position;
            toNico.y = 0f;
            if (toNico.sqrMagnitude < 0.0001f) return;
            ghosh.transform.rotation = Quaternion.LookRotation(toNico);
            ghosh.GetComponent<ActorLocomotionView>()?.Present(toNico, 0f, false);
            nico.transform.rotation = Quaternion.LookRotation(-toNico);
            nico.GetComponent<ActorLocomotionView>()?.Present(-toNico, 0f, false);
        }

        private IEnumerator WalkNicoGhoshAroundFountain(NPCController ghosh, Vector3 target, bool arriving)
        {
            var stop = arriving ? target : ghosh.transform.position;
            // He arrives from and leaves toward the bottom of the screen along a straight column below Nico,
            // which is clear of the fountain footprint (x60..66, z69..74).
            var path = new[] { _nicoGhoshDeparture };
            if (arriving)
            {
                for (int i = path.Length - 2; i >= 0 && ghosh; i--)
                    yield return PlayStoryWalk(ghosh, path[i],
                        Vector3.Distance(ghosh.transform.position, path[i]) / NicoGhoshWalkSpeed);
                if (ghosh) yield return PlayStoryWalk(ghosh, stop,
                    Vector3.Distance(ghosh.transform.position, stop) / NicoGhoshWalkSpeed);
            }
            else
                for (int i = 0; i < path.Length && ghosh; i++)
                    yield return PlayStoryWalk(ghosh, path[i],
                        Vector3.Distance(ghosh.transform.position, path[i]) / NicoGhoshWalkSpeed);
        }

        private IEnumerator PlayNicoGhoshDeparture(NPCController ghosh, Action done, NPCController companion)
        {
            int scene = _nicoFountainSceneVersion;
            _nicoGhoshLeaving = true;
            _nicoFountainAnimating = true;
            try
            {
                var following = ghosh && companion
                    ? StartCoroutine(WalkNicoAfterGhosh(companion, ghosh.transform.position, scene)) : null;
                if (ghosh) yield return WalkNicoGhoshAroundFountain(ghosh, _nicoGhoshDeparture, arriving: false);
                if (scene != _nicoFountainSceneVersion) yield break;
                RemoveNicoSceneGuest(ghosh);
                if (following != null) yield return following;
                if (scene != _nicoFountainSceneVersion) yield break;
                // His theme keeps playing while he walks away, then the town music returns.
                yield return FadeOutAreaMusic(NicoGhoshMusicFade);
            }
            finally
            {
                if (scene == _nicoFountainSceneVersion)
                {
                    _nicoFountainAnimating = false;
                    _nicoGhoshLeaving = false;
                    RestoreTownMusicAfterGhosh();
                }
                else SetAreaMusicVolume();
            }
            if (scene == _nicoFountainSceneVersion && _area == Area.Town && !_interior) done?.Invoke();
        }

        // TOWN.BIN 0x2D220D: after the finished-fountain talk Nico leaves with him, about a tile behind
        // along the same way around the fountain.
        private IEnumerator WalkNicoAfterGhosh(NPCController nico, Vector3 start, int scene)
        {
            float behind = NicoFollowDistance - Vector3.Distance(nico.transform.position, start);
            if (behind > 0f) yield return new WaitForSecondsRealtime(behind / NicoGhoshWalkSpeed);
            if (nico) yield return PlayStoryWalk(nico, start,
                Vector3.Distance(nico.transform.position, start) / NicoGhoshWalkSpeed);
            if (nico && scene == _nicoFountainSceneVersion)
                yield return WalkNicoGhoshAroundFountain(nico, _nicoGhoshDeparture, arriving: false);
            if (scene == _nicoFountainSceneVersion) RemoveNicoSceneGuest(nico);
        }

        private void RemoveNicoSceneGuest(NPCController guest)
        {
            if (!guest) return;
            _townPeople.Remove(guest);
            RemoveGenerated(guest.gameObject);
            RefreshTownNpcCells();
        }

        private void RestoreTownMusicAfterGhosh()
        {
            _nicoGhoshMusic = false;
            if (_area == Area.Town && !_interior) PlayAreaMusic("Town");
            SetAreaMusicVolume();
        }

        private void FinishNicoGhoshVisit(Action done, NPCController companion = null)
        {
            if (_nicoGhoshLeaving) return;
            var ghosh = _nicoFountainGhoshGuest;
            _nicoFountainGhoshGuest = null;
            if (ghosh) StartCoroutine(PlayNicoGhoshDeparture(ghosh, done, companion));
            else { RestoreTownMusicAfterGhosh(); done?.Invoke(); }
        }

        private void SpawnNicoChero()
        {
            if (FindStoryActor("chero")) return;
            SpawnStoryResident("monster_shop_hunter", "chero", "Chero", TownResidentPlacementCatalog.GetTownCells("chero")[0]);
        }
    }
}
