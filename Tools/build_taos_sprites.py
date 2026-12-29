"""Folhas de sprites dos monstros de Tao's Adventure (DS) a partir dos modelos 3D.

  python Tools/build_taos_sprites.py Howhoot             gera tudo em ArtExperiments/HowhootHD
  python Tools/build_taos_sprites.py Howhoot --install   gera e instala no jogo
  depois: python Tools/transcode_mask_blobs_dxt1.py --apply

Monstro novo: Tools/inspect_taos_monster.py N (clipes e textura_4x) e uma entrada em MONSTERS.

Saida: Classic = atlas indexado 128 px (R = indice da paleta) com as poses do DS em resolucao baixa;
Redesigned = atlas com a textura ampliada, malha suavizada, luz e contorno, mais mascara e 4 LUTs de genero;
retratos dos tres generos. Cinco vistas desenhadas e tres espelhadas, como os outros monstros
(a textura dos modelos ja e espelhada, entao nada muda de lado).

As cores de fogo, agua e vento sao do remake: o jogo do DS so tem uma cor por monstro.
"""
import gzip
import json
import math
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import render_glb_sheet as G
import taos_armor
import taos_chrome
import taos_steel

PROJECT = Path(__file__).resolve().parents[1]
TAO = PROJECT.parent / "extracted_assets/taos_adventure/monsters"
RES = PROJECT / "Assets/AzureDreams/Resources"
BODY, WHITE, BAND, RED, YELLOW, BLACK = range(6)
SIX = [0, 1 / 6, 2 / 6, 3 / 6, 4 / 6, 5 / 6]

