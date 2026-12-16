# Conteúdo não utilizado no Azure Dreams original (NTSC-U) — 2026-12-15

Análise estática de TOWN.BIN, DUNGEON.BIN, MAIN.BIN, SLUS e do decomp. Scripts em `Validation/UnusedOriginalContent`
(rodar da raiz do workspace). "Não usado" = nenhuma referência encontrada; não foi testado em emulador.

## Método (NPCs)
- Tabela de tipos de objeto da cidade: TOWN.BIN 0x561F0 (VA 0x800D3950), índice = tipo (porta = 0x50, confere).
- Registros de cena (0x14 bytes): u16 0x4000, u16 flag, u8, u8, u16, u32 script, u16 tipo (+12), u16, u16 x, u16 z (1/64).
- Controle: academia, piscina, cassino, pista e restaurante aparecem com os moradores conhecidos.

## Pessoas
| Pessoa (slot) | Situação |
| --- | --- |
| veldo (17, Beldo na cidade), inu (67, cachorro) | só o nome nos símbolos; sem inicializador |
| 81, 82; uma variante da Mia (0x4ACF4) | inicializador sem nenhuma referência. 81 = segunda coelhinha do cassino (cabelo azul, arte própria; texturas na cena 2b); 82 = corpo da miru |
| hunter4 (55), hunter5 (56), kyaku (63, "cliente") | na tabela, nunca colocados, sem fala; corpos iguais a bet, hunter1 e dai |
| baba (48), roupa normal | nunca colocada; só a versão de piscina (tipo 110) aparece. Arte própria |
| odori3 (72), odori4 (73) | nunca colocadas; o palco usa odori1 e odori2 |
| obasan2 (74) | colocada em uma cena (0x2B3FB8), sem fala; quando aparece não foi decodificado |

## Itens e monstros
- Kind 12: Rope (1, descrição "Bundled Medicinal") e Mallet (2, "Will shrink an opponent"): sem ícone e sem outra referência encontrada ao nome. O efeito não foi rastreado.
- Kind 12/8 "?" ("If you have this....") é usado (entrada da segunda torre).
- Espécie 0x30 "Guy": tem nome na tabela; nenhum código que a crie foi achado no decomp. Salaman (0x2F) é usado (Fire Crystal).

## Restos de desenvolvimento
- Roteiro em japonês na sobra de setores: TOWN.BIN (66 blocos, 0x2D4013..0x87BDA3, com cópias repetidas) e DUNGEON.BIN (12 blocos), com notas de direção
  (ex.: 0x7F2492 "os dois saem andando automaticamente").
- Caminhos `vx035\data\sn\SENGEI00-10.BIN` (0x7F877D), símbolos `F_show970906_tmp`/`SHOW970906_VER` (0x80D7C4; data no nome: 06/09/97),
  `FNO_nouse___168/170`, mensagens de cartão em japonês (MAIN.BIN 0x269148).
- DUMMY_.STR e DUMMYM.STR: nenhuma referência ao setor.

## Usado no original e ausente no remake (implementado em 2026-12-15, ver o fim)
- `TOP_WS.STR` (6,3 s, aproximação da torre até a janela vermelha): toca ao entrar no andar 40 com o bit 0xA2 desligado
  (`action_control_dispatch_g00352.c`, cena 33, OVMOVIE 0x1A30).
- mie (39) e kei (40): dançarinas do teatro com falas (TOWN.BIN 0x4BA498 em diante). Palco original: Vivian, mie, kei, odori1, odori2.
  O remake usa odori1..4.
- ett (32): moradora idosa na cidade (0x2B3DEC), ex-namorada do "Romi the prayer"; fala do pote de óleo e dá uma Big Pita (0x2DC31D).

Arquivos extraídos (sprites, GIFs, textos com falante, filme): `../OriginalUnused/` (fora do git e do build).

## Colocados no remake (2026-12-15)
Código: `TowerGameController.ForgottenResidents.cs`, `TowerGameController.TowerTopMovie.cs`; pontos e prévias em `Validation/ForgottenResidents`.
- **Original:** TOP_WS ao entrar no 40F até o Beldo ser vencido; Mie e Kei no palco (entre a Vivian e odori1/odori2) e nas conversas
  depois do show (falas do disco; posição e saída são encenação do remake); Ett ao norte, perto do Isaac, depois de aceito o pedido dos moinhos.
  O trecho "This is something we made at home..." + Big Pita (0x2DC601) é uma sub-rotina chamada nos dois roteiros (Ett e Isaac); no rascunho
  japonês ele é do Isaac. Ainda **não** foi implementado.
- **Pedido do dono (lugares e falas não são do original):** coelhinha slot 81 no caça-níqueis; obasan nas duas clínicas e na barraca do Shin;
  hunter4 na ferraria e na clínica 2; baba perto da fonte e no teatro; kyaku na barraca de camisetas, nas rebatidas e no boliche.
- slot 81: `Tools/extract_casino_bunny.py` (texturas só na VRAM da captura do caça-níqueis). Não tem arte HD.
