# CLAUDE.md — Azure Dreams Reimagined

Remake em Unity do jogo de PlayStation 1 **Azure Dreams** (Konami, NTSC-U `SLUS_006.14`): fiel ao original em dados,
regras, textos e mapas, com gráficos e mídia redesenhados. Responder ao usuário em **português**.

**Este arquivo tem só regras que valem hoje. Mantenha-o curto: ele é lido inteiro em toda conversa.**
- O que mudou, por quê, medições e testes: seção datada **no fim de `Documentation/HISTORY.md`** (1,5 MB: pesquisar pelo
  nome do recurso, nunca ler inteiro; a nota mais nova prevalece sobre a antiga).
- Aqui só entra regra nova que alguém quebraria sem saber; regra que deixou de valer sai daqui.
- Onde está cada coisa: `Documentation/CODE_INDEX.md` (pesquisar). Trabalho em andamento: `HANDOFF.md`. Protocolo entre agentes: `AGENTS.md`.

## Regra de ouro: "original" = fonte extraída

Pedido de algo **original** (texto, regra, tabela, posição, timing, som, sprite): **não invente**, busque nesta ordem:

1. `../azure-dreams-decomp-master/` — decompilação em **C** (`src/`, `include/`, `docs/`): fórmulas, tabelas, IA, eventos.
2. `../extracted_assets/` — dados e gráficos já extraídos do disco.
3. Disco: `../MAIN`, `../TOWN`, `../DUNGEON`, `../STR`, `../STRT`, `../SLUS_006.14`, `../Azure Dreams.bin`.
4. `../community/`, `Documentation/Community/`, `Documentation/References/` — guias (provisórios: confirmar no decomp).
5. `../Azure Dreams (USA) Game Manual.pdf`, `../pro_grammar's RNG guide to Azure Dreams.txt`.

Sem evidência na fonte, diga isso e marque o que é suposição. Cite a fonte (função, offset) em comentário junto do valor.

## Pastas

| Pasta (`Projetos Pessoais/Azure/`) | O que é |
|---|---|
| `Azure Dreams Reimagined/` | este projeto Unity (git) |
| `_Redesigned assets/` | fontes da arte/mídia nova |
| `extracted_assets/reimagined_pipeline/` | intermediários dos scripts `Tools/` (nunca dentro do projeto) |
| `AzureDreams/` | core C# puro; `python Tools/sync_core.py` testa e copia a DLL para `Assets/Plugins` |
| `Builds/`, `Tools/` (raiz) | builds gerados; ferramentas externas (ffmpeg...) |
| `Old Files/` | aposentados (só consulta; algumas pastas são fonte de `--restore`, não apagar) |
| `bkp/`, `azure-decomp*`, `azure-main`, `extracted`, `extracted_re`, `*.iso` | **não usar** |

- Unity **6000.6.7f1**, URP, alvo **WebGL**. Cena principal: `Assets/AzureDreams/Scenes/ReimaginedDemo.unity`; interiores em
  `Scenes/Interiors/Interior_XX_*.unity`.
- `Assets/AzureDreams/Scripts/`: `TowerGameController` é `partial`, um arquivo por recurso (`TowerGameController.<Recurso>.cs`).
  Recurso novo = arquivo partial novo. `Assets/Scripts/` é legado ainda usado por prefabs.
- `Assets/StreamingAssets/` vai inteiro para o build: sem dados brutos nem diagnóstico. `Validation/` e `ArtExperiments/` ficam fora do git.

## Clássico × Redesigned (Reimagined)

- Original no caminho normal; redesenhado no MESMO caminho dentro de `Reimagined/` (em `Resources` e em `StreamingAssets/Media`).
  Clássico nunca lê `Reimagined`. Efeitos gráficos novos são só do Redesigned. Nunca sobrescrever o original.