# clips: (acao, clipe, instantes 0..1). As entradas de cada acao ficam em SEQUENCES.
# units: unidade de mundo por unidade do modelo. centre: z do meio do corpo, eixo do giro.
# hover: a origem do modelo e o chao (monstro que voa); land: quanto cada quadro dessas acoes pousa (0..1).
# grounded: cada quadro desce ate encostar no chao ({acao: parte}, o resto 1); sem isto o chao e um so por vista, o do
# quadro mais baixo de parado e andando. feet: (altura, |x| minimo) dos vertices que contam como pe (tromba e cauda nao).
# travel: quanto do deslocamento para a frente dos golpes fica no desenho (o jogo ja faz o avanco).
# warm, metal, dark: como separar o corpo na textura; fixed_box: retangulo da textura que fica fora dele;
# seq: troca as entradas de uma acao; plain: triangulos que nao mudam de cor com o genero.
# sheet: (parte, espessura) de uma lamina de face unica, que some de costas e fica tracejada de lado.
# indices/fixed: paleta Classic, 1-8 corpo do claro ao escuro e 9-15 cores fixas; genus: corpo por genero.
MONSTERS = {
    "Bowder": dict(
        folder="10_Bowder", species=58, texture="mon_10_64.png", units=.33, centre=.17,
        clips=[("idle", "002", SIX), ("walk", "003", SIX),       # 003 fecha o ciclo no ultimo quadro: para antes de 1
               ("attack", "006", [.08, .2, .42, .55, .66, .85]), ("magic", "020", [.12, .22, .32, .45, .8]),
               ("sleep", "008", [0, .5]), ("hit", "005", [.3, .6]), ("defeated", "014", [.15, .3, .5])],
        # 9-10 juba e dentes, 11-12 faixas, 13 boca, 14 olho, 15 preto
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [11, 12], RED: [13], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xF4F6F8, 10: 0x98A4B0, 11: 0xE8B080, 12: 0x7C4424, 13: 0xC81810, 14: 0xF8D010, 15: 0x080810},
        body_sat=(.12, .25), portrait=dict(yaw=38, head=(0, 1.02, 1.0), small=250, big=610),
        genus={  # inimigo = azul original do DS (medido na textura)
            "enemy": [0x98ECFF, 0x64D4F4, 0x44B4DC, 0x2C94BC, 0x1C749C, 0x10587C, 0x083C58, 0x042030],
            "fire": [0xFFDCA8, 0xFFA868, 0xF87840, 0xE04C28, 0xB82C1C, 0x881818, 0x581014, 0x28080C],
            "water": [0xD4D0FF, 0xA49CFC, 0x7C70F0, 0x584CD8, 0x4034B0, 0x2C2484, 0x1C1858, 0x0C0A2C],
            "wind": [0xF4F8A8, 0xD8E860, 0xB0CC38, 0x84A828, 0x608420, 0x446018, 0x2C4010, 0x141E08]}),
    "Howhoot": dict(
        folder="57_Howhoot", species=59, texture=None, units=.28, centre=0.0, hover=True, travel=.3,
        land={"sleep": [1, 1], "defeated": [.3, .7, 1]},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "006", [.06, .15, .3, .45, .62, .85]),
               ("magic", "014", [.1, .25, .5, .7, .88]), ("sleep", "008", [0, .5]), ("hit", "013", [.25, .62]),
               ("defeated", "007", [.4, .7, 1])],
        # 9, 13, 10 peito, penachos e garras; 11-12 pernas; 14 olho e bico; 15 preto
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [11, 12], RED: [13, 14], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xF8F8FF, 10: 0x98ACE8, 11: 0xFF8818, 12: 0xA03C08, 13: 0xE89410, 14: 0xFFE838, 15: 0x080810},
        body_sat=(.42, .22), sheet=(0, .07),
        # O azul do DS e quase preto: rampa de violeta a ciano; penachos dourados e pes laranja.
        regions=[(0, .89, .44, 1, RED), (.82, .64, 1, 1, RED), (.76, .8, .82, 1, RED), (.69, .33, 1, .64, BAND)],
        vivid={BODY: "enemy", WHITE: [0x9CB4F0, 0xE4ECFF, 0xFFFFFF], BAND: [0xA83408, 0xFF7C14, 0xFFC040],
               RED: [0xE88008, 0xFFC820, 0xFFF4A0], YELLOW: [0xE8A000, 0xFFE420, 0xFFFF90]},
        portrait=dict(yaw=30, head=(0, 2.0, .2), small=190, big=455),
        genus={
            "enemy": [0x7CF0FF, 0x48BCFF, 0x3C88FF, 0x3C58F8, 0x4434DC, 0x4420A8, 0x301470, 0x180A3C],
            "fire": [0xFFF070, 0xFFBC38, 0xFF7C20, 0xF44424, 0xD01C38, 0x9C1040, 0x640A38, 0x300620],
            "water": [0xE0FFF4, 0x90FFE4, 0x3CECDC, 0x14C0D8, 0x1490C8, 0x1864A4, 0x143C74, 0x081C3C],
            "wind": [0xF8FF80, 0xC8F840, 0x80E030, 0x3CC038, 0x189850, 0x107454, 0x0C4C44, 0x062824]}),
    "Croakkel": dict(
        folder="31_Croakkel", species=60, texture=None, units=.38, centre=.25, travel=.3, warm=1.0,
        grounded={"walk": .75},                                  # fica um quarto do salto da ra
        plain=(0, 1, 12),                                        # lingua: vermelha em todos os generos
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "021", [.12, .3, .5, .62, .75, .9]),
               ("magic", "006", [.1, .25, .4, .55, .75]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .3]),
               ("defeated", "007", [.8, .95, 1])],
        # 9-10 listras roxas, 11, 14, 12 barriga, 13 lingua e boca, 15 olhos
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [11, 14, 12], RED: [13], YELLOW: [], BLACK: [15]},
        fixed={9: 0x9C68FC, 10: 0x5028B0, 11: 0xFCF070, 12: 0xC88018, 13: 0xD01810, 14: 0xF4C038, 15: 0x080810},
        portrait=dict(yaw=30, head=(0, .84, .25), small=330, big=790),
        genus={
            "enemy": [0xFFBC60, 0xFF942C, 0xFA7010, 0xE24E08, 0xB83404, 0x8C2004, 0x5C1204, 0x300804],
            "fire": [0xFFA4A8, 0xFA6878, 0xE43854, 0xC41C40, 0x981030, 0x700A24, 0x480618, 0x24020C],
            "water": [0xA8E4FF, 0x68BCF8, 0x3894EC, 0x2070CC, 0x1650A4, 0x0E387C, 0x082252, 0x041028],
            "wind": [0xDCF898, 0xA8E458, 0x74C434, 0x4CA028, 0x327C1C, 0x205A14, 0x123C0C, 0x081E04]}),
    "Madillon": dict(
        folder="20_Madillon", species=61, texture=None, units=.288, centre=.22, travel=.3, warm=2.0, armor=True, grounded={},  # taos_armor.py
        fixed_box=(.79, .83, .94, .93),                          # olho
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "006", [.06, .1, .14, .18, .6, .85]),
               ("magic", "021", [.04, .08, .4, .4, .4]), ("sleep", "008", [0, .5]), ("hit", "014", [.2, .4]),
               ("defeated", "007", [.6, .85, 1])],
        seq={"magic": [(0, 3), (1, 5), (2, 16)]},                # termina enrolado: Curl Up segura o ultimo quadro
        # 9-10 cara e garras roxas, 14 olho, 15 preto
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [], RED: [], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xB0A0D8, 10: 0x5C4090, 11: 0, 12: 0, 13: 0, 14: 0xF8E838, 15: 0x0C0818},
        portrait=dict(yaw=38, head=(0, .55, .95), small=235, big=560),
        genus={
            "enemy": [0xFFF07C, 0xFFD838, 0xFCB810, 0xE08C08, 0xB46404, 0x844004, 0x582404, 0x2C1004],
            "fire": [0xFFC8A0, 0xFF9468, 0xF0603C, 0xD03C24, 0xA02418, 0x741410, 0x4C0C0C, 0x240608],
            "water": [0xB8F0FF, 0x7CD4F8, 0x48B0EC, 0x2C88CC, 0x1C64A0, 0x124878, 0x0A2E50, 0x04162C],
            "wind": [0xE0FCA0, 0xB4EC64, 0x84CC40, 0x5CA42C, 0x3E7C20, 0x285A18, 0x183C10, 0x0A1E08]}),
    "KingMadillon": dict(
        folder="56_King_Madillon", species=62, texture=None, units=.34, centre=.4, travel=.3, metal=True, steel=True, margin=20, floor=9,  # taos_steel.py
        grounded={},                                             # no DS ele salta enrolado
        fixed_box=(.80, .84, .95, .93),
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.08, .2, .38, .52, .64, .85]),
               ("magic", "021", [.08, .18, .26, .26, .26]), ("sleep", "014", [.4, .55]), ("hit", "014", [.12, .25]),
               ("defeated", "005", [.3, .42, .55])],
        seq={"magic": [(0, 3), (1, 5), (2, 16)]},
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [], RED: [], YELLOW: [14], BLACK: [15]},
        fixed={9: 0x3C80FC, 10: 0x1038B0, 11: 0, 12: 0, 13: 0, 14: 0xD8F8D0, 15: 0x080C1C},
        portrait=dict(yaw=38, head=(0, .85, .8), small=190, big=450),
        genus={
            "enemy": [0xE4ECF8, 0xC0CCE0, 0x98A8C8, 0x7484A8, 0x546488, 0x3C4868, 0x283048, 0x141828],
            "fire": [0xFFDCC0, 0xF8AC80, 0xE07C50, 0xB85434, 0x8C3824, 0x64241C, 0x401614, 0x200A0C],
            "water": [0xD0FCFF, 0x98ECF8, 0x60CCE4, 0x3CA4C4, 0x287CA0, 0x1C5878, 0x103A54, 0x081C2C],
            "wind": [0xE4FCC8, 0xBCEC98, 0x90CC6C, 0x68A84C, 0x488438, 0x306028, 0x1E401C, 0x0E200E]}),
    "Demoroid": dict(
        folder="58_Demoroid", species=65, texture=None, units=.27, centre=0.0, travel=.3, dark=True, margin=16,
        grounded={"walk": .85},                                  # anda aos pulos: fica um pouco do salto do DS
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.1, .2, .34, .75, .87, .97]),
               ("magic", "021", [.12, .25, .4, .5, .75]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "007", [.75, .9, 1])],
        indices={BODY: list(range(1, 9)), WHITE: [], BAND: [], RED: [13], YELLOW: [14], BLACK: []},
        fixed={9: 0, 10: 0, 11: 0, 12: 0, 13: 0x901008, 14: 0xFFFF20, 15: 0},
        portrait=dict(yaw=25, head=(0, 1.75, .3), small=130, big=310),
        genus={
            "enemy": [0xF8B0F4, 0xE484E4, 0xC858CC, 0x9C38B0, 0x68289C, 0x40207C, 0x281458, 0x140A30],
            "fire": [0xFFC0A8, 0xFC9478, 0xE86048, 0xC03C30, 0x902028, 0x641420, 0x400C18, 0x20060C],
            "water": [0xB8F0FF, 0x84D0F8, 0x50A8EC, 0x3080D0, 0x205CA8, 0x163E7C, 0x0E2654, 0x06122C],
            "wind": [0xDCFCB0, 0xB0EC78, 0x80D050, 0x54A838, 0x34802C, 0x205C24, 0x123C1C, 0x081E0E]}),
    "Missure": dict(
        folder="44_Missure", species=66, texture=None, units=.19, centre=0.0, travel=.3, missure=True, margin=16, grounded={},
        lift=(1.5, (.03, .04, .03)),
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.08, .2, .37, .5, .62, .8]),
               ("magic", "021", [.12, .3, .5, .75, .87]), ("sleep", "008", [0, .5]), ("hit", "005", [.25, .5]),
               ("defeated", "007", [.6, .8, 1])],
        # 9-10 lamina, 11-12 laranja do pano, 13 vermelho das faixas, 14 olhos
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [11, 12], RED: [13], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xFFF8D8, 10: 0xD8B050, 11: 0xF89020, 12: 0xB84C10, 13: 0x980C08, 14: 0xFFE010, 15: 0x080C08},
        portrait=dict(yaw=30, head=(0, 3.55, .6), small=150, big=360),
        genus={
            "enemy": [0xB0BCA8, 0x8C9888, 0x6C7868, 0x525E50, 0x3C463C, 0x2A322A, 0x1A201A, 0x0C100C],
            "fire": [0xF0B8A0, 0xD48C74, 0xB06454, 0x8C4840, 0x683230, 0x482224, 0x2E1518, 0x180A0C],
            "water": [0xA8D4F0, 0x7CB0D8, 0x5488B8, 0x3C6894, 0x2A4C70, 0x1C3450, 0x122234, 0x08111C],
            "wind": [0xBCE8A8, 0x90C880, 0x68A45C, 0x4A8044, 0x346030, 0x224424, 0x142C18, 0x0A180C]}),
    "Bloody": dict(
        folder="04_Bloody", species=67, texture=None, units=.42, centre=-.15, travel=.3, bat=True, hover=True, margin=14,
        land={"sleep": [1, 1], "defeated": [.4, .8, 1]},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .25, .37, .5, .7, .87]),
               ("magic", "021", [.12, .3, .5, .7, .87]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "007", [.5, .8, 1])],
        # 9-10 garras azuis, 14 olhos
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [], RED: [], YELLOW: [14], BLACK: [15]},
        fixed={9: 0x90A0F8, 10: 0x4048B0, 11: 0, 12: 0, 13: 0, 14: 0xFFFF20, 15: 0x100408},
        portrait=dict(yaw=25, head=(0, 1.45, 0), small=300, big=720),
        genus={
            "enemy": [0xFF8878, 0xF04C44, 0xD02420, 0xA81414, 0x800C10, 0x5C080C, 0x3C0408, 0x1E0204],
            "fire": [0xFFD890, 0xFCB050, 0xF08428, 0xCC5C14, 0x9C3C0C, 0x702408, 0x481406, 0x240804],
            "water": [0xA8E0FF, 0x68B8F8, 0x3890E8, 0x206CC8, 0x144CA0, 0x0E3478, 0x082050, 0x041028],
            "wind": [0xD0FC98, 0xA0E858, 0x6CC834, 0x449C24, 0x2C781C, 0x1C5414, 0x103A0E, 0x061C08]}),
    "Capran": dict(
        folder="16_Capran", species=68, texture=None, units=.30, centre=.2, travel=.3, capran=True, margin=16, grounded={},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .28, .4, .5, .65, .85]),
               ("magic", "022", [.12, .25, .4, .6, .8]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "007", [.4, .7, 1])],
        # 9-10 antena rosa, 14 e 11 cabeca verde
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [], RED: [], YELLOW: [14, 11], BLACK: []},
        fixed={9: 0xF040B0, 10: 0x902060, 11: 0x58B010, 12: 0, 13: 0, 14: 0xA0FF20, 15: 0},
        portrait=dict(yaw=35, head=(0, 2.05, .9), small=125, big=300),
        genus={
            "enemy": [0xFFF060, 0xFFCC20, 0xFC9C0C, 0xE06C08, 0xB04404, 0x7C2A02, 0x4C1802, 0x240A00],
            "fire": [0xFFC8A8, 0xFF9070, 0xF05844, 0xCC302C, 0x9C1C20, 0x6C1018, 0x440A10, 0x200408],
            "water": [0xC0F4FF, 0x80D8FC, 0x48B0F0, 0x2C84D4, 0x1C5CA8, 0x123E7C, 0x0A2650, 0x041228],
            "wind": [0xECFCA0, 0xC4F060, 0x90D038, 0x60A824, 0x408018, 0x285A10, 0x183A0A, 0x0A1C04]}),
    "Gundagal": dict(
        folder="26_Gundagal", species=69, texture=None, units=.42, centre=-.1, travel=.3, purple=True, margin=16, grounded={},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "006", [.08, .22, .37, .5, .65, .85]),
               ("magic", "020", [.12, .22, .32, .45, .8]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .3]),
               ("defeated", "007", [.7, .87, 1])],
        # 9-12 jubas, 13 olhos
        indices={BODY: list(range(1, 9)), WHITE: [], BAND: [9, 10, 11, 12], RED: [13], YELLOW: [], BLACK: [15]},
        fixed={9: 0xFFB038, 10: 0xE88810, 11: 0xB05C08, 12: 0x683004, 13: 0xF01810, 14: 0, 15: 0x0C0414},
        portrait=dict(yaw=30, head=(0, 1.15, .95), small=190, big=450),
        genus={  # inimigo = roxo original do DS
            "enemy": [0xC888E8, 0xA45CCC, 0x823CAC, 0x64288C, 0x4C1C70, 0x381454, 0x240C38, 0x12061E],
            "fire": [0xFFA890, 0xF07058, 0xD04434, 0xA82C24, 0x80201C, 0x5C1416, 0x3C0C10, 0x1E0608],
            "water": [0xA8DCFF, 0x6CB0F0, 0x4084D4, 0x2C64B0, 0x204C8C, 0x163668, 0x0E2246, 0x061024],
            "wind": [0xCCF498, 0x98D45C, 0x68AC38, 0x4C8828, 0x386820, 0x284C18, 0x183210, 0x0A1A08]}),
    "Gecola": dict(
        folder="06_Gecola", species=70, texture=None, units=.32, centre=.2, travel=.3, gecola=True, margin=16,
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.08, .2, .35, .5, .65, .85]),
               ("magic", "005", [.2, .37, .5, .65, .85]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "009", [.6, .3, 0])],
        # 9-10 chifres e pintas, 11-12 patas
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [11, 12], RED: [], YELLOW: [], BLACK: [15]},
        fixed={9: 0xD8E0FC, 10: 0x7878C0, 11: 0xF08018, 12: 0x902008, 13: 0, 14: 0, 15: 0x10040C},
        portrait=dict(yaw=35, head=(0, .55, 1.3), small=150, big=360),
        genus={  # inimigo = magenta original do DS
            "enemy": [0xF880DC, 0xE450C0, 0xC42CA0, 0x9C1C80, 0x781462, 0x560E48, 0x380A30, 0x1C0418],
            "fire": [0xFFC090, 0xFC8C54, 0xE85C2C, 0xC03C18, 0x902610, 0x64180C, 0x400E08, 0x200604],
            "water": [0xA8E8FF, 0x68C4F8, 0x389CE4, 0x2074C0, 0x145494, 0x0E3A6C, 0x082448, 0x041226],
            "wind": [0xDCFC98, 0xB0E85C, 0x7CC438, 0x549C28, 0x387820, 0x265618, 0x163810, 0x0A1C08]}),
    "Leostar": dict(
        folder="62_Leostar", species=71, texture=None, units=.27, centre=-.3, travel=.3, leostar=True, margin=16, grounded={},
        lift=(1.6, (.03, .015, .05)),
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "006", [.06, .15, .3, .45, .62, .82]),
               ("magic", "021", [.12, .3, .5, .65, .85]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "007", [.5, .8, 1])],
        # 9-10 juba branca, 11-12 desenhos laranja, 14 amarelo, 13 garras e cauda vermelhas
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [11, 12], RED: [13], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xF4ECF0, 10: 0x9C8C98, 11: 0xF89018, 12: 0x9C4408, 13: 0xE02810, 14: 0xFFE020, 15: 0x0A0410},
        portrait=dict(yaw=25, head=(0, 2.7, .3), small=135, big=325),
        genus={  # inimigo = roxo original do DS
            "enemy": [0xB888E0, 0x9460C4, 0x7444A4, 0x583084, 0x422266, 0x2E184A, 0x1E0E32, 0x10061C],
            "fire": [0xFFB08C, 0xF07C58, 0xD05038, 0xA43428, 0x7C2420, 0x581818, 0x3A0E10, 0x1E0608],
            "water": [0xA4D8FF, 0x6CACEC, 0x4480D0, 0x2E60A8, 0x204684, 0x163262, 0x0C2042, 0x061022],
            "wind": [0xC8F094, 0x94D05C, 0x68A83C, 0x4A842C, 0x36641E, 0x264A18, 0x162E10, 0x0A1808]}),
    "Heelan": dict(
        folder="12_Heelan", species=72, texture=None, units=.24, centre=-.3, travel=.3, heelan=True, hover=True, margin=14,
        land={"sleep": [1, 1], "defeated": [.4, .8, 1]},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .25, .37, .5, .7, .87]),
               ("magic", "021", [.12, .3, .5, .7, .87]), ("sleep", "008", [.25, .5]), ("hit", "006", [.12, .3]),
               ("defeated", "007", [.4, .6, .8])],
        # Cores mais vivas que as do DS: cabeca turquesa, corpo azul-eletrico, asas de amarelo a magenta.
        regions=[(.53, 0, 1, .42, YELLOW)],
        vivid={BODY: "enemy", RED: [0x2818A0, 0x2C50F8, 0x30B8FF], YELLOW: [0x087060, 0x10C89C, 0xA0FFD8],
               WHITE: [0xFF98D8, 0xFFF0FF, 0xFFFFFF], BAND: [0x8C1058, 0xE82060, 0xFF7030]},
        # 9-10 olhos das asas, 11-12 bordas magenta, 13 azul do abdome e das bordas, 14 cabeca turquesa
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [11, 12], RED: [13], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xFFF8FF, 10: 0xF0A0DC, 11: 0xE82868, 12: 0x7C1050, 13: 0x2C60F8, 14: 0x20D8A8, 15: 0x0C0828},
        portrait=dict(yaw=30, head=(0, 2.75, -.1), small=95, big=225),
        genus={  # inimigo = laranja original do DS
            "enemy": [0xFFF458, 0xFFD020, 0xFFA010, 0xFF6C18, 0xF83C38, 0xD01858, 0x900C58, 0x4C0838],
            "fire": [0xFFD0E0, 0xFF90B8, 0xFF5890, 0xF42C70, 0xCC1470, 0x980C70, 0x640A58, 0x340630],
            "water": [0xD0FFFF, 0x80F4FF, 0x38D0FF, 0x209CFF, 0x3068F4, 0x4040C8, 0x342890, 0x1C1450],
            "wind": [0xFCFF80, 0xD0FC40, 0x90EC30, 0x40D048, 0x10AC60, 0x0C8468, 0x0A5850, 0x063030]}),
    "Gonphanto": dict(
        folder="45_Gonphanto", species=64, texture=None, units=.22, centre=0.0, travel=.3, dark=True, toes=True, margin=16, grounded={}, feet=(.3, .2),
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "024", [.06, .15, .3, .45, .62, .82]),
               ("magic", "020", [.12, .3, .5, .62, .75]), ("sleep", "008", [0, .5]), ("hit", "005", [.3, .55]),
               ("defeated", "007", [.5, .8, 1])],
        # 9-10 unhas rosadas, 13 laranja e 14 amarelo da testa
        indices={BODY: list(range(1, 9)), WHITE: [], BAND: [9, 10], RED: [13], YELLOW: [14], BLACK: []},
        fixed={9: 0xF8A898, 10: 0xA85050, 11: 0, 12: 0, 13: 0xF08018, 14: 0xFFF010, 15: 0},
        portrait=dict(yaw=35, head=(0, 2.5, 1.5), small=105, big=250),
        genus={
            "enemy": [0xE0D8FC, 0xB8A4F8, 0x9478E8, 0x7454CC, 0x583CA8, 0x3E2880, 0x281858, 0x140C30],
            "fire": [0xFFDCD0, 0xFCA890, 0xEC7860, 0xCC5040, 0xA03430, 0x742020, 0x4C1218, 0x26080C],
            "water": [0xD0F0FF, 0x98D0F8, 0x64ACE8, 0x4088CC, 0x2C68A4, 0x1C4A7C, 0x103054, 0x08182C],
            "wind": [0xE4F8D0, 0xB4E094, 0x84C064, 0x5C9C44, 0x407830, 0x2A5820, 0x1A3814, 0x0C1C0A]}),
    "Louie": dict(
        folder="19_Louie", species=63, texture=None, units=.40, centre=0.0, travel=.3, dark=True, grounded={}, views=[0, 38, 64, 138, 180],  # modelo plano: de perfil exato some
        lift=(2.0, (.05, .03, .1)),
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "006", [.06, .15, .3, .45, .62, .82]),
               ("magic", "034", [.12, .25, .5, .75, .87]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "007", [.5, .8, 1])],
        # 13 boca, 14 olhos
        indices={BODY: list(range(1, 9)), WHITE: [], BAND: [], RED: [13], YELLOW: [14], BLACK: []},
        fixed={9: 0, 10: 0, 11: 0, 12: 0, 13: 0xE02810, 14: 0xFFF820, 15: 0},
        portrait=dict(yaw=20, head=(0, 1.3, 0), small=215, big=510),
        genus={
            "enemy": [0xB898F8, 0x9070E0, 0x6C50C0, 0x5038A0, 0x3C287C, 0x2C1C5C, 0x1C103C, 0x0E081E],
            "fire": [0xFFB0A0, 0xF07868, 0xD04C48, 0xA83038, 0x80202C, 0x5C1424, 0x3C0C1A, 0x1E060E],
            "water": [0xA0D8FF, 0x68ACF0, 0x4080D0, 0x2C60AC, 0x204884, 0x163260, 0x0C1E40, 0x060E20],
            "wind": [0xC8F0A0, 0x94D068, 0x68AC48, 0x4C8838, 0x36682C, 0x244A20, 0x163014, 0x0A180A]}),
    "Agoil": dict(
        folder="22_Agoil", species=73, texture=None, units=.30, centre=0.0, travel=.3, dark=True, margin=30, grounded={},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "016", [.12, .25, .37, .55, .72, .9]),
               ("magic", "013", [.12, .25, .37, .5, .75]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "007", [.62, .87, 1])],
        indices={BODY: list(range(1, 9)), WHITE: [], BAND: [], RED: [13], YELLOW: [14], BLACK: []},
        fixed={9: 0, 10: 0, 11: 0, 12: 0, 13: 0xA01010, 14: 0xFFFF30, 15: 0},
        portrait=dict(yaw=25, head=(0, 1.35, .2), small=165, big=395),
        genus={  # inimigo = rosa original do DS
            "enemy": [0xFFB8FF, 0xF490F4, 0xE068E4, 0xBC48C4, 0x90309C, 0x681C74, 0x44104E, 0x220828],
            "fire": [0xFFC4B0, 0xFF9880, 0xEC6450, 0xC44034, 0x942A28, 0x681A1E, 0x420E14, 0x22060A],
            "water": [0xBCF0FF, 0x88D0FA, 0x54A8EC, 0x3482D0, 0x225EA8, 0x18407C, 0x0E2854, 0x06142C],
            "wind": [0xE0FCB8, 0xB4EC80, 0x84D054, 0x58A83C, 0x38802E, 0x225C24, 0x143C1A, 0x081E0E]}),
    "Unigon": dict(
        folder="24_Unigon", species=74, texture=None, units=.273, centre=0.0, travel=.3, margin=16, grounded={},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "016", [.12, .25, .37, .5, .62, .85]),
               ("magic", "021", [.12, .25, .37, .5, .62]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .25]),
               ("defeated", "007", [.6, .87, 1])],
        # o genero esta na crina, na cauda e nos cascos; 9-12 pelo branco, do claro ao escuro
        indices={BODY: list(range(1, 9)), WHITE: [9, 10, 11, 12], BAND: [], RED: [], YELLOW: [], BLACK: [15]},
        fixed={9: 0xF8F8F8, 10: 0xC8CCD0, 11: 0x949CA4, 12: 0x586068, 13: 0, 14: 0, 15: 0x101418},
        body_sat=(.2, .2),
        portrait=dict(yaw=40, head=(0, 2.35, 1.45), small=130, big=310),
        genus={  # inimigo = azul original do DS
            "enemy": [0x98D8FF, 0x68B8F0, 0x4498D8, 0x2C78B4, 0x1E5A90, 0x14406C, 0x0C2A4A, 0x061628],
            "fire": [0xFFC090, 0xFF9058, 0xF06034, 0xCC3C20, 0x9C2818, 0x701814, 0x480E10, 0x24060A],
            "water": [0xC8C4FF, 0x9C94FC, 0x746CF0, 0x5248D4, 0x3A32AC, 0x282280, 0x181656, 0x0A0A2A],
            "wind": [0xD0F898, 0xA0E05C, 0x70C038, 0x4C9C28, 0x347820, 0x225618, 0x143810, 0x0A1C08]}),
    "Metalbee": dict(
        folder="17_Metalbee", species=75, texture=None, units=.29, centre=-.2, travel=.3, warm=2.0, hover=True, margin=14, chrome=True,  # taos_chrome.py
        land={"sleep": [1, 1], "defeated": [.3, .7, 1]},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "021", [.12, .25, .37, .5, .62, .87]),
               ("magic", "016", [.12, .25, .5, .62, .75]), ("sleep", "008", [0, .5]), ("hit", "010", [.25, .5]),
               ("defeated", "007", [.5, .75, 1])],
        # 9-10 asas, 15 listras pretas
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [], RED: [], YELLOW: [], BLACK: [15]},
        fixed={9: 0xF4F4FF, 10: 0xA8A8D0, 11: 0, 12: 0, 13: 0, 14: 0, 15: 0x0C0A08},
        portrait=dict(yaw=35, head=(0, 2.35, .1), small=190, big=455),
        genus={  # inimigo = amarelo original do DS
            "enemy": [0xFFFF70, 0xFFF020, 0xFCD008, 0xF0A408, 0xC87408, 0x944C08, 0x602C06, 0x301404],
            "fire": [0xFFC8A8, 0xFF9474, 0xF45C44, 0xD0342C, 0xA02020, 0x701418, 0x480C10, 0x240608],
            "water": [0xC0F4FF, 0x80D8FC, 0x48B4F0, 0x2C88D4, 0x1C60A8, 0x12407C, 0x0A2850, 0x041428],
            "wind": [0xECFCA4, 0xC0F060, 0x8CD038, 0x5CA824, 0x3E8018, 0x285A10, 0x183A0A, 0x0A1C04]}),
    "Holip": dict(
        folder="07_Holip", species=76, texture=None, units=.34, centre=.17, travel=.3, purple=True, margin=16, grounded={},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .25, .37, .5, .62, .8]),
               ("magic", "006", [.12, .25, .37, .5, .62]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "007", [.5, .75, 1])],
        # 9-12 faixas rosa, 13 garras, 14 olhos
        indices={BODY: list(range(1, 9)), WHITE: [], BAND: [9, 10, 11, 12], RED: [13], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xFF9CA4, 10: 0xE46C78, 11: 0xA84454, 12: 0x5C2030, 13: 0xE86010, 14: 0xFFF010, 15: 0x08040C},
        portrait=dict(yaw=40, head=(0, .75, .85), small=185, big=440),
        genus={  # inimigo = roxo original do DS
            "enemy": [0xD8C0FF, 0xB098FC, 0x8C70EC, 0x6C50CC, 0x5038A0, 0x382674, 0x24184C, 0x120A28],
            "fire": [0xFFD0A0, 0xFFA060, 0xEC7034, 0xC84C20, 0x983418, 0x6C2212, 0x46140C, 0x240A06],
            "water": [0xB4ECFF, 0x7CCCF8, 0x4CA4E8, 0x307CC8, 0x205A9C, 0x163E74, 0x0E264C, 0x061226],
            "wind": [0xD8F8A4, 0xACE468, 0x7CC440, 0x549C2C, 0x3A7822, 0x265618, 0x163810, 0x0A1C08]}),
    "Dynamon": dict(
        folder="25_Dynamon", species=77, texture=None, units=.33, centre=0.0, travel=.3, margin=16, grounded={},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .25, .37, .5, .62, .8]),
               ("magic", "021", [.12, .25, .37, .5, .75]), ("sleep", "008", [0, .5]), ("hit", "014", [.12, .35]),
               ("defeated", "007", [.37, .75, 1])],
        # 9, 13, 10 cristais, 11-12, 14 ventre dourado
        indices={BODY: list(range(1, 9)), WHITE: [9, 13, 10], BAND: [11, 12], RED: [], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xF8F4E4, 10: 0x706078, 11: 0xB88420, 12: 0x6C4810, 13: 0xB8ACB8, 14: 0xE0A828, 15: 0x04101C},
        body_sat=(.3, .2),
        portrait=dict(yaw=40, head=(0, .85, .75), small=165, big=395),
        genus={  # inimigo = azul original do DS
            "enemy": [0x78C8FF, 0x409CFC, 0x2078EC, 0x1458D0, 0x0C40A8, 0x082C7C, 0x041C50, 0x020E28],
            "fire": [0xFFB898, 0xFC8460, 0xE85438, 0xC43424, 0x94221C, 0x681618, 0x440C10, 0x220608],
            "water": [0xA8FCFC, 0x68E4EC, 0x38C0D0, 0x2098B0, 0x147490, 0x0C526C, 0x083648, 0x041A24],
            "wind": [0xD4F48C, 0xA4DC50, 0x74BC30, 0x509824, 0x38741C, 0x245414, 0x14360C, 0x081A06]}),
    "Hootkun": dict(
        folder="21_Hootkun", species=78, texture=None, units=.30, centre=0.0, travel=.3, owl=True, hover=True, margin=18,
        # O DS so tem verde-oliva: rampa de verde a dourado, bico e pes laranja, peito rosado.
        regions=[(.64, .32, .83, .49, YELLOW), (.43, .62, .57, .8, YELLOW),
                 (.44, .44, .57, .56, WHITE)],
        vivid={BODY: "enemy", WHITE: [0xFF9898, 0xFFDCC0, 0xFFFFF0], YELLOW: [0xD84808, 0xFF8C14, 0xFFD850]},
        land={"sleep": [1, 1], "defeated": [.3, .7, 1]},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .25, .37, .5, .62, .87]),
               ("magic", "021", [.12, .25, .5, .75, .87]), ("sleep", "008", [0, .5]), ("hit", "006", [.25, .37]),
               ("defeated", "007", [.5, .75, 1])],
        # 9-10 peito claro, 14 garras
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [], RED: [], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xFFF0DC, 10: 0xF0A890, 11: 0, 12: 0, 13: 0, 14: 0xFF9018, 15: 0x0C0C04},
        portrait=dict(yaw=25, head=(0, 2.0, 0), small=165, big=395),
        genus={  # inimigo = verde-oliva original do DS
            "enemy": [0xFFF870, 0xFFE030, 0xECC81C, 0xB8BC18, 0x74A41C, 0x3C8424, 0x1C5C24, 0x0C3018],
            "fire": [0xFFE480, 0xFFB040, 0xFF7828, 0xF04828, 0xC82840, 0x941848, 0x601038, 0x300820],
            "water": [0xC8FFFF, 0x78F0FF, 0x38C8FC, 0x2898F0, 0x3068D8, 0x3444B0, 0x282C78, 0x14163C],
            "wind": [0xD8FFC0, 0x90FCA0, 0x48E888, 0x18C47C, 0x0C9C74, 0x0C7464, 0x0A4C48, 0x062828]}),
    "TiWu": dict(
        folder="46_Ti-Wu", species=79, texture=None, units=.24, centre=0.0, travel=.3, fur=True, margin=20, grounded={},
        fixed_box=(.11, .67, .32, .93),                          # caveira do cajado
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .25, .37, .5, .62, .85]),
               ("magic", "010", [.12, .25, .37, .5, .75]), ("sleep", "008", [0, .5]), ("hit", "005", [.12, .25]),
               ("defeated", "008", [.2, .4, .5])],
        # 9-10 cajado, 11-12 maos e pes, 13 rosto vermelho, 14 caveira
        indices={BODY: list(range(1, 9)), WHITE: [9, 10], BAND: [11, 12], RED: [13], YELLOW: [14], BLACK: [15]},
        fixed={9: 0x4C6830, 10: 0x20300C, 11: 0xF0A070, 12: 0xA85830, 13: 0xE81818, 14: 0xF8F8F0, 15: 0x0C0A08},
        portrait=dict(yaw=30, head=(0, 1.8, .75), small=120, big=290),
        genus={  # inimigo = pelo branco-acinzentado original do DS
            "enemy": [0xF8F8FF, 0xD8D8E4, 0xB4B4C4, 0x9090A4, 0x707084, 0x525264, 0x363644, 0x1C1C26],
            "fire": [0xFFDCC8, 0xF8B498, 0xE48C70, 0xC06850, 0x944A3C, 0x6A322A, 0x44201C, 0x22100E],
            "water": [0xD0F0FF, 0xA0D0F4, 0x74ACE0, 0x5088C0, 0x386898, 0x284C72, 0x1A324E, 0x0C1A2A],
            "wind": [0xE0FCC8, 0xB8E498, 0x90C870, 0x6CA450, 0x4E803A, 0x385E2A, 0x243E1C, 0x12200E]}),
    "Meturtle": dict(
        folder="41_Meturtle", species=80, texture=None, units=.155, centre=-.3, travel=.3, margin=16, grounded={},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .25, .37, .5, .62, .85]),
               ("magic", "014", [.25, .37, .5, .62, 1]), ("sleep", "008", [0, .5]), ("hit", "005", [.3, .6]),
               ("defeated", "014", [.25, .5, .75])],
        seq={"magic": [(0, 4), (1, 4), (2, 4), (3, 6), (4, 10)]},  # termina dentro do casco, que segura o ultimo quadro
        # 9-12 casco, 13 garras
        indices={BODY: list(range(1, 9)), WHITE: [13], BAND: [9, 10, 11, 12], RED: [], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xE0C090, 10: 0xB08C60, 11: 0x7C5C3C, 12: 0x4C3420, 13: 0xF0E0C0, 14: 0xF0B848, 15: 0x100C08},
        body_sat=(.08, .1),
        portrait=dict(yaw=40, head=(0, 1.0, 1.4), small=80, big=190),
        genus={  # inimigo = azul original do DS
            "enemy": [0xB4B8FF, 0x9094EC, 0x6C72D0, 0x5056B0, 0x3A408E, 0x2A2E6A, 0x1A1E48, 0x0C0E26],
            "fire": [0xFFB8A0, 0xF88C70, 0xE06048, 0xB84030, 0x8C2C24, 0x641E1A, 0x401212, 0x20080A],
            "water": [0xB0F4FC, 0x74D8EC, 0x44B4D0, 0x2C90B0, 0x1E6E8E, 0x144E68, 0x0C3246, 0x061A24],
            "wind": [0xD0F4A0, 0xA0D868, 0x74B844, 0x529430, 0x3A7224, 0x28521A, 0x183612, 0x0C1C08]}),
    "DoguraChaos": dict(                                          # so chefe
        folder="68_Dogura_Chaos_forma_B", species=81, texture=None, units=.165, centre=0.0, travel=.3, demon=True, margin=24, grounded={},
        clips=[("idle", "002", SIX), ("walk", "003", SIX), ("attack", "020", [.12, .25, .37, .5, .62, .8]),
               ("magic", "006", [.12, .25, .37, .5, .62]), ("sleep", "008", [0, .5]), ("hit", "005", [.08, .15]),
               ("defeated", "040", [.25, .33, .4])],
        # 9, 13 lamina, 10-12 capa vermelha, 14 olhos
        indices={BODY: list(range(1, 9)), WHITE: [9, 13], BAND: [10, 11, 12], RED: [], YELLOW: [14], BLACK: [15]},
        fixed={9: 0xF0F4FF, 10: 0xFF2818, 11: 0xB80C08, 12: 0x580404, 13: 0x8898C8, 14: 0xFFFF30, 15: 0x0C0604},
        portrait=dict(yaw=25, head=(0, 4.9, .5), small=62, big=150),
        genus={  # inimigo = pardo original do DS
            "enemy": [0xE8D0B4, 0xC4A888, 0xA08464, 0x7C6248, 0x5C4632, 0x422F20, 0x2A1C12, 0x160E08],
            "fire": [0xFFC0A0, 0xF09070, 0xCC6448, 0xA04430, 0x783020, 0x562016, 0x38140E, 0x1C0A06],
            "water": [0xB8E0FF, 0x88B8E8, 0x5C90C8, 0x406CA0, 0x2C507C, 0x1E385A, 0x12243C, 0x081220],
            "wind": [0xD0F0A8, 0xA4CC78, 0x7AA454, 0x5A803C, 0x40602C, 0x2C441E, 0x1C2C14, 0x0E160A]}),
}


