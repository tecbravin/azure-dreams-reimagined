using System;
using System.Collections;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Original TOWN.BIN conversations that the remake was missing, spoken by the people the scripts name:
    /// temple visitors (0x5CBF48–0x5CC502: Romi 33, aunt 45, Dai 35, Kicca 36), library visitors
    /// (0x43CB68–0x43D090: Dai, Kicca, Hal 23; farmer 31), the windmill (0x2DB804–0x2DC705: Isaac 30, Shin 34,
    /// farmer 31), the aunt's family (0x66BFC6–0x66D33A: aunt 45, uncle 46, grandpa 47) and Barten (0x6A1004).
    /// Places were not decoded: they are free floor of each room. See Documentation/QuestFlagAudit.md.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string TempleTwoInterior = "Interior_12_temple_2";
        private const string RetailVisitorSeen = "dialogue.visitor.";

        private void SpawnRetailVisitors(string room)
        {
            switch (room)
            {
                case CarpenterInterior:
                    SpawnCarpenterBet();
                    break;
                case TempleTwoInterior:
                    PlaceExtraResident("temple_romi", "Romi", new Vector3(26f, 0f, 15f), Vector3.back);
                    PlaceExtraResident("temple_aunt", AuntName, new Vector3(19f, 0f, 20f), Vector3.back);
                    PlaceExtraResident("temple_dai", "Dai", new Vector3(26f, 0f, 23f), Vector3.right);
                    PlaceExtraResident("temple_kicca", "Kicca", new Vector3(27.2f, 0f, 23f), Vector3.left);
                    break;
                case LibraryRoom: // next to the people who were already here
                    PlaceExtraResident("library_dai", "Dai", new Vector3(24f, 0f, 13f), Vector3.right);
                    PlaceExtraResident("library_kicca", "Kicca", new Vector3(25.2f, 0f, 13f), Vector3.left);
                    PlaceExtraResident("library_hal", "Dr. Hal", new Vector3(15f, 0f, 13f), Vector3.back);
                    break;
            }
        }

        // Shin and the farmer wait beside Isaac while the mill is stopped. On the disc the farmer stays afterwards;
        // here he leaves with Shin (owner request, 2026-12-24) and is found by the fountain instead.
        private void SpawnWindmillVisitors()
        {
            if (_interior || !UsingRetailTown) return;
            var flags = TownRetailScriptFlags.CreatePersistent();
            if (flags.IsFlagSet(WindmillQuestCompleteFlag) || !flags.IsFlagSet(IsaacMetFlag)) return;
            PlaceWindmillVisitor("windmill_shin", "Shin", new Vector2Int(78, 94));
            PlaceWindmillVisitor("windmill_farmer", T("Farmer", "Lavrador"), new Vector2Int(70, 94));
        }

        private void PlaceWindmillVisitor(string id, string name, Vector2Int cell)
        {
            if (FindStoryActor(id)) return;
            SpawnStoryResident("dar", id, name, cell);
            var npc = FindStoryActor(id);
            if (!npc) return;
            npc.dialogueLines = Array.Empty<string>();
            FaceResident(npc, Vector3.forward);
        }

        private static bool VisitorSeen(string id) => TownSaveVariables.GetBool(RetailVisitorSeen + id);

        private void MarkVisitorSeen(string id)
        {
            TownSaveVariables.SetBool(RetailVisitorSeen + id, true);
            PersistTownProgress();
        }

        private bool RetailVisitorTalk(NPCController npc)
        {
            switch (npc.npcId)
            {
                case "temple_romi": // first talk / repeat (flag 3578, Fr_first_romi)
                    if (VisitorSeen("romi"))
                        return StoryTalk(npc, "Thank thee, thank thee.", "Graças, graças.", () => FaceResident(npc, Vector3.back));
                    return TownDialogueSequence(npc, null, () => { MarkVisitorSeen("romi"); FaceResident(npc, Vector3.back); },
                        ("Thank thee, thank thee.", "Graças, graças."),
                        ("I heard from the priest that you were the reason behind the Temple being rebuilt.",
                            "O sacerdote me contou que foi por sua causa que o templo foi reconstruído."),
                        ("Thank thee, thank thee.", "Graças, graças."));
                case "temple_aunt":
                    return TownDialogueSequence(npc, AuntPortrait, () => FaceResident(npc, Vector3.back),
                        ("With a temple as exotic as this one, I’m proud to be a resident of this town.",
                            "Com um templo tão diferente assim, tenho orgulho de morar nesta cidade."),
                        ("I hear Mr. {name} just came along and donated this great temple.",
                            "Ouvi dizer que um tal de {name} apareceu e doou este grande templo."),
                        ("I wonder what kind of extraordinary person this man is?", "Que pessoa extraordinária será essa?"),
                        ("This is certainly a feat to be proud about.", "É mesmo um feito de dar orgulho."));
                case "temple_dai" or "temple_kicca":
                    return TempleCoupleTalk(npc);
                case "library_dai" or "library_kicca":
                    return LibraryCoupleTalk(npc);
                case "library_hal":
                    if (VisitorSeen("library_hal"))
                        return StoryTalk(npc, "Welcome here.", "Seja bem-vindo.");
                    return TownDialogueSequence(npc, null, () => MarkVisitorSeen("library_hal"),
                        ("He’s finally done it.", "Ele finalmente conseguiu."),
                        ("Pretty cool guy, you really can’t judge someone from their appearance.",
                            "Que rapaz bacana. Não dá mesmo para julgar alguém pela aparência."));
                case "windmill_shin":
                    return TownDialogueSequence(npc, null, () => FaceResident(npc, Vector3.forward),
                        ("I got training in the west because I wanted to start an octopus ball restaurant.",
                            "Treinei no oeste porque queria abrir um restaurante de bolinhos de polvo."),
                        ("But when I came back, I could not get flour.", "Só que, quando voltei, não consegui farinha."),
                        ("I thought it was strange and I came here.", "Achei estranho e vim ver o que era."),
                        ("Just listen to the Issac guy’s story, will you?", "Escuta a história desse tal de Isaac, pode ser?"));
                case "windmill_farmer":
                    bool running = TownRetailScriptFlags.CreatePersistent().IsFlagSet(WindmillQuestCompleteFlag);
                    return StoryTalk(npc, running ? "Thank you, Mister!" : "Is it true that man is going to get Guru’s oil? What a guy.",
                        running ? "Obrigado, moço!" : "É verdade que ele vai buscar o óleo do Guru? Que sujeito!",
                        () => FaceResident(npc, Vector3.forward));
                case "family_uncle":
                    return UncleTalk(npc);
                case "carpenter_bet":
                    return CarpenterBetTalk(npc);
                default:
                    return false;
            }
        }

        private void RestoreCouple(string dai, string kicca)
        {
            FaceResident(FindStoryActor(dai), Vector3.right);
            FaceResident(FindStoryActor(kicca), Vector3.left);
        }

        // 0x5CC26B–0x5CC502: one scene for the two of them.
        private bool TempleCoupleTalk(NPCController npc)
        {
            var dai = FindStoryActor("temple_dai") ?? npc;
            var kicca = FindStoryActor("temple_kicca") ?? npc;
            void Done() => RestoreCouple("temple_dai", "temple_kicca");
            void You() => TownDialogueSequence(kicca, null, Done,
                ("Think about it. {name}, out of all people, to make something as magnificent as this.",
                    "Pense só. Logo você, {name}, fazer uma coisa magnífica dessas."),
                ("You never know.", "A gente nunca sabe."));
            void Rush() => StoryTalk(dai, "Okay, okay.\nDon’t rush me like that.", "Tá bom, tá bom.\nNão me apresse assim.", You);
            void Scold() => TownDialogueSequence(kicca, null, Rush,
                ("What are you saying!", "O que você está dizendo?!"),
                ("You don’t consider yourself pure hearted enough to become a monk, do you?",
                    "Você não se acha puro de coração o bastante para virar monge, acha?"),
                ("Stop wasting time and get going to work.\nCome on, go to work!", "Pare de perder tempo e vá trabalhar.\nVamos, ao trabalho!"));
            return TownDialogueSequence(dai, null, Scold,
                ("So I see the temple has been rebuilt.\nIt looks great.", "Então reconstruíram o templo.\nFicou ótimo."),
                ("Looking this spectacular, it makes me want to become a monk myself.",
                    "Bonito desse jeito, dá até vontade de virar monge."));
        }

        // 0x43CB68–0x43CF97.
        private bool LibraryCoupleTalk(NPCController npc)
        {
            var dai = FindStoryActor("library_dai") ?? npc;
            var kicca = FindStoryActor("library_kicca") ?? npc;
            void Done() => RestoreCouple("library_dai", "library_kicca");
            void Thanks() => TownDialogueSequence(kicca, null, Done,
                ("You built this library yourself, didn’t you, {name}. Thanks.", "Foi você que construiu esta biblioteca, né, {name}? Obrigada."),
                ("Dai keeps spending his money on gambling, so we can never afford books.",
                    "O Dai vive gastando dinheiro em apostas, então nunca sobra para livros."),
                ("But I’ve always loved literature.\nEspecially romance novels.", "Mas eu sempre amei literatura.\nPrincipalmente romances."),
                ("Thanks to this library, I can now get back to reading my favorite books.",
                    "Graças a esta biblioteca, posso voltar a ler meus livros favoritos."),
                ("Once again, thanks a whole bunch.", "Mais uma vez, muito obrigada mesmo."));
            void Scold() => TownDialogueSequence(kicca, null, Thanks,
                ("What are you talking about. Brains don’t fit your image.", "Do que você está falando? Inteligência não combina com você."),
                ("Don’t dream nonsense and get going to work.", "Pare de sonhar besteira e vá trabalhar."));
            return TownDialogueSequence(dai, null, Scold,
                ("Good, there is now a library.", "Que bom, agora temos uma biblioteca."),
                ("Looks great.\nPerhaps I could start gathering knowledge here myself.",
                    "Está ótima.\nTalvez eu também comece a juntar conhecimento aqui."));
        }

        // 0x43C804–0x43CADE: added after the line the farmer already had in the library.
        private bool LibraryFarmerOriginal(NPCController npc)
        {
            void Thanks() => StoryTalk(npc, "So I’m very grateful that you built this library for us.\nThank you!",
                "Por isso sou muito grato por você ter construído esta biblioteca para nós.\nObrigado!");
            return TownDialogueSequence(npc, null, () => StoryAsk(npc,
                    "The most imaginative stories, amazing feats and important events are all contained in the pages of these books resting quietly on these shelves.",
                    "As histórias mais criativas, os feitos incríveis e os acontecimentos importantes estão todos nas páginas destes livros, descansando em silêncio nas estantes.",
                    (T("You’re right, kid.", "Você tem razão, garoto."), Thanks), (T("I don’t get it.", "Não entendi."), Thanks)),
                ("I love to read books.", "Eu adoro ler livros."),
                ("Books are magical.\nJust think, this is filled with knowledge, the world and history.",
                    "Livros são mágicos.\nPense só: aqui dentro tem conhecimento, o mundo e a história."),
                ("The library is filled with these. I get excited just looking at them.",
                    "A biblioteca está cheia deles. Fico animado só de olhar."));
        }

        // ------------------------------------------------------------------ the aunt's family
        private void SpawnFamilyUncle()
        {
            if (TownReputation.Read().HighestFloor >= 10)
                PlaceExtraResident("family_uncle", T("Uncle", "Tio"), new Vector3(20f, 0f, 15f), Vector3.forward);
        }

        private bool UncleTalk(NPCController npc)
        {
            void Done() => FaceResident(npc, Vector3.forward);
            if (TownReputation.Read().HighestFloor >= 39 && !TownSaveVariables.GetBool(BeldoClearedKey))
            {
                // 0x66D225–0x66D33A.
                if (VisitorSeen("uncle_farewell"))
                    return StoryTalk(npc, "You’re a popular fellow. Just like me during my younger years.",
                        "Você é um rapaz popular. Igualzinho a mim quando eu era novo.", Done);
                return TownDialogueSequence(npc, null, () => { MarkVisitorSeen("uncle_farewell"); Done(); },
                    ("Sometimes a person must move on, even if it means throwing away everything else in life.",
                        "Às vezes a gente precisa seguir em frente, mesmo que isso signifique abrir mão de todo o resto."),
                    ("{name}, now is such a time for you.", "{name}, essa hora chegou para você."),
                    ("{name}, don’t give up!", "{name}, não desista!"));
            }
            // 0x66D06C–0x66D166.
            void Cheer() => TownDialogueSequence(npc, null, () => { if (!VisitorSeen("uncle")) MarkVisitorSeen("uncle"); Done(); },
                ("Well, tomorrow is another day! Ha ha ha!", "Bom, amanhã é outro dia! Ha ha ha!"),
                ("Give it your best shot!", "Dê o seu melhor!"));
            if (VisitorSeen("uncle"))
                return TownDialogueSequence(npc, null, Done,
                    ("How are you!  {name}!\nHow are you feeling!", "Como vai, {name}!\nComo está se sentindo?!"),
                    ("You look in great shape! Ha ha ha!\nGive it your best shot!", "Você está em ótima forma! Ha ha ha!\nDê o seu melhor!"));
            return StoryAsk(npc, "How are you!  {name}!\nHow are you feeling!", "Como vai, {name}!\nComo está se sentindo?!", ("......", Cheer));
        }

        /// <summary>The aunt's later conversations, each once, as Koh climbs. False when there is nothing new.</summary>
        private bool AuntFamilyScene(NPCController aunt, int floor)
        {
            if (floor >= 30 && !VisitorSeen("aunt_marriage")) { AuntMarriageProposal(aunt); return true; }
            if (floor >= 20 && !VisitorSeen("aunt_age")) { AuntAgeTalk(aunt, floor); return true; }
            if (floor >= 10 && !VisitorSeen("aunt_son")) { AuntSonTalk(aunt, floor); return true; }
            if (floor >= 5 && !VisitorSeen("aunt_dinner")) { AuntDinnerTalk(aunt); return true; }
            return false;
        }

        private NPCController FamilySpeaker(string id, NPCController fallback) => FindStoryActor(id) ?? fallback;

        // 0x66C01A–0x66C21D.
        private void AuntDinnerTalk(NPCController aunt)
        {
            var grandpa = FamilySpeaker("grandpa", aunt);
            void Finish() => MarkVisitorSeen("aunt_dinner");
            StoryTalk(aunt, "Father! Honey!\nDinner is ready!", "Pai! Querido!\nO jantar está pronto!", AuntPortrait, () =>
                StoryTalk(grandpa, "What’s for dinner today?", "O que tem para o jantar hoje?", GrandpaPortrait, () =>
                    StoryAsk(aunt, "Won’t you join us for dinner, {name}?", "Não quer jantar com a gente, {name}?", AuntPortrait,
                        (T("I’d love to.", "Adoraria."), () => WithUncle(aunt, uncle =>
                            StoryTalk(uncle, "No, you’d better not.\nYou’ll get sick.", "Não, melhor não.\nVocê vai passar mal.", () =>
                                StoryTalk(aunt, "What do you mean by that!?\nNo dinner for you tonight!",
                                    "O que você quer dizer com isso?!\nHoje você fica sem jantar!", AuntPortrait, Finish)))),
                        (T("I’m eating at home.", "Vou comer em casa."), () =>
                            StoryTalk(aunt, "I can’t complain, Wreath’s cooking is so delicious.",
                                "Não posso reclamar, a comida da Wreath é uma delícia.", AuntPortrait, Finish)))));
        }

        // Before level 10 the uncle only answers from the other room, as the script calls him in for the joke.
        private void WithUncle(NPCController aunt, Action<NPCController> talk)
        {
            if (!FindStoryActor("family_uncle"))
                PlaceExtraResident("family_uncle", T("Uncle", "Tio"), new Vector3(20f, 0f, 15f), Vector3.forward);
            talk(FamilySpeaker("family_uncle", aunt));
        }

        private static readonly (string Id, string En, string Pt)[] AuntBuildings =
        {
            ("fountain", "Fountain", "Fonte"), ("casino", "Casino", "Cassino"), ("gym", "Gym", "Academia"),
            ("arcade", "Arcade", "Fliperama"), ("circuit", "Circuit", "Pista de corrida"),
            ("theater", "Theater", "Teatro"), ("alley", "Alley", "Boliche")
        };

        // "I hear you built that X recently": only what she has not mentioned yet.
        private void AuntMentionsBuildings(NPCController aunt, Action next)
        {
            var names = new List<string>();
            foreach (var building in AuntBuildings)
            {
                if (!StoryBuilding(building.Id) || VisitorSeen("aunt_built." + building.Id)) continue;
                TownSaveVariables.SetBool(RetailVisitorSeen + "aunt_built." + building.Id, true);
                names.Add(T(building.En, building.Pt));
            }
            if (names.Count == 0) { next?.Invoke(); return; }
            string list = string.Join(T(" and ", " e "), names);
            StoryTalk(aunt, $"On top of that, I hear you built that {list} recently.",
                $"E ainda por cima, ouvi dizer que você construiu há pouco: {list}.", AuntPortrait, next);
        }

        // 0x66C289–0x66C5BF.
        private void AuntSonTalk(NPCController aunt, int floor)
        {
            void Finish() => MarkVisitorSeen("aunt_son");
            void Ask() => StoryAsk(aunt, "{name}, you’re incredible.\nWon’t you become my son!?", "{name}, você é incrível.\nNão quer ser meu filho?!", AuntPortrait,
                (T("Sure, why not?", "Claro, por que não?"), () => WithUncle(aunt, uncle => TownDialogueSequence(uncle, null, () =>
                        StoryTalk(aunt, "What do you mean by that!?\nWhy don’t you make dinner tonight!?",
                            "O que você quer dizer com isso?!\nQue tal você fazer o jantar hoje?!", AuntPortrait, Finish),
                    ("No, you’d better not.\nYou’ll be treated like a slave.", "Não, melhor não.\nVocê vai ser tratado como escravo."),
                    ("Everyday, I have to...", "Todo dia eu tenho que...")))),
                (T("No way.", "De jeito nenhum."), () => StoryTalk(aunt, "You’re worried about Wreath.\nYou are a great kid, you know.",
                    "Você se preocupa com a Wreath.\nVocê é um ótimo garoto, sabia?", AuntPortrait, Finish)));
            TownDialogueSequence(aunt, AuntPortrait, () => AuntMentionsBuildings(aunt, () =>
                    StoryTalk(aunt, "You really had talent, didn’t you?", "Você tinha talento mesmo, hein?", AuntPortrait, Ask)),
                ($"I heard the rumors, {{name}}.\nYou’re now at level {floor} at the tower, right?",
                    $"Ouvi os boatos, {{name}}.\nVocê já está no andar {floor} da torre, né?"),
                ("Incredible!", "Incrível!"));
        }

        // 0x66C639–0x66CBFC.
        private void AuntAgeTalk(NPCController aunt, int floor)
        {
            var grandpa = FamilySpeaker("grandpa", aunt);
            void Finish() => MarkVisitorSeen("aunt_age");
            void Kilos() => TownDialogueSequence(aunt, AuntPortrait, () =>
                    StoryAsk(aunt, "Hey kid.\nDo you like fat women?", "Ei, garoto.\nVocê gosta de mulheres gordas?", AuntPortrait,
                        (T("Doesn’t matter to me.", "Para mim tanto faz."), () => WithUncle(aunt, uncle =>
                            StoryTalk(uncle, "No, you’d better not.\nLies will get you nowhere in life!", "Não, melhor não.\nMentira não leva ninguém a lugar nenhum!", () =>
                                StoryTalk(aunt, "What do you mean by that!?\nAre you saying that {name} is telling a lie?",
                                    "O que você quer dizer com isso?!\nEstá dizendo que o {name} está mentindo?", AuntPortrait, Finish)))),
                        (T("No way.", "De jeito nenhum."), () => StoryTalk(aunt, "Then I’d better start losing weight.",
                            "Então é melhor eu começar a emagrecer.", AuntPortrait, Finish))),
                ("Yes, if only I were 20 kilos lighter...", "É, se eu tivesse uns 20 quilos a menos..."));
            void Years() => TownDialogueSequence(aunt, AuntPortrait, () =>
                    StoryAsk(aunt, "Hey kid.  Do you like older women?", "Ei, garoto. Você gosta de mulheres mais velhas?", AuntPortrait,
                        (T("Age is not a factor.", "Idade não importa."), () => WithUncle(aunt, uncle =>
                            StoryTalk(uncle, "No, you’d better not.\nWives and carpets are better new!", "Não, melhor não.\nEsposa e tapete, só novos!", () =>
                                StoryTalk(grandpa, "They also say wives and wine get better with age.", "Também dizem que esposa e vinho melhoram com a idade.", GrandpaPortrait, () =>
                                    StoryAsk(aunt, "The older the wiser...", "Quanto mais velha, mais sábia...", AuntPortrait,
                                        (T("......(got to be careful of what you say).", "......(preciso tomar cuidado com o que digo)."), Kilos)))))),
                        (T("No way.", "De jeito nenhum."), () => StoryTalk(aunt, "I know, you’d prefer someone younger...",
                            "Eu sei, você prefere alguém mais nova...", AuntPortrait, Kilos))),
                ("Yes, if only I were twenty years younger...", "É, se eu fosse vinte anos mais nova..."));
            TownDialogueSequence(aunt, AuntPortrait, () => AuntMentionsBuildings(aunt, Years),
                ($"Hi {{name}}.\nSo you’re now at level {floor} of the tower.", $"Oi, {{name}}.\nEntão você já está no andar {floor} da torre."),
                ("Magnificent.", "Magnífico."));
        }

        // 0x66CC4B–0x66D065: the girls he has won burst in, object, and leave again.
        private void AuntMarriageProposal(NPCController aunt)
        {
            TownDialogueSequence(aunt, AuntPortrait, () => StartCoroutine(AuntMarriageObjection(aunt)),
                ("Hi {name}.\nOr should I say Wreath’s son.", "Oi, {name}.\nOu devo dizer, filho da Wreath."),
                ("I have something I want to discuss with you.", "Quero conversar uma coisa com você."),
                ("How would you like this girl to be your wife?", "O que acha de se casar com esta moça?"),
                ("I’ll make arrangements to have you meet her, just meet her once and we’ll take it from there.",
                    "Eu marco um encontro. É só conhecer ela uma vez, e depois a gente vê."));
        }

        private IEnumerator AuntMarriageObjection(NPCController aunt)
        {
            var room = _interior;
            var girls = new List<NPCController>();
            var reputation = TownReputation.Read();
            var entry = HomeEntry(_interior);
            _homeFarewellAnimating = true; // holds the input while they walk, like the farewell at home
            try
            {
                var offsets = new[] { new Vector3(-0.6f, 0f, -0.7f), new Vector3(0.6f, 0f, -0.7f), new Vector3(-1.2f, 0f, -1.2f), new Vector3(1.2f, 0f, -1.2f) };
                foreach (var girl in HomeGirlfriends)
                {
                    if (!reputation.IsFlagSet(girl.LoveFlag)) continue;
                    var spot = entry + offsets[girls.Count];
                    SpawnStoryResident(girl.Id, girl.Id, girl.Name, new Vector2Int(Mathf.RoundToInt(entry.x), Mathf.RoundToInt(entry.z)),
                        RetailTownActorPosition(entry, 0f));
                    var npc = FindStoryActor(girl.Id);
                    if (!npc) continue;
                    girls.Add(npc);
                    yield return PlayStoryWalk(npc, RetailTownActorPosition(spot, 0f), 0.3f);
                    if (room != _interior || !_player) yield break;
                    FaceGirlToKoh(npc);
                }
                if (girls.Count > 0)
                    yield return WaitForStoryLine(girls[0], "Absolutely not!", "De jeito nenhum!", null);
                if (room != _interior || !aunt) yield break;
                yield return WaitForStoryLine(aunt, "Whyyyy!?", "Por quêêê?!", AuntPortrait);
                if (room != _interior) yield break;
                foreach (var girl in girls)
                    if (girl)
                    {
                        yield return PlayStoryWalk(girl, RetailTownActorPosition(entry, 0f), 0.35f);
                        if (girl) girl.gameObject.SetActive(false);
                    }
                MarkVisitorSeen("aunt_marriage");
            }
            finally { _homeFarewellAnimating = false; }
        }

        /// <summary>Shows one page and waits until the player closes it (input is released meanwhile).</summary>
        private IEnumerator WaitForStoryLine(NPCController npc, string english, string portuguese, string portrait)
        {
            if (!npc) yield break;
            var room = _interior;
            _homeFarewellAnimating = false;
            StoryTalk(npc, english, portuguese, portrait);
            while (_storySpeaker && _storySpeaker == npc && room == _interior) yield return null;
            _homeFarewellAnimating = true;
        }

        // ------------------------------------------------------------------ Barten
        private bool BartenTalk(NPCController npc)
        {
            if (OkamiBarClosed)
            {
                // 0x6A1180–0x6A135F, then 0x6A13F4.
                if (VisitorSeen("barten_closed"))
                    return TownDialogueSequence(npc, null, null,
                        ("Madam should not have closed the store.", "A Madame não devia ter fechado o bar."),
                        ("I don’t believe the purpose of the bar was only to wait for the blue warrior.",
                            "Não acredito que o bar existisse só para esperar o guerreiro azul."),
                        ("She enjoys just being with the warriors.", "Ela gosta mesmo é de estar com os guerreiros."),
                        ("But I don’t think she realizes that herself.", "Mas acho que nem ela percebeu isso."),
                        ("Can you see if you can bring her smile back?\nI’m sure you’d be the best person to talk to her.",
                            "Pode tentar trazer o sorriso dela de volta?\nTenho certeza de que você é a pessoa certa para falar com ela."));
                void Seen() => MarkVisitorSeen("barten_closed");
                return TownDialogueSequence(npc, null, () => StoryAsk(npc,
                        "Probably because she lost the one thing that was keeping her going.",
                        "Deve ser porque ela perdeu a única coisa que lhe dava forças.",
                        (T("Did I do something wrong?", "Eu fiz algo errado?"), () => TownDialogueSequence(npc, null, Seen,
                            ("No.  A memento of the person she cared for was found.", "Não. Encontraram uma lembrança da pessoa que ela amava."),
                            ("What you did was right.", "O que você fez foi certo."))),
                        (T("How about yourself?", "E você?"), () => TownDialogueSequence(npc, null, Seen,
                            ("I’m worried about Madam.", "Estou preocupado com a Madame."),
                            ("I wish to be by her side until she recovers.", "Quero ficar ao lado dela até que se recupere.")))),
                    ("Madam has stopped running the store.", "A Madame parou de cuidar do bar."));
            }
            if (!VisitorSeen("barten_adult")) // 0x6A1004
                return TownDialogueSequence(npc, null, () => { MarkVisitorSeen("barten_adult"); BartenDrinks(npc); },
                    ("Well if it isn’t Mr. {name}.\nYou didn’t enter from the back door today.",
                        "Ora, se não é o senhor {name}.\nHoje não entrou pela porta dos fundos."),
                    ("Oh right.  You’re an adult now.\nSo now you can legally drink, right?",
                        "Ah, é verdade. Agora o senhor é adulto.\nEntão já pode beber legalmente, certo?"));
            if (CurrentOkamiBarPhase == OkamiBarPhase.Reopened && !VisitorSeen("barten_reopened")) // 0x6A16B4
                return StoryTalk(npc, "Welcome Mr. {name}.\nYou may very well be a very wonderful person.",
                    "Bem-vindo, senhor {name}.\nTalvez o senhor seja uma pessoa maravilhosa.",
                    () => { MarkVisitorSeen("barten_reopened"); BartenDrinks(npc); });
            return BartenDrinks(npc);
        }

        // ------------------------------------------------------------------ the windmill (Isaac)
        // 0x2DB804–0x2DBC9A, told once; after that he goes straight to the request.
        private bool IsaacOriginalRequest(NPCController npc, TownRetailScriptFlags flags)
        {
            bool known = flags.IsFlagSet(IsaacMetFlag);
            flags.SetBit(IsaacMetFlag);
            PersistTownProgress();
            void Accept()
            {
                flags.SetBit(IsaacAcceptedFlag);
                AdvanceTownStory("windmills", 1);
                TownDialogueSequence(npc, null, null,
                    ("What? You said you’d go?\nOh, thank you.", "O quê? Você disse que vai?\nAh, obrigado."),
                    ("I’m counting on you for Guru’s oil pot!\nIt’s the 15th floor of the monster tower.",
                        "Conto com você para buscar o pote de óleo do Guru!\nFica no 15º andar da torre dos monstros."));
            }
            void Refuse() => TownDialogueSequence(npc, null, null,
                ("Is that right? It sure is a hard road to get there.\nI understand. Just forget it.",
                    "É mesmo? O caminho até lá é difícil.\nEu entendo. Pode esquecer."),
                ("Ahhh... I don’t know what to do. I don’t have anyone else to turn to. I’m in deep trouble.",
                    "Ahhh... Não sei o que fazer. Não tenho mais a quem recorrer. Estou numa enrascada."));
            bool Ask() => StoryAsk(npc, "{name}. Let me ask you... Do you think you could go for me?\nI’ll give you a reward of course.",
                "{name}, deixa eu te perguntar... Será que você poderia ir por mim?\nClaro que vou dar uma recompensa.",
                (T("I’ll go and get it for you.", "Eu vou buscar para você."), Accept), (T("No way!", "De jeito nenhum!"), Refuse));
            if (known) return Ask();
            return TownDialogueSequence(npc, null, () => Ask(),
                ("Oh my god, Oh my god! I broke Guru’s oil pot.\nThe windmill won’t work without it.",
                    "Meu Deus, meu Deus! Eu quebrei o pote de óleo do Guru.\nO moinho não funciona sem ele."),
                ("This windmill is used to grind wheat. For 100 years, this windmill has been so useful for the townspeople.",
                    "Este moinho serve para moer trigo. Há 100 anos ele ajuda muito o povo da cidade."),
                ("But all of sudden, its wings stopped.", "Mas, de repente, as pás pararam."),
                ("All we need to do is pour some of Guru’s oil on the axle... but... I broke Guru’s oil pot.",
                    "Era só colocar um pouco do óleo do Guru no eixo... mas... eu quebrei o pote."),
                ("The magic pot produces Guru’s oil on its own. You can’t make Guru’s oil without Guru’s oil pot.",
                    "O pote mágico produz o óleo sozinho. Sem o pote do Guru, não dá para fazer o óleo do Guru."),
                ("A legend says that when Guru’s oil pot was found, there was another pot at the 15th floor of the tower as well.",
                    "Diz a lenda que, quando encontraram o pote do Guru, havia outro no 15º andar da torre."),
                ("But the 15th floor of the tower is a place where few have reached.",
                    "Mas poucos chegaram ao 15º andar da torre."));
        }

        // 0x2DC601 / 0x2DC703: the harvest gift, once, then only the thanks (the remake's Roost lines follow).
        private bool IsaacHarvest(NPCController npc, Action next)
        {
            void Gift()
            {
                if (VisitorSeen("isaac_harvest")) { next?.Invoke(); return; }
                if (_townInventory.TotalItems + FamiliarInventoryCount >= Inventory.SlotCapacity) { next?.Invoke(); return; }
                StoryTalk(npc, "This is something we made at home.\nWould you take with you?", "Isto a gente fez em casa.\nQuer levar com você?", () =>
                {
                    _townInventory.AddDungeonItem(ItemSystem.CreateFloorItem(2, ItemSystem.Kind.Fruit, 40));
                    MarkVisitorSeen("isaac_harvest");
                    TownDialogueSequence(npc, null, next,
                        ("(got a big pita fruit)", "(Recebeu uma Pita grande)"),
                        ("It’s all I can do for you.\nStop by again!", "É tudo o que posso fazer por você.\nApareça de novo!"));
                });
            }
            return StoryTalk(npc, "Hey, {name}! Thanks to you this crop is doing great!",
                "Ei, {name}! Graças a você, esta plantação está indo muito bem!", Gift);
        }

        // ------------------------------------------------------------------ Nico and Nadia
        // 0x669790–0x669991, one per visit, between her usual question.
        private bool NicoCultureTalk(NPCController nico)
        {
            const string key = "dialogue.nico.culture";
            int turn = TownSaveVariables.GetInt(key);
            TownSaveVariables.SetInt(key, (turn + 1) % 4);
            PersistTownProgress();
            if (turn == 0) return false;
            void Rumor()
            {
                if (turn == 1)
                    NicoTalk(nico, NicoNeutral, "By the way...\nI hear Ghosh is really friendly with the dancers.",
                        "Aliás...\nOuvi dizer que o Ghosh é bem amigo das dançarinas.");
                else if (turn == 2)
                    NicoPages(nico, NicoNeutral, null,
                        ("By the way...\nevery time I meet Ghosh, he hands me a rose.", "Aliás...\ntoda vez que encontro o Ghosh, ele me dá uma rosa."),
                        ("That’s pretty cultural, isn’t it?", "Bem culto, não é?"));
                else
                    NicoPages(nico, NicoNeutral, null,
                        ("By the way...\nI hear Ghosh loves puppet shows.", "Aliás...\nouvi dizer que o Ghosh adora teatro de fantoches."),
                        ("That’s pretty cultural, isn’t it?", "Bem culto, não é?"));
            }
            return NicoPages(nico, NicoNeutral, Rumor,
                ("Hey, {name}.", "Ei, {name}."),
                ("I was just talking to Ghosh about what we could do next to make Monsbaiya more cultural.",
                    "Eu estava falando com o Ghosh sobre o que fazer para deixar Monsbaiya mais culta."));
        }

        // 0x662791 / 0x663ED8: after Cherrl is cured.
        private bool NadiaCuredTalk(NPCController nadia)
        {
            if (!VisitorSeen("nadia_cured"))
                return NadiaAsk(nadia, "Welcome Mr. {name}.\nI owe it all to you, Mr. {name}, that her illness has been cured.",
                    "Bem-vindo, Sr. {name}.\nDevo tudo ao senhor. Graças ao senhor, a doença dela foi curada.",
                    (T("Continue", "Continuar"), () => MarkVisitorSeen("nadia_cured")));
            void Stay() => NadiaAsk(nadia, "Is that so, well,\nIf time permits, please, make yourself at home.",
                "É mesmo? Bem,\nse tiver tempo, fique à vontade.", (T("Continue", "Continuar"), null));
            return NadiaAsk(nadia, "Welcome Mr. {name}.\nI don’t want to be in the way, shall I go outside?",
                "Bem-vindo, Sr. {name}.\nNão quero atrapalhar. Quer que eu saia?",
                (T("Uh, um...!?", "Ah, hum...!?"), Stay), (T("No.  Cherrl is still...", "Não. A Cherrl ainda..."), Stay));
        }

        // ------------------------------------------------------------------ girlfriends' mornings
        private bool BeldoVisionMorning(string girl) =>
            TownRetailScriptFlags.CreatePersistent().IsFlagSet(NicoAfterBeldoVisionFlag) &&
            !TownSaveVariables.GetBool(BeldoClearedKey) && !VisitorSeen("vision_" + girl);

        private static bool BeforeBeldoMorning => TownSaveVariables.GetInt(TownReputation.HighestFloorKey) >= 39 &&
            !TownSaveVariables.GetBool(BeldoClearedKey);

        // 0x419D05–0x41A1EA.
        private void FurAfterBeldoVision(NPCController fur)
        {
            void Hurt() => FurSequence(fur, 4, () => MarkVisitorSeen("vision_fur"),
                ("Man, you’ve got no idea how a woman feels!", "Poxa, você não faz ideia de como uma mulher se sente!"),
                ("It’s not easy for a woman to let out her true feelings!", "Não é fácil para uma mulher dizer o que sente de verdade!"),
                ("Go get ’em, {name}!", "Acaba com eles, {name}!"));
            FurSequence(fur, 0, () => FurAsk(fur, 3,
                    "I don’t know how much I’d be able to, but I want to soothe your pain.\nOkay, {name}?",
                    "Não sei o quanto eu consigo, mas quero aliviar a sua dor.\nTá bom, {name}?",
                    (T("You ate something rotten?", "Você comeu alguma coisa estragada?"), Hurt),
                    (T("You really care about me.", "Você se importa mesmo comigo."), Hurt)),
                ("Good morning, {name}.\nWhat’s the matter?  You look a bit under the weather.", "Bom dia, {name}.\nO que foi? Você parece meio abatido."),
                ("Oh my goodness, and this all happened at the tower?", "Nossa, tudo isso aconteceu na torre?"),
                ("Okay. You don’t want me to tell your mother.\nI can appreciate your intentions not to worry your mother.",
                    "Tá. Você não quer que eu conte para a sua mãe.\nEu entendo que você não queira deixar ela preocupada."),
                ("Right, {name}. You’re always like that.\nYou try to do everything yourself, and keep everything to yourself.",
                    "É, {name}. Você é sempre assim.\nTenta fazer tudo sozinho e guarda tudo para si."),
                ("But that’s what I like about you so much.", "Mas é disso que eu gosto tanto em você."));
        }

        // 0x41A20D–0x41A40C.
        private void SelfiAfterBeldoVision(NPCController selfi) =>
            SelfiTalkSequence(selfi, () => MarkVisitorSeen("vision_selfi"),
                new SelfiStoryLine(0, "Good morning, Mr. {name}.", "Bom dia, Sr. {name}."),
                new SelfiStoryLine(0, "What’s wrong?  You do not look too well.", "O que houve? O senhor não parece muito bem."),
                new SelfiStoryLine(0, "Oh my, you went through all that at the tower?", "Minha nossa, o senhor passou por tudo isso na torre?"),
                new SelfiStoryLine(0, "What? A secret to your mother?\nWhy?", "O quê? Um segredo para a sua mãe?\nPor quê?"),
                new SelfiStoryLine(0, "Oh, you don’t want to worry her.  How kind of you, {name}.\nMy heart beat’s faster just thinking about you!",
                    "Ah, não quer deixá-la preocupada. Que gentil, {name}.\nMeu coração dispara só de pensar no senhor!"),
                new SelfiStoryLine(0, "Good Luck!", "Boa sorte!"));

        // 0x41A450–0x41A74B.
        private void MiaAfterBeldoVision(NPCController mia) =>
            MiaSequence(mia, 4, () => MarkVisitorSeen("vision_mia"),
                ("Mr. {name}, something seems different.  You seem... well... gloomy.", "Sr. {name}, o senhor parece diferente. Parece... bem... abatido."),
                ("You’re not the same as usual.\nWhat’s the matter?", "O senhor não está como sempre.\nO que houve?"),
                ("Well, no wonder, considering what happened at the tower.", "Também, não é para menos, com o que aconteceu na torre."),
                ("Uh, yeah... What?  R-right, I won’t tell your mother.", "Ah, é... O quê? C-certo, não vou contar para a sua mãe."),
                ("Yes, yes I understand. Of course, you don’t want to worry her.", "Sim, sim, eu entendo. Claro, o senhor não quer preocupá-la."),
                ("I kinda, well. I get so nervous just being here with you!", "Eu meio que, bem... fico tão nervosa só de estar aqui com o senhor!"),
                ("Best of luck to you.", "Toda a sorte do mundo para o senhor."));

        // 0x41AD0C–0x41AE2A.
        private void MiaBeforeBeldo(NPCController mia) =>
            MiaSequence(mia, 4, null,
                ("I can feel it. Your moment of destiny is almost here, Mr. {name}.", "Eu sinto. Seu momento decisivo está chegando, Sr. {name}."),
                ("I don’t know what I should say.", "Não sei o que dizer."),
                ("I’m so nervous, I could drop dead.", "Estou tão nervosa que podia cair morta."),
                ("But Mr. {name}, I don’t want you dropping dead!", "Mas, Sr. {name}, não quero que o senhor morra!"));

        // 0x41AE97.
        private void SelfiBeforeBeldo(NPCController selfi) =>
            SelfiTalkSequence(selfi, null,
                new SelfiStoryLine(2, "Mr. {name}... You’re about to go to the top level, aren’t you?", "Sr. {name}... O senhor está prestes a ir ao último andar, não é?"),
                new SelfiStoryLine(2, "Mr. {name}, when I’m with you, I get these feelings that I’ve never felt before.",
                    "Sr. {name}, quando estou com o senhor, sinto coisas que nunca senti antes."),
                new SelfiStoryLine(2, "But this is an all together new feeling.", "Mas este é um sentimento completamente novo."),
                new SelfiStoryLine(4, "I don’t know but... it’s as if my heart is trembling. Mr. {name}!",
                    "Não sei, mas... é como se meu coração estivesse tremendo. Sr. {name}!"));

        // 0x41A9C7–0x41AA2D: what each of them repeats in the living room before the last fight.
        private bool HomeGirlfriendBeforeBeldo(NPCController npc) => npc.npcId switch
        {
            "nico" => NicoTalk(npc, NicoWorried, "Be careful!", "Tome cuidado!"),
            "fur" => FurTalk(npc, 3, "Break a leg!", "Arrasa lá!"),
            "mia" => MiaTalk(npc, 4, "Take care of yourself.", "Cuide-se bem."),
            _ => SelfiTalk(npc, 0, "Give it your best shot!", "Dê o seu melhor!")
        };
    }
}
