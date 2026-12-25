"""Hand-read tables for extract_japanese_localization.py (names, pool orders and pages whose split differs)."""

# Groups whose instructions match but whose lines do not.
REJECT = {0x669006, 0x6F681F, 0x67B175}

# US group offset -> (first page, end page, first Japanese sentence, end sentence).
PAGES = {
    0x43D14E: [(0, 1, 0, 1), (1, 2, 1, 2), (2, 3, 3, 4), (3, 4, 2, 3), (4, 5, 4, 6), (5, 6, 6, 7), (6, 7, 7, 8), (7, 8, 8, 9),
               (8, 9, 9, 10), (9, 10, 11, 12), (10, 11, 12, 13), (11, 12, 13, 14), (12, 13, 14, 15), (13, 14, 15, 16)],
    0x569981: [(0, 1, 0, 1), (1, 2, 1, 2), (2, 4, 2, 4)],
    0x569B84: [(1, 2, 0, 1), (2, 4, 1, 3)],
    0x56B53A: [(0, 2, 0, 1), (2, 4, 1, 2), (4, 5, 2, 3), (5, 6, 3, 4), (6, 8, 4, 5), (8, 10, 5, 6)],
    0x56BD62: [(0, 2, 0, 1), (2, 4, 1, 2), (4, 5, 2, 4), (5, 7, 4, 6)],
    0x56C106: [(0, 2, 0, 1), (2, 4, 1, 2), (4, 5, 2, 3), (5, 7, 3, 4), (7, 9, 4, 5), (9, 11, 5, 6)],
}

SPECIES = dict(zip(
    ("Hikewne Kewne Dragon Kid Ifrit Flame Grineut Griffon Saber Snowman Ashra Arachne Battnel Nyuel Death Clown Univern Unicorn "
     "Metal Block Pulunpa Troll Noise U-Boat Baloon Dreamin Blume Volcano Cyclone Manoeva Barong Picket Kraken Weadog Stealth Viper "
     "Naplass Zu Mandara Killer Garuda Glacier Tyrant Golem Maximum").split(),
    ("ハイキューン キューン ドラゴン キッズ イーフリート フレイム グリニュート グリフォン サーベル サスカッチ アシュラ アラクネ バトニュエル ニュエル デスゲイル カゼキリ "
     "ユニバーン ユニシャポー メタル マテリアル プルンパ トロル ノイズ サブマリン バルーン ナイトメア ブルーメ ヴォルカノ サイクロン マネーバ バロン スーベニア クラーケン "
     "ガーディアン ソイルシザー ヴァイパー ナップラス ズー マンダラ キラー ガルーダ グレイシャー ベヒーモス ゴーレム グランモンス").split()))
SMALL_MONSTERS = {"Frog": "ナマケガエル", "Takopoo": "タコプー", "Mushrom": "マシュロム", "Maliling": "マリリン", "Soilclaw": "ソイルクロー", "Salamander": "サラマンダ"}

PEOPLE = {"Guy": "ガイ", "Wreath": "リース", "Weedy": "ウェディ", "Ghosh": "ゴーシュ", "Selfi": "セルフィ", "Patty": "パティ", "Fur": "ファー", "Mia": "ミア",
          "Nico": "ニコ", "Vivian": "ビビアン", "Cherrl": "チェリル", "Pen": "ペン", "Fon": "フォン", "Barry": "バリー", "Beldo": "ベルド", "Okami": "オカミ",
          "Barten": "バーテン", "Wotta": "ウォッタ", "Silver": "シルバー", "Jorda": "ヨダ和尚", "Dr. Hal": "ハル教授", "Tonka": "トンカ", "Hush": "ハッシュ",
          "Nadia": "ナディア", "Coppe": "コッペ", "Isaac": "イサク", "Etto": "エット", "Romi": "ロミ", "Shin": "シン", "Dai": "ダイ", "Chero": "セロひき",
          "Dar": "ダー", "Bet": "ベット", "Kikka": "キッカ", "Kicca": "キッカ", "Shiela": "シイラ", "Master": "魔物屋", "Aunt": "おばさん", "Uncle": "おじさん",
          "Grandpa": "じいさん", "Dodo": "ド坊", "Koh": "コウ", "Monsbaiya": "モンスバイア", "Hunter": "ハンター", "Butler": "執事"}

FURNITURE = ("trophy telephone booster aura_bike shoes trousers jacket vest light range washer fridge tv something sculpture poster "
             "scrolls painting wallpaper_3 wallpaper_2 wallpaper_1 stuffed_deer tiger_fur carpet_3 carpet_2 carpet_1 plant bonsai table canopy bed").split()

DISHES = {"Fried Prawn": "えびフライ", "Fried Rice": "チャーハン", "Curry": "カレー", "Green Sushi": "緑の寿司", "Yellow Sushi": "黄色の寿司", "Blue Sushi": "青い寿司",
          "Red Sushi": "赤い寿司", "Special": "スペシャル", "Beef Rice": "牛どん", "Shining Prawn": "光えびフライ", "Chicken": "焼き鳥", "Spiral Rice": "スパイラルチャーハン",
          "Crystal Curry": "水晶カレー", "Cutlet": "ズロロカツ", "Sandsand": "サンドサンド", "Tofu": "ヒヤヤッコ", "Soy Beans": "ナットー", "Rice": "ゴハン"}

# kind, ids in pool order, first text of the block, strings per record (3 when a second-tower name follows).
ITEM_POOLS = (
    (6, (3, 2, 1), "帰還の魔法陣", 2),
    (12, (6, 7, 4, 5, 3), "魔物が大好きなおいしい肉", 2),
    (1, tuple(range(14, 0, -1)), "目が見えるようになる草。", 3),
    (2, (10, 8, 7, 6, 5, 4, 3, 2, 1), "これを食べた魔物の魔力が尽きて", 3),
    (3, tuple(range(10, 0, -1)), "食べると運が上がる種。", 3),
    (4, (17, 14, 13, 12, 11, 9, 8, 7, 6, 5, 4, 3, 2, 1), "敵を攻撃する酸の雨", 3),
    (5, tuple(range(7, 0, -1)), "フロアに落ちているアイテム", 3),
    (7, (3, 2, 1), "使い魔を自分の周りに", 3),
    (8, (2, 1), "現在の階層を見渡す", 3),
    (9, (5, 4, 3, 2, 1), "アイテムの位置が分かる", 3),
    (10, (3, 2, 1), "玉の使用回数を", 2),
)

