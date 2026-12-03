using System.Collections;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Scripted movement of the prologue: young Nico asking Guy for help, and Guy's familiar
    /// coming through the door. Positions and timings are remake choreography (owner request);
    /// the dialogue pages and portraits stay in TowerGameController.Prologue.cs.
    /// While an act runs the dialogue window is hidden and cannot be advanced.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int ChildhoodGuyAnswers = 1;
        private const int ChildhoodGuyScolds = 3;
        // Offsets from Guy's starting spot: x runs to screen right, z towards the camera.
        private static readonly Vector2 NicoEnters = new(2.7f, .85f);
        private static readonly Vector2 NicoAsks = new(1.15f, .65f);
        private static readonly Vector2 KohEnters = new(3.9f, -.1f);
        private static readonly Vector2 KohWatches = new(2.5f, -.1f);
        private const int KohBackSteps = 3;
        private const float KohBackStepLength = .4f;
        private const float KohBackStepTime = .22f;
        private const float KohBackStepPause = .13f;
        private const float GuyApproachX = 1.35f;
        private const float GuyScoldsX = 2.5f;
        private const float ChildhoodTalkPan = -.4f;
        private const float ChildhoodScoldPan = 1.2f;
        private const string GuyKneelBank = "gy_kneel";
        private const float RainCameraDepth = 12f;
        private const float RainCameraDoorDepth = 13.6f;
        private const float RainCameraFamiliarDepth = 13f;
        private const float RainFamiliarScale = .75f;

        private bool _prologueActing;
        private Coroutine _prologueAct;
        private Vector3 _childhoodHome;
        private float _childhoodPan;
        private float _rainCameraZ = RainCameraDepth;
        private GameObject _childhoodGuy, _childhoodGuyKneeling, _childhoodKoh, _childhoodNico;

        private void BeginPrologueAct(IEnumerator act)
        {
            StopPrologueAct();
            _prologueActing = true;
            _prologueAct = StartCoroutine(RunPrologueAct(act));
        }

        private IEnumerator RunPrologueAct(IEnumerator act)
        {
            yield return act;
            _prologueActing = false;
            _prologueAct = null;
        }

        private void StopPrologueAct()
        {
            if (_prologueAct != null) StopCoroutine(_prologueAct);
            _prologueAct = null;
            _prologueActing = false;
        }

        private Vector3 ChildhoodPoint(float x, float z)
        {
            Vector3 point = _childhoodHome + PrologueScreenRight() * x +
                Quaternion.Euler(0f, CameraYaw(), 0f) * Vector3.back * z;
            point.y = TownTerrainHeight(point);
            return point;
        }

        private Vector3 ChildhoodPoint(Vector2 offset) => ChildhoodPoint(offset.x, offset.y);

        private Vector3 FrameChildhoodPrologue(Vector3 target) =>
            _prologue == Prologue.Childhood ? target + PrologueScreenRight() * _childhoodPan : target;

        private void StageChildhoodCast(Vector3 home)
        {
            _childhoodHome = home;
            _childhoodPan = ChildhoodTalkPan;
            Vector3 right = PrologueScreenRight();
            _childhoodKoh = PlacePrologueActor("youngkoh", ChildhoodPoint(KohEnters));
            _childhoodNico = PlacePrologueActor("youngnico", ChildhoodPoint(NicoEnters));
            _childhoodGuy = PlacePrologueActor("guy", ChildhoodPoint(0f, 0f));
            // The retail field bank has no kneeling cel: a second view holds the composed pose.
            _childhoodGuyKneeling = PlacePrologueActor("guy", ChildhoodPoint(0f, 0f));
            if (_childhoodGuyKneeling && !RetailResidentBanks.ApplyBank(_childhoodGuyKneeling, GuyKneelBank))
            {
                Destroy(_childhoodGuyKneeling);
                _childhoodGuyKneeling = null;
            }
            foreach (var actor in new[] { _childhoodKoh, _childhoodNico, _childhoodGuy, _childhoodGuyKneeling })
                if (actor && actor.TryGetComponent<NPCController>(out var resident)) resident.enabled = false;
            // Establish their original facing cels before the childhood dialogue.
            PresentPrologueActor(_childhoodKoh, -right, 0f, false);
            PresentPrologueActor(_childhoodNico, -right, 0f, false);
            PresentPrologueActor(_childhoodGuy, right, 0f, false);
            if (_childhoodGuyKneeling) _childhoodGuyKneeling.SetActive(false);
        }

        private static void PresentPrologueActor(GameObject actor, Vector3 direction, float cycle, bool moving)
        {
            if (!actor) return;
            if (actor.TryGetComponent<ActorLocomotionView>(out var motion)) motion.Present(direction, cycle, moving);
            else if (actor.TryGetComponent<RetailTownResidentSpriteView>(out var retail)) retail.Present(direction, moving);
        }

        private IEnumerator WalkPrologueActor(GameObject actor, Vector3 to, float duration, Vector3 facing)
        {
            if (!actor) yield break;
            var phase = _prologue;
            Vector3 from = actor.transform.position;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                if (!actor || _prologue != phase) yield break;
                Vector3 point = Vector3.Lerp(from, to, elapsed / duration);
                point.y = TownTerrainHeight(point);
                actor.transform.position = point;
                PresentPrologueActor(actor, facing, elapsed * 2f, true);
                yield return null;
            }
            if (!actor || _prologue != phase) yield break;
            actor.transform.position = to;
            // Stay "walking" for the frame of the last displacement, so the facing is kept.
            PresentPrologueActor(actor, facing, 0f, true);
            yield return null;
            PresentPrologueActor(actor, facing, 0f, false);
        }

        private IEnumerator PrologueChildrenArrive()
        {
            while (_prologueBlack > .4f) yield return null;
            Vector3 left = -PrologueScreenRight();
            var koh = StartCoroutine(WalkPrologueActor(_childhoodKoh, ChildhoodPoint(KohWatches), 1.4f, left));
            yield return WalkPrologueActor(_childhoodNico, ChildhoodPoint(NicoAsks), .85f, left);
            yield return koh;
        }

        private IEnumerator PrologueGuyKneel(bool kneel)
        {
            var from = kneel ? _childhoodGuy : _childhoodGuyKneeling;
            var to = kneel ? _childhoodGuyKneeling : _childhoodGuy;
            if (!from || !to || !from.activeSelf) yield break;
            const float down = .12f, settle = .16f;
            Vector3 fromScale = from.transform.localScale;
            for (float elapsed = 0f; elapsed < down && from; elapsed += Time.unscaledDeltaTime)
            {
                float y = Mathf.Lerp(1f, kneel ? .84f : 1.06f, elapsed / down);
                from.transform.localScale = Vector3.Scale(fromScale, new Vector3(1f, y, 1f));
                yield return null;
            }
            if (!from || !to) yield break;
            from.transform.localScale = fromScale;
            to.transform.position = from.transform.position;
            from.SetActive(false);
            to.SetActive(true);
            PresentPrologueActor(to, PrologueScreenRight(), 0f, false);
            Vector3 toScale = to.transform.localScale;
            for (float elapsed = 0f; elapsed < settle && to; elapsed += Time.unscaledDeltaTime)
            {
                float y = Mathf.SmoothStep(kneel ? 1.12f : .9f, 1f, elapsed / settle);
                to.transform.localScale = Vector3.Scale(toScale, new Vector3(1f, y, 1f));
                yield return null;
            }
            if (to) to.transform.localScale = toScale;
        }

        private IEnumerator PrologueGuyAnswersNico()
        {
            yield return PrologueGuyKneel(true);
            yield return new WaitForSecondsRealtime(.15f);
        }

        private IEnumerator PrologueGuyConfrontsKoh()
        {
            yield return PrologueGuyKneel(false);
            yield return new WaitForSecondsRealtime(.2f);
            Vector3 right = PrologueScreenRight();
            StartCoroutine(PanChildhoodCamera(ChildhoodScoldPan, 1.6f));
            yield return WalkPrologueActor(_childhoodGuy, ChildhoodPoint(GuyApproachX, 0f), .9f, right);
            var retreat = StartCoroutine(PrologueKohBacksAway());
            yield return WalkPrologueActor(_childhoodGuy, ChildhoodPoint(GuyScoldsX, 0f),
                KohBackSteps * (KohBackStepTime + KohBackStepPause), right);
            yield return retreat;
            yield return new WaitForSecondsRealtime(.2f);
            yield return PrologueGuyKneel(true);
            yield return new WaitForSecondsRealtime(.2f);
        }

        private IEnumerator PrologueKohBacksAway()
        {
            var koh = _childhoodKoh;
            Vector3 left = -PrologueScreenRight();
            for (int step = 0; step < KohBackSteps; step++)
            {
                if (!koh || _prologue != Prologue.Childhood) yield break;
                Vector3 from = koh.transform.position;
                Vector3 to = ChildhoodPoint(KohWatches.x + KohBackStepLength * (step + 1), KohWatches.y);
                for (float elapsed = 0f; elapsed < KohBackStepTime; elapsed += Time.unscaledDeltaTime)
                {
                    if (!koh || _prologue != Prologue.Childhood) yield break;
                    float progress = elapsed / KohBackStepTime;
                    Vector3 point = Vector3.Lerp(from, to, progress);
                    point.y = TownTerrainHeight(point) + Mathf.Sin(progress * Mathf.PI) * .09f;
                    koh.transform.position = point;
                    // Walking backwards: he moves to the right while still facing Guy.
                    PresentPrologueActor(koh, left, progress, true);
                    yield return null;
                }
                if (!koh) yield break;
                koh.transform.position = to;
                PresentPrologueActor(koh, left, 0f, true);
                yield return null;
                PresentPrologueActor(koh, left, 0f, false);
                yield return new WaitForSecondsRealtime(KohBackStepPause);
            }
        }

        private IEnumerator PanChildhoodCamera(float pan, float duration)
        {
            float from = _childhoodPan;
            for (float elapsed = 0f; elapsed < duration && _prologue == Prologue.Childhood; elapsed += Time.unscaledDeltaTime)
            {
                _childhoodPan = Mathf.SmoothStep(from, pan, elapsed / duration);
                yield return null;
            }
            if (_prologue == Prologue.Childhood) _childhoodPan = pan;
        }

        /// <summary>Guy's familiar, a Univern, flies in through the house door and lands by the family.</summary>
        private IEnumerator PrologueFamiliarEntrance()
        {
            if (!_prologueHomeLoaded || !_interior || !_prologueCast) yield break;
            const int species = (int)MonsterSpecies.UNIVERN;
            var prefab = HatchedFamiliarPrefab(species);
            if (!prefab) yield break;

            Vector3 door = HomeEntry(_interior);
            Vector3 inward = InteriorDoorInward(_interior);
            Vector3 outside = door - inward * 1.5f;
            Vector3 landing = RainCastPosition(19.2f, 13.1f);

            // Bring the doorway into frame before anything comes through it.
            for (float elapsed = 0f; elapsed < .35f; elapsed += Time.unscaledDeltaTime)
            {
                if (_prologue != Prologue.ReturnInRain) yield break;
                _rainCameraZ = Mathf.SmoothStep(RainCameraDepth, RainCameraDoorDepth, elapsed / .35f);
                yield return null;
            }
            _rainCameraZ = RainCameraDoorDepth;
            if (_prologue != Prologue.ReturnInRain || !_prologueCast) yield break;

            var cell = new Vector2Int(Mathf.RoundToInt(door.x), Mathf.RoundToInt(door.z));
            var familiar = SpawnActor(prefab, cell, "Guy's Univern", species: species, palette: FamiliarPalette(species));
            // The prologue cast owns it, so it leaves with the scene.
            _generated.Remove(familiar);
            familiar.transform.SetParent(_prologueCast.transform, true);
            foreach (var collider in familiar.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (Transform visual in familiar.transform) visual.localScale *= RainFamiliarScale;
            var motion = familiar.GetComponent<ActorLocomotionView>();

            const float doorTime = .8f, landTime = .9f, hover = .45f;
            for (float elapsed = 0f; elapsed < doorTime + landTime; elapsed += Time.unscaledDeltaTime)
            {
                if (!familiar || _prologue != Prologue.ReturnInRain) yield break;
                bool entering = elapsed < doorTime;
                float progress = entering ? elapsed / doorTime : (elapsed - doorTime) / landTime;
                Vector3 from = entering ? outside : door;
                Vector3 to = entering ? door : landing;
                Vector3 point = Vector3.Lerp(from, to, entering ? progress : Mathf.SmoothStep(0f, 1f, progress));
                point = RetailTownActorPosition(entering ? door : point, TownActorFootOffset) +
                    (entering ? Vector3.Scale(point - door, new Vector3(1f, 0f, 1f)) : Vector3.zero);
                float height = entering ? hover : Mathf.SmoothStep(hover, 0f, progress);
                point.y += height + (height > 0f ? Mathf.Sin(elapsed * 11f) * .07f * height / hover : 0f);
                familiar.transform.position = point;
                if (motion) motion.Present(to - from, Mathf.Repeat(elapsed * 2.2f, 1f), true);
                if (!entering) _rainCameraZ = Mathf.SmoothStep(RainCameraDoorDepth, RainCameraFamiliarDepth, progress);
                yield return null;
            }
            if (!familiar || _prologue != Prologue.ReturnInRain) yield break;
            _rainCameraZ = RainCameraFamiliarDepth;
            familiar.transform.position = RetailTownActorPosition(landing, TownActorFootOffset);
            if (motion)
            {
                // Settle facing young Koh.
                Vector3 facing = RainCastPosition(18.55f, 10.65f) - landing;
                motion.Present(facing, 0f, true);
                motion.Present(facing, 0f, false);
            }
            yield return new WaitForSecondsRealtime(.35f);
        }
    }
}