def configure(name):
    """Escolhe o monstro (tambem em cada processo do pool)."""
    global NAME, CFG, MODEL, OUT, SPECIES, FRAMES, FIRST, UNITS, CENTRE_Z, INDICES, FIXED, GENUS, VIEWS
    NAME, CFG = name, MONSTERS[name]
    MODEL = TAO / CFG["folder"] / f"mon_{CFG['folder'][:2]}.glb"
    OUT = PROJECT / f"ArtExperiments/{name}HD"
    SPECIES, UNITS, CENTRE_Z = CFG["species"], CFG["units"], CFG["centre"]
    INDICES, FIXED, GENUS = CFG["indices"], CFG["fixed"], CFG["genus"]
    FRAMES = [(a, c, t) for a, c, ts in CFG["clips"] for t in ts]
    VIEWS = CFG.get("views", [0, 45, 90, 135, 180])
    FIRST = {}
    for index, (action, _, _) in enumerate(FRAMES):
        FIRST.setdefault(action, index)


# Entradas por acao (indice do quadro, ticks). Parado, sono e derrota andam a 8 entradas por segundo no jogo.
SEQUENCES = {"idle": [(i, 5) for i in range(6)], "walk": [(i, 2) for i in range(6)],
             "attack": [(0, 4), (1, 8), (2, 6), (3, 4), (4, 6), (5, 4)],
             "magic": [(0, 4), (1, 8), (2, 6), (3, 6), (4, 4)],
             "sleep": [(0, 4)] * 7 + [(1, 4)] * 7, "hit": [(0, 4), (1, 6)],
             "defeated": [(0, 4), (1, 4), (2, 4), (2, 4)]}