# Page -> how its paragraphs start.
BOOK = {
    "Kewne": "数百年前に|種族名の由来", "Dragon": "その知名度|野性のドラゴン", "Kid": "モンスバイア地方では、キッズ|卵からかえした", "Ifrit": "炎を司る魔神|体内に炎",
    "Flame": "火の粉から|見た目は鎧", "Grineut": "グリフォンが、長く|翼は腕に", "Griffon": "本来、岩山|崖の上から", "Troll": "色々なもの|しかしその賢さ",
    "Baloon": "特定の巣|風船の様な", "Volcano": "火山に集団|体内に蓄えた", "Barong": "どんな物質|本来群れ", "Weadog": "大昔から|魔物たちを手|一説には",
    "Naplass": "居眠りが|眠りを妨げ", "Killer": "両腕に巨大", "Tyrant": "「砂漠の", "Maximum": "魔物の塔で生まれ|塔の最上階付近",
    "Saber": "サスカッチが成長|サーベルという", "Snowman": "極寒の雪山|非常に人なつ", "Ashra": "アラクネが年月|３つの顔", "Arachne": "８本の|アラクネの棲ん",
    "Battnel": "ニュエルを戦闘用|ニュエルが卓越", "Nyuel": "砂漠を渡る|環境に対する", "Pulunpa": "最も弱く|昔は草原", "U-Boat": "潜水艦の|魔物の塔では、特殊",
    "Blume": "巨大な食虫|花言葉", "Manoeva": "アメーバの|見たものに", "Kraken": "イカに似た|全身に電気", "Viper": "毒蛇と|爪や牙に|卵が大好物",
    "Mandara": "集団で村|独自の言葉", "Glacier": "大きな特徴は|恐ろしげな", "Takopoo": "よく磯の|普通のタコ|食用にも", "Mushrom": "朽ちた木|人に害を",
    "Death": "カゼキリの成長|外見は人形", "Clown": "主に渓谷|空中を高速", "Univern": "ユニシャポーが成長|親子の", "Unicorn": "体中に横縞|子供の頃は",
    "Metal": "マテリアルの攻撃|マテリアルよりも", "Block": "金属の体|人間にも非常", "Noise": "音楽好き|もしも森", "Dreamin": "人間に悪夢|主に夜間",
    "Cyclone": "大きな一つ目", "Picket": "盗みが大好き|一見何の", "Stealth": "硬い甲羅|はさみを|また、甲羅", "Zu": "ライオンと|敵を見ると|通常は湿地帯",
    "Garuda": "体は半分|下半身の", "Golem": "魔法使いによって|動きは鈍重", "Maliling": "球状に|転がること", "Soilclaw": "ソイルシザーと|地中のゴミ|やさしい性格",
    "Hikewne": "元はキューン|世界をも", "Frog": "学名モンス|昔は魔術"}

# The pool keeps a line shared by several pages once (with Weadog's page): the opening of these two.
OPENING = {"Garuda": "大昔から魔物の塔を守る魔物の一種。何故守っているのかは不明。\n", "Golem": "大昔から魔物の塔を守る魔物の一種。\n"}

# The string pool stores a repeated last line once; these pages lost theirs when it is read backwards.
SHARED = {"生物だと思": "われる。", "効果があ": "る。", "横縞の有る": "魔物。", "恐れら": "れている。", "かもしだして": "いる。", "しまってい": "る。", "見かけられ": "る。",
          "バトニュエルで": "ある。", "であ": "る。", "魔物で": "ある。"}

# Names of the records whose text sits in SLPM_860.47 (same order as SLUS_006.14 0x80073414).
EQUIPMENT = {
    (2, 9): "オリームの実", (10, 1): "研錬の赤い砂", (12, 11): "美顔薬", (12, 12): "バラの花束", (12, 13): "ハンドバッグ", (12, 14): "ルビィの指輪", (12, 15): "あひるのガー",
    (13, 1): "グルの油壷", (13, 2): "水のメダル", (13, 3): "たこやき", (13, 4): "オルゴール", (13, 6): "青いケープ",
    (14, 1): "銅貨", (14, 2): "銀貨", (14, 3): "金貨",
    (15, 1): "金の剣", (15, 2): "銅の剣", (15, 3): "鉄の剣", (15, 4): "ハガネの剣", (15, 5): "烈火の剣", (15, 6): "吹雪の剣", (15, 7): "疾風の剣", (15, 8): "分裂封じの剣",
    (15, 9): "暗黒剣", (15, 10): "聖なる剣", (15, 12): "父の剣", (15, 13): "トロルの刀", (15, 14): "ハンマー", (15, 15): "ボウガン",
    (16, 1): "木の杖", (16, 2): "しこみ杖", (16, 3): "命の杖", (16, 4): "金縛りの杖", (16, 5): "金の杖", (16, 6): "紅蓮の杖", (16, 7): "流水の杖", (16, 8): "電光の杖", (16, 9): "封印の杖",
    (17, 1): "木の盾", (17, 2): "皮の盾", (17, 3): "鏡の盾", (17, 4): "銅の盾", (17, 5): "鉄の盾", (17, 6): "ハガネの盾", (17, 7): "ダイヤの盾", (17, 8): "灼熱の盾", (17, 9): "凍氷の盾",
    (17, 10): "大地の盾", (17, 11): "命ある盾"}

