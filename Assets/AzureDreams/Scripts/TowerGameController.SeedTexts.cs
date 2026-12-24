namespace AzureDreamsReimagined
{
    // Names and explanations of the Seeding options, in the game's five languages.
    public sealed partial class TowerGameController
    {
        private static string SeedOptionName(SeedOption option) => option switch
        {
            SeedOption.Gold => FileText("Starting gold", "Ouro inicial", "Oro inicial", "Startgold", "Or de départ"),
            SeedOption.RandomMonsters => FileText("Randomize enemy monsters", "Embaralhar monstros inimigos", "Monstruos enemigos al azar", "Gegner zufällig verteilen", "Monstres ennemis aléatoires"),
            SeedOption.RandomSpells => FileText("Randomize monster spells", "Embaralhar magias dos monstros", "Magias de monstruos al azar", "Monsterzauber zufällig", "Sorts des monstres aléatoires"),
            SeedOption.EnemyElements => FileText("Enemy elements", "Elementos dos inimigos", "Elementos enemigos", "Elemente der Gegner", "Éléments des ennemis"),
            SeedOption.StarterMonster => FileText("Starting monster", "Monstro inicial", "Monstruo inicial", "Startmonster", "Monstre de départ"),
            SeedOption.DormantSpells => FileText("Dormant spells awakened", "Magias ocultas despertas", "Magias ocultas despiertas", "Verborgene Zauber erweckt", "Sorts cachés éveillés"),
            SeedOption.MonsterRate => FileText("Monster spawn rate", "Quantidade de monstros", "Cantidad de monstruos", "Monsterhäufigkeit", "Fréquence des monstres"),
            SeedOption.PortableElevators => FileText("Spawn portable elevators", "Elevadores portáteis", "Ascensores portátiles", "Tragbare Aufzüge", "Ascenseurs portables"),
            SeedOption.BarongItems => FileText("Spawn Barong-only items", "Itens exclusivos do Barong", "Objetos exclusivos de Barong", "Nur-Barong-Gegenstände", "Objets réservés au Barong"),
            SeedOption.ItemRate => FileText("Item spawn rate", "Quantidade de itens", "Cantidad de objetos", "Gegenstandshäufigkeit", "Fréquence des objets"),
            SeedOption.Survival => FileText("Survival mode", "Modo sobrevivência", "Modo supervivencia", "Überlebensmodus", "Mode survie"),
            SeedOption.TrapRate => FileText("Trap spawn rate", "Quantidade de armadilhas", "Cantidad de trampas", "Fallenhäufigkeit", "Fréquence des pièges"),
            SeedOption.MonsterDen => FileText("Monster den", "Covil de monstros", "Guarida de monstruos", "Monsterhöhle", "Repaire de monstres"),
            SeedOption.RandomEggs => FileText("Randomize eggs", "Embaralhar ovos", "Huevos al azar", "Eier zufällig", "Œufs aléatoires"),
            SeedOption.RandomStarterItems => FileText("Randomize starting items", "Embaralhar itens iniciais", "Objetos iniciales al azar", "Startausrüstung zufällig", "Objets de départ aléatoires"),
            SeedOption.KohElement => FileText("Koh's element", "Elemento do Koh", "Elemento de Koh", "Kohs Element", "Élément de Koh"),
            SeedOption.StarterElement => FileText("Starting monster's element", "Elemento do monstro inicial", "Elemento del monstruo inicial", "Element des Startmonsters", "Élément du monstre de départ"),
            SeedOption.NoEntryLimit => FileText("No limit on items brought in", "Sem limite de itens na entrada", "Sin límite de objetos al entrar", "Kein Limit beim Betreten", "Sans limite d’objets à l’entrée"),
            SeedOption.BlueCollar => FileText("Start with the Blue Collar", "Começar com o Colar Azul", "Empezar con el Collar Azul", "Mit blauem Halsband starten", "Commencer avec le collier bleu"),
            SeedOption.AllLiftable => FileText("All monsters pushed/lifted", "Empurrar/erguer qualquer monstro", "Empujar/alzar todo monstruo", "Alle Monster schieben/heben", "Pousser/soulever tout monstre"),
            SeedOption.BarongFirstFloor => FileText("Barong on the first floor", "Barong no primeiro andar", "Barong en el primer piso", "Barong im ersten Stock", "Barong au premier étage"),
            SeedOption.NewBalls => FileText("Spawn new spell orbs", "Novos orbes de magia", "Nuevos orbes mágicos", "Neue Zauberorbs", "Nouveaux orbes magiques"),
            SeedOption.SingleRooms => FileText("All single-room floors", "Andares de uma sala só", "Pisos de una sola sala", "Nur Ein-Raum-Etagen", "Étages à salle unique"),
            SeedOption.LevelMinutes => FileText("Enemy levels rise with time", "Nível dos inimigos com o tempo", "Nivel enemigo con el tiempo", "Gegnerlevel steigen mit der Zeit", "Niveau ennemi avec le temps"),
            SeedOption.SecondTowerOpen => FileText("Second tower starts open", "Segunda torre já aberta", "Segunda torre ya abierta", "Zweiter Turm von Anfang an offen", "Seconde tour déjà ouverte"),
            SeedOption.SeededTower => FileText("Seeded tower", "Torre definida pela seed", "Torre según la seed", "Turm nach Seed", "Tour fixée par la seed"),
            SeedOption.FullBlacksmith => FileText("All equipment at the blacksmith", "Todo o equipamento no ferreiro", "Todo el equipo en la herrería", "Alle Ausrüstung beim Schmied", "Tout l’équipement chez le forgeron"),
            _ => string.Empty
        };

        private static string SeedOptionHelp(SeedOption option) => option switch
        {
            SeedOption.Gold => FileText("How much gold you start with, from 0 to 999999.", "Quanto ouro você tem no começo, de 0 a 999999.",
                "Cuánto oro tienes al empezar, de 0 a 999999.", "Wie viel Gold du zu Beginn hast, von 0 bis 999999.", "L’or dont vous disposez au départ, de 0 à 999999."),
            SeedOption.RandomMonsters => FileText(
                "Randomizes which enemies appear on which floors, except Barongs and the tutorial floor. Monsters that can heal themselves do not appear before the 6th floor, and major threats not before the 4th. Levels follow the floor and how dangerous the monster is.",
                "Sorteia quais inimigos aparecem em quais andares, menos os Barongs e o andar do tutorial. Monstros que se curam não aparecem antes do 6º andar, e as grandes ameaças não antes do 4º. O nível segue o andar e o perigo do monstro.",
                "Sortea qué enemigos aparecen en cada piso, salvo los Barong y el piso del tutorial. Los que se curan no aparecen antes del piso 6 y las grandes amenazas no antes del 4. El nivel depende del piso y del peligro del monstruo.",
                "Verteilt die Gegner zufällig auf die Etagen, außer Barongs und der Tutorial-Etage. Monster, die sich heilen, erscheinen nicht vor Etage 6, große Bedrohungen nicht vor Etage 4. Das Level richtet sich nach Etage und Gefährlichkeit.",
                "Répartit les ennemis au hasard, sauf les Barongs et l’étage du tutoriel. Ceux qui se soignent n’apparaissent pas avant l’étage 6, les grandes menaces pas avant le 4. Le niveau suit l’étage et le danger du monstre."),
            SeedOption.RandomSpells => FileText("Changes which spell each kind of monster has.", "Muda a magia que cada tipo de monstro tem.",
                "Cambia la magia de cada tipo de monstruo.", "Ändert, welchen Zauber jede Monsterart hat.", "Change le sort de chaque type de monstre."),
            SeedOption.EnemyElements => FileText(
                "By type: every monster of a kind gets the same new element (all Trolls are wind, for example). Each spawn: every monster gets a random element and keeps its usual spells. Each + spells: the spells take an element drawn for its kind. Monsters wear the colors of their element, as familiars do.",
                "Por tipo: todos os monstros de um tipo ganham o mesmo elemento novo (todos os Trolls de vento, por exemplo). Cada monstro: cada um nasce com um elemento sorteado e mantém as magias normais. Cada + magias: as magias são de um elemento sorteado para o tipo. Os monstros usam as cores do elemento, como os familiares.",
                "Por tipo: todos los de una clase reciben el mismo elemento nuevo (todos los Troll de viento, por ejemplo). Cada monstruo: cada uno nace con un elemento al azar y sus magias normales. Cada + magias: las magias son de un elemento sorteado para su clase. Llevan los colores de su elemento, como los familiares.",
                "Je Art: alle Monster einer Art erhalten dasselbe neue Element (etwa alle Trolle Wind). Je Monster: jedes erscheint mit zufälligem Element und üblichen Zaubern. Je + Zauber: die Zauber haben ein für die Art ausgelostes Element. Monster tragen die Farben ihres Elements wie Vertraute.",
                "Par type : tous les monstres d’un type reçoivent le même nouvel élément (tous les Trolls de vent, par exemple). Par monstre : chacun naît avec un élément au hasard et ses sorts habituels. Chacun + sorts : les sorts ont un élément tiré pour son type. Ils portent les couleurs de leur élément."),
            SeedOption.StarterMonster => FileText("The familiar that joins you at the tower gate.", "O familiar que se junta a você no portão da torre.",
                "El familiar que se une a ti en la puerta de la torre.", "Der Vertraute, der sich dir am Turmtor anschließt.", "Le familier qui vous rejoint à la porte de la tour."),
            SeedOption.DormantSpells => FileText("Monsters with a hidden spell can use it without a fusion.", "Monstros com magia oculta podem usá-la sem precisar de fusão.",
                "Los monstruos con magia oculta pueden usarla sin fusión.", "Monster mit verborgenem Zauber können ihn ohne Fusion einsetzen.", "Les monstres au sort caché peuvent l’utiliser sans fusion."),
            SeedOption.MonsterRate => FileText("How many monsters a floor has and how often new ones arrive.", "Quantos monstros há em cada andar e com que frequência chegam outros.",
                "Cuántos monstruos hay en cada piso y cada cuánto llegan más.", "Wie viele Monster eine Etage hat und wie oft neue kommen.", "Combien de monstres par étage, et à quel rythme d’autres arrivent."),
            SeedOption.PortableElevators => FileText("A rare item. Use it to go one floor up, or throw it at a monster to make it vanish as if it had stepped on a Go up trap. Rarer still while you carry two or more.",
                "Um item raro. Use para subir um andar ou arremesse em um monstro para ele sumir, como numa armadilha de Subida. Fica ainda mais raro se você tiver dois ou mais.",
                "Un objeto raro. Úsalo para subir un piso o lánzalo a un monstruo para que desaparezca, como con una trampa de Subida. Aún más raro si llevas dos o más.",
                "Ein seltener Gegenstand. Benutze ihn, um eine Etage aufzusteigen, oder wirf ihn auf ein Monster, damit es verschwindet. Noch seltener, wenn du zwei oder mehr trägst.",
                "Un objet rare. Utilisez-le pour monter d’un étage, ou lancez-le sur un monstre pour le faire disparaître. Encore plus rare si vous en portez deux ou plus."),
            SeedOption.BarongItems => FileText("Items that only a Barong gives in this tower can also be found on the floor. Rare items become less rare.",
                "Itens que nesta torre só o Barong dá também aparecem no chão. Os itens raros ficam menos raros.",
                "Los objetos que en esta torre solo da un Barong también aparecen en el suelo. Los objetos raros son menos raros.",
                "Gegenstände, die in diesem Turm nur ein Barong gibt, liegen auch am Boden. Seltenes wird weniger selten.",
                "Les objets que seul un Barong donne dans cette tour se trouvent aussi au sol. Les objets rares le sont moins."),
            SeedOption.ItemRate => FileText("How many items lie on each floor. Story items always appear.", "Quantos itens há no chão de cada andar. Itens da história sempre aparecem.",
                "Cuántos objetos hay en cada piso. Los de la historia siempre aparecen.", "Wie viele Gegenstände auf jeder Etage liegen. Storygegenstände erscheinen immer.", "Combien d’objets par étage. Ceux de l’histoire apparaissent toujours."),
            SeedOption.Survival => FileText("The first floor becomes a large room full of useful items: choose there what to carry for the whole run. Nothing lies on the ground on the floors above, so the other item options have no effect.",
                "O primeiro andar vira uma sala grande cheia de itens úteis: escolha ali o que levar para a subida inteira. Nos andares de cima não há nada no chão, e as outras opções de itens não têm efeito.",
                "El primer piso es una gran sala llena de objetos útiles: elige allí qué llevar para toda la subida. En los demás pisos no hay nada en el suelo y las otras opciones de objetos no tienen efecto.",
                "Die erste Etage wird ein großer Raum voller nützlicher Dinge: wähle dort alles für den ganzen Aufstieg. Darüber liegt nichts mehr am Boden, andere Gegenstandsoptionen wirken nicht.",
                "Le premier étage devient une grande salle pleine d’objets utiles : choisissez-y tout pour l’ascension. Il n’y a rien au sol plus haut, et les autres options d’objets sont sans effet."),
            SeedOption.TrapRate => FileText("How many traps each floor has. Very high is double.", "Quantas armadilhas há em cada andar. Muito alta é o dobro.",
                "Cuántas trampas hay en cada piso. Muy alta es el doble.", "Wie viele Fallen jede Etage hat. Sehr hoch ist das Doppelte.", "Combien de pièges par étage. Très élevé, c’est le double."),
            SeedOption.MonsterDen => FileText("How often a room turns out to be a monster den.", "Com que frequência uma sala é um covil de monstros.",
                "Con qué frecuencia una sala es una guarida.", "Wie oft ein Raum eine Monsterhöhle ist.", "À quelle fréquence une salle est un repaire de monstres."),
            >= SeedOption.TrapWarp and < SeedOption.MonsterDen => FileText("How often this trap appears.", "Com que frequência esta armadilha aparece.",
                "Con qué frecuencia aparece esta trampa.", "Wie oft diese Falle vorkommt.", "À quelle fréquence ce piège apparaît."),
            SeedOption.RandomEggs => FileText("Randomizes the monsters found in eggs on each floor, except the Pulunpa egg of the tutorial floor. An egg may hold a Kewne.",
                "Sorteia os monstros dos ovos de cada andar, menos o ovo de Pulunpa do andar do tutorial. Um ovo pode ser de Kewne.",
                "Sortea los monstruos de los huevos de cada piso, salvo el huevo de Pulunpa del tutorial. Un huevo puede ser de Kewne.",
                "Lost die Monster in den Eiern jeder Etage aus, außer dem Pulunpa-Ei der Tutorial-Etage. Ein Ei kann einen Kewne enthalten.",
                "Tire au sort les monstres des œufs de chaque étage, sauf l’œuf de Pulunpa du tutoriel. Un œuf peut contenir un Kewne."),
            SeedOption.RandomStarterItems => FileText("The items of the tutorial floor become a random weapon, shield, spell orb and egg, plus the usual medicinal herb. The egg may hold a Kewne.",
                "Os itens do andar do tutorial viram uma arma, um escudo, um orbe de magia e um ovo sorteados, mais a erva medicinal de sempre. O ovo pode ser de Kewne.",
                "Los objetos del tutorial pasan a ser un arma, un escudo, un orbe mágico y un huevo al azar, más la hierba medicinal. El huevo puede ser de Kewne.",
                "Die Gegenstände der Tutorial-Etage werden zufällig: Waffe, Schild, Zauberorb und Ei, dazu das übliche Heilkraut. Das Ei kann einen Kewne enthalten.",
                "Les objets du tutoriel deviennent une arme, un bouclier, un orbe magique et un œuf au hasard, plus l’herbe médicinale. L’œuf peut contenir un Kewne."),
            SeedOption.KohElement => FileText("Gives Koh an element. A mix magic attack with an element (Flame Sword, for example) then has Koh's element, the spell's and the weapon's.",
                "Dá um elemento ao Koh. Um golpe de Mix Magic com elemento (como a Espada de Fogo) passa a ter o elemento do Koh, o da magia e o da arma.",
                "Da un elemento a Koh. Un golpe de Mix Magic con elemento tiene entonces el de Koh, el de la magia y el del arma.",
                "Gibt Koh ein Element. Ein Mix-Magic-Angriff mit Element hat dann Kohs Element, das des Zaubers und das der Waffe.",
                "Donne un élément à Koh. Une attaque Mix Magic élémentaire a alors l’élément de Koh, celui du sort et celui de l’arme."),
            SeedOption.StarterElement => FileText("The element of your starting familiar. Atypical draws one of the two elements that are not native to it.",
                "O elemento do seu familiar inicial. Atípico sorteia um dos dois elementos que não são os naturais dele.",
                "El elemento de tu familiar inicial. Atípico sortea uno de los dos que no son los suyos.",
                "Das Element deines ersten Vertrauten. Untypisch lost eines der zwei Elemente aus, die nicht seine eigenen sind.",
                "L’élément de votre premier familier. Atypique tire l’un des deux éléments qui ne sont pas les siens."),
            SeedOption.NoEntryLimit => FileText("Normally you can take only 5 items and familiars into the tower. This removes the limit: take as many as your bag holds.",
                "Normalmente só é possível entrar na torre com 5 itens e familiares. Isto tira o limite: leve tudo o que couber na bolsa.",
                "Normalmente solo puedes entrar con 5 objetos y familiares. Esto quita el límite: lleva todo lo que quepa en la bolsa.",
                "Normalerweise darfst du nur 5 Gegenstände und Vertraute mitnehmen. Ohne Limit nimmst du mit, was in die Tasche passt.",
                "Normalement, on n’entre qu’avec 5 objets et familiers. Sans limite, emportez tout ce que le sac peut contenir."),
            SeedOption.BlueCollar => FileText("Start with the Blue Collar, which lets a second familiar fight beside you.", "Comece com o Colar Azul, que deixa um segundo familiar lutar ao seu lado.",
                "Empieza con el Collar Azul, que permite llevar un segundo familiar.", "Beginne mit dem blauen Halsband für einen zweiten Vertrauten.", "Commencez avec le collier bleu, pour un second familier."),
            SeedOption.AllLiftable => FileText("Koh can push and try to pick up every kind of monster. Picking one up still fails 3 times in 8.",
                "Koh pode empurrar e tentar erguer qualquer tipo de monstro. Erguer ainda falha 3 em cada 8 vezes.",
                "Koh puede empujar e intentar alzar cualquier monstruo. Alzarlo aún falla 3 de cada 8 veces.",
                "Koh kann jede Monsterart schieben und hochzuheben versuchen. Das Heben misslingt weiterhin in 3 von 8 Fällen.",
                "Koh peut pousser et tenter de soulever tout monstre. Soulever échoue encore 3 fois sur 8."),
            SeedOption.BarongFirstFloor => FileText("A Barong takes the place of the Pulunpa on the tutorial floor. If you skip Kewne's explanation, it waits near the entrance.",
                "Um Barong fica no lugar do Pulunpa do andar do tutorial. Se você pular a explicação do Kewne, ele espera perto da entrada.",
                "Un Barong ocupa el lugar del Pulunpa del tutorial. Si te saltas la explicación de Kewne, espera cerca de la entrada.",
                "Ein Barong ersetzt den Pulunpa der Tutorial-Etage. Überspringst du Kewnes Erklärung, wartet er nahe dem Eingang.",
                "Un Barong remplace le Pulunpa du tutoriel. Si vous passez l’explication de Kewne, il attend près de l’entrée."),
            SeedOption.NewBalls => FileText("The Advanced Healing, Water Burst and Mighty Wind orbs can be found in the tower and work like their spells.",
                "Os orbes de Cura Avançada, de Rajada de Água e de Vento Poderoso aparecem na torre e funcionam como as magias deles.",
                "Los orbes de curación avanzada, de ráfaga de agua y de viento poderoso aparecen en la torre y funcionan como sus magias.",
                "Die Orbs der großen Heilung, des Wasserschwalls und des mächtigen Windes liegen im Turm und wirken wie ihre Zauber.",
                "Les orbes de soin avancé, de rafale d’eau et de vent puissant se trouvent dans la tour et agissent comme leurs sorts."),
            SeedOption.SingleRooms => FileText("Every random floor is one big room.", "Todo andar aleatório é uma sala grande.", "Todo piso aleatorio es una gran sala.",
                "Jede zufällige Etage ist ein einziger großer Raum.", "Chaque étage aléatoire est une seule grande salle."),
            SeedOption.LevelMinutes => FileText("Enemies gain one level each time this many minutes pass inside the tower. Leaving the tower starts it over. 0 turns it off.",
                "Os inimigos ganham um nível a cada tantos minutos dentro da torre. Sair da torre recomeça a contagem. 0 desliga.",
                "Los enemigos suben un nivel cada tantos minutos dentro de la torre. Salir reinicia la cuenta. 0 lo desactiva.",
                "Gegner steigen nach jeweils so vielen Minuten im Turm um ein Level. Verlassen setzt es zurück. 0 schaltet es aus.",
                "Les ennemis gagnent un niveau toutes les tant de minutes dans la tour. En sortir remet à zéro. 0 désactive."),
            SeedOption.SecondTowerOpen => FileText("The second tower can be entered without defeating Beldo.", "Dá para entrar na segunda torre sem derrotar o Beldo.",
                "Se puede entrar en la segunda torre sin vencer a Beldo.", "Der zweite Turm ist ohne Sieg über Beldo betretbar.", "On peut entrer dans la seconde tour sans vaincre Beldo."),
            SeedOption.SeededTower => FileText("The layout, first monsters, traps and items of each floor come from the seed, the floor and how many times you entered the tower.",
                "O mapa, os primeiros monstros, as armadilhas e os itens de cada andar vêm da seed, do andar e de quantas vezes você entrou na torre.",
                "El mapa, los primeros monstruos, las trampas y los objetos dependen de la seed, el piso y tus visitas a la torre.",
                "Aufbau, erste Monster, Fallen und Gegenstände jeder Etage hängen von Seed, Etage und Anzahl deiner Besuche ab.",
                "Le plan, les premiers monstres, les pièges et les objets dépendent de la seed, de l’étage et du nombre de visites."),
            SeedOption.FullBlacksmith => FileText("The blacksmith sells every sword, shield and spell orb from the start.", "O ferreiro vende todas as espadas, escudos e orbes de magia desde o começo.",
                "La herrería vende todas las espadas, escudos y orbes mágicos desde el principio.", "Der Schmied verkauft von Anfang an alle Schwerter, Schilde und Zauberorbs.",
                "Le forgeron vend dès le début toutes les épées, tous les boucliers et tous les orbes magiques."),
            _ => string.Empty
        };

        private static string SeedRateName(int rate) => rate switch
        {
            1 => FileText("None", "Nenhuma", "Ninguna", "Keine", "Aucun"),
            2 => FileText("Low", "Baixa", "Baja", "Niedrig", "Faible"),
            4 => FileText("High", "Alta", "Alta", "Hoch", "Élevée"),
            5 => FileText("Very high", "Muito alta", "Muy alta", "Sehr hoch", "Très élevée"),
            _ => FileText("Normal", "Normal", "Normal", "Normal", "Normale")
        };

        // Monsters never disappear altogether: 1 and 2 are both "less".
        private static string SeedMonsterRateName(int rate) => rate == 1
            ? FileText("Very low", "Muito baixa", "Muy baja", "Sehr niedrig", "Très faible") : SeedRateName(rate);

        private static string SeedFrequencyName(int value) => value switch
        {
            1 => FileText("Off", "Desligada", "No", "Aus", "Non"),
            2 => FileText("Less", "Menos", "Menos", "Weniger", "Moins"),
            4 => FileText("More", "Mais", "Más", "Mehr", "Plus"),
            _ => FileText("Average", "Média", "Media", "Mittel", "Moyen")
        };

        private static string SeedElementName(int element) => element switch
        {
            1 => FileText("Fire", "Fogo", "Fuego", "Feuer", "Feu"),
            2 => FileText("Water", "Água", "Agua", "Wasser", "Eau"),
            3 => FileText("Wind", "Vento", "Viento", "Wind", "Vent"),
            4 => FileText("Random", "Sorteado", "Al azar", "Zufällig", "Aléatoire"),
            5 => FileText("Atypical", "Atípico", "Atípico", "Untypisch", "Atypique"),
            _ => FileText("Normal", "Normal", "Normal", "Normal", "Normal")
        };

        private string SeedValueText(SeedOption option, int value) => option switch
        {
            SeedOption.MonsterRate => SeedMonsterRateName(value),
            SeedOption.ItemRate or SeedOption.TrapRate => SeedRateName(value),
            >= SeedOption.TrapWarp and <= SeedOption.MonsterDen => SeedFrequencyName(value),
            SeedOption.EnemyElements => value switch
            {
                1 => FileText("By type", "Por tipo", "Por tipo", "Je Art", "Par type"),
                2 => FileText("Each spawn", "Cada monstro", "Cada monstruo", "Je Monster", "Par monstre"),
                3 => FileText("Each + spells", "Cada + magias", "Cada + magias", "Je + Zauber", "Chacun + sorts"),
                _ => FileText("Normal", "Normais", "Normales", "Normal", "Normaux")
            },
            SeedOption.DormantSpells => value switch
            {
                1 => FileText("Starting type", "Tipo inicial", "Tipo inicial", "Startart", "Type initial"),
                2 => FileText("All", "Todos", "Todos", "Alle", "Tous"),
                _ => FileText("Normal", "Normal", "Normal", "Normal", "Normal")
            },
            SeedOption.KohElement => value == 0 ? FileText("None", "Nenhum", "Ninguno", "Keines", "Aucun") : SeedElementName(value),
            SeedOption.StarterElement => SeedElementName(value),
            SeedOption.StarterMonster => FindEggSpecies(value > 0 ? value : (int)AzureDreams.Core.MonsterSpecies.KEWNE)?.name ?? "Kewne",
            SeedOption.LevelMinutes => value == 0 ? FileText("Off", "Desligado", "No", "Aus", "Non") : $"{value} min",
            _ => value.ToString()
        };

        private string SeedRowName(SeedOption option) => option switch
        {
            SeedOption.MonsterDen => SeedOptionName(option),
            >= SeedOption.TrapWarp and < SeedOption.MonsterDen => TrapDisplayName(SeedTrapEffect(option)),
            _ => SeedOptionName(option)
        };

        internal static TowerTrapEffect SeedTrapEffect(SeedOption option) => option switch
        {
            SeedOption.TrapWarp => TowerTrapEffect.Warp, SeedOption.TrapSlam => TowerTrapEffect.Slam,
            SeedOption.TrapFrog => TowerTrapEffect.Frog, SeedOption.TrapPrison => TowerTrapEffect.Prison,
            SeedOption.TrapUpheaval => TowerTrapEffect.Upheaval, SeedOption.TrapGoUp => TowerTrapEffect.GoUp,
            SeedOption.TrapSleep => TowerTrapEffect.Sleep, SeedOption.TrapGoDown => TowerTrapEffect.GoDown,
            SeedOption.TrapSeal => TowerTrapEffect.Seal, SeedOption.TrapReversal => TowerTrapEffect.Reversal,
            SeedOption.TrapStench => TowerTrapEffect.Stench, SeedOption.TrapChaos => TowerTrapEffect.Chaos,
            SeedOption.TrapBlinder => TowerTrapEffect.Blind, SeedOption.TrapBump => TowerTrapEffect.Bump,
            SeedOption.TrapRust => TowerTrapEffect.Rust, SeedOption.TrapSlow => TowerTrapEffect.Slow,
            SeedOption.TrapBomb => TowerTrapEffect.Bomb, SeedOption.TrapPoison => TowerTrapEffect.Poison,
            _ => TowerTrapEffect.Crack
        };

        private static string SeedCreateLabel => FileText("Create Seed", "Criar seed", "Crear seed", "Seed erstellen", "Créer une seed");
        private static string SeedSavedLabel => FileText("Saved seeds", "Seeds salvas", "Seeds guardadas", "Gespeicherte Seeds", "Seeds enregistrées");
        private static string SeedItemsLabel => FileText("Starting items", "Itens iniciais", "Objetos iniciales", "Startgegenstände", "Objets de départ");
    }
}