VIEWS = [0, 45, 90, 135, 180]        # linha 0 = frente ... 4 = costas; as de lado olham para a esquerda
OCTANT_VIEW = [4, 3, 2, 1, 0, 1, 2, 3]
FLIP = [False, True, True, True, False, False, False, False]
TILT = 20.0                           # inclinacao da camera das folhas
CELL, COLUMNS, SS = 256, 15, 3
CLASSIC, CLASSIC_FEET, CLASSIC_SS = 128, 16, 6

LUMA = np.array([.2126, .7152, .0722])


def rgb(value):
    return np.array([value >> 16 & 255, value >> 8 & 255, value & 255], float)


# ---------------------------------------------------------------- textura
def classify(img):
    """(peso do corpo 0..1, classe) por texel, pela cor da textura."""
    c = img[..., :3]
    mx, mn = c.max(-1), c.min(-1)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    r, g, b = c[..., 0], c[..., 1], c[..., 2]
    if CFG.get("warm"):                                  # corpo laranja, barriga amarela, listras roxas
        ratio = g / np.maximum(r, 1e-6) / CFG["warm"]   # 2 = o amarelo tambem e corpo
        body = np.where((r > b * 1.25) & (mx > .2), 1 - np.clip((ratio - .6) / .14, 0, 1), 0)
        k = np.full(mx.shape, BAND)
        k[b > r * .8] = WHITE
        k[mx < .22] = BLACK
        k[body > .5] = BODY
        return body, k
    if CFG.get("metal"):                                 # couraca cinza e o corpo; a cara azul fica
        body = np.where(mx > .1, 1 - np.clip((sat - .56) / .08, 0, 1), 0)
        k = np.where(body > .5, BODY, np.where(mx < .2, BLACK, WHITE))
        return body, k
    if CFG.get("capran"):                                # amarelo a marrom e o corpo; alto da cabeca verde e antena rosa ficam
        k = np.where(mx > .02, BODY, BLACK)
        k[(g > r * 1.03) & (g > .35)] = YELLOW
        k[(r > .5) & (b > g * 1.4)] = WHITE
        return (k == BODY).astype(float), k
    if CFG.get("purple"):                                # pelo roxo e o corpo; juba laranja e olhos vermelhos ficam
        k = np.where(mx > .02, BODY, BLACK)
        k[(r > .2) & (r > b * 1.5)] = BAND
        k[(r > .45) & (b < r * .55) & (g < r * .3)] = RED
        if INDICES[YELLOW]:                              # Holip: garras laranja e olhos amarelos, fora das faixas rosa
            k[(r > .3) & (b < r * .35)] = RED
            k[(r > .5) & (g > r * .75) & (b < r * .5)] = YELLOW
        return (k == BODY).astype(float), k
    if CFG.get("gecola"):                                # magenta e o corpo; chifres, pintas e patas ficam
        k = np.where(mx > .02, BODY, BLACK)
        k[(r > .2) & (b < r * .5)] = BAND
        k[(g > r * .6) & (g > b * .5) & (b > .3)] = WHITE
        return (k == BODY).astype(float), k
    if CFG.get("leostar"):                               # pelo roxo e o corpo; juba, desenhos e garras ficam
        k = np.where(mx > .01, BODY, BLACK)
        k[(r > .28) & (r > b * 1.5)] = BAND
        k[(r > .28) & (b < r * .5) & (g < r * .38)] = RED
        k[(r > .6) & (g > r * .7) & (b < r * .5)] = YELLOW
        k[(np.minimum(np.minimum(r, g), b) > .22) & (sat < .3)] = WHITE
        return (k == BODY).astype(float), k
    if CFG.get("heelan"):                                # amarelo a vermelho das asas e o corpo
        k = np.where(mx > .02, WHITE, BLACK)
        k[(r > .1) & (r <= .62) & (r > b * 1.25)] = BAND
        k[(r > .55) & (b < r * .5)] = BODY
        k[(b > r * 1.25) & (b > g)] = RED
        k[(g > r * 1.2) & (g > b)] = YELLOW
        return (k == BODY).astype(float), k
    if CFG.get("owl"):                                   # verde-oliva a amarelo e o corpo; peito claro fica
        k = np.where(mx > .02, BODY, BLACK)
        k[(np.minimum(np.minimum(r, g), b) > .2) & (sat < .6) & (r > g * .98)] = WHITE
        return (k == BODY).astype(float), k
    if CFG.get("fur"):                                   # pelo cinza e o corpo; maos, rosto e cajado ficam
        k = np.where(mx > .12, BODY, BLACK)
        k[(r > .25) & (r > b * 1.35)] = BAND
        k[(r > .4) & (g < r * .35) & (b < r * .35)] = RED
        k[(g > r * 1.15) & (g > b * 1.15)] = WHITE
        return (k == BODY).astype(float), k
    if CFG.get("demon"):                                 # pele parda e o corpo; capa, lamina e olhos ficam
        k = np.where(mx > .02, BODY, BLACK)
        k[(r > .12) & (g < r * .38) & (b < r * .38)] = BAND
        k[(b > r * 1.03) & (mx > .2)] = WHITE
        k[(r > .7) & (g > r * .85) & (b < r * .5)] = YELLOW
        return (k == BODY).astype(float), k
    if CFG.get("bat"):                                   # vermelho e o corpo; garras azuis e olhos ficam
        k = np.where(mx > .02, BODY, BLACK)
        k[b > r * .55] = WHITE
        k[(r > .5) & (g > r * .6) & (b < r * .5)] = YELLOW
        return (k == BODY).astype(float), k
    if CFG.get("missure"):                               # pelo cinza-esverdeado e o corpo; o resto e quente ou claro
        warm = (r > .28) & (r > b * 1.7) & (r > g * 1.12)
        k = np.where(mx > .02, BODY, BLACK)
        k[warm] = BAND
        k[(r > .2) & (g < r * .35) & (b < r * .35)] = RED
        k[(r > .6) & (g > r * .72) & (b < r * .45)] = YELLOW
        k[(r > .55) & (g > r * .72) & (r > b * 1.12) & (b >= r * .45)] = WHITE
        return (k == BODY).astype(float), k
    if CFG.get("dark"):                                  # tudo e corpo, menos olhos e boca
        k = np.full(mx.shape, BODY)
        k[(r > .5) & (b < r * .4) & (g > r * .6)] = YELLOW
        k[(r > .4) & (b < r * .4) & (g < r * .5)] = RED
        if CFG.get("toes"):                              # unhas rosadas e o laranja da testa
            k[(r > .3) & (r > g * 1.25) & (r > b * 1.12)] = BAND
            k[(r > .5) & (b < r * .4) & (g <= r * .68)] = RED
        return (k == BODY).astype(float), k
    blue = (b > r) & (b >= g * .95)
    body = np.where(blue, np.clip((sat - CFG["body_sat"][0]) / CFG["body_sat"][1], 0, 1), 0)
    warm = (r > b) & (sat > .3)
    k = np.full(mx.shape, WHITE)
    k[mx < .22] = BLACK
    k[warm & (mx >= .22)] = BAND
    if INDICES[RED]:
        k[warm & (r > .3) & (g < r * .35)] = RED
    k[warm & (r > .6) & (g > r * .62) & (b < r * .25)] = YELLOW
    k[body > .5] = BODY
    return body, k


