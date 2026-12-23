using System.Collections.Generic;
using AzureDreams.Core;
using AzureDreamsReimagined.Rendering;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string LibrarianStory = "library_keeper_glasses";
        internal const string SilverflameMemoirObjectId = "library_silverflame_memoir";
        private const int LibrarianGlassesDelivered = 1;
        private static Sprite _silverflameStarSprite;

        private bool LibraryKeeperDialogue(NPCController keeper) => StoryTalk(keeper,
            "Welcome to the library. You can learn about the tower and its monsters here. Please keep your voice down.",
            "Bem-vindo à biblioteca. Aqui você pode aprender sobre a torre e seus monstros. Por favor, fale baixo.",
            StoryStage(LibrarianStory) == LibrarianGlassesDelivered ? null : () => AskForLibraryGlasses(keeper));

        private void AskForLibraryGlasses(NPCController keeper)
        {
            const string en = "Dr. Hal brought several rare books. If only I could find my glasses to catalogue them.";
            const string pt = "O Doutor Hal trouxe vários livros raros. Se ao menos eu conseguisse encontrar meus óculos para cadastrá-los.";
            if (LibraryGlassesIndex(_townInventory) < 0)
            {
                StoryTalk(keeper, en, pt);
                return;
            }

            StoryAsk(keeper, en, pt,
                (T("Give Truth Glasses", "Entregar os Truth Glasses"), () => DeliverLibraryGlasses(keeper)),
                (T("Keep the item", "Manter o item"), null));
        }

        private static int LibraryGlassesIndex(Inventory inventory)
        {
            if (inventory == null) return -1;
            var items = inventory.DungeonItems;
            for (int i = 0; i < items.Count; i++)
                if (IsTruthGlasses(items[i])) return i;
            return -1;
        }

        private void DeliverLibraryGlasses(NPCController keeper)
        {
            if (!keeper || StoryRoom != LibraryRoom || StoryStage(LibrarianStory) == LibrarianGlassesDelivered) return;
            if (!ConsumeLibraryGlasses(_townInventory)) return;
            AdvanceTownStory(LibrarianStory, LibrarianGlassesDelivered);
            StoryTalk(keeper,
                "Ah. There we are. Thank you very much, young man. You continue to surprise me.",
                "Ah. Agora sim. Muito obrigado meu jovem, você continua surpreendendo.");
        }

        private static bool ConsumeLibraryGlasses(Inventory inventory)
        {
            int index = LibraryGlassesIndex(inventory);
            return index >= 0 && inventory.ConsumeDungeonItem(index, ItemKind.Glasses);
        }

        private static bool SilverflameMemoirAvailable =>
            IsSilverflameMemoirReady(StoryStage(LibrarianStory), StoryNewDay(LibrarianStory));

        private static bool IsSilverflameMemoirReady(int stage, bool newDay) =>
            stage == LibrarianGlassesDelivered && newDay;

        private void SpawnSilverflameMemoir()
        {
            if (!SilverflameMemoirAvailable) return;

            // Left case in Interior_07_library: x 9–9.5, z 12–18, height 3.
            // The front faces +X. Place the star 60% along and 80% up the case.
            var marker = new GameObject("Silverflame memoir");
            marker.transform.SetParent(transform, false);
            marker.transform.position = new Vector3(9.60f, 2.40f, 15.60f);
            _generated.Add(marker);

            var texture = AssetMode.Load<Texture2D>("Tower/Familiar_exp_star");
            if (texture)
            {
                if (!_silverflameStarSprite || _silverflameStarSprite.texture != texture)
                {
                    if (_silverflameStarSprite) Destroy(_silverflameStarSprite);
                    _silverflameStarSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(.5f, .5f), Mathf.Max(texture.width, texture.height) / .42f);
                }
                marker.AddComponent<SpriteRenderer>().sprite = _silverflameStarSprite;
                marker.AddComponent<CameraFacingSprite>();
                if (AssetMode.IsReimagined) GlowHalo.Attach(marker.transform, new Color(1f, .79f, .27f, .8f), .85f);
            }

            var narrator = marker.AddComponent<NPCController>();
            narrator.npcId = "Silverflame";
            narrator.enabled = false;
            marker.GetComponent<CharacterStats>().displayName = "Silverflame";

            var interaction = marker.AddComponent<TownObject>();
            interaction.objectId = SilverflameMemoirObjectId;
            interaction.persistInteraction = false;
            interaction.interactionRadius = 1.50f;
            _townObjects.Add(interaction);
        }

        private void OpenSilverflameMemoir(NPCController narrator)
        {
            if (!narrator || !SilverflameMemoirAvailable) return;

            float scale = Mathf.Max(.5f, Mathf.Min(Screen.width / 640f, Screen.height / 480f));
            float width = Screen.width / scale * .87f - 26f;
            // Leave a little room for pixel-snapped font measurement in the dialogue renderer.
            var style = new GUIStyle(_dialogueTextStyle ?? new GUIStyle
            {
                font = AssetMode.Load<Font>(WindowDesignSystem.FontResource),
                fontSize = MobileProfile.Active ? MinTextSize + 2 : MinTextSize
            }) { wordWrap = false };
            var pages = SilverflameMemoirPages(width, style);
            ShowPage(0);

            void ShowPage(int page)
            {
                if (!narrator) return;
                _dialogueTextScroll = Vector2.zero;
                StoryTalk(narrator, pages[page], pages[page], page + 1 < pages.Count ? () => ShowPage(page + 1) : null);
            }
        }

        private List<string> SilverflameMemoirPages(float width, GUIStyle style)
        {
            var lines = BuildTowerLogLines(new List<string>(GameLanguage.CurrentCode switch
            {
                "pt-BR" => SilverflamePortuguese,
                "es" => SilverflameSpanish,
                "de" => SilverflameGerman,
                "fr" => SilverflameFrench,
                _ => SilverflameMemoir
            }),
                Mathf.Max(1f, width - 8f), style);
            var pages = new List<string>((lines.Count + 2) / 3);
            for (int first = 0; first < lines.Count; first += 3)
                pages.Add(string.Join("\n", lines.GetRange(first, Mathf.Min(3, lines.Count - first))));
            return pages;
        }

        private static readonly string[] SilverflameMemoir =
        {
            "Memoirs of the Knight\nIn my limited time in the tower, I managed to find many treasures and wonders.",
            "If you find these notes, use this knowledge to go as high in the tower as you can.",
            "Much still eludes me, but maybe you can. I believe in you.",
            "Fire Sword/Scarlet Wand + Scorch Shield = Burning Skin",
            "Blizzard Sword/Stream Wand + Ice Shield = Mana Sap",
            "Gulfwind Sword/Gulf Wand + Earth Shield = Terraform",
            "Iron Sword + Iron Shield = Iron Fist",
            "Steel Sword + Steel Shield = Steel Resolve",
            "Copper Sword + Copper Shield = Penicillin",
            "Vital Sword / Life Wand + Live Shield = Lifeline",
            "Wooden Wand + Wood Shield/Leather Shield = Kung Fu",
            "Rusty Sword + Leather Shield = Meek Wrath",
            "Holy Sword + Diamond Shield = Divine Protection",
            "Dark Sword + Dark Shield = Corruption",
            "Seraphim Sword/Trained Wand + Mirror Shield = Hero's Resolve",
            "Gold Sword/Money Wand + Gold Shield = Risk Management",
            "Seal Wand + Demon Hunter Shield = Witcher",
            "Lifeline = increases regeneration to 3",
            "Burning Skin = physical attackers take damage when they hit Koh",
            "Mana Sap = when Koh attacks an enemy, there is a 10% chance his active familiars recover 1 MP",
            "Terraform = before attack damage is calculated, raise Koh’s tile by one level if the enemy is at or below his height",
            "Penicillin= immune to poison",
            "Meek Wrath = 30% de chance de envenenar o alvo",
            "Divine Protection = all damage is reduced by 10%",
            "Corruption = damage taken is dealt to active familiars instead (the shield penalty is applied first, then damage is calculated as if it would hit koh, then it is applied to familiars. if there are two familiars, the damage is split between them).",
            "Kung Fu = increase evasion by 10%",
            "Hero's Resolve = 10% chance of dealing double damage",
            "Risk Management = taking damage gives gold equal to the floor number",
            "Iron Fist = +5% chance to crit",
            "Steel Resolve = 10% chance of taking only 1 damage from physical hits",
            "Witcher = 20% chance to blind target",
            "Your friend, Silverflame"
        };

        private static readonly string[] SilverflamePortuguese =
        {
            "Memórias do Cavaleiro\nNo pouco tempo que passei na torre, encontrei muitos tesouros e maravilhas.",
            "Se encontrar estas anotações, use o que aprendi para subir o mais alto que puder na torre.",
            "Ainda há muito que não encontrei. Talvez você consiga. Eu acredito em você.",
            "Espada de Fogo/Varinha Escarlate + Escudo Abrasador = Pele Ardente",
            "Espada da Nevasca/Varinha da Torrente + Escudo de Gelo = Dreno de Mana",
            "Espada do Vendaval/Varinha do Vendaval + Escudo de Terra = Terraformação",
            "Espada de Ferro + Escudo de Ferro = Punho de Ferro",
            "Espada de Aço + Escudo de Aço = Firmeza de Aço",
            "Espada de Cobre + Escudo de Cobre = Penicilina",
            "Espada Vital/Varinha da Vida + Escudo Vivo = Elo Vital",
            "Varinha de Madeira + Escudo de Madeira/Escudo de Couro = Kung Fu",
            "Espada Enferrujada + Escudo de Couro = Ira Contida",
            "Espada Sagrada + Escudo de Diamante = Proteção Divina",
            "Espada Sombria + Escudo Sombrio = Corrupção",
            "Espada Serafim/Varinha Treinada + Escudo Espelhado = Determinação do Herói",
            "Espada de Ouro/Varinha do Dinheiro + Escudo de Ouro = Gestão de Risco",
            "Varinha do Selo + Escudo Caça-Demônios = Bruxo",
            "Elo Vital = aumenta a regeneração para 3.",
            "Pele Ardente = quem acerta Koh com um ataque físico também sofre dano.",
            "Dreno de Mana = ao atacar, Koh tem 10% de chance de restaurar 1 PM aos familiares ativos.",
            "Terraformação = antes de calcular o dano do ataque, eleva o ladrilho de Koh em um nível se o inimigo estiver à mesma altura ou abaixo.",
            "Penicilina = concede imunidade a veneno.",
            "Ira Contida = 30% de chance de envenenar o alvo.",
            "Proteção Divina = reduz todo dano recebido em 10%.",
            "Corrupção = aplica primeiro a penalidade do escudo e calcula o dano como se Koh fosse atingido. Os familiares ativos recebem o dano no lugar dele. Se houver dois, dividem o dano.",
            "Kung Fu = aumenta a evasão em 10%.",
            "Determinação do Herói = 10% de chance de causar dano em dobro.",
            "Gestão de Risco = ao sofrer dano, ganha ouro igual ao número do andar.",
            "Punho de Ferro = aumenta a chance de acerto crítico em 5 pontos percentuais.",
            "Firmeza de Aço = 10% de chance de sofrer apenas 1 ponto de dano de ataques físicos.",
            "Bruxo = 20% de chance de cegar o alvo.",
            "Seu amigo, Silverflame.",
        };

        private static readonly string[] SilverflameSpanish =
        {
            "Memorias del caballero\nEn el poco tiempo que pasé en la torre, encontré muchos tesoros y maravillas.",
            "Si encuentras estas notas, aprovéchalas para subir lo más alto que puedas en la torre.",
            "Todavía me quedan muchas cosas por descubrir. Quizá tú las encuentres. Confío en ti.",
            "Espada de fuego/Varita escarlata + Escudo abrasador = Piel ardiente",
            "Espada de ventisca/Varita del torrente + Escudo de hielo = Drenaje de maná",
            "Espada del vendaval/Varita del vendaval + Escudo de tierra = Terraformación",
            "Espada de hierro + Escudo de hierro = Puño de hierro",
            "Espada de acero + Escudo de acero = Temple de acero",
            "Espada de cobre + Escudo de cobre = Penicilina",
            "Espada vital/Varita de la vida + Escudo vivo = Vínculo vital",
            "Varita de madera + Escudo de madera/Escudo de cuero = Kung-fu",
            "Espada oxidada + Escudo de cuero = Ira contenida",
            "Espada sagrada + Escudo de diamante = Protección divina",
            "Espada oscura + Escudo oscuro = Corrupción",
            "Espada serafín/Varita entrenada + Escudo espejo = Determinación del héroe",
            "Espada de oro/Varita del dinero + Escudo de oro = Gestión del riesgo",
            "Varita del sello + Escudo cazademonios = Brujo",
            "Vínculo vital = aumenta la regeneración a 3.",
            "Piel ardiente = quien asesta un ataque físico a Koh también recibe daño.",
            "Drenaje de maná = cuando Koh ataca, hay un 10 % de probabilidad de que sus familiares activos recuperen 1 PM.",
            "Terraformación = antes de calcular el daño, la casilla de Koh sube un nivel si el enemigo está a la misma altura o más abajo.",
            "Penicilina = concede inmunidad al veneno.",
            "Ira contenida = 30 % de probabilidad de envenenar al objetivo.",
            "Protección divina = reduce todo el daño recibido un 10 %.",
            "Corrupción = primero se aplica la penalización del escudo y se calcula el daño como si lo recibiera Koh. El daño recae sobre sus familiares activos. Si hay dos, se reparte entre ellos.",
            "Kung-fu = aumenta la evasión un 10 %.",
            "Determinación del héroe = 10 % de probabilidad de infligir el doble de daño.",
            "Gestión del riesgo = al sufrir daño, ganas una cantidad de oro igual al número de la planta.",
            "Puño de hierro = aumenta la probabilidad de golpe crítico en 5 puntos porcentuales.",
            "Temple de acero = 10 % de probabilidad de recibir solo 1 punto de daño de un ataque físico.",
            "Brujo = 20 % de probabilidad de cegar al objetivo.",
            "Tu amigo, Silverflame.",
        };

        private static readonly string[] SilverflameGerman =
        {
            "Erinnerungen eines Ritters\nIn meiner kurzen Zeit im Turm habe ich viele Schätze und Wunder entdeckt.",
            "Wenn du diese Aufzeichnungen findest, nutze mein Wissen, um so weit wie möglich im Turm aufzusteigen.",
            "Vieles ist mir verborgen geblieben. Vielleicht findest du es. Ich glaube an dich.",
            "Feuerschwert/Scharlachstab + Glutschild = Brennende Haut",
            "Schneesturmschwert/Stromstab + Eisschild = Manaraub",
            "Sturmschwert/Sturmstab + Erdschild = Geländeformung",
            "Eisenschwert + Eisenschild = Eisenfaust",
            "Stahlschwert + Stahlschild = Stählerner Wille",
            "Kupferschwert + Kupferschild = Penicillin",
            "Vitalschwert/Lebensstab + Lebendschild = Lebensband",
            "Holzstab + Holzschild/Lederschild = Kung-Fu",
            "Rostiges Schwert + Lederschild = Gebändigter Zorn",
            "Heiliges Schwert + Diamantschild = Göttlicher Schutz",
            "Dunkelschwert + Dunkelschild = Verderbnis",
            "Seraphimschwert/Trainingsstab + Spiegelschild = Heldenmut",
            "Goldschwert/Geldstab + Goldschild = Risikomanagement",
            "Siegelstab + Dämonenjägerschild = Hexer",
            "Lebensband = erhöht die Regeneration auf 3.",
            "Brennende Haut = wer Koh mit einem physischen Angriff trifft, erleidet selbst Schaden.",
            "Manaraub = bei einem Angriff von Koh besteht eine Chance von 10 %, dass seine aktiven Vertrauten 1 MP zurückerhalten.",
            "Geländeformung = bevor der Schaden berechnet wird, steigt Kohs Feld um eine Stufe, falls der Gegner gleich hoch oder tiefer steht.",
            "Penicillin = macht gegen Gift immun.",
            "Gebändigter Zorn = vergiftet das Ziel mit einer Chance von 30 %.",
            "Göttlicher Schutz = verringert erlittenen Schaden um 10 %.",
            "Verderbnis = zuerst gilt der Schildmalus. Danach wird der Schaden so berechnet, als träfe er Koh. Seine aktiven Vertrauten erleiden den Schaden. Sind zwei aktiv, teilen sie ihn sich.",
            "Kung-Fu = erhöht die Ausweichchance um 10 %.",
            "Heldenmut = verursacht mit einer Chance von 10 % doppelten Schaden.",
            "Risikomanagement = bei erlittenem Schaden erhältst du so viel Gold, wie die Stockwerksnummer angibt.",
            "Eisenfaust = erhöht die Chance auf einen kritischen Treffer um 5 Prozentpunkte.",
            "Stählerner Wille = mit einer Chance von 10 % verursacht ein physischer Treffer nur 1 Schaden.",
            "Hexer = blendet das Ziel mit einer Chance von 20 %.",
            "Dein Freund Silverflame.",
        };

        private static readonly string[] SilverflameFrench =
        {
            "Mémoires du chevalier\nDurant le peu de temps que j’ai passé dans la tour, j’ai découvert bien des trésors et des merveilles.",
            "Si tu trouves ces notes, sers-t’en pour monter le plus haut possible dans la tour.",
            "Il reste bien des choses que je n’ai pas trouvées. Peut-être les découvriras-tu. Je crois en toi.",
            "Épée de feu/Baguette écarlate + Bouclier ardent = Peau brûlante",
            "Épée du blizzard/Baguette du torrent + Bouclier de glace = Siphon de mana",
            "Épée du vent/Baguette du vent + Bouclier de terre = Terraformation",
            "Épée de fer + Bouclier de fer = Poing de fer",
            "Épée d’acier + Bouclier d’acier = Volonté d’acier",
            "Épée de cuivre + Bouclier de cuivre = Pénicilline",
            "Épée vitale/Baguette de vie + Bouclier vivant = Lien vital",
            "Baguette de bois + Bouclier de bois/Bouclier de cuir = Kung-fu",
            "Épée rouillée + Bouclier de cuir = Colère contenue",
            "Épée sacrée + Bouclier de diamant = Protection divine",
            "Épée sombre + Bouclier sombre = Corruption",
            "Épée des séraphins/Baguette d’entraînement + Bouclier miroir = Résolution du héros",
            "Épée d’or/Baguette de fortune + Bouclier d’or = Gestion des risques",
            "Baguette du sceau + Bouclier du chasseur de démons = Sorceleur",
            "Lien vital = porte la régénération à 3.",
            "Peau brûlante = un ennemi qui touche Koh avec une attaque physique subit aussi des dégâts.",
            "Siphon de mana = quand Koh attaque, ses familiers actifs ont 10 % de chances de récupérer 1 PM.",
            "Terraformation = avant le calcul des dégâts, la case de Koh monte d’un niveau si l’ennemi est à la même hauteur ou plus bas.",
            "Pénicilline = immunise contre le poison.",
            "Colère contenue = 30 % de chances d’empoisonner la cible.",
            "Protection divine = réduit tous les dégâts subis de 10 %.",
            "Corruption = applique d’abord le malus du bouclier, puis calcule les dégâts comme si Koh les subissait. Ils sont infligés à ses familiers actifs. S’ils sont deux, ils se les partagent.",
            "Kung-fu = augmente l’esquive de 10 %.",
            "Résolution du héros = 10 % de chances d’infliger le double de dégâts.",
            "Gestion des risques = lorsque tu subis des dégâts, tu gagnes une quantité d’or égale au numéro de l’étage.",
            "Poing de fer = augmente les chances de coup critique de 5 points de pourcentage.",
            "Volonté d’acier = 10 % de chances de ne subir qu’un point de dégâts d’une attaque physique.",
            "Sorceleur = 20 % de chances d’aveugler la cible.",
            "Ton ami, Silverflame.",
        };
    }
}
