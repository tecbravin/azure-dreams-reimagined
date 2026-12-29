# Vozes dos diálogos na versão japonesa (SLPM-86047)

Lista completa: `../extracted_assets/japan_rom/voices.csv` (uma linha por disparo: módulo, offset, falante, fala, arquivo STR,
arquivo XA, canal, setores, segundos) e `voices_unused.csv`. Refazer: `python Tools/list_japanese_voices.py`.

## Onde é disparada
No roteiro, pelo comando `0x1D` logo antes do texto da fala (`script_play_voice_cue`, decomp `src/engine/script/opcode_29_dispatch_command.c`):
- palavra 1: canal XA << 24 | número do arquivo STR << 19 | primeiro setor
- palavra 2: arquivo XA << 24 | último setor
Os setores contam do início do STR. O número do STR é a letra do nome: 0 = A02301AK ... 16 = Q_GUY_M (tabela de posições em SLPM 0x41398).
A versão americana retirou esses comandos dos roteiros da cidade. Os 11 que restaram, na cena do Beldo, tocam efeitos sonoros: o disco americano não tem voz em inglês.

## O que há em cada arquivo
| STR | Falas |
|---|---|
| STRT/A02301AK | Nico (casa e fonte), Ghosh, Chero |
| STRT/B01203BM | Fur e a loja geral |
| STRT/C00304AP | Selfi (cidade e 2º andar da torre) |
| STRT/D00601BG | Mia |
| STRT/E00505AM | Patty e o restaurante (inclui os nomes dos pratos) |
| STRT/F00704AL | Vivian, Fon, teatro |
| STRT/G00508AN | Cherrl, Hush, Nadia |
| STRT/H00401BH | Prólogo com Guy e Wreath; Beldo no 31º andar |
| STRT/I00402BJ | Casa do Koh: Jorda, Wreath, Weedy e visitas da manhã |
| STRT/J00121AG | Resposta das garotas aos presentes (textos no SLPM; quem fala é definido pelo jogo) |
| STRT/K00402AM | Ghosh |
| STRT/L00210EO | Kewne. Só 25 das 134 gravações têm disparo; o resto (7 min) não é usado |
| STRT/M00101BL | Voz da escolha do nome |
| STRT/N02701DQ, O00601FE | Moradores e caçadores; muitos têm só a saudação gravada, com texto longo depois |
| STR/P00104AB | 25 sons curtos, sem disparo encontrado nos roteiros |
| STR/Q_GUY_M | Final com Beldo, Kewne e Guy |

## Limites
- Um disparo só entra na lista se uma gravação começa exatamente naquele setor, arquivo e canal.
- O falante vem do comando de página (`0x57`) mais próximo; pode errar em trechos chamados como sub-rotina. Os disparos sem texto são quase todos sub-rotinas (gritos, nomes de pratos).
- Ninguém ouviu as gravações para conferir. TOWN.BIN repete cenas: a mesma gravação pode ter vários disparos.

## No jogo
Configurações → Narração. `Tools/build_japanese_narration.py --install` casa cada fala do remake com a gravação; código em `Narration.cs` e `TowerGameController.Narration.cs`.