def classes(img):
    body, k = classify(img)
    for u0, v0, u1, v1, klass in CFG.get("regions", ()):  # partes que a cor nao separa: classe pela posicao na textura
        h, w = k.shape
        box = np.zeros(k.shape, bool)
        box[int(v0 * h):int(v1 * h), int(u0 * w):int(u1 * w)] = True
        box &= k != BLACK
        k[box] = klass
        body = np.where(box, float(klass == BODY), body)
    if "fixed_box" in CFG:                               # u0, v0, u1, v1: nao muda com o genero
        u0, v0, u1, v1 = CFG["fixed_box"]
        h, w = k.shape
        box = np.zeros(k.shape, bool)
        box[int(v0 * h):int(v1 * h), int(u0 * w):int(u1 * w)] = True
        k[box & (k == BODY)] = YELLOW
        body = np.where(box, 0, body)
    return body, k


def vivid(img, k):
    """Cores mais vivas: a luminancia de cada classe corre por uma rampa de varias cores (escuro -> claro).
    vivid = {classe: rampa ou "enemy"}; "enemy" usa a rampa do genero, que assim tambem vale nas outras paletas."""
    out = img.copy()
    luma = img[..., :3] @ (LUMA / LUMA.sum())
    for klass, ramp in CFG["vivid"].items():
        m = k == klass
        if not m.any():
            continue
        colors = np.array([rgb(c) for c in (GENUS["enemy"][::-1] if ramp == "enemy" else ramp)]) / 255
        lo, hi = np.percentile(luma[m], [3, 97])
        t = np.clip((luma - lo) / max(hi - lo, 1e-3), 0, 1) * .88 + .12
        new = np.stack([np.interp(t, np.linspace(0, 1, len(colors)), colors[:, c]) for c in range(3)], -1)
        weight = m.astype(float)
        weight = sum(np.roll(weight, (i, j), (0, 1)) for i in (-1, 0, 1) for j in (-1, 0, 1)) / 9 * (weight if img.shape[0] < 128 else 1)
        out[..., :3] = out[..., :3] * (1 - weight[..., None]) + new * weight[..., None]
    return out


