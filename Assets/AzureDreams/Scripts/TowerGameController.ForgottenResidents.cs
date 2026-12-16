using System;
using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// People of the original disc that the remake was missing.
    ///  - Ett (slot 32): used in the original; lines from TOWN.BIN 0x2DC31F-0x2DC5xx.
    ///  - Mie / Kei (slots 39 / 40): theater dancers; lines from TOWN.BIN 0x4BA49A-0x4BD342.
    ///  - Second casino bunny (slot 81), hunter4, kyaku ("customer") and baba in everyday clothes: their
    ///    sprites are on the disc but the original never places them. Places and lines are the owner's.
    /// See Documentation/UnusedOriginalContent.md.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static string AuntName => T("Aunt", "Tia");
        private static string HunterName => T("Hunter", "Caçador");
        private static string CustomerName => T("Customer", "Cliente");
        private static string OldLadyName => T("Old lady", "Senhora");

        /// <summary>Free floor measured on each room's captured geometry, clear of furniture, mats and arrivals.</summary>
        private void SpawnForgottenInteriorResidents(string room)
        {
            SpawnRetailVisitors(room);
            switch (room)
            {
                case CasinoSlotsRoom: // between the passage and the street door, facing the visitors
                    PlaceExtraResident("extra_casino_bunny", T("Attendant", "Atendente"), new Vector3(13f, 0f, 17f), Vector3.forward);
                    break;
                case HushClinic:
                    PlaceExtraResident("extra_clinic_aunt", AuntName, new Vector3(12.8f, 0f, 11f), Vector3.forward);
                    break;
                case CherrlHospital:
                    PlaceExtraResident("extra_clinic_aunt", AuntName, new Vector3(22.5f, 0f, 17f), Vector3.forward);
                    // Screen-left is +X indoors: the aisle between the table (x 22.5) and the beds (x 24).
                    PlaceExtraResident("extra_clinic_hunter", HunterName, new Vector3(23.2f, 0f, 12.2f), Vector3.forward);
                    break;
                case BlacksmithInterior: // against the customer side of the counter (its edge is z 12.06), looking at Barry
                    PlaceExtraResident("extra_smith_hunter", HunterName, new Vector3(17.2f, 0f, 12.55f), Vector3.back);
                    break;
                case "Interior_2a_arcade_2": // below the batting game's water (x 14.5-18.5, z 13.5-19.5)
                    PlaceExtraResident("extra_arcade_customer", CustomerName, new Vector3(17f, 0f, 20.4f), Vector3.back);
                    break;
                case BowlingInterior: // beside the attendant's counter (x 28), off the lanes (x 16 / 23)
                    PlaceExtraResident("extra_bowling_customer", CustomerName, new Vector3(26.2f, 0f, 17.8f), Vector3.right);
                    break;
            }
        }

        private void SpawnForgottenTownResidents()
        {
            if (_interior || !UsingRetailTown) return;
            SpawnWindmillVisitors();
            var flags = TownRetailScriptFlags.CreatePersistent();
            if (flags.IsFlagSet(IsaacAcceptedFlag) || flags.IsFlagSet(WindmillQuestCompleteFlag))
                PlaceExtraResident("ett", "Ett", new Vector3(72f, 0f, 93f), Vector3.forward);
            if (OctopusDumplingStallAvailable)
                PlaceExtraResident("extra_stall_aunt", AuntName,
                    new Vector3(OctopusDumplingStandPosition.x + 1.3f, 0f, OctopusDumplingStandPosition.y + 1.9f), Vector3.back);
            if (!StoryBuilding("fountain")) return;
            // On the ground just above the raised fountain plaza (x 56-72 / z 64-80), looking at it.
            PlaceExtraResident("extra_fountain_baba", OldLadyName, new Vector3(67f, 0f, 62.8f), Vector3.forward);
            // The T-shirt counter faces +Z from the seller at (73, 75).
            PlaceExtraResident("extra_stall_customer", CustomerName, new Vector3(73.8f, 0f, 77.4f), Vector3.back);
        }

        private void PlaceExtraResident(string id, string name, Vector3 point, Vector3 facing)
        {
            if (FindStoryActor(id)) return;
            var cell = new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.z));
            SpawnStoryResident("dar", id, name, cell, RetailTownActorPosition(point, 0f));
            var npc = FindStoryActor(id);
            if (!npc) return;
            npc.dialogueLines = Array.Empty<string>();
            FaceResident(npc, facing);
        }

        private static void FaceResident(NPCController npc, Vector3 facing)
        {
            if (!npc) return;
            npc.transform.rotation = Quaternion.LookRotation(facing);
            npc.GetComponent<ActorLocomotionView>()?.Present(facing, 0f, false);
        }

        private bool ForgottenResidentTalk(NPCController npc)
        {
            if (RetailVisitorTalk(npc)) return true;
            // Back to whatever they were looking at when the talk ends.
            bool Say(string en, string pt, Vector3 facing) => StoryTalk(npc, en, pt, () => FaceResident(npc, facing));
            switch (npc.npcId)
            {
                case "extra_casino_bunny":
                    return Say("Welcome! I hope you have a lot of fun here!",
                        "Bem-vindo! Espero que você se divirta muito aqui!", Vector3.forward);
                case "extra_clinic_aunt":
                    return Say("Doctor Hush is our specialist. He's a little silly, but he has a good heart.",
                        "O Doutor Hush é nosso especialista. Ele é um pouco bobo, mas tem bom coração.", Vector3.forward);
                case "extra_clinic_hunter":
                    return Say("I used to be an adventurer like you, but then I took an arrow in the knee.",
                        "Eu era um aventureiro como você, mas tomei uma flechada no joelho.", Vector3.forward);
                case "extra_stall_aunt":
                    return Say("Hmm, the restaurant's food is very good, but these octopus balls have been my favorite since this place was just an oasis.",
                        "Hum, a comida do restaurante é muito boa, mas esses bolinhos são meus preferidos desde que aqui era só um oásis.", Vector3.back);
                case "extra_smith_hunter":
                    return Say("This shop is very important to the city. When we get hurt in the tower, we can always count on Barry to start over stronger.",
                        "Essa loja é muito importante para a cidade. Quando somos feridos na torre, sempre podemos contar com o Barry para recomeçar mais fortes.", Vector3.back);
                case "extra_fountain_baba":
                    return Say("Ah, I feel young again watching the people here. It's so peaceful.",
                        "Ah, eu me sinto jovem de novo olhando as pessoas aqui. É tão pacífico.", Vector3.forward);
                case "extra_stall_customer":
                    return Say("My son loves this character. As for me, I'm not much into superheroes.",
                        "Meu filho adora esse personagem. Já eu, não gosto muito de super-heróis.", Vector3.back);
                case "extra_arcade_customer":
                    return Say("I didn't expect this, but I'm having a lot of fun here.",
                        "Não esperava por isso, mas estou me divertindo bastante aqui.", Vector3.back);
                case "extra_bowling_customer":
                    return Say("I think I'm in love. I come here so often that I'm starting to get good at this game. And I don't even like bowling.",
                        "Acho que estou apaixonado. Estou começando a ficar bom nesse jogo de tanto que venho aqui. E nem gosto de boliche.", Vector3.right);
                case "theater_baba":
                    return Say("When I was young, I was as beautiful as they are. It makes you think about enjoying life as much as you can.",
                        "Quando eu era jovem, era tão bonita quanto elas. Faz você pensar em aproveitar a vida o quanto pode.", Vector3.back);
                case "ett":
                    return EttTalk(npc);
                default:
                    return false;
            }
        }

        /// <summary>TOWN.BIN 0x2DC31F (windmills running) and 0x2DC572 (Koh still looking for the pot).</summary>
        private bool EttTalk(NPCController ett)
        {
            void Done() => FaceResident(ett, Vector3.forward);
            if (!TownRetailScriptFlags.CreatePersistent().IsFlagSet(WindmillQuestCompleteFlag))
                return StoryTalk(ett, "You're going to go get Guru's oil pot for us? Thank god, thank god.",
                    "Você vai buscar o pote de óleo do Guru para nós? Graças a Deus, graças a Deus.", Done);
            void Romi() => TownDialogueSequence(ett, null, Done,
                ("I'm sorry. I used to have a boyfriend called Romi. They called him \"Romi the prayer\".",
                    "Desculpe. Eu tive um namorado chamado Romi. Chamavam ele de \"Romi, o rezador\"."),
                ("He had a habit of praying to anything. I ended up with the same habit, I guess.",
                    "Ele tinha a mania de rezar para qualquer coisa. Acho que acabei pegando a mesma mania."),
                ("Romi would be an older guy by now. Thank God, thank God.",
                    "O Romi já deve ser um senhor de idade. Graças a Deus, graças a Deus."));
            return StoryAsk(ett, "How lucky is that!\nThank God, thank God.", "Mas que sorte!\nGraças a Deus, graças a Deus.",
                (T("Don't pray.", "Não precisa rezar."), Romi), (T("I'm not God", "Eu não sou Deus"), Romi));
        }

        // ------------------------------------------------------------ Mie and Kei after the show
        private bool _dancerSceneActive, _dancersLeaving;
        private NPCController _sceneMie, _sceneKei;
        private Action _afterDancerScene;

        /// <summary>
        /// The two dancers talk to Vivian (and to Koh, who is in their way) before she greets him. Each set belongs
        /// to one show of her story (another show on the same day repeats the last one). Where they stand and how they leave is
        /// the remake's staging (the Japanese script only says everyone but Vivian goes to the back room).
        /// </summary>
        private void PlayDancersAfterShow(NPCController vivian, int stage, Action next)
        {
            if (StoryRoom != TheaterRoom || !vivian || _dancerSceneActive ||
                (stage is not (5 or 6 or 7 or 9 or 10 or 11) && stage < StoryComplete))
            {
                next?.Invoke();
                return;
            }
            NPCController Place(string id, string name, Vector3 offset)
            {
                var home = vivian.transform.position;
                var spot = home + offset;
                if (!TownPositionOpen(spot, feetHeight: spot.y)) spot = home + new Vector3(-offset.x, 0f, offset.z);
                PlaceExtraResident(id, name, spot, home - spot);
                var npc = FindStoryActor(id);
                if (npc) npc.transform.position = new Vector3(spot.x, home.y, spot.z);
                return npc;
            }
            var mie = _sceneMie = Place("mie", "Mie", new Vector3(-1.1f, 0f, .25f));
            var kei = _sceneKei = Place("kei", "Kei", new Vector3(-2f, 0f, .45f));
            if (!mie || !kei)
            {
                RemoveDancers();
                next?.Invoke();
                return;
            }
            _dancerSceneActive = true;
            _afterDancerScene = next;
            var fon = FindStoryActor("theater_fon");
            void Run(params (NPCController Who, string En, string Pt)[] lines)
            {
                void Line(int i)
                {
                    if (i >= lines.Length) { StartCoroutine(DancersLeave()); return; }
                    var (who, en, pt) = lines[i];
                    if (!who) { Line(i + 1); return; }
                    // Vivian shows face 0 in these scenes (0x4BD28D); Fon has his own portrait.
                    if (who == vivian) VivianTalk(who, 0, en, pt, () => Line(i + 1));
                    else if (who == fon) FonTalk(who, en, pt, () => Line(i + 1));
                    else StoryTalk(who, en, pt, () => Line(i + 1));
                }
                Line(0);
            }
            (NPCController, string, string) outOfTheWay =
                (mie, "Would you get out of the way, already!?", "Dá para sair da frente de uma vez!?");
            (NPCController, string, string) excuseMe = (mie, "Excuse me, Mr. {name}, would you mind letting me through please?",
                "Com licença, senhor {name}, poderia me deixar passar, por favor?");
            switch (stage)
            {
                case 5: // 0x4BA49A
                    Run((mie, "You made a mistake while dancing, didn't you.", "Você errou enquanto dançava, não foi?"),
                        (kei, "Be more careful, will you?", "Toma mais cuidado, tá?"),
                        (mie, "I don't want people thinking we're all bad because of all your mistakes.",
                            "Não quero que pensem que todas nós somos ruins por causa dos seus erros."), outOfTheWay);
                    break;
                case 6: // 0x4BACD2
                    Run((mie, "You turned in the opposite direction again, didn't you!", "Você virou para o lado errado de novo, não foi!"),
                        (kei, "Wake up, would you?", "Vê se acorda!"),
                        (mie, "We wouldn't want the whole show to look bad just because of you, right?",
                            "A gente não quer que o show inteiro fique feio só por sua causa, certo?"), outOfTheWay);
                    break;
                case 7: // 0x4BB1E0 (the show went on without Vivian)
                    Run((mie, "Everything went so smoothly today, didn't it?", "Hoje deu tudo tão certo, não deu?"),
                        (kei, "It surely did!", "Deu mesmo!"),
                        (mie, "I wonder why? Why do you think, Vivian?", "Por que será? O que você acha, Vivian?"), outOfTheWay);
                    break;
                case 9: // 0x4BBA5D
                    Run((mie, "Hey you.\nYou weren't all that bad today.", "Ei, você.\nHoje você até que não foi tão mal."),
                        (kei, "... yeah, you weren't too bad.", "... é, não foi tão mal."),
                        (mie, "But don't be thinking you can slack off now.", "Mas não vai achando que agora pode relaxar."),
                        (fon, "{name}.\nWhat did you do to Vivian?\nShe has completely changed,",
                            "{name}.\nO que você fez com a Vivian?\nEla mudou completamente,"),
                        (fon, "and practically overnight!\nYou're a special person, {name}.",
                            "e praticamente da noite para o dia!\nVocê é uma pessoa especial, {name}."), outOfTheWay);
                    break;
                case 10: // 0x4BC2E6
                    Run((mie, "You know, you're pretty good.", "Sabe, você é muito boa."),
                        (kei, "I'd have to agree.", "Tenho que concordar."),
                        (mie, "I mean, I had to keep up with you.", "Quer dizer, fui eu que tive que acompanhar você."), outOfTheWay);
                    break;
                case 11: // 0x4BC79E: they learn who owns the theater
                    Run((mie, "Vivian, let's go out and have some fun.", "Vivian, vamos sair para nos divertir."),
                        (kei, "Yeah, let's go! let's go!", "É, vamos! Vamos!"),
                        (vivian, "Sorry, I've already made arrangements for today.", "Desculpa, já tenho compromisso para hoje."),
                        (mie, "With that cute guy again, right.", "Com aquele bonitinho de novo, né?"),
                        (mie, "Excuse me, I heard that you were the owner of this place.\nIs that true?",
                            "Com licença, ouvi dizer que o dono deste lugar é você.\nÉ verdade?"),
                        (fon, "Yes it's true.", "É verdade."),
                        (fon, "But strangely enough, although this guy went to the trouble of building it,",
                            "Mas o curioso é que, mesmo tendo todo o trabalho de construir isto,"),
                        (fon, "he lets the staff take full control. Pretty unselfish huh?",
                            "ele deixa tudo nas mãos da equipe. Que desprendimento, hein?"),
                        (kei, "You're kidding!", "Não brinca!"),
                        (mie, "I... I...\nI might have said rude things to you in the past...", "Eu... eu...\nAcho que já fui grosseira com você..."),
                        (fon, "Don't worry.\nI told you, he's given full control to the staff.",
                            "Não se preocupe.\nEu já disse, ele deixou tudo nas mãos da equipe."),
                        (fon, "That means I, the manager, choose all the performers.", "Ou seja, quem escolhe os artistas sou eu, o gerente."),
                        (fon, "Regardless, even if {name} was involved, {name} wouldn't ignore the true ability of any person when selecting.",
                            "E mesmo que {name} participasse, {name} não ignoraria o talento de ninguém na hora de escolher."),
                        (fon, "He's not the kind of person that will fire a performer on a personal grudge.",
                            "Não é do tipo que demite um artista por rancor pessoal."),
                        (fon, "He's not stupid!", "Bobo é que ele não é!"),
                        (kei, "Cool!", "Que legal!"), excuseMe);
                    break;
                default: // 0x4BD20E
                    Run((mie, "Vivian, let's go out to have some fun.", "Vivian, vamos sair para nos divertir."),
                        (kei, "Yeah, let's go! let's go!", "É, vamos! Vamos!"),
                        (vivian, "Sorry, I've already made arrangements for today.", "Desculpa, já tenho compromisso para hoje."),
                        (mie, "With that cute guy again, right.", "Com aquele bonitinho de novo, né?"), excuseMe);
                    break;
            }
        }

        /// <summary>Update gate: holds Koh while they leave, and lets them leave if the talk was cancelled halfway.</summary>
        private bool HandleDancerScene()
        {
            if (!_dancerSceneActive) return false;
            if (_dancersLeaving) return true;
            if (_storySpeaker) return false;
            StartCoroutine(DancersLeave());
            return true;
        }

        private IEnumerator DancersLeave()
        {
            _dancersLeaving = true;
            var next = _afterDancerScene;
            try
            {
                // Down the open foyer to the street mat (13.5, 27.5), one behind the other.
                var exit = new Vector3(13.5f, 0f, 26.5f);
                if (_sceneKei) StartCoroutine(PlayStoryWalk(_sceneKei, WalkPoint(_sceneKei, exit), 1.9f));
                if (_sceneMie) yield return PlayStoryWalk(_sceneMie, WalkPoint(_sceneMie, exit + Vector3.right), 1.9f);
            }
            finally { RemoveDancers(); }
            if (StoryRoom == TheaterRoom) next?.Invoke();
        }

        private void RemoveDancers()
        {
            _dancerSceneActive = _dancersLeaving = false;
            _afterDancerScene = null;
            foreach (var npc in new[] { _sceneMie, _sceneKei })
            {
                if (!npc) continue;
                _townPeople.Remove(npc);
                RemoveGenerated(npc.gameObject);
            }
            _sceneMie = _sceneKei = null;
            if (_interior) RefreshTownNpcCells();
        }

        private static Vector3 WalkPoint(NPCController npc, Vector3 target) =>
            new(target.x, npc.transform.position.y, target.z);
    }
}
