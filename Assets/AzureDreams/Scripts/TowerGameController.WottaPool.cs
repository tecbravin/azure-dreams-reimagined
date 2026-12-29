using System;
using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Wotta's original Water Medal request (TOWN.BIN 0x537B77–0x5390CF), what happens if Koh sells the medal
    /// instead (0x533017, flag 4600) and his greeting when Koh brings a girl (0x537929 / 0x537A17).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int WaterMedalSoldFlag = 4600; // F_sell_mizu_medaru
        private const int SoldMedalPoolPrice = 1000;
        private const int RegularPoolPrice = 10; // TOWN.BIN 0x533395
        private const string SoldMedalScoldedKey = "pool.sold_medal_scolded";

        private static bool WaterMedalSold => TownRetailScriptFlags.CreatePersistent().IsFlagSet(WaterMedalSoldFlag);

        // Wotta buys the medal back, so the pool opens, but Koh loses the free pass.
        private void OnTownItemSold(byte kind, byte subtype)
        {
            if (kind != QuestItemKind || subtype != WaterMedalId || PoolRestored) return;
            var flags = TownRetailScriptFlags.CreatePersistent();
            flags.SetBit(WaterMedalSoldFlag);
            flags.SetBit(PoolQuestCompleteFlag);
            flags.SetBit(PoolOpenFlag);
            if (StoryStage("hal") >= HalWaterMedalSearch && StoryStage("hal") < HalPoolRestored)
                AdvanceTownStory("hal", HalPoolRestored);
        }

        private IEnumerator EnterPoolFromTown(Vector3 outside)
        {
            yield return LoadInterior(PoolRestored ? PoolOpenRoom : PoolClosedRoom, outside, spawnAboveExitMarker: true);
            if (!InRestoredPool) yield break;
            // With a girl he lets them in for free (WottaGreetsDate).
            if (MiaStage() == MiaPoolDate || TownSaveVariables.GetInt(VivianPoolDateKey) == 1) yield break;
            bool sold = WaterMedalSold;
            bool hasFreePass = !sold && TownRetailScriptFlags.CreatePersistent().IsFlagSet(PoolQuestCompleteFlag);
            if (hasFreePass) yield break;
            var wotta = FindStoryActor("wookie");
            if (!wotta) yield break;
            var room = _interior;
            bool paid = false;
            if (sold)
            {
                void AskSold() => StoryAsk(wotta, $"Oh, it’s you {{name}}.\nAdmission to the pool is {SoldMedalPoolPrice} G.",
                    $"Ah, é você, {{name}}.\nA entrada da piscina custa {SoldMedalPoolPrice} G.",
                    (T("I’m going to the pool", "Vou entrar"), () =>
                    {
                        if (_gold < SoldMedalPoolPrice)
                        {
                            StoryTalk(wotta, "If you haven’t got the money, get out of here.", "Se não tem dinheiro, dê o fora daqui.");
                            return;
                        }
                        _gold -= SoldMedalPoolPrice;
                        paid = true;
                        PersistTownProgress();
                        StoryTalk(wotta, $"Enjoy.\n(Paid {SoldMedalPoolPrice} G.)", $"Divirta-se.\n(Pagou {SoldMedalPoolPrice} G.)");
                    }),
                    (T("I’m not going in", "Não vou entrar"), () => StoryTalk(wotta, "Then get out of here.", "Então dê o fora daqui.")));
                if (!TownSaveVariables.GetBool(SoldMedalScoldedKey))
                    TownDialogueSequence(wotta, null, () =>
                        {
                            TownSaveVariables.SetBool(SoldMedalScoldedKey, true);
                            AskSold();
                        },
                        ("Hey, {name}!\nYou sold the Water Medal, didn’t you?", "Ei, {name}!\nVocê vendeu o Medalhão da Água, não foi?"),
                        ("It cost me 5000 G to buy it back.", "Paguei 5000 G para comprá-lo de volta."),
                        ("Oh mannnn!\nFrom now on, I’m charging only you 1000 G for admission!",
                            "Ah, caraaamba!\nDe agora em diante, só de você eu cobro 1000 G de entrada!"));
                else AskSold();
            }
            else
            {
                // TOWN.BIN 0x53333E–0x53358E: regular pool admission when open without the lifetime pass.
                TownDialogueSequence(wotta, null, () => StoryAsk(wotta,
                        $"Admission to the pool is {RegularPoolPrice} G.",
                        $"A entrada da piscina custa {RegularPoolPrice} G.",
                        (T("I’m going to the pool", "Vou entrar"), () =>
                        {
                            if (_gold < RegularPoolPrice)
                            {
                                paid = true;
                                TownDialogueSequence(wotta, null, null,
                                    ("Wo, you don’t even have 10 G?\nWell, don’t tell anyone, but I’ll let you in for free.",
                                        "Uau, você não tem nem 10 G?\nBem, não conte a ninguém, mas vou deixar você entrar de graça."),
                                    ("Have lots of fun!", "Divirta-se bastante!"));
                                return;
                            }
                            _gold -= RegularPoolPrice;
                            paid = true;
                            PersistTownProgress();
                            StoryTalk(wotta, $"Have lots of fun!\n(Paid {RegularPoolPrice} G.)",
                                $"Divirta-se bastante!\n(Pagou {RegularPoolPrice} G.)");
                        }),
                        (T("I’m not going in", "Não vou entrar"), () =>
                            StoryTalk(wotta, "Is that so... even though it’s so much fun...\nNext time, then.",
                                "É mesmo... mesmo sendo tão divertido...\nNa próxima, então."))),
                    ("Hey, {name}!\nYou came to have fun at the pool?",
                        "Ei, {name}!\nVeio se divertir na piscina?"));
            }
            while (_storySpeaker && room == _interior) yield return null;
            if (!paid && room && room == _interior) yield return LeaveInterior();
        }

        private void WottaGreetsDate(NPCController wotta, Action next)
        {
            if (!wotta) { next?.Invoke(); return; }
            if (WaterMedalSold)
                TownDialogueSequence(wotta, null, next,
                    ("Wow!  You’ve brought a girl today.", "Uau! Hoje você trouxe uma garota."),
                    ("I would normally charge you, but because you brought her, I’m letting you in for free today.",
                        "Normalmente eu cobraria, mas, como você trouxe ela, hoje a entrada é de graça."),
                    ("Have lots of fun!", "Divirta-se bastante!"));
            else
                TownDialogueSequence(wotta, null, next,
                    ("Wow!  You’ve brought a girl today.", "Uau! Hoje você trouxe uma garota."),
                    ("Way to go, {name}.  Gotta keep a close eye on you.  Enjoy your precious time with her.",
                        "Mandou bem, {name}. Vou ter que ficar de olho em você. Aproveite o tempo com ela."),
                    ("Have lots of fun!", "Divirta-se bastante!"));
        }

        private bool WottaMedalRequest(NPCController npc)
        {
            void Accepted()
            {
                TownSaveVariables.SetBool(PoolRequestSeen, true);
                if (StoryStage("hal") == HalPoolRequest) AdvanceTownStory("hal", HalWaterMedalSearch);
                PersistTownProgress();
                TownDialogueSequence(npc, null, null,
                    ("My friend!  Eternal friend!", "Meu amigo! Amigo eterno!"),
                    ("God, may you bless this person with happiness for the rest of his life!",
                        "Deus, abençoe esta pessoa com felicidade pelo resto da vida!"));
            }
            void Refused() => StoryTalk(npc, "You call yourself a man!?", "E você se diz homem?!");
            const string asked = "pool.medal_request_told";
            if (TownSaveVariables.GetBool(asked)) // 0x53891C
                return TownDialogueSequence(npc, null, () => StoryAsk(npc,
                        "Could you please go to level 25 of the tower to get the Water Medal back?",
                        "Pode ir ao 25º andar da torre e trazer o Medalhão da Água de volta?",
                        (T("Leave it to me!", "Deixa comigo!"), Accepted), (T("No way.", "De jeito nenhum."), Refused)),
                    ("I’m begging you.\nPlease {name}!\nPretty please!", "Eu imploro.\nPor favor, {name}!\nPor favorzinho!"));

            void Offer() => TownDialogueSequence(npc, null, () => StoryAsk(npc, "Think of the swimsuits!", "Pense nos maiôs!",
                    (T("Leave it to me!", "Deixa comigo!"), Accepted), (T("No way.", "De jeito nenhum."), Refused)),
                ("{name}.  Will you go for me?", "{name}. Você vai por mim?"),
                ("Wooow, wait, wait.\nIf you bring it back for me...", "Opaaa, espera, espera.\nSe você trouxer ele de volta..."),
                ("I’ll give you an eternal passport for life with unlimited access to the Wookie Wookie Pool!",
                    "Eu dou a você um passe vitalício, com acesso ilimitado à piscina Wookie Wookie!"));
            void Explain()
            {
                TownSaveVariables.SetBool(asked, true);
                PersistTownProgress();
                TownDialogueSequence(npc, null, Offer,
                    ("Yes.  The pool!\nIn the summer...", "Sim. A piscina!\nNo verão..."),
                    ("Well, in Monsbaiya, it’s summer year ’round, and the pool is filled with girls looking gorgeous in their swimsuits and bikinis.",
                        "Bem, em Monsbaiya é verão o ano todo, e a piscina vive cheia de garotas lindas de maiô e biquíni."),
                    ("It’s a fun, fun, fun pool!", "É uma piscina muito, muito, muito divertida!"),
                    ("... however...\nas you can see, the water is dirty.", "... só que...\ncomo você pode ver, a água está suja."),
                    ("To keep the water clean, the Water Medal is needed, but the Water Medal was stolen.",
                        "Para manter a água limpa, é preciso o Medalhão da Água, mas ele foi roubado."),
                    ("The Medal is made from the metal with magical powers, which is what keeps the water clean.",
                        "O medalhão é feito de um metal com poderes mágicos, e é isso que mantém a água limpa."),
                    ("Since this pool was made with the Water Medal in mind, it is not made with tools to replace the water, or any other method to change the water...",
                        "Como a piscina foi feita contando com o medalhão, ela não tem como trocar a água de outro jeito..."),
                    ("Without the Water Medal, there’s no way we can continue operating the pool.",
                        "Sem o Medalhão da Água, não temos como manter a piscina aberta."),
                    ("I’m certain it was Picket that took it.  He lives on level 25 in the tower.",
                        "Tenho certeza de que foi o Picket. Ele vive no 25º andar da torre."),
                    ("He’s a demon that loves to steal.\nHe comes to the city from time to time to cause mischief.",
                        "É um demônio que adora roubar.\nDe vez em quando ele vem à cidade aprontar."));
            }
            void AskBack() => StoryAsk(npc, "Please!  Could you get the Water Medal back?", "Por favor! Pode recuperar o Medalhão da Água?",
                // Both answers lead to the explanation (0x80... E624 / E656).
                (T("I’ll get it back for you.", "Vou recuperá-lo para você."), () => StoryTalk(npc, "You would... really!", "Você faria... sério?!", Explain)),
                (T("What are you talking about?", "Do que você está falando?"), () =>
                    StoryTalk(npc, "Oh, sorry, sorry.\nLook at this.", "Ah, desculpe, desculpe.\nOlhe só isto.", Explain)));
            bool rookie = TownSaveVariables.GetInt(TownReputation.HighestFloorKey) < 5;
            return TownDialogueSequence(npc, null, AskBack,
                rookie
                    ? ("Well, well, well, {name}.  I hear you’re now an adult.\nYou’re going to the tower, right?",
                        "Ora, ora, ora, {name}. Ouvi dizer que agora você é adulto.\nVocê vai à torre, né?")
                    : ("Well, well, well, {name}.  I hear you’re doing pretty well at the tower.",
                        "Ora, ora, ora, {name}. Ouvi dizer que você está indo muito bem na torre."),
                ("......\n......\n......", "......\n......\n......"),
                ("{name}! I’ve got a favor that only you can help me with!", "{name}! Tenho um favor que só você pode me fazer!"),
                ("A thief!  A thief stole the Water Medal!\nI went after him, but he ran into the tower.",
                    "Um ladrão! Um ladrão roubou o Medalhão da Água!\nCorri atrás dele, mas ele fugiu para a torre."),
                ("Without it, we cannot use the pool.", "Sem ele, não podemos usar a piscina."));
        }

        // 0x538B51–0x538C41.
        private bool WottaMedalReminder(NPCController npc) =>
            StoryAsk(npc, "Hey, {name}.\nDid you get the Water Medal back?", "Ei, {name}.\nConseguiu recuperar o Medalhão da Água?",
                (T("Not yet", "Ainda não"), () => StoryTalk(npc, "I’m depending on you.", "Estou contando com você.")),
                (T("What are you talking about?", "Do que você está falando?"), () =>
                    StoryTalk(npc, "Woe!  Don’t forget about it.", "Puxa! Não esquece disso.")));

        // 0x538C82–0x5390CF: Koh holds the medal.
        private bool WottaMedalDelivery(NPCController npc) =>
            StoryAsk(npc, "Hey, {name}.\nDid you get the Water Medal back?", "Ei, {name}.\nConseguiu recuperar o Medalhão da Água?",
                (T("Be thankful", "Pode agradecer"), () =>
                {
                    int medal = FindStoryItem(QuestItemKind, WaterMedalId);
                    if (medal < 0 || !_townInventory.ConsumeDungeonItem(medal, QuestItemKind)) return;
                    var flags = TownRetailScriptFlags.CreatePersistent();
                    flags.SetBit(PoolQuestCompleteFlag);
                    flags.SetBit(PoolOpenFlag);
                    if (StoryStage("hal") >= HalWaterMedalSearch && StoryStage("hal") < HalPoolRestored)
                        AdvanceTownStory("hal", HalPoolRestored);
                    PersistTownProgress();
                    TownDialogueSequence(npc, null, () => StartCoroutine(LoadInterior(PoolOpenRoom)),
                        ("Th - This is the...!  It’s the Water Medal!", "E-este é o...! É o Medalhão da Água!"),
                        ("Yes, yes, yes, yes, yes!  Thank you my friend!", "Sim, sim, sim, sim, sim! Obrigado, meu amigo!"),
                        ("Now...  this year is going to be another exciting Wookie Wookie year for Monsbaiya!",
                            "Agora... este vai ser mais um ano animado de Wookie Wookie em Monsbaiya!"),
                        ("{name}!  You are free to come and go as you wish!", "{name}! Você pode entrar e sair quando quiser!"),
                        ("Bring a girlfriend, bring your whole family, come alone, I don’t care!",
                            "Traga a namorada, traga a família toda, venha sozinho, tanto faz!"),
                        ("It’s the least I can do! Okay, could you step outside?\nI’ve got to prepare to reopen this place!",
                            "É o mínimo que posso fazer! Agora, pode dar licença?\nTenho que preparar a reabertura!"),
                        ("Bye for now!\nI can’t wait to get things going again!", "Até já!\nMal posso esperar para reabrir tudo!"),
                        ("Yeah!  Yahoo!\nWookie Wookie!  Yes!", "É isso! Iahuu!\nWookie Wookie! Sim!"));
                }),
                (T("Not yet", "Ainda não"), () => StoryTalk(npc, "I’m depending on you.", "Estou contando com você.")));

        // 0x539197: the first visit to the reopened pool.
        private bool WottaReopenedWelcome(NPCController npc)
        {
            if (VisitorSeen("wotta_reopened") || WaterMedalSold) return false;
            return TownDialogueSequence(npc, null, () => MarkVisitorSeen("wotta_reopened"),
                ("Hey, {name}. Thanks for coming!\nDid you come to swim in the pool?", "Ei, {name}. Obrigado por vir!\nVeio nadar na piscina?"),
                ("Please, have a whale of a time.", "Por favor, divirta-se à beça."),
                ("Well, I’ve got to go.  The task of managing this pool is calling me!", "Bem, preciso ir. O trabalho de cuidar desta piscina me chama!"),
                ("Farewell!\nOff to work!  Work, work, work!\nWookie Wookie!", "Até mais!\nAo trabalho! Trabalho, trabalho, trabalho!\nWookie Wookie!"));
        }
    }
}