def load_textures():
    small = np.asarray(Image.open((MODEL.parent / CFG["texture"] if CFG["texture"] else next(MODEL.parent.glob("*.png")))).convert("RGB")) / 255.0
    big = np.asarray(Image.open(OUT / "texture_4x.png").convert("RGB")) / 255.0
    return small, big


# ---------------------------------------------------------------- malha
class Model:
    def __init__(self):
        self.g = G.Glb(str(MODEL))
        self.names = [a["name"][-3:] for a in self.g.j["animations"]]
        parts = self.g.meshes(None, 0)                  # todas as partes usam a mesma textura
        mat, at, tris = parts[0][4], 0, []
        for part in parts:
            tris.append(part[3] + at)
            at += len(part[0])
        q, tri = np.concatenate([p[0] for p in parts]), np.concatenate(tris)
        self.uv = np.concatenate([p[1] for p in parts])
        self.rest = q[:, 2].mean()
        self.slab = None
        if "sheet" in CFG:
            part, thick = CFG["sheet"]
            start, count = sum(len(p[0]) for p in parts[:part]), len(parts[part][0])
            front = tris[part]
            back = front - start + len(q)
            _, same = np.unique(np.round(q[start:start + count], 4), axis=0, return_inverse=True)
            same = same.reshape(-1)
            edges = {}
            for t in front - start:
                for i, j in ((0, 1), (1, 2), (2, 0)):
                    edges.setdefault(frozenset((same[t[i]], same[t[j]])), []).append((t[i], t[j]))
            rim = [e[0] for e in edges.values() if len(e) == 1]       # borda: fecha a lateral
            walls = [w for i, j in rim for w in ((j + start, i + start, i + len(q)), (j + start, i + len(q), j + len(q)))]
            self.slab = start, count, front, same, thick
            tri = np.concatenate([tri, back[:, ::-1], np.array(walls)])
            self.uv = np.concatenate([self.uv, self.uv[start:start + count]])
            q = self.thicken(q)
        self.wrap = self.g.wrap(mat)
        self.double = bool(mat.get("doubleSided"))
        # Vertices repetidos (costuras de UV) compartilham a normal.
        _, self.weld = np.unique(np.round(q, 4), axis=0, return_inverse=True)
        self.weld = self.weld.reshape(-1)
        self.tri = tri
        self.corner_uv = self.uv[tri]
        if CFG.get("plain"):
            self.corner_uv = self.corner_uv * [.5, 1]
            self.corner_uv[list(CFG["plain"]), :, 0] += .5
        self.level(3)
        self.armor = None                                # casca refeita: taos_armor ou taos_steel
        shell = taos_armor if CFG.get("armor") else taos_steel if CFG.get("steel") else \
            taos_chrome if CFG.get("chrome") else None
        if shell:
            shell.setup(self, CFG["clips"][0][1])
            self.armor = shell

    def level(self, n):
        """Pesos baricentricos de cada triangulo dividido em n*n."""
        pts = [(i, j) for i in range(n + 1) for j in range(n + 1 - i)]
        at = {p: k for k, p in enumerate(pts)}
        self.bary = np.array([[(n - i - j) / n, i / n, j / n] for i, j in pts])
        sub = []
        for i in range(n):
            for j in range(n - i):
                sub.append((at[i, j], at[i + 1, j], at[i, j + 1]))
                if i + j < n - 1:
                    sub.append((at[i + 1, j], at[i + 1, j + 1], at[i, j + 1]))
        self.sub = np.array(sub)

    def thicken(self, q):
        """Acrescenta a face de tras da lamina, recuada pela normal."""
        if not self.slab:
            return q
        start, count, front, same, thick = self.slab
        p = q[front]
        face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        acc = np.zeros((same.max() + 1, 3))
        for c in range(3):
            np.add.at(acc, same[front[:, c] - start], face)
        acc /= np.maximum(np.linalg.norm(acc, axis=1, keepdims=True), 1e-9)
        return np.concatenate([q, q[start:start + count] - acc[same] * thick])

    def pose(self, clip, t):
        q = np.concatenate([p[0] for p in self.g.meshes(self.names.index(clip), t)])
        keep = CFG.get("travel", 1)
        if keep != 1:
            q = q - [0, 0, (q[:, 2].mean() - self.rest) * (1 - keep)]
        return self.armor.attach(self, q) if self.armor else self.thicken(q)

    def surface(self, q, smooth):
        """Posicoes, normais e uv por triangulo pequeno (M,3,*)."""
        p = q[self.tri]
        face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        acc = np.zeros((self.weld.max() + 1, 3))
        for c in range(3):
            np.add.at(acc, self.weld[self.tri[:, c]], face)
        nv = acc / np.maximum(np.linalg.norm(acc, axis=1, keepdims=True), 1e-9)
        nrm = nv[self.weld[self.tri]]
        unit = face / np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-9)
        # Dobra forte (dentes, orelhas, garras): fica com a normal da propria face.
        sharp = (nrm * unit[:, None]).sum(-1, keepdims=True) < .35
        if self.armor:
            sharp &= (self.part != 1)[:, None, None]             # a casca se desloca pela normal: sem frestas
        nrm = np.where(sharp, unit[:, None], nrm)
        b = self.bary
        P = np.einsum("kc,tcx->tkx", b, p)
        N = np.einsum("kc,tcx->tkx", b, nrm)
        N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9)
        U = np.einsum("kc,tcx->tkx", b, self.corner_uv)
        if smooth:  # Phong tessellation: arredonda a silhueta do modelo de 250 triangulos
            off = ((P[:, :, None] - p[:, None]) * nrm[:, None]).sum(-1, keepdims=True)
            proj = P[:, :, None] - off * nrm[:, None]
            P = P * .4 + np.einsum("kc,tkcx->tkx", b, proj) * .6
        if self.armor:
            R = np.einsum("kc,tcx->tkx", b, self.corner_rest)
            P = self.armor.displace(self, P, N, R, self.part)
            U = np.concatenate([U, R, np.broadcast_to(self.part[:, None, None], (*R.shape[:2], 1))], -1)
        s = self.sub
        return P[:, s].reshape(-1, 3, 3), N[:, s].reshape(-1, 3, 3), U[:, s].reshape(-1, 3, U.shape[-1])


def rotation(yaw, tilt=TILT):
    a, b = math.radians(-yaw), math.radians(tilt)
    return np.array([[1, 0, 0], [0, math.cos(b), -math.sin(b)], [0, math.sin(b), math.cos(b)]]) @ \
        np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])


def bilinear(tex, u, v, wrap):
    h, w = tex.shape[:2]
    x, y = u * w - .5, v * h - .5
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = (x - x0)[:, None], (y - y0)[:, None]

    def at(ix, iy):
        return tex[G.texel((iy + .5) / h, h, wrap[1]), G.texel((ix + .5) / w, w, wrap[0])]
    return (at(x0, y0) * (1 - fx) + at(x0 + 1, y0) * fx) * (1 - fy) + \
        (at(x0, y0 + 1) * (1 - fx) + at(x0 + 1, y0 + 1) * fx) * fy


def raster(dog, P, N, U, turn, scale, size, origin, tex, nearest):
    """tex: (H,W,C). Devolve atributos (size,size,C), normal na vista, profundidade e cobertura."""
    p = (P - [0, 0, CENTRE_Z]) @ turn.T
    n = N @ turn.T
    x, y, z = p[..., 0] * scale + origin[0], origin[1] - p[..., 1] * scale, p[..., 2]
    d = (x[:, 1] - x[:, 0]) * (y[:, 2] - y[:, 0]) - (x[:, 2] - x[:, 0]) * (y[:, 1] - y[:, 0])
    depth = np.full((size, size), -1e9)
    ids = np.full((size, size), -1)
    bars = np.zeros((size, size, 2))
    for t in np.nonzero((np.abs(d) > 1e-9) & (dog.double | (d < 0)))[0]:
        X, Y = x[t], y[t]
        x0, x1 = max(int(X.min()), 0), min(int(X.max()) + 2, size)
        y0, y1 = max(int(Y.min()), 0), min(int(Y.max()) + 2, size)
        if x0 >= x1 or y0 >= y1:
            continue
        gx = np.arange(x0, x1) + .5 - X[0]
        gy = (np.arange(y0, y1) + .5 - Y[0])[:, None]
        w1 = (gx * (Y[2] - Y[0]) - (X[2] - X[0]) * gy) / d[t]
        w2 = ((X[1] - X[0]) * gy - gx * (Y[1] - Y[0])) / d[t]
        w0 = 1 - w1 - w2
        zz = w0 * z[t, 0] + w1 * z[t, 1] + w2 * z[t, 2]
        view = depth[y0:y1, x0:x1]
        m = (w0 >= -1e-7) & (w1 >= -1e-7) & (w2 >= -1e-7) & (zz > view)
        if m.any():
            view[m] = zz[m]
            ids[y0:y1, x0:x1][m] = t
            bars[y0:y1, x0:x1][m] = np.stack([w1[m], w2[m]], 1)
    hit = ids >= 0
    k, b = ids[hit], bars[hit]
    w = np.c_[1 - b.sum(1), b]
    uv = np.einsum("nc,ncx->nx", w, U[k])
    nn = np.einsum("nc,ncx->nx", w, n[k])
    nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
    nn *= np.where(nn[:, 2:] < 0, -1, 1)
    if nearest:
        val = tex[G.texel(uv[:, 1], tex.shape[0], dog.wrap[1]), G.texel(uv[:, 0], tex.shape[1], dog.wrap[0])]
    else:
        val = bilinear(tex, uv[:, 0], uv[:, 1], dog.wrap)
    attr = np.zeros((size, size, tex.shape[2]))
    attr[hit] = val
    nor = np.zeros((size, size, 3))
    nor[hit] = nn
    if dog.armor:
        local = np.zeros((size, size, 4))
        local[hit] = uv[:, 2:]
        attr, nor = dog.armor.carve(attr, nor, local, hit, scale, not nearest)
    return attr, nor, depth, hit


def grow(m, r):
    out = m.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if (dx or dy) and dx * dx + dy * dy <= r * r + .5:
                src = m[max(0, -dy):m.shape[0] - max(0, dy), max(0, -dx):m.shape[1] - max(0, dx)]
                out[max(0, dy):m.shape[0] - max(0, -dy), max(0, dx):m.shape[1] - max(0, -dx)] |= src
    return out


