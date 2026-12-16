using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Nico's rough morning call before her route is complete (TOWN.BIN 0x41965C–0x4198A8, home wake-up module,
    /// VA = file + 0x7FC09640):
    ///   Nico (motion 0x16) "Get up!" / (motion 0x1D, Koh motion 0x17) "Pow!" — Weedy (motion 0x17) "Yup!" —
    ///   [Good Morning. Nico.] -> "It's almost high noon! / Hurry up and get up!";
    ///   [Can't you be bit more gentle?] -> "I can't help my tomboy / attitude, so there!" then the same high-noon line —
    ///   Nico "Here." — Weedy (motions 0x1E, 0x1C) "Get up!" — sets flag 0x93 —
    ///   Wreath "Thanks again for waking him up / every morning." — Nico "Don't mention it." /
    ///   "He will never get up until I / get a good kick into him."
    /// The code that picks this script among the morning visits was not found (no direct pointer to it; it is not one
    /// of the seven romance entries of the 0x3E5000 selection table). It fills the family-visit slot at random
    /// (one morning in two) while Nico's route is not complete: the frequency is an inference.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private bool _nicoPowWake;
        private bool _nicoPowHoldKoh, _nicoPunchLanded, _nicoMorningPowPlaying;

        // LoadInterior awaits PlayWakeUp, whose Nico branch awaits a dialogue choice.
        // Route only that dialogue before the loading gate; never allow free movement here.
        private bool HandleWakeUpLoadingDialogue()
        {
            if (!WakeUpLoadingDialogueReady) return false;
            HandleTownStory();
            return true;
        }

        private bool WakeUpLoadingDialogueReady => _changingInterior && _wakingInBed &&
            _nicoPowHoldKoh && !_wakeUpVisitorArriving && !_wakeUpVisitorLeaving &&
            _storySpeaker && _storyChoices != null;

        private static bool RollNicoMorningCall() => Random.value < 0.5f;

        private void NicoPowWakeUp(NPCController nico)
        {
            _nicoPowWake = false;
            NicoTalk(nico, NicoPlayful, "Get up!", "Levante!", () => StartCoroutine(NicoMorningPow(nico)));
        }

        private IEnumerator NicoMorningPow(NPCController nico)
        {
            if (_nicoMorningPowPlaying) yield break;
            int version = _weedyWakeUpVersion;
            var room = _interior;
            bool CurrentVisit() => version == _weedyWakeUpVersion && room == _interior && nico && _wakeUpVisitor == nico;
            NPCController CurrentNico() => CurrentVisit() ? nico : null;
            if (!CurrentVisit()) yield break;
            _nicoMorningPowPlaying = true;
            _wakeUpVisitorArriving = true;
            try
            {
                var view = nico.GetComponent<RetailTownResidentSpriteView>();
                if (view) view.PlayClip("action_07"); // both fists over her head and down (bank of slot 11)
                yield return new WaitForSecondsRealtime(0.32f);
                if (!CurrentVisit()) yield break;
                PlayRetailSound(RetailSfx.Punch);
                ShakeCamera(0.1f, 0.25f);
                if (_player) Rendering.ActorSpriteDepth.Flash(_player);
                _nicoPunchLanded = true; // Koh may rise now
                yield return new WaitForSecondsRealtime(0.15f);
                if (!CurrentVisit()) yield break;
                if (view) view.PlayClip("action_08");
            }
            finally
            {
                if (version == _weedyWakeUpVersion)
                {
                    _nicoMorningPowPlaying = false;
                    _wakeUpVisitorArriving = false;
                }
            }
            if (!CurrentVisit()) yield break;
            NicoTalk(CurrentNico(), NicoPlayful, "Pow!", "Paf!", () => WeedyHomeReply("Yup!", "Isso!", () => NicoAsk(CurrentNico(), NicoNeutral,
                "{name}!", "{name}!",
                (T("Good Morning. Nico.", "Bom dia, Nico."), () => NicoHighNoon(CurrentNico())),
                (T("Can’t you be bit more gentle?", "Não dá para ter um pouco mais de cuidado?"), () =>
                    NicoTalk(CurrentNico(), NicoPlayful, "I can’t help my tomboy\nattitude, so there!", "É meu jeito de moleca,\ne pronto!",
                        () => NicoHighNoon(CurrentNico())))), leaveAfterReply: false));
        }

        private void NicoHighNoon(NPCController nico) =>
            NicoPages(nico, NicoNeutral, () => WeedyHomeReply("Get up!", "Levanta!", () =>
                {
                    var wreath = _townPeople.Find(person => person && person.npcId == "wreath");
                    void NicoReply() => NicoPages(nico, NicoPlayful, null,
                        ("Don’t mention it.", "Não precisa agradecer."),
                        ("He will never get up until I\nget a good kick into him.", "Ele nunca levanta até eu\ndar um bom chute nele."));
                    if (wreath)
                        StoryTalk(wreath, "Thanks again for waking him up\nevery morning.",
                            "Obrigada mais uma vez por acordá-lo\ntodas as manhãs.", WreathPortrait, NicoReply);
                    else NicoReply();
                }),
                ("It’s almost high noon!\nHurry up and get up!", "Já é quase meio-dia!\nAnde, levante logo!"),
                ("Here.", "Tome."));
    }
}
