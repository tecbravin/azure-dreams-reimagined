using System;
using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Dr. Hal's house, from the original scene script (TOWN.BIN 0x6E5809-0x6E698E, speaker 0x17 = Hal):
    ///  1. Introduction ("I am (or should be) the Great Professor of Archeology."). Asking about the tower
    ///     sends him to his shelf ("There should be something in that book..."); the books come down on him
    ///     and he asks to leave it for another time.
    ///  2. On later days, his wish for a library (two versions: the Record of the Ishtaria War / the Castle
    ///     of Count Dracula hits the bookstore).
    ///  3. "If only this city had a Library..." [I'll build it for you] sets F_hal_build (4800, the library
    ///     plan at Tonka's; the script clears 0x12C1 and sets 0x12C0).
    ///  4. While the plan waits: "What happened about the Library?" [wait] / [give it up].
    ///  5. Once it is being built: "You really are building a Library!".
    /// The script's own flag tests choosing between these were not decoded: the order above advances one
    /// step per new day (StoryNewDay), which is an inference.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string HalStepKey = StoryPrefix + "hal.originalStep";
        private const string HalDayKey = StoryPrefix + "hal.originalDay";
        private bool _halShelfAnimating;

        private bool HalStory(NPCController npc)
        {
            if (StoryRoom != DrHalHouse || _halShelfAnimating) return false;
            var flags = TownRetailScriptFlags.CreatePersistent();
            // Once the library stands, the extra bookcases are gone (TowerGameController.DrHalClutter.cs) and Hal
            // thanks Koh (user-requested line, not original text).
            if (StoryBuilding("library"))
                return TownDialogueSequence(npc, HalPortraitPath, null,
                    ("A man is as important as the change\nhe brings to the world.", "Um homem é tão importante quanto a\nmudança que ele traz ao mundo."),
                    ("Thank you very much, {name}.\nNow I need to go to the store to buy\nsome furniture.",
                        "Muito obrigado, {name}.\nAgora, preciso ir à lojinha comprar\nalguns móveis."));
            if (ConstructionPendingFor("library"))
                return TownDialogueSequence(npc, HalPortraitPath, null,
                    ("You really are building a\nLibrary!", "Você está mesmo construindo uma\nbiblioteca!"),
                    ("{name}, you are truly a special\nperson!", "{name}, você é mesmo uma pessoa\nespecial!"),
                    ("I'll get my books ready right\naway.", "Vou preparar meus livros agora\nmesmo."));
            if (flags.IsFlagSet(LibraryPlanFlag))
                return TownDialogueSequence(npc, HalPortraitPath, () => StoryAsk(npc, "It was too big a burden for\nyou, wasn't it?",
                        "Foi um fardo grande demais para\nvocê, não foi?", HalPortraitPath,
                        (T("Wait just a little longer.", "Espere só mais um pouco."), () => HalTalk(npc,
                            "Just concern yourself with\ngetting the Library built, and\nleave the management of the books and details to me.",
                            "Só se preocupe em construir a\nbiblioteca e deixe o cuidado com os\nlivros e os detalhes comigo.")),
                        (T("Give it up.", "Desista."), () => HalTalk(npc,
                            "Ha ha ha, don't worry.\nI wasn't taking it too\nseriously in the first place.",
                            "Ha ha ha, não se preocupe.\nEu nem estava levando isso tão\na sério.", () =>
                            {
                                flags.ClearBit(LibraryPlanFlag);
                                SetHalStep(3);
                            }))),
                    ("What happened about the\nLibrary?", "E aquela história da\nbiblioteca?"));

            int step = TownSaveVariables.GetInt(HalStepKey);
            bool newDay = StoryDay > TownSaveVariables.GetInt(HalDayKey, -1);
            switch (step)
            {
                case 0:
                case 1 when !newDay:
                    return HalIntroduction(npc, towerVariant: step == 0);
                case 1:
                case 2 when !newDay:
                    if (step == 1) SetHalStep(2);
                    return HalLibraryWish(npc, ishtaria: true);
                case 2:
                case 3 when !newDay:
                    if (step == 2) SetHalStep(3);
                    return HalLibraryWish(npc, ishtaria: false);
                default:
                    return TownDialogueSequence(npc, HalPortraitPath, () => StoryAsk(npc, "Well, there's no sense asking\nyou, is there?",
                            "Bom, não adianta pedir isso\npara você, não é?", HalPortraitPath,
                            (T("I'll build it for you.", "Eu construo para você."), () => TownDialogueSequence(npc, HalPortraitPath,
                                () => UnlockConstructionPlan(LibraryPlanFlag),
                                ("Wh... what did you say!?\nYou can never judge anyone from\ntheir looks.",
                                    "O... o que você disse!?\nNão se pode julgar ninguém pela\naparência."),
                                ("If it's true, then I express my\nsincere gratitude.", "Se for verdade, expresso minha\nsincera gratidão."),
                                ("Just concern yourself with\ngetting the Library built, and\nleave the management of the books and details to me.",
                                    "Só se preocupe em construir a\nbiblioteca e deixe o cuidado com os\nlivros e os detalhes comigo."))),
                            (T("You're right.", "Tem razão."), null)),
                        ("If only this city had a\nLibrary...", "Se ao menos esta cidade tivesse\numa biblioteca..."));
            }
        }

        private bool ConstructionPendingFor(string id) =>
            PendingConstructionId == id;

        private string HalPortraitPath => null; // the shared Dr. Hal portrait mapping (StoryAsk) applies

        private void SetHalStep(int step)
        {
            TownSaveVariables.SetInt(HalStepKey, step);
            TownSaveVariables.SetInt(HalDayKey, StoryDay);
            PersistTownProgress();
        }

        private bool HalIntroduction(NPCController npc, bool towerVariant)
        {
            string tower = towerVariant ? "The monster tower..." : "The tower of monsters...";
            string towerPt = towerVariant ? "A torre dos monstros..." : "A torre de monstros...";
            return StoryAsk(npc, "I am (or should be) the Great\nProfessor of Archeology.\nWhy have you come here?",
                "Eu sou (ou deveria ser) o Grande\nProfessor de Arqueologia.\nPor que veio aqui?", HalPortraitPath,
                (T("No particular reason.", "Por nada em especial."), () => HalTalk(npc,
                    "Well, hurry on, would you.\nI'm busy here.", "Então ande logo, está bem?\nEstou ocupado.")),
                (T("Tell me about the tower.", "Fale sobre a torre."), () => HalTalk(npc, tower, towerPt,
                    () => HalTalk(npc, "There should be something in\nthat book...", "Deve haver algo\nnaquele livro...",
                        () => StartCoroutine(HalShelfCollapse(npc, () =>
                        {
                            if (TownSaveVariables.GetInt(HalStepKey) == 0) SetHalStep(1);
                            HalTalk(npc, "Uh... sorry but can't it wait\n'til another time?",
                                "Ahn... desculpe, mas não pode\nficar para outra hora?");
                        }))))));
        }

        private bool HalLibraryWish(NPCController npc, bool ishtaria) =>
            TownDialogueSequence(npc, HalPortraitPath, null,
                ("Before I know it, my books have\ntaken over my home.", "Quando vi, meus livros já tinham\ntomado conta da casa."),
                ("If only this city had a\nLibrary, I would then have a\nplace to donate all these books.",
                    "Se ao menos esta cidade tivesse\numa biblioteca, eu teria onde\ndoar todos estes livros."),
                (ishtaria ? "That way I would be able to\nfind the books I wanted, and it\nwould enhance the education level of the people."
                          : "That way I would be able to see\nthe books when I wanted, and it\nwould enhance the education level of the people.",
                    "Assim eu acharia os livros que\nquisesse, e isso elevaria o nível\nde educação do povo."),
                ("Don't you think that's a great\nidea?", "Não acha uma ótima\nideia?"),
                (ishtaria ? "Oh, today, the Record of the\nIshtaria War hits the bookstore\nand I've got to get a copy..."
                          : "Oh, today, the Castle of Count\nDracula hits the bookstore,\nI've got to get a copy...",
                    ishtaria ? "Ah, hoje o Registro da Guerra de\nIshtaria chega à livraria\ne eu preciso de um exemplar..."
                             : "Ah, hoje O Castelo do Conde\nDrácula chega à livraria,\npreciso de um exemplar..."));

        /// <summary>
        /// Hal reaches into his shelf and the books come down on him (the cutscene between the two lines
        /// moves him, shakes the camera and plays a crash; the exact shelf mesh positions were not decoded,
        /// so the books fall from just above him).
        /// </summary>
        private IEnumerator HalShelfCollapse(NPCController hal, Action done)
        {
            _halShelfAnimating = true;
            try
            {
                if (!hal) yield break;
                var start = hal.transform.position;
                var shelf = start + Vector3.back * 0.9f; // towards the back wall, where the shelves stand
                yield return PlayStoryWalk(hal, shelf, 0.45f);
                yield return new WaitForSecondsRealtime(0.35f);
                PlayRetailSound(RetailSfx.Punch);
                ShakeCamera(0.12f, 0.45f);
                var colors = new[] { new Color(.55f, .18f, .12f), new Color(.2f, .32f, .55f), new Color(.25f, .45f, .2f), new Color(.6f, .48f, .2f) };
                var books = new System.Collections.Generic.List<(Transform View, Vector3 From, Vector3 To, float Delay, Vector3 Spin)>();
                for (int i = 0; i < 12; i++)
                {
                    var from = shelf + new Vector3(UnityEngine.Random.Range(-.45f, .45f), 1.6f + UnityEngine.Random.Range(0f, .5f), UnityEngine.Random.Range(-.2f, .1f));
                    var to = new Vector3(from.x + UnityEngine.Random.Range(-.35f, .35f), shelf.y + .05f, from.z + UnityEngine.Random.Range(.05f, .5f));
                    var book = CreatePrimitive(PrimitiveType.Cube, "Falling book", from, new Vector3(.22f, .07f, .3f), null, false);
                    var renderer = book.GetComponent<Renderer>();
                    var tint = new MaterialPropertyBlock();
                    tint.SetColor("_BaseColor", colors[i % colors.Length]);
                    tint.SetColor("_Color", colors[i % colors.Length]);
                    renderer.SetPropertyBlock(tint);
                    DetailProp(book, "Book", new Vector3(.22f, .07f, .3f), Color.Lerp(colors[i % colors.Length], Color.white, .35f));
                    books.Add((book.transform, from, to, i * 0.05f, UnityEngine.Random.onUnitSphere * 540f));
                }
                for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime)
                {
                    foreach (var (view, from, to, delay, spin) in books)
                    {
                        if (!view) continue;
                        float k = Mathf.Clamp01((t - delay) / 0.45f);
                        view.position = Vector3.Lerp(from, to, k * k);
                        view.rotation = Quaternion.Euler(spin * k);
                    }
                    yield return null;
                }
                Rendering.ActorSpriteDepth.Flash(hal.gameObject);
                yield return new WaitForSecondsRealtime(0.6f);
                foreach (var (view, _, _, _, _) in books) if (view) RemoveGenerated(view.gameObject);
                if (hal) yield return PlayStoryWalk(hal, start, 0.4f);
            }
            finally { _halShelfAnimating = false; }
            done?.Invoke();
        }
    }
}