# Descriptions the remake kept as they were on the disc (None = the one read from the pool with its name).
DESCRIPTIONS = {
    (1, 2): None, (1, 3): None, (1, 8): None, (1, 9): None, (1, 10): None, (1, 13): None, (1, 14): None,
    (4, 1): None, (4, 2): None, (4, 3): None, (4, 4): None, (4, 5): None, (4, 6): None, (4, 7): None, (4, 8): None, (4, 9): None, (4, 12): None, (4, 13): None,
    (4, 14): None, (4, 17): None, (5, 5): None, (5, 6): None, (5, 7): None, (9, 1): None, (9, 2): None, (9, 3): None, (9, 4): None, (9, 5): None,
    (12, 11): "お肌をツルツルにするクリームだ。男の俺には必要の無い薬だ。", (12, 12): "ゴーシュが、よく女の子にプレゼントしてるやつだ。",
    (12, 13): "女の子に人気のタイプのバッグだ。俺が使うのは恥ずかしいぞ。", (12, 14): "ルビィは自分の情熱を伝えたい時に相手に贈る宝石らしい・・・。誰が決めたんだ？",
    (12, 15): "あひるのガーだ。・・・かわいい。", (13, 1): "風車に使用する油のたっぷり入った壷。", (13, 2): "プールから盗まれていた、水をきれいにするメダル。これさえあれば・・・。",
    (13, 4): "心地よい音色を奏でる小さなオルゴール。", (13, 6): "古びた青いケープだ。着れそうにないぞ。",
    (14, 1): "銅製のコイン。価値は低い。", (14, 2): "銀製のコイン。中くらいの価値。", (14, 3): "金製のコイン。価値は高い。",
    (15, 1): "金でコーティングされた高価な剣。攻撃力 1", (15, 2): "銅製のごく普通の剣。攻撃力 2", (15, 3): "鉄製の剣。攻撃力 3", (15, 4): "ハガネ製のとても硬い剣。攻撃力 4",
    (15, 5): "火の属性を持つ剣。攻撃力 5", (15, 6): "水の属性を持つ剣。攻撃力 5", (15, 7): "風の属性を持つ剣。攻撃力 5", (15, 8): "急所を斬り付けて分裂をさせない剣。攻撃力 5",
    (15, 9): "のろわれた剣。攻撃力 10", (15, 10): "神の加護を受けた聖なる剣。攻撃力 7", (15, 12): "父のかたみの剣。ソウルシューター。攻撃力 8",
    (15, 13): "盾を避けて、直接攻撃できるショーテルという種類の刀。トロルタイプ専用の武器。", (15, 14): "棒の先に鉄球のついたメイスという種類の武器。トロルタイプ専用の武器。",
    (15, 15): "わずかな力で矢を発射できる遠距離用の武器。トロルタイプ専用の武器。", (16, 1): "木製の杖。攻撃力 1", (16, 2): "研錬の赤い砂で鍛えることができる杖。攻撃力 1",
    (17, 4): "銅製の盾。防御力 4", (17, 5): "鉄製の盾。防御力 5", (17, 6): "ハガネ製のとても硬い盾。防御力 6"}

# Spell table at SLPM_860.47, elemental forms included.
_spells = (
    "Breath ア・ブレス NeaBreath ネアブレス NoaBreath ノアブレス Sled ア・スレッド NeaSled ネアスレッド NoaSled ノアスレッド Brid ア・ブリッド NeaBrid ネアブリッド NoaBrid ノアブリッド "
    "Rise ア・ライズ NeaRise ネアライズ NoaRise ノアライズ Poison ア・ポイズン NeaPoison ネアポイズン NoaPoison ノアポイズン DeaWall デアウォール DeWall デ・ウォール DeoWall デオウォール "
    "DeaMirror デアミラー DeMirror デ・ミラー DeoMirror デオミラー DeaRock デアロック DeRock デ・ロック DeoRock デオロック DeaHeal デアヒール DeHeal デ・ヒール DeoHeal デオヒール "
    "DeaForth デアフォース DeForth デ・フォース DeoForth デオフォース LaBlind ラオブライン LeBlind レオブライン LoBlind ロ・ブライン LaBind ラオバインド LeBind レオバインド LoBind ロ・バインド "
    "LaSleep ラオスリープ LeSleep レオスリープ LoSleep ロ・スリープ LaDown ラオダウン LeDown レオダウン LoDown ロ・ダウン LaGrave ラオグレイブ LeoGrave レオグレイブ LoGrave ロ・グレイブ").split()
SPELLS = dict(zip(_spells[::2], _spells[1::2]))
SPELLS.update({"Acid Rain": "ヲ・アシッド", "Dark Wave": "ヲ・ラヲラ", "Flay Finger": "フレイフィンガー", "Ice Finger": "アイスフィンガー", "Thunder Finger": "エレクフィンガー",
               "Flame Sword": "フレイムソード", "Blizzard Sword": "ブリザードソード", "Wind Cutter": "ウインドカッター", "Heat Wave": "ヒートウェイブ", "Snow Wave": "スノーウェイブ",
               "Thunder Wave": "サンダーウェイブ", "Burning Blade": "バーンブレード", "Aqua Blade": "アクアブレード", "Thunder Blade": "サンダーブレード", "Fire Shoot": "ファイアシュート",
               "Snow Shoot": "スノーシュート", "Gaia Shoot": "ガイアシュート", "Mt. Burn": "マウンテンバーン", "Aqua Wheel": "アクアホイール", "Earth Shaker": "アースクエイク",
               "Dark Shoot": "ダークシュート"})

