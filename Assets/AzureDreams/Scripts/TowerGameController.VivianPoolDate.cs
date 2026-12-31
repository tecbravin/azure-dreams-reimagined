using System;
using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Pool scene pieces decoded from the pool overlay (TOWN.BIN 0x51E000; script VA -> file =
    /// VA - 0x80010000 + 0x5298D0):
    ///  - Exit doors (table 0x521720 -> 0x53935C..0x539409): Wotta stops Koh in swimwear ("Wookieeee!?
    ///    You going out to town in that?" / "Use the changing room to get changed."), otherwise says
    ///    "Come again!" and the scene returns to town (0D 00 06).
    ///  - Vivian's date (event 0x533602 + talk 0x533628 for speaker 12): ONE continuous scene from the
    ///    arrival. Koh's dives are the subroutines 0x8001A640/0x533EA0 (walk to the edge, "(Splash.)").
    ///    It ends by jumping into the exit routine above ("Come again!", back to town).
    /// </summary>
    public sealed partial class TowerGameController
    {
        // ---------------------------------------------------------------- exit doors
        /// <summary>Wotta's lines at the pool exit. Returns true when the exit is handled here.</summary>
        private bool PoolExitDialogue()
        {
            if (!InRestoredPool) return false;
            if (_poolExitContact) return _poolKohWearingSwimsuit; // already spoken while Koh stays on the mat
            _poolExitContact = true;
            var wotta = FindStoryActor("wookie");
            if (_poolKohWearingSwimsuit)
            {
                // TOWN.BIN 0x53935C / 0x5393B4.
                if (wotta)
                    TownDialogueSequence(wotta, null, null,
                        ("Wookieeee!?\nYou going out to town in that?", "Wookieeee!?\nVocê vai sair pra cidade assim?"),
                        ("Use the changing room to get\nchanged.", "Use o vestiário para se\ntrocar."));
                else _message = T("I need to change first.", "Preciso me trocar primeiro.");
                return true;
            }
            if (!wotta) return false;
            // TOWN.BIN 0x539409.
            StoryTalk(wotta, "Come again!", "Volte sempre!", () => StartCoroutine(LeaveInterior()));
            return true;
        }

        // ---------------------------------------------------------------- Koh's dive
        private void PlayKohPoolDive(Action next) => StartCoroutine(KohPoolDive(next));

        /// <summary>Koh walks to the water and jumps in ("(Splash.)", TOWN.BIN 0x533ECF), then the scene goes on.</summary>
        private IEnumerator KohPoolDive(Action next)
        {
            if (!_player || !InRestoredPool) { next?.Invoke(); yield break; }
            if (!_poolKohWearingSwimsuit) WearKohSwimsuit();
            var actor = _player;
            var start = actor.transform.position - Vector3.up * TownActorFootOffset;
            if (!TryFindPoolWaterNear(start, out var water)) { next?.Invoke(); yield break; }
            _poolSceneAnimating = true;
            try
            {
                var flat = water - start; flat.y = 0f;
                _townFacing = new Vector2(flat.x, flat.z).normalized;
                _kohSprite?.SetFacing(_townFacing);
                const float duration = 0.6f;
                for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
                {
                    if (!actor || _player != actor || !InRestoredPool) yield break;
                    float k = Mathf.Clamp01(t / duration);
                    float horiz = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, k) : k;
                    var point = Vector3.Lerp(start, water, horiz) + Vector3.up * (1.1f * 4f * k * (1f - k));
                    actor.transform.position = point + Vector3.up * TownActorFootOffset;
                    _kohSprite?.SetAirborne(true);
                    yield return null;
                }
                actor.transform.position = water + Vector3.up * TownActorFootOffset;
                _playerCell = new Vector2Int(Mathf.RoundToInt(water.x), Mathf.RoundToInt(water.z));
                _kohSprite?.SetAirborne(false);
                UpdateKohPoolSwimming(actor.transform.position);
                StartCoroutine(PlayPoolSlideSplash(_poolSlideVersion, water, slideSound: false));
                _message = T("(Splash.)", "(Tchibum.)");
                yield return new WaitForSecondsRealtime(1.4f);
            }
            finally { _poolSceneAnimating = false; }
            if (InRestoredPool) next?.Invoke();
        }

        private bool TryFindPoolWaterNear(Vector3 from, out Vector3 water)
        {
            water = default;
            float best = float.MaxValue;
            for (float dz = -8f; dz <= 8f; dz += 0.5f)
            for (float dx = -8f; dx <= 8f; dx += 0.5f)
            {
                var candidate = new Vector3(Mathf.Round(from.x) + dx + 0.5f, from.y, Mathf.Round(from.z) + dz + 0.5f);
                if (!_interior.TryGetPoolWaterHeight(candidate, out float height)) continue;
                candidate.y = height;
                // Land a little way from the edge, not on the first water cell.
                float distance = (candidate - from).sqrMagnitude;
                if (distance < 2.25f || distance >= best || !TownPositionOpen(candidate, height)) continue;
                best = distance;
                water = candidate;
            }
            return best < float.MaxValue;
        }

        // ---------------------------------------------------------------- the date's ending
        /// <summary>TOWN.BIN 0x533D25 -> 0x5393EF: Vivian leaves, Wotta says "Come again!", back to town.</summary>
        private IEnumerator PlayVivianPoolDateEnding(NPCController vivian)
        {
            if (vivian) yield return PlayPoolDeparture(vivian);
            SetVivianPoolVisit(3);
            if (!InRestoredPool) yield break;
            if (_poolKohWearingSwimsuit) RemoveKohSwimsuit();
            var wotta = FindStoryActor("wookie");
            _poolExitContact = true;
            if (wotta) StoryTalk(wotta, "Come again!", "Volte sempre!", () => StartCoroutine(LeaveInterior()));
            else yield return LeaveInterior();
        }
    }
}