- **Carregar sempre com `AssetMode.Load`** (ou `AssetMode.LoadLocal` para o caminho exato), nunca `Resources.Load`: no navegador
  quase tudo vem de pacotes que `Resources` não enxerga. Mídia: `AssetMode.ResolveMedia`. Soltar textura: `WebDeferredResources.Unload`.
- `Resources/Reimagined/media_overlay.txt` é gerado pelo Editor. Músicas clássicas: `Tools/adsnd`.

## Como trabalhar

- **Não conduzir o Play nem gravar saves/PlayerPrefs do dono.** Testar com objetos isolados no Editor parado (`Validation/<Tarefa>/`)
  e limpar a cena no fim. Vários agentes editam a mesma árvore: não desfazer mudança alheia.
- Compilar: `unity recompile --project-path <projeto> --format json`. Não editar scripts durante um build.
- Antes de edição arriscada, cópia em `~/edits/orig/`. Nunca mover/renomear asset sem o `.meta`. Antes de remover um asset, procurar o
  GUID e o caminho em texto; duplicatas costumam ser intencionais.
- Relatar o que não foi testado (partida, navegador, celular). Depois de criar/renomear scripts: `python Tools/build_code_index.py`.
- Procurando otimizações: ver antes `python Documentation/check_performance_ledger.py` e `python Documentation/asset_ledger.py`.

## Decisões do dono (não reabrir)

- Usar o hardware atual para ficar mais bonito; não reduzir arte visível. Imagens: só economia **sem perda** (vídeo e música podem
  ser recomprimidos). Melhor demorar mais para abrir do que mostrar arte faltando (vale no celular).
- **Não quer:** música própria para os chefes da segunda torre, aviso "[E] Falar/Abrir", lista de missões, barra de vida de chefe,
  indicador de zoom, halo no Maço de Ervas, noite na cidade, janelas acesas, fumaça de chaminé, vaga-lumes na cidade.
- **Sem som/efeito:** andar contra parede; passos na cidade e nos prédios; poeira ao deslizar no gelo safira; vento e passos na torre (as duas).
- UI no tema **azul**; dourado novo só para recordes e dinheiro. Texto mínimo 16, escolhas 20, diálogo em até 3 linhas.
- Esquiva corrigida em relação ao bug do original: manter.

## Regras técnicas que quebram fácil

**Texto e UI**
- Todo texto por `T(en, pt)`; a chave é o inglês. Texto novo precisa de entrada em `Resources/Localization/` (`Spanish`, `EuropeanMenu`
  de/fr, `Italian`, `Russian`, `JapaneseMenu`, `Chinese`), senão aparece em inglês. Mudar o inglês de uma fala tira a voz dela.
- Caractere novo em japonês/chinês: conferir com `glyphs.py` (`Validation/Japanese`, `Chinese`); refazer com `Tools/build_language_fonts.py`.
- Fala passa por `DrawDialogueText` (narração). `_message = x` **acrescenta** uma linha ao log.
- `useGUILayout = false`: nada de `GUILayout`. Janela nova: `FlexWindow`; listas: `HudForm`; texto: `CrispLabel`/`DrawHudText`.
  Conferir com `bash Validation/TextFit/run.sh`. Botão novo no HUD consulta `HudCoveredByMenu`.
- Dicas de tecla vêm do mapeamento atual (`BindingLabel`, `WithInteractHint`), nunca letra fixa.

**Saves e seeds**
- Chaves `ad_town_` só por `TownSaveVariables`. Códigos de seed já compartilhados valem para sempre: opção nova antes de `Count`, sem
  reordenar nem mudar padrões, listas de sorteio ou `SeedSalt` (`Validation/Seeding/Golden.cs`). Conteúdo novo de andar não pode mudar andares com seed.

**Torre**
- Turnos em fases: Koh → familiares → monstros. Na última fase usar `_towerTurnPlayerFrom`; a casa de um monstro é `Cell`, não a posição do
  sprite. Som/efeito na decisão do monstro: `PlayRetailSound`, `SpawnFx` ou `QueueMonsterSpriteAction`. Ver `WalkTogether.cs`.