# Short lines several people say, and pages cut badly: read against both discs. None = no official text.
REVIEWED = {
    "Come again!": "また、来てくれよな。", "Good Luck!": "頑張ってこいよ！", "Good luck.": "がんばってね。", "Good-bye.": "さよなら。",
    "Guy": "ガイ", "Guy...": "あなた・・・・。", "selfi": "セルフィ", "Selfi": "セルフィ", "Ha Ha Ha.": "ははははっ。", "Ha ha ha.": "ははははっ。", "Ha, ha, ha...": "ははははっ。",
    "He, he, he.": "へへへっ。", "Hi {name}!": "おお、{name}。", "Hi!  {name}!": "あぁっ！{name}！", "Hmm.  {name}...": "ふーん。{name}って・・・。",
    "Huh!?": "えっ？", "Huh...": "フン。", "Huh?": "えっ？", "Huh???": "ハァ？？？", "I'd feel lonelier.": "余計に心細くなるぞ。",
    "I'll tell you one more time, so make sure you listen well.": "もう一度だけ言うから、ちゃんと聞いておくのだぞ。",
    "I’ll tell you one more time, so make sure you listen well.": "もう一度だけ言うから、ちゃんと聞いておくのだぞ。",
    "If you try to enter with too many items, the entrance of the tower will close, not allowing you to enter.": "たくさんのアイテムを持って入ろうとすると、塔の入り口は、その者をこばむ。",
    "Mumble, mumble, mumble, mumble...": "ぶつぶつぶつぶつ・・・", "Mumble, mumble... Mumble, mumble...": "ぶつぶつ・・・ぶつぶつ・・・",
    "Yes": "はい", "Yes.": "うん。", "Yes!": "うん！", "Yes?": "うん？", "No": "いいえ", "No.": "いいや。", "Nope.": "違うぞ。", "No way!": "いやだよ。", "No way.": "いやだよ。",
    "Of course": "もちろん。", "Of course!": "もちろんさ！", "Of course.": "もちろん。", "Oh!": "わっ！", "Oh.": "ふーん。", "Oh...": "そう・・・。", "Really?": "本当？",
    "Oh, hi {name}.": "あらっ。{name}くん。", "Yeah, I guess you're right.\nJust a fragment of my imagination.": "そうだよね。\nちょっとした想像。",
    "Thank you very much!": "ありがとうございました。", "Thank you very much.": "ありがとうございます。", "Thank you": "ありがとう。", "Thank you.": "ありがとう。", "Thanks!": "サンキュ！", "Thanks.": "サンキュ。",
    "That's right.": "そうだぞ。", "That’s right.": "その通り。", "[That’s right!]": "［そうだぞ。］", "There.": "ほれ。", "Welcome.": "いらっしゃい。", "Welcome.  {name}.": "いらっしゃい。{name}。",
    "What is it!?": "なんだ？", "What is it?": "なんだ？", "What?": "えっ？", "What’s the matter?": "なんだ？", "Why?": "どうして？", "You're kidding.": "えぇーウソぉ！",
    "Yes, yes.\nCome on, come on, aaaah,\nawww, almost.\nOh, {name}.": "いいわっ。\nきてー、きてきて、きてー。\nあぁーん、惜しい。\nあら、{name}くん。",
    "You're absolutely right.": "その通りでございます。", "You're right.": "そうだな。", "Yup!": "だよー！", "Eeeeeek!": "きゃーーーーーーーー。", "Ahhh.": "きゃーっ！！",
    "giggle...": "うふふっ♥", "... giggle...": "うふふっ♥", "Giggle.": "ふふふっ。", "giggle.": "ふふふっ。",
    "What would you like to do?": "今日はどうする？", "You don't have enough gold.": "お金が足りないぞ。", "You don't have enough money.": "お金が足りないぞ。",
    "You don’t have enough money.": "お金が足りないぞ。", "Actually quite interesting.": "ある意味、面白いぞ。",
    "a daughter of the noble Rode family.\nHa ha ha ha.": "由緒ある、ロード家の娘である私と違って。\nほほほほほっ。",
    "Ho, ho, ho, ho. With a memento of his father, the great monster tamer,": "ふぉっふぉっふぉっ。魔物使いだった父親の形見を手に、",
    "Is that so... you know, I was with Ghosh until just moments ago.": "そう・・・。さっきまで、ゴーシュくんといたのよ。",
    "The netherworld... Sealed by the blood of a monster tamer...": "結界か・・・魔物使いの血による封印・・・。",
    "I don't have cash right now.": "今、手持ちがないんだ。", "What kind of feeling?": "どんな気持ちだ？", "Should I get you a doctor?": "医者を呼ぼうか？",
    "Huh!? Wh... what's this!? It's his cape! This cape belongs to him... I know for sure...":
        "なんだい？\nこっ・・・これは？！\nあの人の、青のケープ。\n私の大切なあの人の・・・\n私が間違えるはずがないわ。",
    "Oh, you're awake.": "やあ、気が付いたかい？", "You are about to be reborn.": "君は今から生まれ変わるんだよ。", "All you can decide on is your name.": "君が、決められるのは名前だけ。",
    "What star you will be born under can only be determined by God.": "どんな星の下に生まれるかは、神様が決める事。",
    "Please hurry up and decide. I want to finish my job and take a nap.": "さあ、はやいとこ決めてくれ。さっさと仕事をすませて昼寝がしたいんだ。",
    "Well then, I shall donate {0} G.": "ならば、私は{0}G寄付させていただこう。", "By the way, are you interested in entertainment, {name}?": "ところで、{name}は芸能には興味ある？",
    "I'm uneasy about the way he looked at me, so I'm going right back to the hospital.": "くやしいから、もう病院にもどるね。", "See you later, {name}.": "またね、{name}くん。",
    "(got octopus ball.)": "（タコ焼きを手に入れた。）", "Don't you have any money?\nWell it's alright, take it,\nyou thief!": "・・・って、金がないのかい。まあいいや。もってけどろぼう！",
    "Sure. Give me that cute book.": "見るぞ。", "SAVE DATA": "セーブデータ",
    "As you know, this city has many hunters.\nYou never know when someone's going to get injured and run to the hospital.": "この、街はハンターが多いでしょ。",
    "You've got to be alert 24 hours a day.\nSo there's really no time, day or night, that I can actually rest.":
        "24時間、いつケガ人が病院に運ばれて来るか分からないの。\nだから、休みらしい休みが無いの。",
    # The disc jokes about liking little girls here; the US line is used instead.
    "A sculpture of a Venus.": "ヴィーナスの彫刻だ。", "Sculpture": "彫刻",
    "Face enemy monsters and attack with [{0}]!": None, "General Store · Fur": None, "On top of that, I hear you built that {0} recently.": None}