def smooth_step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def paint(attr, nor, depth, hit, unit, line):
    """Luz de cima e da esquerda, brilho leve e contorno escuro. attr = rgb + peso do corpo."""
    base, body = attr[..., :3], attr[..., 3]
    key = np.array([-.45, .72, .53])
    lit = np.clip((nor * key).sum(-1), 0, 1)
    fill = np.clip((nor * [.6, .1, .55]).sum(-1), 0, 1)
    shade = .56 + .62 * smooth_step(.05, .95, lit) + .12 * fill
    col = base * shade[..., None]
    half = np.array([-.26, .42, .87])
    spec = np.clip((nor * half).sum(-1), 0, 1) ** 26 * .28
    col = col + spec[..., None] * (1 - col.clip(0, 1))
    edge = smooth_step(.0, .42, nor[..., 2])          # escurece onde a superficie foge da camera
    col = col * (.5 + .5 * edge)[..., None]
    col = np.clip(col, 0, 1)
    # Contorno interno: salto de profundidade entre partes (perna na frente do corpo, focinho no peito).
    d = np.where(hit, depth, np.nan)
    step = np.zeros(hit.shape, bool)
    for ax in (0, 1):
        for s in (-1, 1):
            other = np.roll(d, s * max(1, line // 2), ax)
            step |= np.nan_to_num(other - d, nan=0) > .16 * unit
    ink = np.array([.015, .05, .08])
    k = (step & hit)[..., None] * .62
    col = col * (1 - k) + ink * k
    # Contorno externo.
    out = grow(hit, line) & ~hit
    col[out] = ink
    alpha = (hit | out).astype(float)
    mask = np.where(hit, body, 0)
    # O contorno acompanha o corpo mais proximo, para mudar junto com o genero.
    mask[out] = 1
    return col, alpha, mask


def shrink(img, n):
    h, w = img.shape[0] // n, img.shape[1] // n
    return img[:h * n, :w * n].reshape(h, n, w, n, -1).mean((1, 3))


# ---------------------------------------------------------------- quadros
_DOG = _TEX = None


def setup():
    global _DOG, _TEX
    if _DOG is None:
        _DOG = Model()
        small, big = load_textures()
        body, _ = classes(big)
        _, klass = classes(small)
        if "vivid" in CFG:
            big, small = vivid(big, classes(big)[1]), vivid(small, klass)
        if "lift" in CFG:
            gain, add = CFG["lift"]
            big = big + ((big * gain + add).clip(0, 1) - big) * body[..., None]
            small = np.where((klass == BODY)[..., None], (small * gain + add).clip(0, 1), small)
        _TEX = (np.dstack([small, klass]), np.dstack([big, body]))
        if CFG.get("plain"):                             # segunda copia da textura, que nao muda com o genero
            _TEX = (np.hstack([_TEX[0], np.dstack([small, np.full(klass.shape, RED)])]),
                    np.hstack([_TEX[1], np.dstack([big, body * 0])]))
    return _DOG, _TEX


def hd_frame(args):
    view, frame, ppu, ground = args
    dog, tex = setup()
    _, clip, t = FRAMES[frame]
    P, N, U = dog.surface(dog.pose(clip, t), True)
    size = CELL * SS
    a, n, d, h = raster(dog, P, N, U, rotation(VIEWS[view]), ppu * UNITS * SS, size,
                        (size / 2, size - (ground + .5) * SS), tex[1], False)
    col, alpha, mask = paint(a, n, d, h, 1, 4)
    small = shrink(np.dstack([col * alpha[..., None], mask * alpha, alpha]), SS)
    al = np.maximum(small[..., 4:], 1e-6)
    return view, frame, np.dstack([small[..., :3] / al, small[..., 4]]), small[..., 3] / al[..., 0]


def classic_index(attr, nor, hit, n):
    """Um indice por pixel final: classe mais votada e luminancia media dela."""
    lit = np.clip((nor * [-.45, .72, .53]).sum(-1), 0, 1)
    shade = .72 + .42 * lit
    luma = np.clip((attr[..., :3] @ LUMA) * shade, 0, 1) * 255
    h = hit.shape[0] // n
    def split(x):
        return x.reshape(h, n, h, n).transpose(0, 2, 1, 3).reshape(h, h, n * n)
    kl, lu, hi = split(attr[..., 3].round().astype(int)), split(luma), split(hit)
    votes = np.stack([((kl == k) & hi).sum(-1) if INDICES[k] else np.zeros((h, h)) for k in range(6)], -1).astype(float)
    votes[..., YELLOW] *= 2.2      # o olho tem poucos texels
    votes[..., RED] *= 1.3
    best = votes.argmax(-1)
    out = np.zeros((h, h), np.uint8)
    cover = hi.mean(-1) > .45
    for k, idx in INDICES.items():
        if not idx:
            continue
        m = (kl == k) & hi
        mean = (lu * m).sum(-1) / np.maximum(m.sum(-1), 1)
        cols = [GENUS["enemy"][i - 1] if k == BODY else FIXED[i] for i in idx]
        steps = np.array([rgb(c) @ LUMA for c in cols])
        near = np.abs(mean[..., None] - steps).argmin(-1)
        pick = cover & (best == k)
        out[pick] = np.array(idx)[near][pick]
    # Contorno de um pixel por dentro da silhueta, so embaixo e dos lados (como nos sprites do PS1).
    solid = out > 0
    border = solid & ~(np.roll(solid, 1, 1) & np.roll(solid, -1, 1) & np.roll(solid, -1, 0))
    out[border & (out <= 8)] = np.minimum(out[border & (out <= 8)] + 2, 8)
    return out


def classic_frame(args):
    view, clip, t, ground = args
    dog, tex = setup()
    P, N, U = dog.surface(dog.pose(clip, t), False)
    size = CLASSIC * CLASSIC_SS
    a, n, d, h = raster(dog, P, N, U, rotation(VIEWS[view]), 64 * UNITS * CLASSIC_SS, size,
                        (size / 2, size - (CLASSIC_FEET + ground) * CLASSIC_SS), tex[0], True)
    return classic_index(a, n, h, CLASSIC_SS)


def land(dog, view, frame, drop):
    """Altura (projetada) que o quadro desce, alem de drop, para encostar no chao."""
    action, clip, t = FRAMES[frame]
    parts = CFG.get("land", {}).get(action)
    part = parts[frame - FIRST[action]] if parts else CFG["grounded"].get(action, 1) if "grounded" in CFG else 0
    if not part:
        return 0
    y = ((dog.pose(clip, t) - [0, 0, CENTRE_Z]) @ rotation(VIEWS[view]).T)[:, 1]
    low = y.min()
    if "feet" in CFG:                                    # a tromba pode passar um pouco dos pes, sem sumir no chao
        height, side = CFG["feet"]
        rest = dog.pose(FRAMES[0][1], 0)
        low = min(y[(rest[:, 1] < height) & (np.abs(rest[:, 0]) > side)].min(), low + .06 / UNITS)
    return (low - drop) * part


def ground_drop(dog):
    """Quanto a pata mais baixa fica abaixo da origem projetada, por vista (unidades do modelo), em parado e andando."""
    if CFG.get("hover"):
        return [0] * len(VIEWS)
    out = []
    for yaw in VIEWS:
        turn = rotation(yaw)
        out.append(min(((dog.pose(c, t) - [0, 0, CENTRE_Z]) @ turn.T)[:, 1].min()
                       for a, c, t in FRAMES if a in ("idle", "walk")))
    return out


def fit(dog, drop):
    """Maior ppu em que todos os quadros cabem na celula (mais contorno)."""
    wide = up = down = 0
    for v, yaw in enumerate(VIEWS):
        turn = rotation(yaw)
        for f, (_, c, t) in enumerate(FRAMES):
            p = (dog.pose(c, t) - [0, 0, CENTRE_Z]) @ turn.T - [0, land(dog, v, f, drop[v]), 0]
            wide, up = max(wide, np.abs(p[:, 0]).max()), max(up, (p[:, 1] - drop[v]).max())
            down = max(down, (drop[v] - p[:, 1]).max())
    room = CELL - CFG.get("margin", 10)
    return min(room / 2 / wide, room / (up + down)) / UNITS, down


# ---------------------------------------------------------------- paletas
def genus_ramp(name):
    return np.array([rgb(c) for c in GENUS[name]])


def lut(name, enemy_curve):
    """Linha 0: luminancia -> cor do corpo. O inimigo usa a curva medida na propria folha (nao muda nada)."""
    out = np.repeat(np.linspace(0, 255, 256)[None, :, None], 4, 0).repeat(3, 2)
    if name == "enemy":
        out[0] = enemy_curve
        return out
    base = genus_ramp("enemy") @ LUMA
    order = np.argsort(base)
    for c in range(3):
        out[0, :, c] = np.interp(np.arange(256), np.r_[0, base[order], 255],
                                 np.r_[genus_ramp(name)[order[0], c] * .35, genus_ramp(name)[order, c], 255])
    return out


def enemy_curve(sheet, mask):
    px = sheet[(mask > .97) & (sheet[..., 3] > .97)][:, :3] * 255
    l = np.clip(px @ LUMA, 0, 255).astype(int)
    n = np.bincount(l, minlength=256)
    good = np.nonzero(n > 30)[0]
    curve = np.zeros((256, 3))
    for c in range(3):
        mean = np.bincount(l, px[:, c], 256)[good] / n[good]
        curve[:, c] = np.interp(np.arange(256), np.r_[0, good, 255], np.r_[0, mean, 255])
    return curve


def recolor(img, mask, table):
    l = np.clip(img[..., :3] * 255 @ LUMA, 0, 255).astype(int)
    m = mask[..., None]
    return np.dstack([img[..., :3] * (1 - m) + table[0][l] / 255 * m, img[..., 3]])


def to_image(a):
    return Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8))