- Monstro que nasce durante o planejamento: `IsReservedThisTurn` + `ReserveSpawnTile`. "É monstro da torre?": `IsTowerMonster(species)`.
- Teleporte novo respeita `IsCaptured`; dano direto novo passa por `ChaosBarrier`; cura de MP por `PureHeartGain`; redução de atributo
  consulta `ResistsDebuff`. `SpawnFx` não desenha com Partículas desligada (padrão no celular): o que informa o jogador precisa de alternativa.
- Magia nova: `SpellCue` (já sai com luz e som) e, acima do id 54, as tabelas citadas em `HISTORY.md` ("Ids de magia 55").

**Arte instalada (folhas juntadas)**
- Folhas HD e muitas clássicas não estão mais em grade: `<nome>_Pack.txt` diz onde está cada quadro. **Ferramenta que lê a folha
  instalada exige `--unpack`; depois de instalar arte, `--install`:** monstros `Tools/pack_monster_atlases.py`, moradores
  `pack_resident_atlases.py`, Koh/armas/clássicas `pack_sheets.py`, moto `pack_aura_bike.py`, Beldo `pack_beldo_boss.py`,
  pisos `pack_tower_tiles.py` (+ `optimize_png_lossless.py`), salas e fachadas `crop_interior_pages.py` (`--restore` antes de mudar UV).
- Pivô/célula: `Rendering.SpriteCells`, nunca `sprite.pivot`/`rect`/`bounds`. Folhas indexadas dos monstros fora de otimizador de PNG
  (`Tools/check_indexed_atlases.py`). Instaladores antigos `install_*_hd.py` desfazem correções: pesquisar a espécie/pessoa no histórico antes.
- Cor nova de monstro = LUT, não atlas novo (`Documentation/MonsterHDColorVariants.md`).
- Compressão da Unity exige lados múltiplos de 4 (com mipmaps, potência de 2). `Monsbaiya.obj` com `meshCompression: 0`; os 8 modelos de
  `TownHumanoidView` com Read/Write.

**Shaders e render**
- Ler a página com `PAGE(uv)` em `TownCaptured` e `InteriorObjectSurface`. Ruído: `AzureNoiseTap`. Nada usa stencil (profundidade sem ele).
- Shader criado por código entra na lista de aquecimento de `FramePacing.cs`. Material da cidade em `Materials/TownCaptured`: `_FaceSide: -1`.
- A cidade é mostrada espelhada pela câmera (`TownMirror.cs`); as coordenadas não mudam. `TownSurfaceCulling` é o último passo de `BuildTownMap`.
- Sol da cidade (`TowerGameController.SunAndDepth.cs`): a direção vem de `ActorGroundShadow.LightCast`; mudou ali, mudar também o vetor em
  `TownNaturalSurface.shader/.cginc`. Cenário montado ou alterado em jogo: chamar `MarkSceneryMapsStale()`.
- Textura guardada só em `MaterialPropertyBlock` é descarregada: guardar também num campo. Malha gerada igual a cada montagem: `KeptTownMesh`.
- Sem lambda que capture variável em código por quadro ou por turno (aloca mesmo sem uso).

**Navegador**
- Nunca criar outro `AudioContext`. `AudioClip.SetData` com o som inteiro e offset 0. Publicar pelo menu
  `Azure Dreams > WebGL > Unity Play`. Referência a textura em asset de pacote não é igual à da cena.
## 2026-12-31 Pisos HD (Codex)
TownInteriorScene.HdObjects + InteriorObjectSurface e RetailFloorMesh + RetailTowerTile: UV global espelhado e rotacionado em duas escalas, ajuste de exposição por paleta no bar e ferreiro, gelo uniforme no 33. Validation/Floors55/check.jpg com seis cenas em Edit Mode. Console com mensagens de render pass durante a validação. Sem Play ou build.