# Second-tower names, lines the remake joins or cuts differently, and lines that named the PlayStation buttons,
# put together by hand from the disc. None = a wrong pair; JapaneseMenu.json has the text.
REVIEWED.update({
    "Haw! I can see the perfect woman for you! That woman is a bit on the vicious side, but is very kind hearted... you could say she's a healthy and pretty woman. To have her notice you, you must support her dream. You might think of her as a hard-to-handle tomboy, but deep inside there is no doubt she is very much a lady. Sometimes you can't see the forest for the trees. Pay special attention to that.": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！その女性はちょっと乱暴だけど、やさしい・・・そうね健康美少女って感じかしら。彼女をふりむかせるにはまず彼女の夢をサポートしてあげることかしらね。雑な男女・・・なんて思ってるかもしれないけど中味はしっかり女の子ちゃんなの。近くにいすぎると、見えないものってありますわよね。そのことに気を付けてやって下さい。",
    "Haw! I can see the perfect woman for you right here in my crystal ball! Ironically, I can also see the [Flame of Destiny] with it. It may be that this person is a sister of your arch rival. To have her notice you, your manliness might be the key. A location of beauty, such as the fountain at the park, may be the place fit for her.": "ンマ！！貴方様にピッタリちゃんな女性が私の水晶球に見えましたわ！皮肉なことですがそれと同時に「宿命の炎」も見えます。もしかしたらその女性は貴方様の宿敵の兄妹であったりするかも。彼女をふりむかせるには、一言でいえばそうね・・・男らしさってところかしら。まあ公園の噴水のような美しい場所ならば彼女にもふさわしいと思いますけれど。",
    "Haw! I can see the perfect woman for you! That woman appears to have a realistic sense of spending, and may often be saying things that upset you. The person is very shy, and hides her true feelings. Your lucky item is octopus dumplings. Good luck!": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！その女性とは、財布の紐は硬そうで、普段貴方様に憎まれ口を叩いてしまう・・・ずいぶん恥ずかしがり屋ちゃんのようね。それで思ってもいないことを口にしてしまうこともあるようよ。ラッキーアイテムは「たこやき」。がんばってね。",
    "Haw! I can see the perfect woman for you! She is a very family oriented and clear minded person. She will be an excellent wife! To have her notice you, bring out the motherhood side of her. Eating everything on your plate is a main ingredient to your good health.": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！家庭的でずいぶんとしっかり者のようね。この女性はいいお嫁さんになりそうよ！彼女をふりむかせるにはズバリ！母性本能ちゃんをくすぐる！こちょ！って。あとは好き嫌いをしないことかしら。なんでも食べて健康第一。",
    "Haw! I can see the perfect woman for you! In one word this person can be compared to a star. But the destiny of this star is headed on a different road from your own. Depending on your actions, you may meet this star. Your lucky color is [Blue]. Anyway, Blue, think Blue.": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！この女性はいうなれば星ね、そう星よ！けれども残念なことにその星の運命と貴方様の運命は別々の道を歩んでいるのね。あなたの行動次第でその星に巡り会うことができるわ。ラッキーカラーは「青」。とにかく青よ青。",
    "Haw! I can see the perfect woman for you! First you will meet each other in a bar without knowing the existence of each other... and then, love in the air! A star needs the light of the sun to shine brightly. You must be her sun to fulfill her dream.": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！最初はお互いの存在すらも知らない同士が酒場で出会う・・・そして恋の予感！星は太陽の光がなければ輝けないの。そう、貴方様が太陽になって彼女の夢をかなえてあげて。",
    "Haw! I can see the perfect woman for you! She's a cute girl, younger than yourself. It appears here that you have not met this person yet. I see lots of books. That should be enough to give you an idea, right?": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！年下のかわいい女の子ちゃんだわ。貴方様はこの女性とまだ出会っていらっしゃらないのね！本がたくさん見えます。これだけ言えばよござんしょ？",
    "Haw! I can see the perfect woman for you! She dislikes having men even talk to her. Continue to talk to her, and she will open up her heart. Be careful, though. She is one young lady you don't want as an enemy.": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！男の人に話しかけられるのが苦手なようね。何度も話しかけて彼女の心を開くのよ。でも気をつけて。彼女、敵にまわすと恐ろしいわ。",
    "Haw! I can see the perfect woman for you! Her aura is much weaker than what you would normally expect from a girl. Your lucky zone is the hospital. Always tell yourself that you truly want to meet this girl. Good luck!": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！その女性の発するオーラは普通の女性のそれに比べてかなり弱いですわ。ラッキーゾーンは病院。それとその女性に会いたいといつも心に念じながら街を歩いて。がんばってね。",
    "Haw! I can see the perfect woman for you! She's a cute person you'd want to take good care of. The lucky item is an herb that I have never seen before. Depending on your actions, you may completely change the life of a young lady. Be very careful.": "ンマ！！貴方様にピッタリちゃんな女性が見えましたわ！守ってあげたい感じのかわいい人だわ。ラッキーアイテムは、見たこともない薬草。貴方様の行動次第で一人の少女の人生を大きく変えてしまうかもしれません。よく気をつけて。",
    "Haw! I can see the perfect woman... what? No, a man... what am I seeing? The perfect man for you is brought up by rich parents, stingy, a show-off, and arrogant. Seeing how much he loves women, perhaps there is no way to have him think seriously of you.": "ンマ！！貴方様にピッタリちゃんな女性が見え・・・え？男性ですね・・・これは・・・？貴方様にピッタリちゃんな男性は・・・お金持ちのおぼっちゃんでお金に汚く、キザでごう慢なあの男です。彼をふりむかせるには・・・・・・どうやら私の水晶でもわからないようね。",
    "Hah! I see it! The one thing you lack the most when you fight is how to use your tools! Pay attention to the timing, direction, placement and height of the target. Many misses can be caused by simple misunderstandings. I pray for your health.": "ンマ！！わかりましたわ！戦いにおいて貴方様に最も欠けている要素が！その要素は・・・道具の使い方がなってないわ！道具を使うタイミング、方向、場所、相手の高さを間違えないでね。勘違いからミスすることが多いようよ。ではご健闘をお祈りしますわ。",
    "Hah! I see it! The one thing you lack the most when you fight is magic. Fire, water and wind are the three categories. For fire monsters use water magic; for water monsters use wind magic; for wind monsters use fire magic. Your specific commands make the difference. I pray for your health.": "ンマ！！わかりましたわ！戦いにおいて貴方様に最も欠けている要素が！その要素は・・・魔法のことがよくわかってないみたいね。魔法には火・水・風3種類の属性があるの。火の魔物に効果があるのは水の魔法。水の魔物に効果があるのは風の魔法。風の魔物に効果があるのは火の魔法。ここぞという時には貴方様が細かく指示を出すことをお勧めするわ。ではご健闘をお祈りしますわ。",
    "Hah! I see it! The one thing you lack the most when you fight is how to use your weapons. You cannot leave all the fighting to your monsters. Use one weapon well and keep getting better at it. Choose weapons depending on who you are fighting. I pray for your health.": "ンマ！！わかりましたわ！戦いにおいて貴方様に最も欠けている要素が！その要素は・・・武器の扱いがてんでなっちゃいない。すべての戦いを使い魔まかせにはできないもの。一つの武器を集中してみがくほうがいいかもしれないわ。敵によって武器を持ち換えることが必要な時もありますわ。ではご健闘をお祈りしますわ。",
    "Hah! I see it! The one thing you lack the most when you fight is knowing your enemy first! Study their physical and magical levels, magic and special powers. Even harmless-looking monsters may have unusual defenses. I pray for your health.": "ンマ！！わかりましたわ！戦いにおいて貴方様に最も欠けている要素が！その要素は・・・戦に勝つにはまず敵を知れ！よ。敵の体力値、魔力値、魔法、それに特殊能力にも注意が必要だわね。一見、何も能力のない奴に思えても、変わった守りを持つ魔物もいらっしゃるようねぇ。ではご健闘をお祈りしますわ。",
    "Hah! I see it! The one thing you lack the most when you fight is fusion! The post fusion monster will be of the stronger category, and its appearance will be that of the higher level monster. Fusing monsters without magic can still produce new magic or increase basic status.": "ンマ！！わかりましたわ！戦いにおいて貴方様に最も欠けている要素が！その要素は・・・融合！属性は強い方になりますわ。姿は基本的に、レベルの高い魔物の方に依存します。魔法を覚えている魔物同士でないと意味がないように思えるけれどもそうではないの。新しい魔法を覚えたり、能力が上がったりしますわよ。",
    "Haw! I can see it. Collect all the monsters you can. Obtain every type of familiar that exists in Monsbaiya, accommodate them in your home, and collect every page of the illustrated monster book.": "ンマ！見えましたわ。貴方様にオススメのわくわくライフが！！ズバリ！使い魔をとことんまで集めるの。モンスバイアに棲息する全種の魔物を貴方様のお家に集結させてみてはいかが？モンスター図鑑のページも全部そろうわよねぇ。",
    "Haw! I can see it. Throw your heart and soul into volunteer work! Provide donations to places like the temple and hospital. Being appreciated by the people is not a bad feeling.": "ンマ！見えましたわ。貴方様にオススメのわくわくライフが！！ズバリ！ボランティアに身も心も捧げる！稼いだお金でお寺や病院に寄付するの。人に感謝されるのって悪くないですわよね。",
    "Haw! I can see it. Enjoy your life to the fullest! A gambler's life! How about building facilities such as a casino, or a horse track? That depends on whether the local carpenter knows how to build those.": "ンマ！見えましたわ。貴方様にオススメのわくわくライフが！！ズバリ！満喫！ギャンブラーライフ！カジノや競魔場を建ててみてはいかが？まあ、それがどんな物か大工さんが知らなければしようがないけれども。",
    "Haw! I can see it. Thank your mother! Take good care of your mother. Your mother brought you up alone through tough times. By making your house bigger using the money you've earned, she will be relieved.": "ンマ！見えましたわ。貴方様にオススメのわくわくライフが！！ズバリ！お母様ありがとう！親孝行よ！女手ひとつで育ててくれたお母様に、立派になった自分を見せてあげましょう。貴方様のお稼ぎになったお金でお家が大きくなったら、きっとお母様も安心することでしょう。",
    "Haw! I can see it. A lifestyle full of entertainment suits you! You could build an entertainment center, a bowling center and a pool. Just imagine the girl of your dreams in a swimsuit!": "ンマ！見えましたわ。貴方様にオススメのわくわくライフが！！ズバリ！遊びまくりライフですわ！！遊戯場やボーリング場を建てたり・・・そうそうプールなんてのもあったわね。好きな女の子の水着姿、最高よね！",
    "Haw! I can see it. The total conquest of the Monster Tower! You, along with your most loyal monsters, heading for the top level of the tower! What could be waiting at the final level?": "ンマ！見えましたわ。貴方様にオススメのわくわくライフが！！ズバリ！魔物の塔の完全制覇ですわ！！強い絆で結ばれた使い魔たちと塔の最上階をめざす！ロマンですわ～！さあ塔の最上階には何が待っているのでしょ？",
    "Haw! I can see it. Enjoy your life collecting items! This city sells an abundance of items. Consider the Aura Bike: it is pricey, but any collector would go crazy for it.": "ンマ！見えましたわ。貴方様にオススメのわくわくライフが！！ズバリ！コレクターズライフを満喫！この街にはかなりの品物が売られていますわ。オーラバイクなんていかが？お高いけれど、コレクターちゃんなら夢中になりますわよ。",
    "Red herb": "赤い草",
    "Blue herb": "青い草",
    "Yellow herb": "黄色い草",
    "Black herb": "黒い草",
    "Green herb": "緑の草",
    "Pink herb": "ピンクの草",
    "White herb": "白い草",
    "Gray herb": "灰色の草",
    "Purple herb": "紫色の草",
    "Light blue herb": "水色の草",
    "Gold herb": "金色の草",
    "Silver herb": "銀色の草",
    "Orange herb": "オレンジ色の草",
    "Vermilion herb": "朱色の草",
    "Navy herb": "紺色の草",
    "Red fruit": "赤い実",
    "Blue fruit": "青い実",
    "Black fruit": "黒い実",
    "Green fruit": "緑の実",
    "Yellow fruit": "黄色い実",
    "Pink fruit": "ピンクの実",
    "White fruit": "白い実",
    "Brown fruit": "茶色い実",
    "Light blue fruit": "水色の実",
    "Red seed": "赤い種",
    "Blue seed": "青い種",
    "Black seed": "黒い種",
    "White seed": "白い種",
    "Yellow seed": "黄色い種",
    "Purple seed": "紫色の種",
    "Green seed": "緑色の種",
    "Light blue seed": "水色の種",
    "Gold seed": "金色の種",
    "Silver seed": "銀色の種",
    "Warped orb": "いびつな玉",
    "Bright orb": "明るい玉",
    "Heavy orb": "重い玉",
    "Light orb": "軽い玉",
    "Pretty orb": "きれいな玉",
    "Small orb": "小さい玉",
    "Large orb": "大きい玉",
    "Dirty orb": "汚い玉",
    "Slimy orb": "ぬるぬるの玉",
    "Shining orb": "輝く玉",
    "Rough orb": "ざらざらな玉",
    "Clear orb": "透明な玉",
    "Bumpy orb": "ごつごつな玉",
    "Smooth orb": "つるつるな玉",
    "Luxurious scroll": "豪華な巻き物",
    "Tattered scroll": "ぼろの巻き物",
    "Old scroll": "古い巻き物",
    "Miraculous scroll": "奇蹟の巻き物",
    "New scroll": "新しい巻き物",
    "Thin scroll": "薄い巻き物",
    "Thick scroll": "厚い巻き物",
    "Large bell": "大きい鈴",
    "Small bell": "小さい鈴",
    "Old bell": "古い鈴",
    "Round glasses": "丸いメガネ",
    "Square glasses": "四角いメガネ",
    "Light blue loupe": "水色のルーペ",
    "Purple loupe": "紫のルーペ",
    "Brown loupe": "茶色いルーペ",
    "White loupe": "白いルーペ",
    "Black loupe": "黒いルーペ",
    "But I’m making no money on this, because you’re about the only one that orders orange juice in a bar.": "まぁ、酒場でジュースを飲むのは{name}さんぐらいですが。",
    "On the other hand, although the cane cannot be strengthened, it can increase the power of mixture magic, as well as often having its own special powers.": "杖は鍛えることは出来ないが協力魔法を増幅させるし、特殊な能力を持つ物も多い。",
    "Wow, you’re really something.": "すごいな、あんた。",
    "You’re not some famous gambler by chance, are you?": "もしかして、名のあるゲーマーかい？",
    "Before I know it, my books have\ntaken over my home.": "気がついたら、本に家を占領されてしもうた。",
    "If only this city had a\nLibrary...": "この街に図書館があれば・・・。",
    "[{0}: Shiver, shiver, brrrrrrrrr...]": "［{0}：ゾゾゾゾゾゾゾソッ］",
    "Your father, Guy, was super.": "お前の親父、ガイには世話になったよ。",
    "He would frequently come to sell top quality monsters.": "いい魔物を沢山売りに来てくれたものだ。",
    "{0} and now you can leave up to {1} items in our home safe.": "{0}この家の金庫に保管しておけるアイテムは、全部で{1}個だよ。",
    "It’s okay, bro.\nA person cannot grow until he knows the humiliation of losing.\nDon’t worry about it!": "いいんだよ。兄ちゃん。\n人間、負ける事をしらなきゃ大物にはなれねぇ。\n気にするこたぁないぜ！",
    "All the cash I had didn’t amount to much anyway.\n......sniff......": "なあに、俺の有り金全部なんてたかが知れてらぁよ。\n・・・う・・・",
    "Are you going to be in today’s race?\nIf you are, I’m gonna bet on you.": "今日はレースに出るのかい？\nもし出るんなら、おれはあんたに賭けるぜ。",
    "No, you’d better not.\nYou’ll be treated like a slave.": "あかん、あかん。\nこき使われるだけだぞ。",
    "Everyday, I have to...": "俺なんて、毎日まい・・・・",
    "No.  A memento of the person she cared for was found.": "いいえ。大切な人の形見が見つかったんです。",
    "What you did was right.": "いけないハズがありません。",
    "I’m worried about Madam.": "オカミさんが心配です。",
    "I wish to be by her side until she recovers.": "あの人が、立ち直るまでもう少しそばにいようと思います。",
    "This windmill is used to grind wheat. For 100 years, this windmill has been so useful for the townspeople.": "この風車は、湖の水をここの畑に運んだり麦を加工したりするのに使うんだ。",
    "But all of sudden, its wings stopped.": "だが、急に羽の回りが止まってしまった。",
    "The magic pot produces Guru’s oil on its own. You can’t make Guru’s oil without Guru’s oil pot.": "自然にグルの油を作る不思議な壷だ。グルの油壷が無いとグルの油はできない。",
    "A legend says that when Guru’s oil pot was found, there was another pot at the 15th floor of the tower as well.": "言い伝えによると、グルの油壷を見つけた時、塔の15階にもう一つあったらしい。",
    "By the way...\nI hear Ghosh loves puppet shows.": "ところで、\nゴーシュってさぁ・・・人形劇が好きなんだってさ。",
    "Mr. {name}... You’re about to go to the top level, aren’t you?": "{name}さん・・・。最上階、そろそろ行っちゃいそうですわね。",
    "Or, should I say, I've always disliked any man saying those kinds of things to me, but with you it's different, {name}.": "いえ、ふつう、男の人にそういう事言われるの嫌いだったんですけど。{name}さんは、違うんですぅ。",
    "[Hold on!  My name’s Dodo!]": "「ちゃうわっ！俺の名前はド坊や！」",
    "[I’m telling ya!  That’s a Butcher!\nThe subject is Performer!  Performer!]": "「だから番台ちゃうって言うとるやろ！\n漫才や漫才！」",
    "[No, that would be a Butcher!]": "「それは番台さんや！」",
    "[Well, do you know?]": "「で、知っとるんか？」",
    "[Close but yet so way way off.  That’s Perfume!\nWe’re PERFORMERS, here to PER-FORM!]": "「それを言うなら犯罪者やーっ！\n漫才するのは漫・才・師やろがーっ！」",
    "[What in the world are you\ntalking about?]": "「何の話をしとんじゃわれーっ！」",
    "[What are you talking about!  You’re going way off the topic!\nAnd a burger cost a dime a few years ago?  Exactly how long ago?]": "「何の話をしとんじゃわれーっ！\nそもそもナガラ川っちゅうのは何処の話をしとるんじゃ！」",
    "[Yes, but you’re the one\nconfusing the audience!]": "「はいはい。お前のせいでお客さんが混乱しとるやないか！」",
    "[!!  You’re the one\nconfusing the audience!]": "「！！！お前のせいでお客さんが混乱しとるやないか！」",
    "!!\nDon’t laugh!\nYou guys looked at us and laughed, didn’t you!": "！！\n笑うなーっ！\nお前等、今俺を見てわろたやろ！",
    "[Hey, hey, come on!  What’s\ngotten into you!?]": "「おいおい、どうしたんや！？」",
    "Hi everyone!\nWe’re Fon and Dodo! I’m Fon! And this is the Poet.": "こんにちはー！フォンアンドド坊でーす！\nぼくがフォンで！こいつが詩織ですわ。",
    "Well, in Monsbaiya, it’s summer year ’round, and the pool is filled with girls looking gorgeous in their swimsuits and bikinis.": "夏には・・・、と言ってもモンスバイアは年中夏だが、水着の女の子でいっぱいの、",
    "It’s a fun, fun, fun pool!": "楽しい楽しいプールだっ！！",
    "Please, have a whale of a time.": "ぜひ、ウォォォッと遊んでいってくれよ。",
    "Well, I’ve got to go.  The task of managing this pool is calling me!": "じゃあ、プールの管理の仕事が俺を待ってるんだ！",
    "He's so cool and young, and his long red hair is ponytailed in the back. He's only a 15 year-old young man.": "ナウでヤングな感じの、赤くて長い髪を後ろで束ねた、15歳の男の子なんですって。",
    "I’m Mademoiselle Shiela, known as the mother of Monsbaiya.": "私、モンスバイアの母マドモアゼルシイラですわ。",
    "I'm Mademoiselle Shiela, known as the mother of Monsbaiya.": "私、モンスバイアの母マドモアゼルシイラですわ。",
    "But this is an all together new feeling.": "こんな気持ち、初めてですわ。",
    "Hey, {name}!": "よぉー。{name}。",
    "Hey, {name}.": "よぉー。{name}。",
    "Oh, {name}.\nIt seems this city also has a casino.": "あら、{name}くん。\nこの街にも、カジノがあったのね。",
    "I couldn't quit at the casino in the city of Haruka...": "ハルカの街でも、はまったケド・・・",
    "What!?  You’ve got\n{0} G": "なに、{0}Gも持ってるのか！？",
    "{0}, I've got no idea that Bet is secretly training, get the hint?": "{0}お兄ちゃん。ベットが秘密の特訓をしてるなんて、僕知らないんだから。",
    "{0}, this bowling center is really fun, isn't it?": "{0}お兄ちゃん。ボーリング場って面白いね。",
    "The kid you’re talking\nabout...\nHe’s {0}.": "あら、兄さん。\nこの坊やは、このジムを作った方よ。\n{0}さんよ。",
    "Press up or down on Directional button to move.\nPress {0} to hit.": "方向キー上下で移動、{0}で打撃です。",
    "Hit the switch in front of the\nlever by pressing {0}.": "レバーの前にあるスイッチを、\n{0}を押して叩いてください。",
    "When you’ve decided how much\nyou wish to wager,\npress {0}.": "金額が決まったら{0}を押します。",
    "While rotating,\nthe slot machine can be stopped\nby pressing {0}.": "スロットが回転を始めたら{0}を押してスロットを止めてください。",
    "Press {0} for the\nswitch you want to bet on.": "賭けるスイッチを{0}を押して叩いてください。",
    "Press {0}\nwhen the betting amount\nhas been determined.": "金額が決まったら{0}を押します。",
    "Press {0} when moving\non to the diving board.": "飛び込み台に移動したら{0}を押してください。",
    "The attack button is {0} button.\nThe item button is {1}.": "こうげきぼたんは {0}\nあいてむぼたんは {1}",
    "To hurry, hurry, {0} button.\nTo jump, use {1} button.": "いそげやいそげ {0}\nじゃんぷするのは {1}♪",
    "Press {0} button to move forward, and {1} button to move backwards.": "前に進むには{0}、\n後退りするには{1}を使うのじゃ。",
    "If you keep pressing the button, the horse will trot slowly, and if you quickly push the button several times, the horse will trot faster.": "ボタンを押し続けるとゆっくり走り、連打すると速く走るぞい。",
    "Press {0} button for the horse jump.": "{0}でジャンプじゃ。",
    "And adjust the amount you wish\nto bet by pressing up or down\non Directional button.": "上下で賭ける金額を調整します。",
    "Adjust the amount you want to\nbet by pressing up or down on\nDirectional button.": "上下で賭ける金額を調整します。",
    "You can move left or right by\npressing left or right on\nDirectional button.": "左右で左右に移動。",
    "Oh hi, {name}.": "あらっ。{name}くん。",
    "restaurant,": "食堂の、",
    "Rice": "ゴハン",
    "Hiyayakko tofu": "ヒヤヤッコ",
    "Next": None, "Face": None, "Right": None, "Up": None})
