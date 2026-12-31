using System;
using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private bool _poolSceneAnimating, _poolEntrySceneChecked, _poolHecklersStarted;
        private float _poolEntryStarted;

        private void PlaceVivianBesideKoh(NPCController vivian)
        {
            if (!_player || !vivian) return;
            var feet = _player.transform.position - Vector3.up * TownActorFootOffset;
            if (Vector3.Distance(vivian.transform.position, feet) < 2.5f) return;
            foreach (var offset in new[] { Vector3.right, Vector3.left, Vector3.back, Vector3.forward })
            {
                var spot = RetailTownActorPosition(feet + offset, 0f);
                if (!TownPositionOpen(spot, spot.y)) continue;
                vivian.transform.position = spot;
                vivian.GetComponent<ActorLocomotionView>()?.Present(feet - spot, 0f, false);
                return;
            }
        }
        private const int VivianPoolEventFlag = 0x1200;
        private const int MiaPoolEventFlag = 0x1201;
        private const int PoolOpenFlag = 4604; // Fp_pool_open
        private const int VivianPoolPresentFlag = 4606; // Fp_bibian_pool
        private const int MiaPoolPresentFlag = 4607; // Fp_mia_pool
        private const int KohSwimsuitFlag = 4610; // F_player_mizugi

        private static string PoolSwimsuitBank(string id) => id switch
        {
            "pool_nico" => "pool_niko", "pool_selfi" => "pool_selfy",
            "pool_patty" => "pool_paty", "pool_fur" => "pool_far",
            "pool_cherrl" => "pool_cheril", "pool_ghosh" => "pool_gosh",
            "mia" => "pool_mia", "vivian" => "pool_vivian", _ => null
        };

        private bool WearingPoolSprite(NPCController npc)
        {
            if (!npc) return false;
            var bank = PoolSwimsuitBank(npc.npcId);
            return bank != null && npc.GetComponent<RetailTownResidentSpriteView>() is { } view && view.UsesResidentPath(RetailResidentBanks.Folder + bank)
                || npc.TryGetComponent<PoolAttireView>(out _);
        }

        private void ConfigureRestoredPoolEventState()
        {
            _poolEntrySceneChecked = _poolHecklersStarted = false;
            _poolEntryStarted = Time.unscaledTime;
            var flags = TownRetailScriptFlags.CreatePersistent();
            if (TownSaveVariables.GetInt(VivianPoolDateKey) is 1 or 2) flags.SetBit(VivianPoolEventFlag);
            if (MiaStage() == MiaPoolDate) flags.SetBit(MiaPoolEventFlag);
        }

        // Apart on purpose: a lambda inside the per-frame check allocates its closure on every call.
        private void BeginMiaPoolDate(NPCController mia) =>
            WottaGreetsDate(FindStoryActor("wookie"), () => MiaPoolConversation(mia));

        private bool HandleRestoredPoolEvents()
        {
            if (!InRestoredPool || _storySpeaker || _poolSceneAnimating || _inventoryOpen || _settingsOpen) return false;
            if (!_poolEntrySceneChecked)
            {
                if (MiaStage() == MiaPoolDate && FindStoryActor("mia") is { } mia)
                {
                    _poolEntrySceneChecked = true;
                    BeginMiaPoolDate(mia);
                    return true;
                }
                if (TownSaveVariables.GetInt(VivianPoolDateKey) == 1)
                {
                    // Vivian may be spawned a frame after the room: keep looking for a moment instead of
                    // giving up on the first frame (the date then never started).
                    if (FindStoryActor("vivian") is { } vivian)
                    {
                        _poolEntrySceneChecked = true;
                        PlaceVivianBesideKoh(vivian); // she arrives with him (event 0x533602 at the entrance)
                        return VivianPoolStory(vivian);
                    }
                    if (Time.unscaledTime - _poolEntryStarted < 3f) return false;
                }
                _poolEntrySceneChecked = true;
            }
            if (!_poolHecklersStarted && !TownSaveVariables.GetBool(VivianPoolHecklersSeenKey) &&
                TownSaveVariables.GetInt(VivianPoolDateKey) == 2 && FindStoryActor("vivian") is { } date &&
                Vector3.Distance(date.transform.position, _player.transform.position) < 4f &&
                FindStoryActor("pool_heckler_big") is { } brother)
            {
                _poolHecklersStarted = true;
                StartCoroutine(PlayPoolHecklerApproach(brother, date));
                return true;
            }
            return false;
        }

        private void ChangePoolOutfit(NPCController npc, Action next, Vector3? returnTo = null)
        {
            if (_poolSceneAnimating || !npc) return;
            StartCoroutine(PlayPoolOutfitChange(npc, next, returnTo));
        }

        private IEnumerator PoolDeckWalk(NPCController npc, Vector3 destination)
        {
            if (!npc) yield break;
            // The northern deck (Z=15) skirts the water rectangle X18..29/Z18..30.
            var lane = new Vector3(npc.transform.position.x, npc.transform.position.y, 15f);
            yield return PoolOutfitWalkLeg(npc, lane);
            if (!npc) yield break;
            lane = new Vector3(destination.x, destination.y, 15f);
            yield return PoolOutfitWalkLeg(npc, lane);
            if (npc) yield return PoolOutfitWalkLeg(npc, destination);
        }

        private IEnumerator PoolOutfitWalkLeg(NPCController npc, Vector3 target)
        {
            if (!npc) yield break;
            // Keep the dialogue actor alive/enabled throughout the clothing change.
            // PlayStoryWalk disables NPCController, whose OnDisable cancels dialogue.
            var view = npc.GetComponent<ActorLocomotionView>();
            var from = npc.transform.position;
            var direction = target - from;
            direction.y = 0f;
            float duration = Mathf.Max(.15f, direction.magnitude / 3.5f);
            for (float elapsed = 0f; npc && InRestoredPool && elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float step = AssetMode.IsReimagined ? EaseCutsceneWalk(elapsed / duration) : elapsed / duration;
                npc.transform.position = Vector3.Lerp(from, target, step);
                view?.Present(direction, elapsed * 4f, true);
                yield return null;
            }
            if (!npc) yield break;
            if (InRestoredPool) npc.transform.position = target;
            view?.Present(direction, 0f, false);
        }

        private IEnumerator PlayPoolOutfitChange(NPCController npc, Action next, Vector3? returnTo = null)
        {
            _poolSceneAnimating = true;
            var home = returnTo ?? npc.transform.position;
            // The changing house has two doors (mesh: door recesses X19.5-22.5 at Z13, a sign over
            // each at X20 and X22). Koh uses the X20 one; the women go through the other door.
            bool male = npc.npcId.Contains("ghosh") || npc.npcId == "wookie";
            var changing = new Vector3(male ? PoolChangingRoomPosition.x : PoolWomenChangingRoomX, home.y, PoolChangingRoomPosition.z);
            Renderer[] hidden = null;
            bool[] wasEnabled = null;
            try
            {
                yield return PoolDeckWalk(npc, changing);
                if (!npc || !InRestoredPool) yield break;
                // Hide only Mia/the bather's presentation. Deactivating the NPC also
                // cancels dialogue and fires unrelated OnDisable handlers mid-scene.
                hidden = npc.GetComponentsInChildren<Renderer>(true);
                wasEnabled = new bool[hidden.Length];
                for (int i = 0; i < hidden.Length; i++)
                {
                    wasEnabled[i] = hidden[i].enabled;
                    hidden[i].enabled = false;
                }
                yield return new WaitForSecondsRealtime(.35f);
                if (!npc || !InRestoredPool) yield break;
                for (int i = 0; i < hidden.Length; i++)
                    if (hidden[i]) hidden[i].enabled = wasEnabled[i];
                hidden = null;
                ApplyPoolPresentation(npc);
                yield return PoolDeckWalk(npc, home);
                if (npc && _player)
                    npc.GetComponent<ActorLocomotionView>()?.Present(_player.transform.position - npc.transform.position, 0f, false);
            }
            finally
            {
                if (hidden != null)
                    for (int i = 0; i < hidden.Length; i++)
                        if (hidden[i]) hidden[i].enabled = wasEnabled[i];
                _poolSceneAnimating = false;
            }
            if (npc && InRestoredPool) next?.Invoke();
        }

        // Mia's pool date (TOWN.BIN 0x536A0A–0x536E39): the command blocks between the lines are not decoded. After
        // changing she walks over to Koh (MiaPoolConversation) and, after "I'm so excited.", both walk together to
        // screen-left (+X) along the north deck (Z 15), where Ghosh then shows up (user description).
        private Vector3 MiaBesideKoh() => _player
            ? new Vector3(_player.transform.position.x, 1f, Mathf.Max(15f, _player.transform.position.z) + 1f)
            : Vector3.zero;

        private IEnumerator PlayMiaPoolWalkTogether(NPCController mia)
        {
            if (!mia || !_player) yield break;
            _poolSceneAnimating = true;
            try
            {
                var kohStart = _player.transform.position;
                // Interior camera faces -Z: world +X is screen-left. Both walk
                // horizontally, on parallel lanes, rather than Mia leading Koh.
                var legs = new[] { new Vector3(kohStart.x, 0f, Mathf.Max(15f, kohStart.z)),
                    new Vector3(Mathf.Max(kohStart.x + 3.5f, 22.5f), 0f, Mathf.Max(15f, kohStart.z)) };
                var miaLocomotion = mia.GetComponent<ActorLocomotionView>();
                _townFacing = Vector2.right;
                _kohSprite?.SetFacing(_townFacing);
                foreach (var leg in legs)
                {
                    var kohFrom = _player.transform.position;
                    var kohTo = RetailTownActorPosition(leg, TownActorFootOffset);
                    float duration = Mathf.Max(.2f, Vector3.Distance(new Vector3(kohFrom.x, 0f, kohFrom.z), leg) / 2.2f);
                    var miaFrom = mia.transform.position;
                    var miaTo = RetailTownActorPosition(leg + Vector3.forward, 0f);
                    var direction = kohTo - kohFrom; direction.y = 0f;
                    for (float t = 0f; t < duration && _player; t += Time.unscaledDeltaTime)
                    {
                        float step = AssetMode.IsReimagined ? EaseCutsceneWalk(t / duration) : t / duration;
                        _player.transform.position = Vector3.Lerp(kohFrom, kohTo, step);
                        if (mia)
                        {
                            mia.transform.position = Vector3.Lerp(miaFrom, miaTo, step);
                            miaLocomotion?.Present(Vector3.right, t * 4f, true);
                        }
                        _playerLocomotion?.Present(direction, t * 4f, true);
                        UpdateCameraFollow(snap: false);
                        yield return null;
                    }
                    if (!_player) yield break;
                    _player.transform.position = kohTo;
                    if (mia) mia.transform.position = miaTo;
                    _playerCell = new Vector2Int(Mathf.RoundToInt(kohTo.x), Mathf.RoundToInt(kohTo.z));
                }
                _playerLocomotion?.Present(Vector3.right, 0f, false);
                if (mia) miaLocomotion?.Present(Vector3.right, 0f, false);
                _townFacing = new Vector2(1f, 0f);
                _kohSprite?.SetFacing(_townFacing);
                yield return new WaitForSecondsRealtime(.25f);
            }
            finally { _poolSceneAnimating = false; }
        }

        private IEnumerator MiaPoolWalkThenGhosh(NPCController mia)
        {
            yield return PlayMiaPoolWalkTogether(mia);
            if (mia && InRestoredPool) MiaPoolGhoshEntrance(mia);
        }

        private void MiaPoolGhoshEntrance(NPCController mia)
        {
            if (!_poolSceneAnimating) StartCoroutine(PlayMiaPoolGhoshEntrance(mia));
        }

        private IEnumerator PlayMiaPoolGhoshEntrance(NPCController mia)
        {
            _poolSceneAnimating = true;
            try
            {
                var ghosh = FindStoryActor("pool_ghosh");
                if (ghosh && mia)
                {
                    var stop = mia.transform.position + Vector3.right * 1.5f;
                    yield return PoolDeckWalk(ghosh, stop);
                    if (ghosh) ghosh.GetComponent<ActorLocomotionView>()?.Present(mia.transform.position - ghosh.transform.position, 0f, false);
                }
            }
            finally { _poolSceneAnimating = false; }
            if (mia && InRestoredPool) MiaPoolGhoshConversation(mia);
        }

        private void FinishMiaPoolDate(NPCController mia)
        {
            var flags = TownRetailScriptFlags.CreatePersistent();
            flags.ClearBit(MiaPoolEventFlag);
            flags.SetBit(MiaPoolPresentFlag);
            AdvanceTownStory("mia", MiaLibraryFollowUpOne);
            if (mia && InRestoredPool) StartCoroutine(PlayPoolDeparture(mia));
        }

        private IEnumerator PlayPoolDeparture(NPCController npc)
        {
            _poolSceneAnimating = true;
            try
            {
                var exit = HomeEntry(_interior) + Vector3.forward * 2f;
                exit.y = npc.transform.position.y;
                yield return PoolDeckWalk(npc, exit);
                if (npc) npc.gameObject.SetActive(false);
            }
            finally { _poolSceneAnimating = false; }
        }

        private IEnumerator PlayPoolHecklerApproach(NPCController brother, NPCController vivian)
        {
            _poolSceneAnimating = true;
            try
            {
                var little = FindStoryActor("pool_heckler_little");
                if (brother && vivian)
                    yield return PlayStoryWalk(brother, vivian.transform.position + Vector3.right * 1.4f, .6f);
                if (little && brother)
                    yield return PlayStoryWalk(little, brother.transform.position + Vector3.forward, .6f);
            }
            finally { _poolSceneAnimating = false; }
            if (brother && InRestoredPool) VivianPoolHecklers(brother);
        }

        private void FinishVivianPoolTrip(NPCController vivian)
        {
            // Original ending: Wotta's "Come again!" and back to town (TowerGameController.VivianPoolDate.cs).
            StartCoroutine(PlayVivianPoolDateEnding(vivian));
        }

        private IEnumerator PlayVivianPoolReturn(NPCController vivian)
        {
            if (vivian) yield return PlayPoolDeparture(vivian);
            SetVivianPoolVisit(3);
            if (InRestoredPool) yield return LoadInterior(BarRoom);
        }

        private IEnumerator PlayPoolHecklerDeparture()
        {
            foreach (string id in new[] { "pool_heckler_big", "pool_heckler_little" })
                if (FindStoryActor(id) is { } npc) yield return PlayPoolDeparture(npc);
        }
    }
}
