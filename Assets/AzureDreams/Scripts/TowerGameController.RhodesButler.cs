namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string RhodesButlerStory = "rhodes_butler";
        private const int ButlerAnnoyedGhosh = 5;
        private const int ButlerAskedForSelfi = 6;
        private const int ButlerGreeting = 7;

        // Advance at most one conversation per in-game day, even when Koh skips a visit.
        private static int RhodesButlerVisit(int stage, bool newDay)
        {
            if (stage >= ButlerAnnoyedGhosh) return newDay ? ButlerGreeting : stage;
            return newDay || stage == 0 ? stage + 1 : stage;
        }

        private bool RhodesButlerDialogue(NPCController npc) =>
            ShowRhodesButlerVisit(npc, StoryStage(RhodesButlerStory), StoryNewDay(RhodesButlerStory));

        private bool ShowRhodesButlerVisit(NPCController npc, int stage, bool newDay)
        {
            int visit = RhodesButlerVisit(stage, newDay);
            switch (visit)
            {
                case 1:
                case 2:
                    // Original first greeting, speaker 0x50 at TOWN.BIN 0x6D0009.
                    return ButlerDailyLine(
                        "Hello Mr. {name}.\nMaster Ghosh and Miss Selfi are\npresently out.",
                        "Olá, senhor {name}.\nO senhor Ghosh e a senhorita Selfi\nestão fora no momento.");
                case 3:
                    return ButlerDailyLine(
                        "Good morning, I'm afraid miss selfi and Mr. Ghosh are not home.",
                        "Bom dia. Lamento informar que a senhorita Selfi e o senhor Ghosh não estão em casa.");
                case 4:
                    return ButlerDailyLine(
                        "Good morning, I'm afraid Mr. Ghosh said to tell you he is not home at the moment.",
                        "Bom dia. Receio que o senhor Ghosh tenha me pedido para dizer que não está em casa no momento.");
                case 5 when stage < ButlerAnnoyedGhosh:
                    return StoryAsk(npc,
                        "I don't think Mr. Ghosh wants to see you in the premises. May I ask why you keep returning?",
                        "Creio que o senhor Ghosh não deseje vê-lo nesta propriedade. Posso perguntar por que insiste em voltar?",
                        (T("to annoy him.", "Para irritá-lo."), () => RhodesButlerReply(npc, ButlerAnnoyedGhosh, complete: true)),
                        (T("I want to see Selfi.", "Quero ver a Selfi."), () => RhodesButlerReply(npc, ButlerAskedForSelfi, complete: true)));
                case ButlerAnnoyedGhosh:
                case ButlerAskedForSelfi:
                    return RhodesButlerReply(npc, stage, complete: false);
                default:
                    return StoryTalk(npc,
                        "Good morning Mr. Koh, I hope you are doing well today.",
                        "Bom dia, senhor Koh. Espero que esteja bem hoje.");
            }

            bool ButlerDailyLine(string en, string pt) => StoryTalk(npc, en, pt,
                visit > stage ? () => AdvanceTownStory(RhodesButlerStory, visit) : null);
        }

        private bool RhodesButlerReply(NPCController npc, int reply, bool complete)
        {
            System.Action done = complete
                ? () => AdvanceTownStory(RhodesButlerStory, reply) : null;
            return reply == ButlerAnnoyedGhosh
                ? StoryTalk(npc, "I see. I'll make sure to tell him you came here.\nEven when you don't.",
                    "Compreendo. Farei questão de dizer a ele que o senhor esteve aqui.\nMesmo nos dias em que não vier.", done)
                : StoryTalk(npc,
                    "Despite her brazen attitude, Miss Selfi is a very sweet lady. Don't tell her I told this, but sometimes she says your name in her sleep.",
                    "Apesar do jeito atrevido, a senhorita Selfi é uma moça muito doce. Não diga a ela que lhe contei, mas às vezes ela diz seu nome enquanto dorme.", done);
        }
    }
}