# ---------------------------------------------------------------- montagem
def build(pool):
    dog, _ = setup()
    drop = ground_drop(dog)
    ppu, below = fit(dog, drop)
    base = max(below, 0) * ppu * UNITS + CFG.get("floor", 4)                       # linha do chao dentro da celula
    jobs = [(v, f, ppu, base - (drop[v] + land(dog, v, f, drop[v])) * ppu * UNITS) for v in range(5) for f in range(len(FRAMES))]
    count = len(jobs)
    rows = -(-count // COLUMNS)
    H, W = rows * CELL, COLUMNS * CELL
    sheet, mask = np.zeros((H, W, 4)), np.zeros((H, W))
    rects = [None] * (rows * COLUMNS)
    for v, f, img, m in pool.map(hd_frame, jobs, chunksize=4):
        k = v * len(FRAMES) + f
        x, y = k % COLUMNS * CELL, k // COLUMNS * CELL
        sheet[y:y + CELL, x:x + CELL], mask[y:y + CELL, x:x + CELL] = img, m
        yy, xx = np.nonzero(img[..., 3] > .02)
        x0, x1, y0, y1 = max(xx.min() - 2, 0), min(xx.max() + 3, CELL), max(yy.min() - 2, 0), min(yy.max() + 3, CELL)
        assert yy.min() > 0 and xx.min() > 0 and xx.max() < CELL - 1 and yy.max() < CELL - 1, (v, f)
        # No ar, o recorte vai ate o chao: o jogo recusa pivo muito fora dele.
        if CFG.get("hover") or CELL - base - y1 > .4 * (y1 - y0):
            y1 = max(y1, math.ceil(CELL - base))
        x0, x1 = min(x0, CELL // 2), max(x1, CELL // 2 + 1)                     # idem para os lados
        w, h = int(x1 - x0), int(y1 - y0)
        rects[k] = {"x": int(x + x0), "y": int(H - (y + y1)), "width": w, "height": h,
                    "pivotX": (CELL / 2 - x0) / w, "pivotY": (y1 - (CELL - base)) / h}
    for k, r in enumerate(rects):
        if r is None:
            rects[k] = dict(rects[0])
    actions = []
    for name, seq in {**SEQUENCES, **CFG.get("seq", {})}.items():
        actions.append({"name": name, "directions": [
            {"frames": [OCTANT_VIEW[o] * len(FRAMES) + FIRST[name] + i for i, _ in seq], "ticks": [t for _, t in seq]}
            for o in range(8)]})
    layout = {"cellSize": CELL, "columns": COLUMNS, "rows": rows, "ticksPerSecond": 60, "pixelsPerUnit": round(ppu, 3),
              "flipX": FLIP, "frameRects": rects, "actions": actions}
    return sheet, mask, layout, drop


def build_classic(pool, drop):
    cols = []
    for name, picks in (("idle", [0, 3]), ("walk", [0, 1, 2, 4, 5]), ("attack", [0, 1, 2, 3, 5]),
                        ("magic", [0, 1, 1, 2, 3, 4]), ("sleep", [0, 1]), ("hit", [1])):
        cols += [FRAMES[FIRST[name] + i] for i in picks]
    assert len(cols) == 21
    atlas = np.zeros((5 * CLASSIC, 21 * CLASSIC, 4), np.uint8)
    dog, _ = setup()
    jobs = [(v, c, t, -(drop[v] + land(dog, v, FRAMES.index((a, c, t)), drop[v])) * 64 * UNITS)
            for v in range(5) for a, c, t in cols]
    for k, idx in enumerate(pool.map(classic_frame, jobs, chunksize=4)):
        y, x = k // 21 * CLASSIC, k % 21 * CLASSIC
        atlas[y:y + CLASSIC, x:x + CLASSIC, 0] = idx
        atlas[y:y + CLASSIC, x:x + CLASSIC, 3] = (idx > 0) * 255
    return atlas


def portrait(small):
    """Cabeca de tres quartos. small: 30x32 indexado; senao 256x256 com mascara."""
    dog, tex = setup()
    P, N, U = dog.surface(dog.pose(FRAMES[0][1], 0), not small)
    cfg = CFG["portrait"]
    turn = rotation(cfg["yaw"], 8)
    head = (np.array(cfg["head"]) - [0, 0, CENTRE_Z]) @ turn.T
    if small:
        n, size = 10, 320
        a, no, d, h = raster(dog, P, N, U, turn, cfg["small"], size, (size / 2 - head[0] * cfg["small"], size / 2 + head[1] * cfg["small"]), tex[0], True)
        return classic_index(a, no, h, n)
    size = 768
    a, no, d, h = raster(dog, P, N, U, turn, cfg["big"], size, (size / 2 - head[0] * cfg["big"], size / 2 + head[1] * cfg["big"]), tex[1], False)
    col, alpha, m = paint(a, no, d, h, 1, 6)
    s = shrink(np.dstack([col * alpha[..., None], m * alpha, alpha]), 3)
    al = np.maximum(s[..., 4:], 1e-6)
    return np.dstack([s[..., :3] / al, s[..., 4]]), s[..., 3] / al[..., 0]


def indexed_colors(idx, genus):
    table = np.zeros((16, 4), np.uint8)
    for i in range(1, 16):
        table[i] = [*rgb(GENUS[genus][i - 1] if i <= 8 else FIXED[i]), 255]
    return Image.fromarray(table[idx])


def main():
    configure(sys.argv[1])
    low = NAME.lower()
    OUT.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(8, initializer=configure, initargs=(NAME,)) as pool:
        sheet, mask, layout, drop = build(pool)
        classic = build_classic(pool, drop)
    to_image(sheet).save(OUT / f"{NAME}.png")
    to_image(np.dstack([mask, mask * 0, mask * 0, sheet[..., 3]])).save(OUT / f"{NAME}_VariantMask.png")
    (OUT / f"{NAME}.json").write_text(json.dumps(layout, separators=(",", ":")))
    Image.fromarray(classic).save(OUT / f"monster_{SPECIES:02x}.png")
    curve = enemy_curve(sheet, mask)
    tables = {g: lut(g, curve) for g in GENUS}
    for g, t in tables.items():
        Image.fromarray(t.clip(0, 255).astype(np.uint8), "RGB").save(OUT / f"{NAME}_Lut_{g}.png")
    face, face_mask = portrait(False)
    tiny = portrait(True)
    for g in ("fire", "water", "wind"):
        to_image(recolor(face, face_mask, tables[g])).save(OUT / f"portrait_{low}_{g}.png")
        indexed_colors(tiny, g).save(OUT / f"portrait_{low}_{g}_classic.png")
    preview(sheet, mask, tables, classic)
    print("ppu", layout["pixelsPerUnit"], "folha", sheet.shape[1::-1], "classic", classic.shape[1::-1])
    if "--install" in sys.argv:
        install()


def preview(sheet, mask, tables, classic):
    n = len(FRAMES)
    bg = Image.new("RGBA", (6 * 256, 5 * 256 + 4 * 256), (92, 98, 110, 255))

    def cel(k, g):
        x, y = k % COLUMNS * CELL, k // COLUMNS * CELL
        s = np.s_[y:y + CELL, x:x + CELL]
        return to_image(recolor(sheet[s], mask[s], tables[g]))
    for v in range(5):
        for c, f in enumerate((0, FIRST["walk"] + 1, FIRST["attack"] + 2, FIRST["magic"] + 1, FIRST["sleep"], FIRST["hit"] + 1)):
            bg.alpha_composite(cel(v * n + f, "enemy"), (c * 256, v * 256))
    for r, g in enumerate(GENUS):
        for c, v in enumerate((0, 1, 2)):
            bg.alpha_composite(cel(v * n, g), (c * 256, (5 + r) * 256))
            i = classic[v * CLASSIC:(v + 1) * CLASSIC, 0:CLASSIC, 0]
            bg.alpha_composite(indexed_colors(i, g).resize((256, 256), 0), ((c + 3) * 256, (5 + r) * 256))
    bg.convert("RGB").save(OUT / "preview.png")


# ---------------------------------------------------------------- instalacao
def install(lock=None):
    low = NAME.lower()
    import shutil
    import build_streamed_hd_art as E
    hd = RES / "Reimagined/Monsters/HD"
    copies = [(OUT / f"monster_{SPECIES:02x}.png", RES / f"Monsters/RetailActions/monster_{SPECIES:02x}.png"),
              (OUT / f"{NAME}.json", hd / f"{NAME}.json")]
    copies += [(OUT / f"{NAME}_Lut_{g}.png", hd / f"{NAME}_Lut_{g}.png") for g in GENUS]
    drawn = (TAO.parent / f"portraits/75/0{CFG['folder'][:2]}.png").exists()   # ficha do DS: build_taos_portraits.py
    for g in () if drawn else ("fire", "water", "wind"):
        copies.append((OUT / f"portrait_{low}_{g}.png", RES / f"Reimagined/Tower/StatusPortraits/portrait_{low}_{g}.png"))
        copies.append((OUT / f"portrait_{low}_{g}_classic.png",
                       PROJECT / f"Assets/AzureDreams/Sprites/Portraits/ADStateDisplay/portrait_{low}_{g}.png"))
    for src, dst in copies:
        shutil.copyfile(src, dst)
    keep = PROJECT / "Validation/HdMove/Originals/Monsters/HD"
    lines = {}
    for name in (NAME, f"{NAME}_VariantMask"):
        img = Image.open(OUT / f"{name}.png").convert("RGBA")
        shutil.copyfile(OUT / f"{name}.png", keep / f"{name}.png")
        is_mask = name.endswith("Mask")
        if is_mask:
            img = img.resize((img.width // 2, img.height // 2), Image.BOX)
        arr = np.array(img)
        if not is_mask:
            arr = E.bleed(arr)
        blob = gzip.compress(E.encode_chain(np.ascontiguousarray(np.flipud(arr)), 1), 9, mtime=0)
        (E.OUT / f"Monsters/HD/{name}.dxt5z").write_bytes(blob)
        # caminho, largura, altura, mips, filtro, wrap, linear, formato (0 = DXT5)
        lines[f"Monsters/HD/{name}"] = f"Monsters/HD/{name}\t{img.width}\t{img.height}\t1\t2\t1\t{int(is_mask)}\t0"
    from contextlib import nullcontext
    with lock or nullcontext():
        manifest(E, lines)


def manifest(E, lines):
    raw = E.MANIFEST.read_bytes().decode("utf-8")
    nl = "\r\n" if "\r\n" in raw else "\n"
    rows = [r for r in raw.split(nl) if r.split("\t")[0] not in lines]
    at = next(i for i, r in enumerate(rows) if r.startswith("Monsters/HD/") and r.split("\t")[0] > min(lines))
    rows[at:at] = list(lines.values())
    E.MANIFEST.write_bytes(nl.join(rows).encode("utf-8"))
    print("instalado; rode Tools/transcode_mask_blobs_dxt1.py --apply")


def install_built(names):
    """Instala varios ja gerados, em paralelo; so o manifesto e escrito um por vez."""
    from multiprocessing import Manager
    with Manager() as manager, ProcessPoolExecutor(5) as pool:
        lock = manager.Lock()
        for job in [pool.submit(install_one, n, lock) for n in names]:
            job.result()


def install_one(name, lock):
    configure(name)
    install(lock)


if __name__ == "__main__":
    if sys.argv[1] == "--install-built":
        install_built(sys.argv[2:])
    else:
        main()