REVIEWED.update({
    "My husband’s rude.\nOnly three months into our\nmarriage, just because": "うちの旦那ったら、ひどいの。\n結婚して3ヶ月であたしがほんのちょっと、",
    "I gained 20 kilos above my\nprevious 40 kilos, he started\ngetting angry": "40キロンの体重からたったの20キロン太っただけで詐欺だ、",
    "and said he wanted a divorce.\nI’ve got to make an effort to\nlose weight.": "もう離婚だって怒り出すのよ。\nしかたないからがんばんなきゃ。",
    "Pant, pant.\nThat should be good for\n10 kilos.": "ハァ、ハァ、\n・・・10キロンぐらい減ったかしら。",
    "Gotta lose weight.": "痩せなくちゃ",
    "Gotta lose weight.\nGotta lose weight.\nGotta lose weight.\nGotta lose weight.\nGotta lose weight.": "痩せなくちゃ\n痩せなくちゃ\n痩せなくちゃ\n痩せなくちゃ\n痩せなくちゃ",
    "Gotta lose weight.\nGotta lose weight.\nGotta lose weight.\nGotta lose weight.\nGotta lose weight.\nGotta lose weight.": "痩せなくちゃ\n痩せなくちゃ\n痩せなくちゃ\n痩せなくちゃ\n痩せなくちゃ\n痩せなくちゃ",
    "That's a relief.  There was so much stress accumulating, I thought I would die.": "よかったァ。ストレスのたまりすぎで死ぬかと思ったわ。",
    "'Cuz I enjoy teasing you more than anything in the world.": "{name}をおちょくんのが、私の生き甲斐やったんやもん。",
    "... however...\nas you can see, the water is dirty.": "・・・しかし・・・。\n見ても分かる通り、水がにごってる。",
    "To keep the water clean, the Water Medal is needed, but the Water Medal was stolen.": "水をきれいにする、水のメダルが盗まれたんだ。",
    "I’m so grateful for this place.\nAt this age,": None})

# Jokes of the disc about gay people and little girls, softened at the owner's request (2026-12-25).
REVIEWED.update({
    "I say no to fenderbender": "芸はNo！だ。",
    "I heard you wear frilly pink panties.": "貴方・・・。ピンクのフリフリパンツをはいてるらしいですね。",
    "The lead character in the novel called Love for Loli is also named {name}.": "ローリーへの愛と言う小説の主人公が{name}って言うんですぅ。",
})
