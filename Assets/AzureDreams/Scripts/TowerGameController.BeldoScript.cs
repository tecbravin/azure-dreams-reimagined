using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Beldo's retail scripts, page by page. Sources in DUNGEON.BIN: the floor 31 apparition from about
    /// 0x1274800 (further copies every 0x6000 bytes), the confrontation from about 0x135CD00 and the finale from
    /// about 0x135E300. "Wait" counts are the
    /// scripts' 30 Hz frames; pages with empty text are the original silent pages under a voice or picture.
    /// Beldo's own poses follow the pose scripts (BeldoArena.cs). Not recreated: Koh's and Kewne's poses between
    /// pages (a short wait stands in where the script paused).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string BeldoPortrait = "Dialogue/Beldo_variant0_frame0";
        // Retail variant 1: Beldo showing the creature fused with his hand.
        private const string BeldoFusedPortrait = "Dialogue/Beldo_variant1_frame0";

        private static string KewneFace(int variant) => KewnePortraitPrefix + variant + "_frame0";

        private IEnumerator BeldoVisionScript(int scene)
        {
            IEnumerator Say(string english, string portuguese) =>
                BeldoSay(scene, "Beldo", BeldoPortrait, english, portuguese);

            yield return BeldoWait(10);
            yield return Say("How do you do. It’s an honor to meet you.", "Como vai? É uma honra conhecê-lo.");
            yield return Say("You came all this way. Well you have grown up quite well. Like the son of Guy that you are.",
                "Você veio de tão longe. Ora, como você cresceu. Digno do filho de Guy que é.");
            yield return Say("Hm hm hm hm. Do you know who I am? I bet you don’t.",
                "Hm, hm, hm, hm. Sabe quem eu sou? Aposto que não.");
            yield return Say("The last man your father Guy saw.", "O último homem que seu pai, Guy, viu.");
            yield return Say("That’s me, I am Beldo the most powerful monster tamer of all.",
                "Sou eu: Beldo, o mais poderoso de todos os domadores de monstros.");
            yield return Say("And yes, it was me who killed Guy. It was as easy as the snap of a finger with my magic.",
                "E sim, fui eu quem matou Guy. Com a minha magia, foi fácil como estalar os dedos.");
            yield return Say("But... My right hand is throbbing.", "Mas... minha mão direita está latejando.");
            yield return Say("I thirst for your blood. The right hand that was cut off by your father.",
                "Tenho sede do seu sangue. A mão direita que seu pai cortou.");
            yield return Say("Yes, my right hand was once cut off by Guy. Harming my body is such a unforgivable act.",
                "Sim, Guy certa vez cortou minha mão direita. Ferir meu corpo é um ato imperdoável.");
            yield return Say("Uuuuummmm. Do you understand? My grudge is bigger than just killing Guy.",
                "Uuuuummmm. Você entende? Meu rancor não se contenta com a morte de Guy.");
            yield return Say("I will shred you into pieces too. My actual body is on the top floor.",
                "Vou despedaçar você também. Meu verdadeiro corpo está no último andar.");
            yield return Say("Grow up to become stronger than your father. I look forward to it.",
                "Cresça e fique mais forte que seu pai. Mal posso esperar.");
            yield return Say("If you wish to find out about your father, and about me, come to the top floor.",
                "Se quiser saber sobre seu pai, e sobre mim, venha ao último andar.");
            yield return Say("I’ll be waiting.", "Estarei esperando.");
            BeldoCloseWindow();
            yield return BeldoWait(10);
            if (_beldoVision) RemoveGenerated(_beldoVision);
            _beldoVision = null;
            TownRetailScriptFlags.CreatePersistent().ApplyOneTimeFlagOperation(BeldoVisionFlag);
            PersistTownProgress();
            BeldoEndScene();
        }

        private IEnumerator BeldoIntroductionScript(int scene)
        {
            IEnumerator Beldo(string portrait, string english, string portuguese) =>
                BeldoSay(scene, "Beldo", portrait, english, portuguese);
            // The retail script hides both portraits while the flashback pictures are up.
            IEnumerator Past(string speaker, string english, string portuguese) =>
                BeldoSay(scene, speaker, null, english, portuguese);
            IEnumerator Picture(int index) => BeldoShowPicture(scene, index);
            IEnumerator Button() => BeldoButton(scene);
            BeldoBeginStaging();
            // Retail: the scripted Kewne flies up first; the first page waits until its action 4 begins.
            StartCoroutine(BeldoKewneApproach(scene));
            while (_beldoKewnePhase < 4 && scene == _beldoGeneration) yield return null;

            yield return Beldo(BeldoPortrait, "Well done. You have trained him and led him here. Well done.",
                "Muito bem. Você o treinou e o trouxe até aqui. Muito bem.");
            yield return BeldoSay(scene, "{name}", null, "[?????]", "[?????]");
            yield return Beldo(BeldoPortrait, "Quite reasonable that you are so surprised, but this guy is a part of me!",
                "É natural que esteja tão surpreso, mas este sujeito é parte de mim!");
            BeldoClearText();
            PlayBeldoVoice(2);
            yield return BeldoFusion(scene);

            yield return Beldo(BeldoFusedPortrait, "Now I shall tell you everything, just as I promised.",
                "Agora vou contar tudo, como prometi.");
            yield return Beldo(BeldoFusedPortrait,
                "Seven years ago, your father Guy and I met in the tower, and together we tried to reach the top floor.",
                "Há sete anos, conheci seu pai, Guy, na torre. Juntos, tentamos chegar ao último andar.");
            yield return Beldo(BeldoFusedPortrait, "The top floor is where the ultimate egg can be found.",
                "É no último andar que se encontra o Ovo Supremo.");
            BeldoCloseWindow();
            yield return BeldoWait(6);

            // Flashback: the 18 sepia pictures, in the script's order.
            yield return Picture(0);
            yield return Past("Guy", "Wow! This is the ultimate egg!", "Uau! Este é o Ovo Supremo!");
            yield return Picture(1);
            BeldoWindow("Guy", null, "", "");
            PlayBeldoVoice(1);
            yield return BeldoWait(40);
            PlayRetailSound(RetailSfx.BeldoStrike);
            yield return Button();
            yield return BeldoWait(10);
            yield return Picture(2);
            yield return Past("Guy", "W...what’re you doing, Beldo!", "O... o que você está fazendo, Beldo?!");
            yield return Picture(3);
            yield return Past("Beldo", "I owe you for what you have done so far, Guy. I appreciate that. But, this belongs to me.",
                "Sou grato por tudo que você fez até aqui, Guy. Mas isto me pertence.");
            yield return Past("Beldo", "I am the one who is going use its power. I’m the proper bearer of the ultimate power.",
                "Sou eu quem vai usar seu poder. Sou o legítimo portador do poder supremo.");
            yield return Picture(2);
            yield return Past("Guy", "B... Beldo... You are...", "B... Beldo... Você é...");
            yield return Picture(4);
            yield return Past("Beldo", "I am the best and the only monster tamer in the world who can fuse with monsters.",
                "Sou o melhor domador do mundo e o único capaz de se fundir com monstros.");
            yield return Past("Beldo", "I shall take this egg. It will be part of me and the world will be mine.",
                "Vou tomar esse ovo. Ele será parte de mim e o mundo será meu.");
            yield return Picture(5);
            BeldoWindow("Guy", null, "I won’t let you.", "Eu não vou deixar.");
            PlayRetailSound(RetailSfx.WeaponSwing);
            yield return BeldoWait(10);
            PlayRetailSound(RetailSfx.Hit);
            yield return Button();
            yield return Picture(16);
            BeldoClearText();
            PlayBeldoVoice(3);
            yield return Button();
            yield return BeldoWait(10);
            yield return Picture(6);
            BeldoWindow("Beldo", null, "", "");
            yield return BeldoWait(6);
            BeldoWindow("Beldo", null, "Wooooow...!", "Uooooou...!");
            PlayBeldoVoice(1);
            yield return Button();
            yield return Picture(7);
            BeldoWindow("Guy", null, "", "");
            PlayRetailSound(RetailSfx.BeldoStrike);
            yield return Button();
            yield return Picture(8);
            yield return Past("Guy", "Ha Ha Ha.", "Ha, ha, ha.");
            yield return Picture(9);
            yield return Past("Guy", "The Fire, The Water, The Wind. And the power of all nature!",
                "O Fogo, a Água, o Vento. E o poder de toda a natureza!");
            yield return Picture(10);
            yield return Past("Guy",
                "Born between the fine line of humans and monsters, let this egg be sealed for the sake of my blood. Abra cadabra!",
                "Nascido na tênue fronteira entre humanos e monstros, que este ovo seja selado em nome do meu sangue. Abracadabra!");
            yield return Picture(17);
            BeldoClearText();
            PlayBeldoVoice(4);
            yield return Button();
            yield return BeldoWait(10);
            yield return Picture(6);
            BeldoWindow("Beldo", null, "You Idiot!", "Seu idiota!");
            PlayBeldoVoice(1);
            yield return Button();
            yield return Picture(11);
            BeldoWindow("Guy", null, "", "");
            PlayRetailSound(RetailSfx.BeldoStrike);
            yield return Button();
            yield return Picture(12);
            yield return Past("Beldo", "You will regret your stupidity! Although... Almost..",
                "Vai se arrepender da sua estupidez! Se bem que... Quase...");
            yield return Past("Beldo", "But you have died and I have survived.", "Mas você morreu e eu sobrevivi.");
            yield return Picture(13);
            yield return Past("Beldo", "Haaaa!", "Haaaa!");
            yield return BeldoWait(10);
            yield return Picture(14);
            BeldoWindow("Beldo", null, "", "");
            PlayBeldoVoice(2);
            yield return BeldoWait(20);
            yield return Past("Beldo", "Huh...", "Hã...");
            yield return Picture(15);
            yield return Past("Beldo", "The netherworld... Sealed by the blood of a monster tamer...",
                "O mundo inferior... Selado pelo sangue de um domador de monstros...");
            yield return Past("Beldo", "Well, that’s alright. All I need is the blood of a monster tamer.",
                "Bem, tudo bem. Só preciso do sangue de um domador de monstros.");
            yield return Past("Beldo",
                "The blood of someone who is strong enough to reach the top floor or the blood of a monster tamer who is even stronger.",
                "O sangue de alguém forte o bastante para alcançar o último andar ou o de um domador ainda mais forte.");
            BeldoRemovePicture();

            yield return Beldo(BeldoFusedPortrait, "Do you... understand, Mr.{name}?", "Está... entendendo, Sr. {name}?");
            yield return Beldo(BeldoFusedPortrait, "That’s right! The blood is yours.", "Isso mesmo! É o seu sangue.");
            PlayBeldoVoice(1);
            BeldoArmGesture();
            yield return BeldoWait(50);
            yield return Beldo(BeldoFusedPortrait, "Now I’ve got new blood to open the seal of the monster tamer’s blood.",
                "Agora tenho sangue novo para romper o selo do sangue do domador.");
            yield return Beldo(BeldoFusedPortrait, "Three gods and souls. I command here on the blood of the monster tamer.",
                "Três deuses e almas. Eu vos ordeno, pelo sangue do domador de monstros.");
            yield return Beldo(BeldoFusedPortrait, "Break this spell!", "Quebrem este feitiço!");
            BeldoClearText();
            yield return BeldoBreakSeal(scene);
            yield return Beldo(BeldoFusedPortrait, "You are going to be killed by the sword of your own father.",
                "Você vai morrer pela espada do seu próprio pai.");
            BeldoCloseWindow();
            yield return BeldoWait(6);
            BeldoEndStaging();
            BeldoEndScene();
            PlayAreaMusic(BeldoDuelMusicCue);
        }

        private IEnumerator BeldoRescueScript(int scene)
        {
            IEnumerator Beldo(string portrait, string english, string portuguese) =>
                BeldoSay(scene, "Beldo", portrait, english, portuguese);
            IEnumerator Kewne(int face, string english, string portuguese) =>
                BeldoSay(scene, "Kewne", KewneFace(face), english, portuguese);

            BeldoRescueStaging();
            yield return BeldoWait(12);
            PlayBeldoVoice(5);
            yield return BeldoWait(6);
            BeldoShakePose();
            yield return Beldo(BeldoFusedPortrait, "Ohhh?! W... what happened?", "Ohhh?! O... o que aconteceu?");
            yield return Beldo(BeldoFusedPortrait, "You are a part of me now. You won’t survive without me.",
                "Agora você é parte de mim. Não vai sobreviver sem mim.");
            BeldoClearText();
            PlayBeldoVoice(2);
            yield return BeldoSeparate(scene);
            yield return BeldoWait(26);
            BeldoCloseWindow();
            yield return BeldoWait(30);

            yield return Kewne(12, "This man is my master. {name}, he is the very best monster tamer in body and mind.",
                "Este homem é meu mestre. {name}, ele é o melhor domador de monstros, de corpo e alma.");
            yield return Kewne(12, "I can’t take any command but his.", "Não posso obedecer a nenhuma ordem que não seja dele.");
            yield return Kewne(12, "{name}! This is the sword of Guy, your father. It is a masterpiece. Soul Shooter!",
                "{name}! Esta é a espada de Guy, seu pai. É uma obra-prima. Soul Shooter!");
            BeldoCloseWindow();
            _beldoKohDown = false;
            _beldoSwordGiven = true;
            yield return BeldoWait(20);
            yield return Kewne(4, "Please avenge Guy with this.", "Por favor, vingue Guy com ela.");
            BeldoCloseWindow();
            yield return BeldoApproach(scene);
            yield return Kewne(6, "Woooo! For the blood and love of your father! Lethal Soul Shooter!",
                "Uooo! Pelo sangue e pelo amor do seu pai! Soul Shooter letal!");
            BeldoCloseWindow();
            yield return BeldoWait(30);
            yield return Beldo(BeldoPortrait, "Oh my god! I don’t wanna die...!", "Meu Deus! Eu não quero morrer...!");
            BeldoCloseWindow();
            // Retail order: the voice clip starts, 48 frames later Koh attacks, and Beldo starts to dwindle.
            PlayBeldoVoice(6);
            yield return BeldoWait(48);
            yield return BeldoSwordStrike(scene);
            var fallen = BeldoSprite();
            if (!_beldoSkipping && fallen && fallen.BeginBeldoKneel())
                yield return BeldoWait(22);
            if (scene != _beldoGeneration) yield break;
            StartCoroutine(BeldoDwindle(scene));
            yield return Beldo(BeldoPortrait, "Oh my god!", "Meu Deus!");
            BeldoCloseWindow();
            RemoveDefeatedBeldo();
            yield return BeldoWait(30);

            yield return Kewne(5, "You will regret your stupidity.", "Você vai se arrepender da sua estupidez.");
            BeldoCloseWindow();
            yield return BeldoWait(20);
            yield return Kewne(7, "Hmmm... Oh, yeah... I didn’t die. What..", "Hmm... Ah, é... eu não morri. O que..");
            yield return Kewne(4, "Ah!", "Ah!");
            BeldoCloseWindow();
            yield return BeldoWait(20);
            yield return Kewne(8, "Well, looks like I am your master now!", "Bem, parece que agora eu sou seu mestre!");
            BeldoWindow("Kewne", KewneFace(7), "", "");
            yield return BeldoWait(30);
            yield return Kewne(9, "I’m so sorry, {name}. I tricked you.", "Me desculpe, {name}. Eu enganei você.");
            yield return Kewne(9, "But you always took good care of me. Just like your father did.",
                "Mas você sempre cuidou bem de mim. Assim como seu pai cuidava.");
            yield return Kewne(9, "That’s why I couldn’t leave you to die.", "Por isso não pude deixar você morrer.");
            yield return Kewne(9, "No. Ever since the first time I sensed Guy in you, you were to have been my master.",
                "Não. Desde a primeira vez que senti Guy em você, era para você ser meu mestre.");
            yield return Kewne(9, "Would you... Can you forgive me?", "Você... pode me perdoar?");

            BeldoWindow("{name}", null, "", "");
            _beldoChoice = 0;
            _beldoFirstChoice = ("Not bad to have a talking one", "Até que um que fala não é nada mau");
            _beldoSecondChoice = ("Betrayal is never forgiven", "Traição não se perdoa");
            _beldoChoosing = true;
            yield return BeldoButton(scene);
            _beldoChoosing = false;

            var flags = TownRetailScriptFlags.CreatePersistent();
            flags.SetBit(BeldoFinaleFlag);
            if (_beldoChoice == 0)
                yield return Kewne(10, "{name}!", "{name}!");
            else
            {
                flags.SetBit(KewneDepartedFlag);
                _beldoKewneLeaves = true;
                yield return Kewne(11, "Of course. I’m sorry. But I really liked you, {name}.\nGood-bye.",
                    "Claro. Me desculpe. Mas eu gostava muito de você, {name}.\nAdeus.");
            }
            BeldoCloseWindow();
            yield return BeldoWait(6);
            CompleteBeldoVictory();
        }

        /// <summary>Remake-only ending for defeating Beldo outright; retail has no script for it.</summary>
        private IEnumerator BeldoVictoryScript(int scene, GameObject kneelingBeldo)
        {
            if (kneelingBeldo)
            {
                yield return BeldoWait(22);
                if (scene != _beldoGeneration) yield break;
                if (kneelingBeldo) RetireTowerHitView(kneelingBeldo);
            }
            yield return BeldoSay(scene, "{name}", null,
                "Beldo is defeated. The Ultimate Egg and my father’s sword are finally safe.",
                "Beldo foi derrotado. O Ovo Supremo e a espada do meu pai finalmente estão a salvo.");
            CompleteBeldoVictory();
        }

        private void BeldoEndScene()
        {
            _beldoScene = BeldoScene.None;
            _beldoSpeaker = _beldoPortrait = null;
            _beldoPicture = _beldoLeavingPicture = null;
            _beldoRoutine = null;
        }
    }
}
