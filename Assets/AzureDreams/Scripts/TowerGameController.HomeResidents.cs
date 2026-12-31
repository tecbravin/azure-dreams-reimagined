using System;
using UnityEngine;
using UnityEngine.InputSystem;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        internal const string CherrlHealingQuestCompleted = "quest.cherrl.healing_herb_delivered";
        internal const string WreathFruitAvailable = "home.wreath_pita_available";
        [Serializable] private sealed class MonsterBookPage { public int number; public string name, description, portrait, namePtBr, descriptionPtBr; public int species; }
        [Serializable] private sealed class MonsterBook { public MonsterBookPage[] pages; }
        private const string WeedyPortrait = "Dialogue/Weedy_variant0_frame0";
        private const string WeedyBookOfferPortrait = "Dialogue/Weedy_variant1_frame0";
        private const string WeedyBookEyesClosed = "Dialogue/Weedy_variant1_frame1";
        private const string WeedyBookEyesClosedRetail = "Dialogue/Weedy_variant1_frame2";
        private const string WeedyBookEyesHalfClosed = "Dialogue/Weedy_variant1_frame3";
        private static readonly int[] WeedyBookBlinkDurations = { 96, 6, 16, 4 };
        private const int WreathFruitGivenFlag = 22; // sn_mam_pan_give
        private const int FirstHouseGoodsPurchaseFlag = 5321; // F_sb22_goods_first
        private const int PoolRequestAcceptedFlag = 1531; // F_sbs13_pad02
        private const int PoolInvitationFinishedFlag = 1533; // F_sbs13_pad04
        private const string WreathPortrait = "Dialogue/Wreath_variant0_frame0";
        private const string WreathPregnantPortrait = "Dialogue/Wreath_variant1_frame0";
        private const string WreathAmuletPortrait = "Dialogue/WreathBrokenAmulet";
        private const string WreathAmuletOriginalPortrait = "Dialogue/Wreath_variant2_frame0";
        private const string WreathBirthPortrait = "Dialogue/Wreath_variant3_frame0";
        private const string WreathHomecomingKey = StoryPrefix + "wreath.homecoming";
        private const int WreathBeldoVisionSeenFlag = 0x1389; // F_veldil_dungeon_deatta
        private enum WreathHomecoming { Unscheduled, Pending, Seen }
        private NPCController _wreathServiceSpeaker;
        private NPCController _weedyDialogueSpeaker;
        private MonsterBook _weedyBook;
        private bool _weedyReading;
        private bool _weedyBookIndexOpen;
        private int _weedyPage;
        private readonly int[] _weedyPageByNumber = new int[WeedyBookLastPage + 1];
        private Vector2 _weedyDescriptionScroll;
        private GUIStyle _weedyDescriptionStyle;
        private GUIStyle _weedyIndexHeadingStyle, _weedyIndexEntryStyle;

        // Reimagined addition: with the level 3 house (CurrentHomeRank 2) Weedy hands Koh one random
        // fruit the first time they talk after each tower run. EnterTower clears the key.
        internal const string WeedyFruitGivenKey = "home.weedy_fruit_given";
        private static readonly int[] WeedyFruitIds = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };

        private bool WeedyFruitGift(NPCController npc)
        {
            if (CurrentHomeRank < 2 || TownSaveVariables.GetBool(WeedyFruitGivenKey)) return false;
            if (_townInventory.TotalItems + FamiliarInventoryCount >= Inventory.SlotCapacity)
                return StoryTalk(npc, "Yup! I found a fruit for you, but your hands are full! Make some room, okay?",
                    "Isso! Achei uma fruta pra você, mas não cabe mais nada! Libera um espaço, tá?", WeedyPortrait);
            int id = WeedyFruitIds[UnityEngine.Random.Range(0, WeedyFruitIds.Length)];
            var fruit = ItemSystem.CreateFloorItem((byte)id, ItemSystem.Kind.Fruit, (sbyte)(id <= 2 ? 40 : 0));
            _townInventory.AddDungeonItem(fruit);
            TownSaveVariables.SetBool(WeedyFruitGivenKey, true);
            PersistTownProgress();
            var entry = _townInventory.DungeonItems[_townInventory.DungeonItems.Count - 1];
            string name = InventoryItemName(entry);
            return StoryTalk(npc, "Yup! Yup! I picked this in the garden. It’s for you, {name}!",
                "Isso! Isso! Colhi isso no jardim. É pra você, {name}!", WeedyPortrait,
                () => StoryTalk(npc, $"(Received {name}!)", $"(Você recebeu {name}!)", WeedyPortrait,
                    () => WeedyBookOffer(npc)));
        }

        // TOWN.BIN 0x3E677C–0x3E6852.
        private bool WeedyStory(NPCController npc) => WeedyFruitGift(npc) || WeedyBookOffer(npc);

        private bool WeedyBookOffer(NPCController npc)
        {
            return StoryAsk(npc, "Do you want to read my Monster Book?", "Quer ler meu Livro dos Monstros?",
                WeedyBookOfferPortrait,
                (T("Sure. Give me that cute book.", "Claro. Me empresta esse livrinho fofo."), OpenWeedyBook),
                (T("I’m too busy for that. Sorry.", "Agora não dá. Foi mal."), null));
        }

        private void WeedyHomeReply(string english, string portuguese, Action next = null, bool leaveAfterReply = true)
        {
            if (_weedyWakeUpCompanion && _wakeUpVisitor)
            {
                StartCoroutine(leaveAfterReply
                    ? WeedyWakeUpReply(english, portuguese, next)
                    : PlayWeedyWakeUpReply(english, portuguese, next, leaveAfterReply: false));
                return;
            }
            var weedy = FindStoryActor("weedy");
            if (!weedy || !weedy.gameObject.activeInHierarchy)
            {
                // Replies also occur during other visitors' scenes. Never drop a line
                // (or its continuation) because the resident is absent from that room.
                if (!_weedyDialogueSpeaker)
                {
                    var root = new GameObject("Weedy dialogue speaker");
                    root.transform.SetParent(transform, false);
                    var stats = root.AddComponent<CharacterStats>();
                    stats.characterId = "weedy";
                    stats.displayName = "Weedy";
                    _weedyDialogueSpeaker = root.AddComponent<NPCController>();
                    _weedyDialogueSpeaker.npcId = "weedy";
                    _generated.Add(root);
                }
                weedy = _weedyDialogueSpeaker;
            }
            StoryTalk(weedy, english, portuguese, WeedyPortrait, next);
        }

        // TOWN.BIN 0x41C47A–0x41C4E3: every word sits on its own line of the same window ("Get up!" / "Yup!" /
        // "Up!" / "Pp!" / "p!" / "!"), each one preceded by Weedy's motion 0x1D (the arms-up hop, bank action_04)
        // and a wait; then a new page with the name token: "{name}! Yup!".
        private const string NL = "\n";
        private void WeedyWakeUpStory(NPCController npc)
        {
            StartCoroutine(WeedyWakeUpHops(npc, 6));
            StoryTalk(npc, "Get up!\nYup!\nUp!\nPp!\np!\n!", "Levanta!\nIsso!\nVanta!\nTa!\na!\n!", WeedyPortrait,
                () => StoryTalk(npc, "{name}! Yup!", "{name}! Isso!", WeedyPortrait));
        }

        private System.Collections.IEnumerator WeedyWakeUpHops(NPCController npc, int hops)
        {
            if (!npc) yield break;
            var view = npc.GetComponent<RetailTownResidentSpriteView>();
            Vector3 ground = npc.transform.position;
            for (int hop = 0; hop < hops && npc; hop++)
            {
                if (view) view.PlayClip("action_04");
                const float air = 0.3f;
                for (float t = 0f; t < air && npc; t += Time.unscaledDeltaTime)
                {
                    npc.transform.position = ground + Vector3.up * (0.28f * Mathf.Sin(t / air * Mathf.PI));
                    yield return null;
                }
                if (npc) npc.transform.position = ground;
                yield return new WaitForSecondsRealtime(0.12f);
            }
            if (view) view.ResumeLocomotion();
        }

        private int WeedyBookBlinkFrame()
        {
            int elapsed = Mathf.FloorToInt((Time.unscaledTime - _storyPortraitStarted) * 60f);
            return StoryPortraitFrame(WeedyBookBlinkDurations, elapsed);
        }

        private Texture2D WeedyBookDialoguePortrait()
        {
            int frame = WeedyBookBlinkFrame();
            if (AssetMode.IsReimagined) return StreamPortraitFrame(WeedyBookOfferPortrait, frame == 3 ? 1 : frame);
            var open = StreamPortrait(WeedyBookOfferPortrait);
            var closed = StreamPortrait(WeedyBookEyesClosed);
            // The existing HD closed-eye artwork matches retail frame 2.
            return frame == 2
                ? closed ?? open ?? StreamPortrait(WeedyBookEyesClosedRetail)
                : open;
        }

        private void DrawWeedyBookBlink(Texture2D portrait, Rect box)
        {
            if (AssetMode.IsReimagined || _storyPortraitPath != WeedyBookOfferPortrait ||
                Event.current.type != EventType.Repaint) return;
            var halfClosed = StreamPortrait(WeedyBookEyesHalfClosed);
            if (!portrait || !halfClosed || WeedyBookBlinkFrame() is not (1 or 3)) return;

            // Frames 1 and 3 share the same half-blink. Draw only the eye area from
            // the supplemental frame to retain the existing portrait's silhouette and alpha.
            DrawDialoguePortraitPatch(portrait, halfClosed, box, Rect.MinMaxRect(520f / 1024f, 560f / 1536f,
                880f / 1024f, 699f / 1536f));
        }

        private bool WreathSequence(NPCController npc, Action done, params (string English, string Portuguese)[] pages)
        {
            bool ShowPage(int index)
            {
                var (english, portuguese) = pages[index];
                Action next = index + 1 < pages.Length ? () => { ShowPage(index + 1); } : done;
                return StoryTalk(npc, english, portuguese, WreathPortrait, next);
            }
            return ShowPage(0);
        }

        private const int WreathIsaacMetFlag = 5214; // Ftt_fkoya_isaku_scene00 (Koh met Isaac)
        private const int WreathIsaacToldFlag = 158;  // Wreath's first Isaac talk

        private bool WreathStory(NPCController npc)
        {
            var reputation = TownReputation.Read();
            int entry = TownSaveVariables.GetInt(TownReputation.WakeEntryKey);
            var context = new TownHomeDialogueSelector.Context
            {
                Gold = _gold,
                Progress = reputation.HighestFloor,
                HouseQuery = CurrentHomeRank,
                EventState = entry != 0 ? 2 : 0,
                SelectionMode = entry != 0 ? 2 : 0,
                DispatchState = entry != 0 ? 1 : 0,
                SelectedEntry = entry,
                EnabledRecords = TownRetailStoryEventSelector.CountHomeHelpers(reputation),
                FamiliarA = _familiarActor.Species,
                FamiliarB = _bagFamiliars.Count > 0 ? _bagFamiliars[0].Species : 0
            };
            bool HasFlag(int flag) => flag switch
            {
                WreathFruitGivenFlag => !TownSaveVariables.GetBool(WreathFruitAvailable),
                FirstHouseGoodsPurchaseFlag => reputation.IsFlagSet(flag) ||
                    Array.Exists(GeneralStock, item => GeneralStoreOwned(item.Id) > 0),
                PoolRequestAcceptedFlag => reputation.IsFlagSet(flag) || TownSaveVariables.GetBool(PoolRequestSeen),
                PoolInvitationFinishedFlag => reputation.IsFlagSet(flag) || PoolRestored,
                // Owner: Wreath mentions Isaac only once. The original repeats the reminder (0x800172A3)
                // every new day until Koh meets Isaac (flag 5214); once her first Isaac talk set flag 158,
                // treat him as already met here so the selector moves on to her other topics.
                WreathIsaacMetFlag => reputation.IsFlagSet(flag) || reputation.IsFlagSet(WreathIsaacToldFlag),
                _ => reputation.IsFlagSet(flag)
            };
            uint address = TownHomeDialogueSelector.Select(context, HasFlag, reputation.ApplyOneTimeFlagOperation);
            TownSaveVariables.SetString("dialogue.wreath.retail_text_address", address.ToString("X8"));
            TownSaveVariables.Save();

            // TOWN.BIN 0x3E5000, loaded at 0x80016000. Each pair is a
            // message page, and the selected address owns its own ending.
            void OfferDeparture()
            {
                if (TownSaveVariables.GetBool(WreathFruitAvailable)) WreathDepartureChoice(npc);
            }
            switch (address)
            {
                case 0x8001602A or 0x80016359 when PendingWreathHomecoming:
                    return WreathHomecomingConversation(npc);
                case 0x80016359: return WreathServices(npc, WreathServicePrompt.Depart);
                case 0x800164CC:
                    return StoryAsk(npc, "What? You're buying something for the house?",
                        "O quê? Vai comprar alguma coisa pra casa?", WreathPortrait,
                        (T("Yes I am.", "Sim."), () => WreathSequence(npc, OfferDeparture,
                            ("You've made my day.", "Que alegria ouvir isso!"),
                            ("Well, let's see.", "Bem, vamos ver."),
                            ("Why don't you go out to the town and browse through the stores to see what you can get.",
                                "Que tal dar uma volta pela cidade e olhar nas lojas para ver o que você encontra?"),
                            ("It would be great if you could get something that everyone could use, like a TV or refrigerator, but within a price range you're comfortable with.",
                                "Seria ótimo comprar alguma coisa pra todo mundo usar, como uma TV ou uma geladeira. Mas só se couber no seu bolso."))),
                        (T("I'm buying it for my own use.", "Vou comprar algo para mim."), () => WreathSequence(npc, OfferDeparture,
                            ("Is that so.\nHmm...", "É mesmo.\nHmm..."),
                            ("You've become so cold hearted. Oh, Guy.", "Você anda tão insensível... Ah, Guy."),
                            ("What did I do wrong in bringing up this child? Whew!",
                                "Onde foi que eu errei na criação desse menino? Ai, ai!"))));
                case 0x8001688A:
                    return WreathSequence(npc, OfferDeparture,
                        ("Good morning. {name}.", "Bom dia, {name}."),
                        ("Until now, every time you went on an adventure, you have had to sell all items you could not take with you, right?",
                            "Até agora, toda vez que saía pra se aventurar, você tinha que vender os itens que não podia levar, não é?"),
                        ("Well if you had a carpenter expand your house so that it had a larger storage space, you could store your items there.",
                            "Se pedisse ao carpinteiro para ampliar a casa e fazer um depósito maior, você poderia guardar seus itens lá."),
                        ("Every storage room you add, the more items you would be able to store.",
                            "Quanto mais depósitos tiver, mais itens vai poder guardar."),
                        ("Also, think of all that extra space you would have for everyone to relax!",
                            "Além disso, imagine todo o espaço a mais para todo mundo descansar!"),
                        ("Well, what do you think?", "Então, o que acha?"));
                case 0x80016BCF:
                case 0x80016C24:
                case 0x80016C77:
                case 0x80016CCE:
                case 0x80016D77:
                    var page = address switch
                    {
                        0x80016BCF => ("Nico is a tremendous help to the house.", "A Nico ajuda muito aqui em casa."),
                        0x80016C24 => ("Fur is a tremendous help to the house.", "A Fur ajuda muito aqui em casa."),
                        0x80016C77 => ("Selfi is a tremendous help to the house.", "A Selfi ajuda muito aqui em casa."),
                        0x80016CCE => ("Mia is a tremendous help to the house.", "A Mia ajuda muito aqui em casa."),
                        _ => ("Come on, {name}.\nAll these girlfriends, I've got to keep a closer eye on you.",
                            "Ora, {name}.\nCom tantas namoradas, vou ter que ficar de olho em você.")
                    };
                    return WreathSequence(npc, () =>
                    {
                        TownSaveVariables.SetInt(TownReputation.WakeEntryKey, 0);
                        TownSaveVariables.Save();
                        WreathDepartureChoice(npc, afterHelper: true);
                    }, page);
                case 0x80016E0C:
                    return WreathSequence(npc, OfferDeparture,
                        ("{name}.", "{name}."),
                        ("Thanks to you, {name}, the house has become a much more comfortable place to live in.",
                            "Graças a você, {name}, nossa casa ficou muito mais confortável."),
                        ("Once again, thank you very much.", "Mais uma vez, muito obrigada."),
                        ("It might be good to spend the money you've saved on the town.",
                            "Que tal usar o dinheiro que você juntou pra ajudar a cidade?"),
                        ("Why not talk to the bishop about it?", "Por que não conversa com o bispo sobre isso?"),
                        ("As I recall, the bishop is a very kind person, always looking out for other people.",
                            "Pelo que me lembro, o bispo tem um coração enorme. Está sempre cuidando dos outros."),
                        ("As a result, he hasn't done a thing about the temple...",
                            "Mas acaba deixando o próprio templo de lado..."),
                        ("It might be a good thing to make the temple look more impressive.",
                            "O templo podia ficar mais bonito."));
                case 0x80017152:
                    return WreathSequence(npc, OfferDeparture,
                        ("By the way, Mr. Issac, who lives in front of the pond, just dropped by.",
                            "Aliás, o Sr. Isaac, que mora em frente ao lago, acabou de passar por aqui."),
                        ("He seemed to be somewhat troubled.", "Ele parecia um pouco preocupado."),
                        ("{name}, could you not talk to him and find out what's on his mind?",
                            "{name}, será que você pode falar com ele e ver o que está acontecendo?"));
                case 0x800172A3:
                    return WreathSequence(npc, OfferDeparture,
                        ("Could you not talk to Mr. Issac to see what's on his mind?",
                            "Será que você pode falar com o Sr. Isaac e ver o que está preocupando ele?"),
                        ("Mr. Issac lives by the fields where there is a windmill, south of the city.",
                            "O Sr. Isaac mora perto dos campos onde fica o moinho, ao sul da cidade."),
                        ("Do you know where it is?", "Você sabe onde fica?"));
                case 0x800173E4:
                    return WreathSequence(npc, OfferDeparture,
                        ("Oh, I've got something to tell you.", "Ah, tenho uma coisa pra te contar."),
                        ("You know Wotta who manages the Woogie Woogie Pool?",
                            "Você conhece o Wotta, que cuida da piscina Woogie Woogie?"),
                        ("Well, he was telling me that he needed to talk to you.", "Ele me disse que precisava falar com você."));
                case 0x80017501:
                    return WreathSequence(npc, OfferDeparture,
                        ("Have you been to the Woogie Woogie Pool?", "Você já foi à piscina Woogie Woogie?"),
                        ("Wotta was looking for you.", "O Wotta estava procurando por você."));
                default: return WreathDepartureChoice(npc);
            }
        }

        private static bool PendingWreathHomecoming =>
            TownSaveVariables.GetInt(WreathHomecomingKey) == (int)WreathHomecoming.Pending;

        private static void ScheduleWreathHomecoming()
        {
            if (TownSaveVariables.GetInt(WreathHomecomingKey) == (int)WreathHomecoming.Unscheduled)
                TownSaveVariables.SetInt(WreathHomecomingKey, (int)WreathHomecoming.Pending);
        }

        // TOWN.BIN 0x42884D–0x428E08. Koh can ask about selling items or simply greet Wreath.
        private bool WreathHomecomingConversation(NPCController npc)
        {
            void Finish()
            {
                TownSaveVariables.SetInt(WreathHomecomingKey, (int)WreathHomecoming.Seen);
                PersistTownProgress();
                if (TownSaveVariables.GetBool(WreathFruitAvailable)) WreathDepartureChoice(npc);
            }

            void ExplainSafe()
            {
                int capacity = HomeStorageCapacity;
                if (capacity > 10)
                {
                    string thanks = capacity == 60
                        ? "Thanks to you, {name}, the house is a lot bigger,"
                        : "Thanks to you, {name}, the house has a lot more space,";
                    WreathSequence(npc, Finish,
                        ($"{thanks} and now you can leave up to {capacity} items in our home safe.",
                            $"Graças a você, {{name}}, a casa tem muito mais espaço. Agora pode guardar até {capacity} itens no nosso cofre."),
                        ("If there are items you want to keep aside, leave them with me, and I’ll keep them in the safe.",
                            "Se quiser guardar algum item, deixe comigo que eu ponho no cofre."));
                    return;
                }
                WreathSequence(npc, Finish,
                    ("If you’re not taking items to the tower, you can always leave them with me.",
                        "Se não for levar algum item à torre, pode deixar comigo."),
                    ("I’ll keep them in the safe. You can leave up to 10 items in our home safe.",
                        "Vou guardar tudo no cofre. Você pode deixar até 10 itens nele."));
            }

            return StoryAsk(npc, "Oh hi, {name}.", "Ah, oi, {name}.", WreathPortrait,
                (T("I’m home.", "Cheguei."), () => StoryTalk(npc, "You must be tired, get some sleep.",
                    "Você deve estar cansado. Vai dormir um pouco.", WreathPortrait, ExplainSafe)),
                (T("I’m selling some items.", "Vou vender alguns itens."), () => WreathSequence(npc, ExplainSafe,
                    ("Of course, because you can only take up to five items and familiars with you when entering the tower.",
                        "É claro. Ao entrar na torre, você só pode levar cinco itens e familiares no total."),
                    ("Go to the general store and sell everything you don’t need.",
                        "Vá à loja de variedades e venda tudo de que não precisa."),
                    ("You must be tired, get some sleep.", "Você deve estar cansado. Vai dormir um pouco."))));
        }

        private void WreathWakeUpStory(NPCController npc, bool survived)
        {
            if (!survived)
            {
                // TOWN.BIN 0x41C137–0x41C402.
                // The defeat visitor owns this wake-up; do not append Weedy's separate morning event.
                WreathSequence(npc, null,
                    ("Oh, you’re up. You don’t need to feel you should get up yet.",
                        "Ah, você acordou. Não precisa se levantar ainda."),
                    ("It seems that you’re pushing yourself awfully lately. But you never tell me anything unless you really wanted to, isn’t that right?",
                        "Você anda se esforçando demais. Mas só me conta as coisas quando quer, não é?"),
                    ("That’s fine, you’re a grown man now.", "Tudo bem, você já é adulto."),
                    ("But at the same time, don’t do anything to bring tears to those who care about you. You need to take better care of yourself.",
                        "Só não faça quem se importa com você chorar. Você precisa se cuidar melhor."),
                    ("Tell me if you plan to go somewhere.", "Avise se estiver pensando em sair."));
                return;
            }
            if (TownRetailScriptFlags.CreatePersistent().IsFlagSet(WreathBeldoVisionSeenFlag) &&
                !TownSaveVariables.GetBool(BeldoClearedKey))
            {
                // TOWN.BIN 0x41B085–0x41B14D.
                WreathSequence(npc, null,
                    ("Well, you’re up!", "Ah, você acordou!"),
                    ("Aren’t you working yourself too hard recently? You can take it easier, you know.",
                        "Você não anda se esforçando demais? Pode ir com mais calma, sabia?"),
                    ("Tell me if you plan to go somewhere.", "Avise se estiver pensando em sair."));
                return;
            }
            if (TownSaveVariables.GetBool(BeldoClearedKey))
            {
                // TOWN.BIN 0x415871–0x415A44.
                WreathSequence(npc, () => GiveWreathFruit(npc, () => WeedyHomeReply("It’s always the same.", "É sempre a mesma coisa.")),
                    ("You’re up! You don’t need to be up so early.", "Você acordou! Não precisa levantar tão cedo."),
                    ("What? Are you going to the tower?", "O quê? Já vai à torre?"),
                    ("You can’t get your mind away from the tower, can you?", "Você não consegue parar de pensar na torre, né?"),
                    ("You seem like you’ve grown up...", "Parece que você cresceu..."),
                    ("Yet on the other hand you’re still like a kid.", "Mas às vezes ainda parece uma criança."),
                    ("Here you are.", "Aqui está."),
                    ("Go do you’re best!", "Vá lá e dê o seu melhor!"));
                return;
            }

            // TOWN.BIN 0x3E658F–0x3E6732.
            WreathSequence(npc, () => GiveWreathFruit(npc),
                ("You’re up! You don’t need to be up so early.", "Você acordou! Não precisa levantar tão cedo."),
                ("What? Are you going to the tower?", "O quê? Já vai à torre?"),
                ("You can’t get your mind away from the tower, can you?", "Você não consegue parar de pensar na torre, né?"),
                ("You seem like you’ve grown up, yet on the other hand you’re still like a kid.",
                    "Você cresceu tanto, mas às vezes ainda parece uma criança."),
                ("Here you are. Go do you’re best!", "Aqui está. Vá lá e dê o seu melhor!"));
        }

        private bool WreathDepartureChoice(NPCController npc, bool afterHelper = false) =>
            StoryAsk(npc, afterHelper ? "What is it?  Are you going to the Tower?" : "Are you heading out for the tower already?",
                afterHelper ? "O que foi? Você vai à Torre?" : "Já está indo para a torre?", WreathPortrait,
                (T("I'm off to the tower.", "Vou para a torre."), () => WreathOfferFruit(npc)),
                (T("I've got a favor to ask.", "Quero pedir um favor."), () => WreathServices(npc, WreathServicePrompt.Favor)),
                (T("I'm not leaving yet.", "Ainda não vou sair."), () =>
                    StoryTalk(npc, "Tell me when you're ready to leave.", "Avise quando estiver pronto para sair.", WreathPortrait)));

        private bool HasRoomForWreathFruit =>
            _townInventory.TotalItems + FamiliarInventoryCount < Inventory.SlotCapacity;

        private void WreathOfferFruit(NPCController npc)
        {
            if (!TownSaveVariables.GetBool(WreathFruitAvailable)) { WreathFarewell(npc); return; }
            if (!HasRoomForWreathFruit)
            {
                GiveWreathFruit(npc);
                return;
            }
            StoryTalk(npc, "Then take this with you.", "Então leva isso com você.", WreathPortrait,
                () => GiveWreathFruit(npc));
        }

        private void GiveWreathFruit(NPCController npc, Action done = null)
        {
            if (!TownSaveVariables.GetBool(WreathFruitAvailable)) { done?.Invoke(); return; }
            if (!HasRoomForWreathFruit)
            {
                StoryTalk(npc, "Your bag is full. Come back when you have room for the fruit.",
                    "Sua sacola está cheia. Volte quando tiver espaço pra fruta.", WreathPortrait, done);
                return;
            }
            _townInventory.AddDungeonItem(ItemSystem.CreateFloorItem(ItemSystem.Id.PitaFruit, ItemSystem.Kind.Fruit, 40));
            TownSaveVariables.SetBool(WreathFruitAvailable, false);
            TownRetailScriptFlags.CreatePersistent().SetBit(WreathFruitGivenFlag);
            PersistTownProgress();
            StoryTalk(npc, "(A Pita Fruit is received!)", "(Você recebeu uma Fruta Pita!)", WreathPortrait, done);
        }

        private void WreathFarewell(NPCController npc) => StoryTalk(npc, "Take care.", "Tome cuidado.", WreathPortrait);

        private enum WreathServicePrompt { Favor, Depart, Repeat }

        private bool WreathServices(NPCController npc, WreathServicePrompt prompt)
        {
            bool repeat = prompt == WreathServicePrompt.Repeat;
            string cancel = prompt switch
            {
                WreathServicePrompt.Repeat => T("No, there's nothing more.", "Não, era só isso."),
                WreathServicePrompt.Depart => T("I'm off.", "Já vou."),
                _ => T("No, it's nothing.", "Não, não é nada.")
            };
            return StoryAsk(npc, repeat ? "Is there anything else?" : "What is it?",
                repeat ? "Mais alguma coisa?" : "O que foi?", WreathPortrait,
                (T("Open the safe for me.", "Abra o cofre para mim."), () =>
                    WreathSequence(npc, () =>
                    {
                        _wreathServiceSpeaker = npc;
                        OpenHomeStorage(fromWreath: true);
                    },
                    ("Oh, you're going to transfer items in and out of it, right?", "Ah, vai guardar ou retirar uns itens, né?"))),
                (T("Sell Items", "Vender Itens"), () =>
                {
                    _wreathServiceSpeaker = npc;
                    _wreathItemSale = true;
                    SetBarryShopPage(BarryShopPage.Sell);
                }),
                (T("SAVE DATA", "Salvar jogo"), () =>
                {
                    _wreathServiceSpeaker = npc;
                    OpenSaveSlots(false);
                }),
                (cancel, () =>
                {
                    if (prompt == WreathServicePrompt.Depart) WreathFarewell(npc);
                    else StoryTalk(npc, "Is that so.", "Ah, entendi.", WreathPortrait);
                }));
        }

        private void ReturnToWreathServices()
        {
            var speaker = _wreathServiceSpeaker;
            _wreathServiceSpeaker = null;
            if (speaker && HouseIndex >= 0) WreathServices(speaker, WreathServicePrompt.Repeat);
        }

        private void ResetWeedyBook()
        {
            _weedyReading = false;
        }

        private bool HandleWeedyBookInput()
        {
            if (!_weedyReading) return false;
            if (_cancel?.WasPressedThisFrame() == true)
            {
                PlayRetailSound(RetailSfx.Cancel);
                if (_weedyBookIndexOpen) ResetWeedyBook();
                else _weedyBookIndexOpen = true;
            }
            else if (_weedyBookIndexOpen)
            {
                if (_interact?.WasPressedThisFrame() == true) OpenWeedyBookEntry(_weedyPage);
                else if (MenuDirectionPressed(1)) MoveWeedyIndexCursor(0, -1);
                else if (MenuDirectionPressed(2)) MoveWeedyIndexCursor(0, 1);
                else if (MenuDirectionPressed(3)) MoveWeedyIndexCursor(-1, 0);
                else if (MenuDirectionPressed(4)) MoveWeedyIndexCursor(1, 0);
            }
            else if (MenuDirectionPressed(3)) TurnWeedyPage(-1);
            else if (MenuDirectionPressed(4)) TurnWeedyPage(1);
            return true;
        }

        private void OpenWeedyBook()
        {
            if (!LoadWeedyBook())
            { _message = T("Weedy's book is unavailable.", "O livro da Weedy está indisponível."); return; }
            Array.Fill(_weedyPageByNumber, -1);
            for (int index = 0; index < _weedyBook.pages.Length; index++)
            {
                int number = _weedyBook.pages[index].number;
                if (number > 0 && number < _weedyPageByNumber.Length)
                    _weedyPageByNumber[number] = index;
            }
            _weedyReading = true;
            _weedyBookIndexOpen = true;
            PlayMapPaperSound(opening: true);
            SelectWeedyPage(Array.FindIndex(_weedyBook.pages, page => page.number is >= 1 and <= 50));
        }

        private void SelectWeedyPage(int index)
        {
            _weedyPage = Mathf.Clamp(index, 0, _weedyBook.pages.Length - 1);
            _weedyDescriptionScroll = Vector2.zero;
        }

        private void TurnWeedyPage(int direction)
        {
            int previous = _weedyPage;
            // Pages of monsters not met yet are skipped.
            for (int page = previous + direction; page >= 0 && page < _weedyBook.pages.Length; page += direction)
                if (IsBookPageSeen(page)) { SelectWeedyPage(page); break; }
            if (_weedyPage != previous)
            {
                if (AssetMode.IsReimagined) PlayMapPaperSound(opening: direction >= 0);
                else PlayRetailSound(RetailSfx.Cursor);
            }
        }

        private void OpenWeedyBookEntry(int pageIndex)
        {
            if (!IsBookPageSeen(pageIndex)) return; // like the original: nothing happens
            SelectWeedyPage(pageIndex);
            _weedyBookIndexOpen = false;
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void MoveWeedyIndexCursor(int horizontal, int vertical)
        {
            int index = WeedyIndexNeighbour(horizontal, vertical);
            if (index < 0) return;
            SelectWeedyPage(index);
            PlayRetailSound(RetailSfx.Cursor);
        }

        private string WeedyBookEntryName(MonsterBookPage page) => page.number switch
        {
            9 => "Balloon",
            49 => "HiKewne",
            50 => "LazyFrog",
            _ => T(page.name, page.namePtBr)
        };

        private string WeedyIndexEntryLabel(MonsterBookPage page)
        {
            // Only the page number and the monster name (the evolution page number in
            // parentheses after Dragon, Ifrit, Grineut... was removed on request).
            return $"{page.number:00} {(SeenBookPages().Contains(page.number) ? WeedyBookEntryName(page) : "???")}";
        }

        private void DrawWeedyBookIndex(Rect panel, string title, string back)
        {
            _weedyIndexHeadingStyle ??= new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleCenter };
            _weedyIndexEntryStyle ??= new GUIStyle(_bodyStyle) { fontSize = MinTextSize, alignment = TextAnchor.MiddleLeft };
            DrawInventoryText(new Rect(panel.x + 12f, panel.y + 10f, panel.width - 24f, 26f),
                title, _weedyIndexHeadingStyle);
            DrawWeedyIndexSheet(panel);
            var closeDoor = new Rect(panel.center.x - 32f, panel.yMax - 37f, 64f, 27f);
            bool close = DrawInventoryButton(closeDoor, string.Empty); // the shops' animated door, no text
            DrawDoorIcon(closeDoor);
            if (close)
            {
                PlayRetailSound(RetailSfx.Cancel);
                ResetWeedyBook();
            }
        }

        private void DrawWeedyIndexEntry(Rect rect, int number)
        {
            int index = _weedyPageByNumber[number];
            if (index < 0) return;
            bool seen = IsBookPageSeen(index);
            var prevColor = GUI.color;
            if (!seen) GUI.color = prevColor * new Color(1f, 1f, 1f, 0.48f);
            bool clicked = DrawInventoryButton(rect, WeedyIndexEntryLabel(_weedyBook.pages[index]),
                index == _weedyPage, _weedyIndexEntryStyle);
            GUI.color = prevColor;
            if (clicked) OpenWeedyBookEntry(index);
        }

        private bool HasWeedyPageInDirection(int direction)
        {
            for (int p = _weedyPage + direction; p >= 0 && p < _weedyBook.pages.Length; p += direction)
                if (IsBookPageSeen(p)) return true;
            return false;
        }

        private GUIStyle _weedyCounterStyle;

        private void DrawWeedyBook(float width, float height)
        {
            if (!_weedyReading) return;
            string title = T("Weedy's Monster Book", "Livro dos monstros da Weedy");
            string back = BindingLabel(_cancel, "Q");
            if (_weedyBookIndexOpen)
            {
                float indexWidth = Mathf.Min(836f, width - 20f), indexHeight = Mathf.Min(440f, height - 20f);
                var panel = new Rect((width - indexWidth) * 0.5f, (height - indexHeight) * 0.5f, indexWidth, indexHeight);
                DrawHudPanel(panel);
                DrawWeedyBookIndex(panel, title, back);
                return;
            }
            var page = _weedyBook.pages[_weedyPage];
            var portrait = StreamPortrait("Book/" + page.portrait);
            var detail = WeedyPageRect(width, height);
            DrawHudPanel(detail);
            // Title and page counter in separate boxes (one long string had to shrink to the edge).
            _weedyCounterStyle ??= new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleRight };
            DrawInventoryText(new Rect(detail.x + 24f, detail.y + 17f, detail.width - 160f, 26f), title, _bodyStyle);
            DrawInventoryText(new Rect(detail.xMax - 116f, detail.y + 17f, 92f, 26f),
                $"{page.number:00} / {_weedyBook.pages.Length}", _weedyCounterStyle);
            if (Event.current.type == EventType.Repaint)
                DrawHudFill(new Rect(detail.x + 24f, detail.y + 46f, detail.width - 48f, 1f), new Color(0.38f, 0.78f, 1f, 0.48f));
            var portraitRect = new Rect(detail.x + 28f, detail.y + 56f, WeedyPictureSize, WeedyPictureSize);
            if (portrait)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    DrawHudFill(portraitRect, new Color(0.05f, 0.10f, 0.20f, 0.55f));
                    GUI.DrawTexture(portraitRect, portrait, ScaleMode.ScaleToFit);
                    DrawHudBorder(portraitRect, new Color(0.38f, 0.78f, 1f, 0.65f), 1f);
                }
            }
            DrawInventoryText(new Rect(detail.x + 290f, detail.y + 56f, detail.width - 316f, 28f), WeedyBookEntryName(page), _bodyStyle);
            // Line by line without a GUI scroll view (its clip kept the description blurry). Same
            // font size as before (skin label), no padding between lines.
            _weedyDescriptionStyle ??= new GUIStyle(GUI.skin.label)
                { wordWrap = false, alignment = TextAnchor.UpperLeft, padding = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Clip,
                  font = _bodyStyle.font, fontSize = MinTextSize }; // the size it is drawn with, or each line shrinks on its own
            var viewport = new Rect(detail.x + 290f, detail.y + 92f, detail.width - 316f, 268f);
            _weedyDescriptionScroll.y = DrawScrollingParagraph("weedy", viewport, T(page.description, page.descriptionPtBr),
                _weedyDescriptionStyle, _weedyDescriptionScroll.y);
            DrawWeedyGenusPortraits(page, detail);
            float buttonsY = detail.yMax - 47f;
            float footW = Mathf.Min(160f, (detail.width - 76f) / 3f);
            bool prevEnabled = GUI.enabled;
            var prevColor = GUI.color;
            bool hasPrev = HasWeedyPageInDirection(-1), hasNext = HasWeedyPageInDirection(1);
            GUI.enabled = prevEnabled && hasPrev;
            if (!GUI.enabled) GUI.color = prevColor * new Color(1f, 1f, 1f, 0.48f);
            if (DrawInventoryButton(new Rect(detail.x + 28f, buttonsY, footW, 32f), T("Previous", "Anterior")))
                TurnWeedyPage(-1);
            GUI.enabled = prevEnabled;
            GUI.color = prevColor;
            if (DrawInventoryFittedButton(new Rect(detail.center.x - footW * 0.5f, buttonsY, footW, 32f), T("Index", "Índice") + $" [{back}]"))
            {
                PlayRetailSound(RetailSfx.Cancel);
                _weedyBookIndexOpen = true;
            }
            GUI.enabled = prevEnabled && hasNext;
            if (!GUI.enabled) GUI.color = prevColor * new Color(1f, 1f, 1f, 0.48f);
            if (DrawInventoryButton(new Rect(detail.xMax - 28f - footW, buttonsY, footW, 32f), T("Next", "Próxima")))
                TurnWeedyPage(1);
            GUI.enabled = prevEnabled;
            GUI.color = prevColor;
        }
    }
}
